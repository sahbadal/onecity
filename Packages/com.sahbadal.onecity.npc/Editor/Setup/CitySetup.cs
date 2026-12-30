using System;
using System.Collections.Generic;
using OneCity.Core;
using OneCity.Core.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneCity.Npc.Editor
{
    public enum CrowdLevel
    {
        Quiet,
        Normal,
        Busy,
        Packed
    }

    /// <summary>What to add to the open scene.</summary>
    [Serializable]
    public sealed class SetupOptions
    {
        public string Folder = "";
        public CrowdLevel Crowd = CrowdLevel.Normal;
        public bool AddGoals = true;
        public bool AddPlaces = true;
        public bool AddEvents = true;
        public bool MarkPlayer = true;
        public bool AddSpeech = true;
        public bool AddSound = true;
    }

    /// <summary>Everything the Setup window does, also for use from your own editor scripts. Whatever the scene already has is kept.</summary>
    public static class CitySetup
    {
        private const string NetworkName = "Path Network";
        private const string EventsName = "City Events";
        private const int MinCrowd = 10;
        private const int MaxCrowd = 1500;
        private const float RoadWidthStep = 4f;
        private const float WidestRoad = 24f;

        public static CityWorld World => Object.FindFirstObjectByType<CityWorld>();
        public static PathNetwork Network => Object.FindFirstObjectByType<PathNetwork>();
        public static PedestrianSystem Pedestrians => Object.FindFirstObjectByType<PedestrianSystem>();

        /// <summary>Sets up the open scene in one go. Returns what was done, one line per step.</summary>
        /// <exception cref="InvalidOperationException">No footpath was found. The message says what to do.</exception>
        public static List<string> Run(SetupOptions options)
        {
            var report = new List<string>();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Set Up City");
            int group = Undo.GetCurrentGroup();
            try
            {
                bool isNewCity = World == null;
                PathNetwork network = GetOrCreateNetwork();
                if (network.LinkCount == 0)
                    report.Add(GenerateFootpaths(network));
                else
                    report.Add($"Footpaths: kept the {network.LinkCount} paths that are there.");

                string folder = GetFolder(options.Folder);
                GetOrCreateWorld(folder);
                PedestrianSystem pedestrians = GetOrCreatePedestrians(folder);
                report.Add(isNewCity ? "City: clock, population and people were added." : "City: kept the clock and population that are there.");

                if (isNewCity)
                    report.Add($"Crowd: {SetCrowd(options.Crowd)} people at the busiest time.");
                if (!isNewCity)
                    report.Add(AddNewest(pedestrians));
                if (options.AddGoals && GetSettings(pedestrians).Minds.Count == 0)
                {
                    PedestrianSystemEditor.AddStarterMind(pedestrians);
                    report.Add("Goals: office workers, students, tourists and seniors, each with their own day.");
                }
                if (options.AddPlaces)
                    report.Add($"Places: {PedestrianSystemEditor.FindPlaces(pedestrians)}");
                if (options.AddEvents)
                    report.Add(AddStarterEvents(folder));
                if (options.MarkPlayer)
                    report.Add(MarkPlayer());
                if (options.AddSpeech)
                    report.Add(AddSpeech(folder));
                if (options.AddSound && GetSettings(pedestrians).Sounds == null)
                    report.Add(AddSimpleSounds());
                return report;
            }
            finally
            {
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkAllScenesDirty();
            }
        }

        /// <summary>Makes the footpaths, also for roads that have them built in and for wide roads. Returns a short summary.</summary>
        public static string GenerateFootpaths(PathNetwork network)
        {
            var settings = network.GetComponent<AutoFootpath>();
            string summary;
            try
            {
                summary = AutoFootpathEditor.Generate(settings);
            }
            catch (InvalidOperationException) when (AutoFootpathEditor.ChooseRoadsWithFootpath(settings))
            {
                summary = AutoFootpathEditor.Generate(settings) + " They are the raised edges of your roads.";
            }

            // Separate parts mostly mean that the roads are too wide for a crossing.
            int parts = network.BuildGraph().ComponentCount;
            float width = settings.MaxRoadWidth;
            for (float wider = width + RoadWidthStep; parts > 1 && wider <= WidestRoad; wider += RoadWidthStep)
            {
                SetMaxRoadWidth(settings, wider);
                string widerSummary = AutoFootpathEditor.Generate(settings);
                int widerParts = network.BuildGraph().ComponentCount;
                if (widerParts >= parts)
                    continue;
                parts = widerParts;
                width = wider;
                summary = $"{widerSummary} Crossings are made over roads of up to {wider:0} m.";
            }
            if (settings.MaxRoadWidth > width)
            {
                SetMaxRoadWidth(settings, width);
                AutoFootpathEditor.Generate(settings);
            }
            return $"Footpaths: {summary}";
        }

        private static void SetMaxRoadWidth(AutoFootpath settings, float width)
        {
            var data = new SerializedObject(settings);
            data.FindProperty("_maxRoadWidth").floatValue = width;
            data.ApplyModifiedProperties();
        }

        /// <summary>The settings folder that the scene uses, or the one that a new setup would use.</summary>
        public static string GetFolder(string wanted = "")
        {
            PedestrianSettings settings = GetSettings(Pedestrians);
            if (settings != null)
                return GetFolderOf(settings);
            if (!string.IsNullOrWhiteSpace(wanted))
                return wanted.Trim().TrimEnd('/');
            // Each scene gets its own, so that changing one city does not change another.
            string sceneName = EditorSceneManager.GetActiveScene().name;
            return string.IsNullOrEmpty(sceneName) ? SettingsAssets.DefaultFolder : $"Assets/OneCity/{sceneName}";
        }

        public static string GetFolderOf(Object asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            return string.IsNullOrEmpty(path) ? SettingsAssets.DefaultFolder : path.Substring(0, path.LastIndexOf('/'));
        }

        public static PedestrianSettings GetSettings(PedestrianSystem pedestrians) => pedestrians == null
            ? null
            : new SerializedObject(pedestrians).FindProperty("_settings").objectReferenceValue as PedestrianSettings;

        public static PathNetwork GetOrCreateNetwork()
        {
            PathNetwork network = Network;
            if (network == null)
            {
                network = new GameObject(NetworkName).AddComponent<PathNetwork>();
                Undo.RegisterCreatedObjectUndo(network.gameObject, "Create Path Network");
            }
            if (network.GetComponent<AutoFootpath>() == null)
                Undo.AddComponent<AutoFootpath>(network.gameObject);
            return network;
        }

        public static CityWorld GetOrCreateWorld(string folder)
        {
            CityWorld world = World;
            if (world == null)
                return CityWorldCreator.Create(folder);

            var data = new SerializedObject(world);
            Fill<CityTimeSettings>(data.FindProperty("_timeSettings"), folder);
            Fill<PopulationProfile>(data.FindProperty("_populationProfile"), folder);
            data.ApplyModifiedProperties();
            return world;
        }

        public static PedestrianSystem GetOrCreatePedestrians(string folder)
        {
            PedestrianSystem pedestrians = Pedestrians;
            if (pedestrians == null)
                return PedestrianSystemCreator.Create(Network, folder);

            var data = new SerializedObject(pedestrians);
            Fill<PedestrianSettings>(data.FindProperty("_settings"), folder);
            SerializedProperty network = data.FindProperty("_network");
            if (network.objectReferenceValue == null)
                network.objectReferenceValue = Network;
            data.ApplyModifiedProperties();
            return pedestrians;
        }

        /// <summary>Fits the number of people to the size of the city. Returns that number.</summary>
        public static int SetCrowd(CrowdLevel level)
        {
            int people = SuggestCrowd(level, MeasurePaths(Network));
            SetCrowd(people);
            return people;
        }

        public static void SetCrowd(int people)
        {
            PopulationProfile profile = World != null ? World.PopulationProfile : null;
            if (profile != null)
            {
                Undo.RecordObject(profile, "Set Crowd");
                profile.MaxPopulation = people;
                EditorUtility.SetDirty(profile);
            }

            PedestrianSettings settings = GetSettings(Pedestrians);
            if (settings == null || settings.MaxPedestrians >= people)
                return;
            var data = new SerializedObject(settings);
            data.FindProperty("_maxPedestrians").intValue = people;
            data.ApplyModifiedProperties();
        }

        internal static int SuggestCrowd(CrowdLevel level, float metresOfPath)
        {
            float metresPerPerson = level == CrowdLevel.Quiet ? 80f : level == CrowdLevel.Normal ? 40f : level == CrowdLevel.Busy ? 20f : 8f;
            return Mathf.Clamp(Mathf.RoundToInt(metresOfPath / metresPerPerson / 5f) * 5, MinCrowd, MaxCrowd);
        }

        public static float MeasurePaths(PathNetwork network)
        {
            float metres = 0f;
            for (int i = 0; network != null && i < network.LinkCount; i++)
            {
                PathNetwork.Link link = network.GetLink(i);
                if (!link.IsCrossing)
                    metres += Vector3.Distance(network.GetPosition(link.A), network.GetPosition(link.B));
            }
            return metres;
        }

        /// <summary>Adds rain, an explosion and a festival, ready to be started.</summary>
        public static string AddStarterEvents(string folder)
        {
            var known = new HashSet<CrowdEvent>();
            foreach (CityEvent cityEvent in FindEvents())
            {
                known.Add(cityEvent.Event);
                AddEffect(cityEvent);
            }

            int added = 0;
            foreach (CrowdEvent crowdEvent in StarterEvents.LoadOrCreate($"{folder}/Events"))
            {
                if (known.Contains(crowdEvent))
                    continue;
                AddEvent(crowdEvent);
                added++;
            }
            return added == 0 ? "Events: kept those that are there." : $"Events: added {added}. Start them from the Events page while the game runs, or from your game.";
        }

        public static CityEvent[] FindEvents() => Object.FindObjectsByType<CityEvent>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);

        /// <summary>Puts an event in the middle of the footpaths. Move it to where it should happen.</summary>
        public static CityEvent AddEvent(CrowdEvent crowdEvent)
        {
            GameObject parent = GameObject.Find(EventsName);
            if (parent == null)
            {
                parent = new GameObject(EventsName);
                Undo.RegisterCreatedObjectUndo(parent, "Add City Event");
            }

            var gameObject = new GameObject(crowdEvent.name);
            gameObject.transform.SetParent(parent.transform, false);
            gameObject.transform.position = FindMiddle(Network);
            var cityEvent = gameObject.AddComponent<CityEvent>();
            var data = new SerializedObject(cityEvent);
            data.FindProperty("_event").objectReferenceValue = crowdEvent;
            data.ApplyModifiedPropertiesWithoutUndo();
            AddEffect(cityEvent);
            Undo.RegisterCreatedObjectUndo(gameObject, "Add City Event");
            return cityEvent;
        }

        // Something to see, unless the event already has it.
        private static void AddEffect(CityEvent cityEvent)
        {
            var data = new SerializedObject(cityEvent);
            SerializedProperty effect = data.FindProperty("_effect");
            if (cityEvent.Event == null || effect.objectReferenceValue != null)
                return;
            GameObject created = EventEffects.Create(cityEvent.Event.name, cityEvent.transform, $"{GetFolderOf(cityEvent.Event)}/Effects");
            if (created == null)
                return;
            Undo.RegisterCreatedObjectUndo(created, "Add Event Effect");
            effect.objectReferenceValue = created;
            data.ApplyModifiedProperties();
        }

        /// <summary>A few metres in front of the player, to try an event there.</summary>
        public static Vector3 FindSpotAhead(float distance)
        {
            Transform view = Camera.main != null ? Camera.main.transform : null;
            if (view == null)
                return FindMiddle(Network);
            var player = Object.FindFirstObjectByType<CrowdObstacle>();
            Vector3 ahead = new Vector3(view.forward.x, 0f, view.forward.z).normalized;
            return (player != null ? player.transform.position : view.position) + ahead * distance;
        }

        /// <summary>Makes people walk around the player, look and greet. Works for normal and VR players.</summary>
        public static string MarkPlayer()
        {
            if (Object.FindFirstObjectByType<CrowdObstacle>() != null)
                return "Player: people already react to it.";
            GameObject player = FindPlayer();
            if (player == null)
                return "Player: none found. Add a Crowd Obstacle to your player, so that people walk around it.";
            Undo.AddComponent<CrowdObstacle>(player);
            return $"Player: people walk around '{player.name}', look at it and greet it.";
        }

        /// <summary>Brings a city that was set up with an older version up to date. Your own changes stay.</summary>
        public static string AddNewest(PedestrianSystem pedestrians)
        {
            PedestrianSettings settings = GetSettings(pedestrians);
            string folder = GetFolderOf(settings);
            var report = new List<string>();
            var shop = AssetDatabase.LoadAssetAtPath<PlaceType>($"{folder}/Place_Shop.asset");
            if (shop != null && AssetDatabase.LoadAssetAtPath<PlaceType>($"{folder}/Place_Cafe.asset") == null)
                report.Add(OpenShops(settings, folder, shop));

            bool hasCafes = AssetDatabase.LoadAssetAtPath<PlaceType>($"{folder}/Place_Cafe.asset") != null;
            int activities = hasCafes ? StarterMind.AddNewActivities(folder, settings.Minds) : 0;
            if (activities > 0)
                report.Add("people also eat in cafés, get coffee and jog");
            if (settings.Speech != null && StarterSpeech.AddNewLines(settings.Speech) > 0)
                report.Add("they have more to say");
            if (settings.Sounds == null && !CrowdSoundMaker.HasSimpleSounds(folder))
            {
                AddSimpleSounds();
                report.Add("the city can be heard");
            }
            if (settings.Sounds != null && CrowdSoundMaker.RemoveSimpleVoices(settings.Sounds))
                report.Add("the calculated voices are gone");
            AssetDatabase.SaveAssets();
            return report.Count == 0 ? "Newest activities: already there." : $"Newest activities: {string.Join(", ", report)}.";
        }

        // Shops used to be only for looking at. Now people go in, and those that sell food are cafés.
        private static string OpenShops(PedestrianSettings settings, string folder, PlaceType shop)
        {
            PedestrianSystemEditor.AddPlaceTypes(settings);
            var cafe = AssetDatabase.LoadAssetAtPath<PlaceType>($"{folder}/Place_Cafe.asset");
            if (shop.InsideRoom == 0)
            {
                var data = new SerializedObject(shop);
                data.FindProperty("_insideRoom").intValue = 8;
                data.FindProperty("_maxInsideSeconds").floatValue = 70f;
                data.ApplyModifiedProperties();
            }

            int cafes = 0;
            foreach (Place place in Object.FindObjectsByType<Place>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (place.Type != shop)
                    continue;
                if (place.Source != null && PlaceFinder.IsFurniture(place.name, shop))
                {
                    Undo.DestroyObjectImmediate(place.gameObject);
                    continue;
                }
                if (!NameMatcher.Matches(place.name, DefaultPlaceTypes.CafeNames))
                    continue;
                var data = new SerializedObject(place);
                data.FindProperty("_type").objectReferenceValue = cafe;
                data.ApplyModifiedProperties();
                cafes++;
            }
            return $"people go into shops, and {cafes} of them are cafés and restaurants";
        }

        /// <summary>Adds a simple shop that people can be seen in, beside a footpath and as near as possible to a point.</summary>
        public static string AddOpenShop(bool isCafe, Vector3 near)
        {
            PedestrianSettings settings = GetSettings(Pedestrians);
            if (settings == null || Network == null)
                return "Set up the city first.";
            string folder = GetFolderOf(settings);
            AddNewest(Pedestrians);
            PedestrianSystemEditor.AddPlaceTypes(settings);
            var type = AssetDatabase.LoadAssetAtPath<PlaceType>($"{folder}/Place_{(isCafe ? "Cafe" : "Shop")}.asset");
            GameObject shop = OpenShopMaker.AddBesidePath(Network, type, near, settings.PeopleSize, isCafe, folder);
            if (shop == null)
                return "There is no room for it beside a footpath.";
            Selection.activeGameObject = shop;
            EditorSceneManager.MarkAllScenesDirty();
            return $"Added '{shop.name}'. It is an example: put a Place Inside on your own shops to open them in the same way.";
        }

        /// <summary>Footsteps, voices, the crowd, the city, rain and the like, until you have your own recordings.</summary>
        public static string AddSimpleSounds()
        {
            PedestrianSettings settings = GetSettings(Pedestrians);
            if (settings == null)
                return "Sound: set up the city first.";
            CrowdSounds sounds = CrowdSoundMaker.MakeSimpleSounds(GetFolderOf(settings), settings.Sounds, FindCrowdEvents());
            var data = new SerializedObject(settings);
            data.FindProperty("_sounds").objectReferenceValue = sounds;
            data.ApplyModifiedProperties();
            return "Sound: added simple footsteps, crowd, city and event sounds. Replace them with your own on the Sound page.";
        }

        /// <summary>The kinds of event that are used in this scene.</summary>
        internal static List<CrowdEvent> FindCrowdEvents()
        {
            var events = new List<CrowdEvent>();
            foreach (CityEvent cityEvent in FindEvents())
            {
                if (cityEvent.Event != null && !events.Contains(cityEvent.Event))
                    events.Add(cityEvent.Event);
            }
            return events;
        }

        /// <summary>Gives people something to say, and lets the player talk with them.</summary>
        public static string AddSpeech(string folder)
        {
            PedestrianSettings settings = GetSettings(Pedestrians);
            if (settings == null)
                return "Speech: set up the city first.";
            var data = new SerializedObject(settings);
            SerializedProperty speech = data.FindProperty("_speech");
            bool isNew = speech.objectReferenceValue == null;
            if (isNew)
            {
                speech.objectReferenceValue = StarterSpeech.LoadOrCreate(folder);
                data.ApplyModifiedProperties();
            }

            CrowdObstacle player = FindMarkedPlayer();
            if (player != null && player.GetComponent<PlayerTalk>() == null)
                Undo.AddComponent<PlayerTalk>(player.gameObject);
            string text = isNew ? "Speech: people have something to say." : "Speech: kept the lines that are there.";
            return player != null ? $"{text} '{player.name}' can talk with them." : $"{text} Add a Player Talk to your player, so that it can talk with them.";
        }

        private static CrowdObstacle FindMarkedPlayer()
        {
            foreach (CrowdObstacle obstacle in Object.FindObjectsByType<CrowdObstacle>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (obstacle.AttractsAttention)
                    return obstacle;
            }
            return null;
        }

        // In VR the camera moves with the head, so it is where the player really is.
        private static GameObject FindPlayer()
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null)
                return tagged;
            var controller = Object.FindFirstObjectByType<CharacterController>();
            if (controller != null)
                return controller.gameObject;
            return Camera.main != null ? Camera.main.gameObject : null;
        }

        /// <summary>Takes everything of OneCity out of the scene. Settings files stay.</summary>
        public static int RemoveFromScene()
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Remove OneCity");
            int group = Undo.GetCurrentGroup();
            var objects = new HashSet<GameObject>();
            AddOwners<CityWorld>(objects);
            AddOwners<PathNetwork>(objects);
            AddOwners<PedestrianSystem>(objects);
            AddOwners<CityEvent>(objects);
            AddOwners<CrowdAlarm>(objects);
            AddOwners<CrowdZone>(objects);
            AddOwners<Place>(objects);

            int removed = 0;
            foreach (GameObject item in objects)
            {
                if (item == null)
                    continue;
                if (item.TryGetComponent(out CityEvent cityEvent))
                    RemoveEffect(cityEvent);
                // An object that also has other things on it, such as a shop model, only loses our components.
                if (HasOtherParts(item))
                    RemoveComponents(item);
                else
                    Undo.DestroyObjectImmediate(item);
                removed++;
            }
            foreach (CrowdObstacle obstacle in Object.FindObjectsByType<CrowdObstacle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (obstacle.TryGetComponent(out PlayerTalk talk))
                    Undo.DestroyObjectImmediate(talk);
                Undo.DestroyObjectImmediate(obstacle);
            }
            foreach (string parentName in new[] { EventsName, PlaceFinder.ParentName })
            {
                GameObject parent = GameObject.Find(parentName);
                if (parent != null && parent.transform.childCount == 0 && !HasOtherParts(parent))
                    Undo.DestroyObjectImmediate(parent);
            }
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkAllScenesDirty();
            return removed;
        }

        // Only the simple effect that the setup made. Effects of the game stay.
        private static void RemoveEffect(CityEvent cityEvent)
        {
            var effect = new SerializedObject(cityEvent).FindProperty("_effect").objectReferenceValue as GameObject;
            if (effect != null && effect.transform.parent == cityEvent.transform && EventEffects.IsOurs(effect))
                Undo.DestroyObjectImmediate(effect);
        }

        private static void AddOwners<T>(HashSet<GameObject> objects) where T : Component
        {
            foreach (T component in Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                objects.Add(component.gameObject);
        }

        private static bool HasOtherParts(GameObject item)
        {
            if (item.transform.childCount > 0)
                return true;
            foreach (Component component in item.GetComponents<Component>())
            {
                if (component != null && !(component is Transform) && !IsOurs(component))
                    return true;
            }
            return false;
        }

        private static void RemoveComponents(GameObject item)
        {
            // Backwards, because Auto Footpath needs the Path Network that was added before it.
            Component[] components = item.GetComponents<Component>();
            for (int i = components.Length - 1; i >= 0; i--)
            {
                if (components[i] != null && IsOurs(components[i]))
                    Undo.DestroyObjectImmediate(components[i]);
            }
        }

        private static bool IsOurs(Component component)
        {
            string space = component.GetType().Namespace;
            return space == "OneCity.Core" || space == "OneCity.Npc";
        }

        private static Vector3 FindMiddle(PathNetwork network)
        {
            if (network == null || network.NodeCount == 0)
                return Vector3.zero;
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < network.NodeCount; i++)
                sum += network.GetPosition(i);
            Vector3 middle = sum / network.NodeCount;

            Vector3 nearest = network.GetPosition(0);
            for (int i = 1; i < network.NodeCount; i++)
            {
                if ((network.GetPosition(i) - middle).sqrMagnitude < (nearest - middle).sqrMagnitude)
                    nearest = network.GetPosition(i);
            }
            return nearest;
        }

        private static void Fill<T>(SerializedProperty property, string folder) where T : ScriptableObject
        {
            if (property.objectReferenceValue == null)
                property.objectReferenceValue = SettingsAssets.LoadOrCreate<T>(folder);
        }
    }
}
