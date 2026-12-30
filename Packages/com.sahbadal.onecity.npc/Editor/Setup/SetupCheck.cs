using System;
using System.Collections.Generic;
using OneCity.Core;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneCity.Npc.Editor
{
    /// <summary>Looks for mistakes and gaps in the open scene, in plain words and where possible with a fix.</summary>
    public static class SetupCheck
    {
        private const float MaxPlaceDistance = 8f;
        private const int ManyTriangles = 20000;
        private const int ManyOnMobile = 80;

        public sealed class Finding
        {
            public MessageType Kind;
            public string Text;
            /// <summary>What to select to see it, or null.</summary>
            public Object Target;
            public string FixName;
            public Action Fix;
        }

        public static List<Finding> Run()
        {
            var findings = new List<Finding>();
            string folder = CitySetup.GetFolder();
            CheckWorld(findings, folder);
            PathNetwork network = CheckNetwork(findings);

            PedestrianSystem pedestrians = CitySetup.Pedestrians;
            if (pedestrians == null)
            {
                Add(findings, MessageType.Error, "There are no people yet.", null, "Add", () => CitySetup.GetOrCreatePedestrians(folder));
                return findings;
            }

            PedestrianSettings settings = CitySetup.GetSettings(pedestrians);
            if (settings == null || new SerializedObject(pedestrians).FindProperty("_network").objectReferenceValue == null)
            {
                Add(findings, MessageType.Error, "The Pedestrian System misses its settings or its paths.", pedestrians, "Fix",
                    () => CitySetup.GetOrCreatePedestrians(folder));
                return findings;
            }

            CheckCrowd(findings, settings);
            CheckCharacters(findings, settings);
            CheckMinds(findings, pedestrians, settings);
            CheckPlaces(findings, pedestrians, network);
            CheckEvents(findings, settings);
            CheckPlayer(findings, pedestrians);
            CheckAnimations(findings, settings);
            return findings;
        }

        private static void CheckWorld(List<Finding> findings, string folder)
        {
            CityWorld[] worlds = Object.FindObjectsByType<CityWorld>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (worlds.Length == 0)
            {
                Add(findings, MessageType.Error, "There is no City World, so there is no time and no population.", null, "Add",
                    () => CitySetup.GetOrCreateWorld(folder));
                return;
            }
            if (worlds.Length > 1)
                Add(findings, MessageType.Error, $"There are {worlds.Length} City Worlds. Keep only one.", worlds[1]);

            var data = new SerializedObject(worlds[0]);
            if (data.FindProperty("_timeSettings").objectReferenceValue == null || worlds[0].PopulationProfile == null)
                Add(findings, MessageType.Error, "The City World misses its time or population settings.", worlds[0], "Fix",
                    () => CitySetup.GetOrCreateWorld(folder));
        }

        private static PathNetwork CheckNetwork(List<Finding> findings)
        {
            PathNetwork[] networks = Object.FindObjectsByType<PathNetwork>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (networks.Length == 0 || networks[0].LinkCount == 0)
            {
                Add(findings, MessageType.Error, "There are no footpaths. Use 'Set up my city' on the Start page.", networks.Length > 0 ? networks[0] : null);
                return null;
            }
            if (networks.Length > 1)
                Add(findings, MessageType.Warning, $"There are {networks.Length} Path Networks. People use only the one in their Pedestrian System.", networks[1]);

            PathGraph graph = networks[0].BuildGraph();
            if (graph.ComponentCount > 1)
            {
                Add(findings, MessageType.Warning, $"The footpaths are in {graph.ComponentCount} separate parts. People cannot walk from one to another. "
                    + "Add crossings in the Scene view, or raise Max Road Width in Auto Footpath and generate again.", networks[0]);
            }
            if (graph.EntranceCount == 0)
                Add(findings, MessageType.Warning, "No point is an entrance, so people have no home to come from. Mark some in the Path Network.", networks[0]);
            return networks[0];
        }

        private static void CheckCrowd(List<Finding> findings, PedestrianSettings settings)
        {
            PopulationProfile profile = CitySetup.World != null ? CitySetup.World.PopulationProfile : null;
            if (profile == null)
                return;
            if (profile.MaxPopulation == 0)
                Add(findings, MessageType.Warning, "The population is 0, so the city stays empty. Set it on the Crowd page.", profile);
            if (profile.MaxPopulation > settings.MaxPedestrians)
            {
                Add(findings, MessageType.Warning, $"The city wants {profile.MaxPopulation} people, but the limit is {settings.MaxPedestrians}.", settings, "Raise the limit",
                    () => CitySetup.SetCrowd(profile.MaxPopulation));
            }

            bool isMobile = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            if (isMobile && settings.GetDrawing(CrowdPlatform.Mobile).MaxVisible > ManyOnMobile)
                Add(findings, MessageType.Warning, $"More than {ManyOnMobile} people drawn at once is a lot for a headset. Lower it on the Devices page.", settings);
        }

        private static void CheckCharacters(List<Finding> findings, PedestrianSettings settings)
        {
            int found = 0;
            foreach (GameObject character in settings.Characters)
            {
                if (character == null)
                {
                    Add(findings, MessageType.Warning, "A character in the settings is missing. Make the characters again on the People page.", settings);
                    continue;
                }
                found++;
                if (character.GetComponentInChildren<Animator>() == null)
                    Add(findings, MessageType.Warning, $"Character '{character.name}' has no Animator, so it will slide without moving.", character);

                else
                    CheckController(findings, character);

                int triangles = CountTriangles(character, out bool hasSimpler);
                if (triangles > ManyTriangles && !hasSimpler)
                {
                    Add(findings, MessageType.Warning, $"Character '{character.name}' has {triangles:N0} triangles and no simpler shape for people further away. "
                        + "Turn on Generate Mesh LODs in its model, or make it with the Character Maker.", character);
                }
            }
            if (found == 0)
                Add(findings, MessageType.Info, "People are simple capsules. Give them characters on the People page.", settings);
        }

        private static void CheckController(List<Finding> findings, GameObject character)
        {
            RuntimeAnimatorController used = character.GetComponentInChildren<Animator>().runtimeAnimatorController;
            if (used is AnimatorOverrideController changed)
                used = changed.runtimeAnimatorController;
            if (used == null)
                Add(findings, MessageType.Warning, $"Character '{character.name}' has no Animator Controller, so it will slide without moving.", character);
            else if (used is UnityEditor.Animations.AnimatorController controller
                     && !Array.Exists(controller.parameters, parameter => parameter.name == "Speed" && parameter.type == AnimatorControllerParameterType.Float))
                Add(findings, MessageType.Warning, $"The controller '{controller.name}' has no float named 'Speed', so '{character.name}' does not walk.", controller);
        }

        private static int CountTriangles(GameObject character, out bool hasSimpler)
        {
            int triangles = 0;
            hasSimpler = character.GetComponentInChildren<LODGroup>() != null;
            foreach (SkinnedMeshRenderer renderer in character.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                Mesh mesh = renderer.sharedMesh;
                if (mesh == null)
                    continue;
                for (int i = 0; i < mesh.subMeshCount; i++)
                    triangles += (int)mesh.GetIndexCount(i) / 3;
                hasSimpler |= AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)) is ModelImporter { generateMeshLods: true };
            }
            return triangles;
        }

        private static void CheckMinds(List<Finding> findings, PedestrianSystem pedestrians, PedestrianSettings settings)
        {
            if (settings.Minds.Count == 0)
            {
                Add(findings, MessageType.Info, "People have no goals and only stroll around.", settings, "Give goals",
                    () => PedestrianSystemEditor.AddStarterMind(pedestrians));
            }
            foreach (NpcMind mind in new HashSet<NpcMind>(settings.Minds))
            {
                if (mind == null)
                    continue;
                try
                {
                    foreach (string problem in new MindModel(mind).Problems)
                        Add(findings, MessageType.Warning, $"Mind '{mind.name}': {problem}", mind);
                }
                catch (InvalidOperationException exception)
                {
                    Add(findings, MessageType.Error, exception.Message, mind);
                }
            }
        }

        private static void CheckPlaces(List<Finding> findings, PedestrianSystem pedestrians, PathNetwork network)
        {
            Place[] places = Object.FindObjectsByType<Place>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (places.Length == 0)
            {
                Add(findings, MessageType.Info, "There are no benches, shops or other places to use.", null, "Find them",
                    () => PedestrianSystemEditor.FindPlaces(pedestrians));
                return;
            }

            var tooFar = new List<Place>();
            foreach (Place place in places)
            {
                if (place.Type == null)
                    Add(findings, MessageType.Warning, $"'{place.name}' has no Place Type, so nobody uses it.", place);
                else if (network != null && !PlaceFinder.TryFindPath(network, place.transform.position, MaxPlaceDistance, out _))
                    tooFar.Add(place);
            }
            if (tooFar.Count == 0)
                return;
            Add(findings, MessageType.Warning, $"{tooFar.Count} places are more than {MaxPlaceDistance} m from a footpath, so nobody uses them, "
                + $"for example '{tooFar[0].name}'.", tooFar[0], "Remove them", () =>
            {
                foreach (Place place in tooFar)
                {
                    if (place != null)
                        Undo.DestroyObjectImmediate(place);
                }
            });
        }

        private static void CheckEvents(List<Finding> findings, PedestrianSettings settings)
        {
            bool hasShelter = false;
            foreach (Place place in Object.FindObjectsByType<Place>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                hasShelter |= place.Type != null && place.Type.Shelter != ShelterKind.None;

            foreach (CityEvent cityEvent in CitySetup.FindEvents())
            {
                if (cityEvent.Event == null)
                {
                    Add(findings, MessageType.Warning, $"City Event '{cityEvent.name}' has no Crowd Event.", cityEvent);
                    continue;
                }
                if (cityEvent.Event.Responses.Count == 0)
                    Add(findings, MessageType.Warning, $"Nobody does anything in '{cityEvent.Event.name}'. Add a response to it.", cityEvent.Event);
                if (!hasShelter && cityEvent.Event.Responses.Exists(response => response.Behaviour == CrowdBehaviour.TakeShelter))
                {
                    Add(findings, MessageType.Info, $"People want to take shelter in '{cityEvent.Event.name}', but no place gives any. "
                        + "Choose a shelter for shops or bus stops on the Places page.", settings);
                }
            }
        }

        private static void CheckPlayer(List<Finding> findings, PedestrianSystem pedestrians)
        {
            bool hasViewer = new SerializedObject(pedestrians).FindProperty("_viewer").objectReferenceValue != null;
            if (!hasViewer && Camera.main == null)
            {
                Add(findings, MessageType.Warning, "No camera has the tag MainCamera, so people are drawn around the Pedestrian System and not around the player. "
                    + "Set the tag, or choose the Viewer in the Pedestrian System.", pedestrians);
            }
            if (Object.FindFirstObjectByType<AudioListener>() == null)
                Add(findings, MessageType.Warning, "Nothing can be heard, because there is no Audio Listener. Add one to the camera of the player.", Camera.main);
            if (Object.FindFirstObjectByType<CrowdObstacle>() == null)
                Add(findings, MessageType.Info, "People do not notice the player.", null, "Fix", () => CitySetup.MarkPlayer());
        }

        // One line for all, because a missing animation is not a mistake: people just stand still for it.
        private static void CheckAnimations(List<Finding> findings, PedestrianSettings settings)
        {
            var known = new HashSet<string>();
            foreach (GameObject character in settings.Characters)
            {
                Animator animator = character != null ? character.GetComponentInChildren<Animator>() : null;
                if (animator == null || !(animator.runtimeAnimatorController is UnityEditor.Animations.AnimatorController controller))
                    continue;
                foreach (AnimatorControllerParameter parameter in controller.parameters)
                    known.Add(parameter.name);
            }
            if (known.Count == 0)
                return;

            var missing = new SortedSet<string>();
            foreach (NpcMind mind in settings.Minds)
            {
                for (int i = 0; mind != null && i < mind.Actions.Count; i++)
                {
                    // With something in the hand, the arm moves by itself.
                    if (mind.Actions[i] != null && mind.Actions[i].Props.Count == 0)
                        AddMissing(missing, known, mind.Actions[i].Animation);
                }
            }
            foreach (PlaceType type in settings.PlaceTypes)
            {
                if (type != null)
                    AddMissing(missing, known, type.Animation);
            }
            foreach (CityEvent cityEvent in CitySetup.FindEvents())
            {
                for (int i = 0; cityEvent.Event != null && i < cityEvent.Event.Responses.Count; i++)
                {
                    if (cityEvent.Event.Responses[i].Props.Length == 0)
                        AddMissing(missing, known, cityEvent.Event.Responses[i].Animation);
                }
            }
            if (missing.Count > 0)
            {
                Add(findings, MessageType.Info, $"Optional: there is no animation for {string.Join(", ", missing)}, so people just stand while doing it. "
                    + "To change that, add files with these names to the Animations folder and make the characters again.", settings);
            }
        }

        private static void AddMissing(SortedSet<string> missing, HashSet<string> known, string animation)
        {
            if (!string.IsNullOrEmpty(animation) && !known.Contains(animation))
                missing.Add(animation);
        }

        private static void Add(List<Finding> findings, MessageType kind, string text, Object target, string fixName = null, Action fix = null) =>
            findings.Add(new Finding { Kind = kind, Text = text, Target = target, FixName = fixName, Fix = fix });
    }
}
