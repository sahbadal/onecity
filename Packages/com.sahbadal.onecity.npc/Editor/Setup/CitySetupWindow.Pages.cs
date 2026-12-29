using System.Collections.Generic;
using OneCity.Core;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    public sealed partial class CitySetupWindow
    {
        [SerializeField] private DefaultAsset _characterFolder;
        [SerializeField] private float _hour = 12f;
        private string _message;

        private void DrawCrowd()
        {
            PedestrianSettings settings = CitySetup.GetSettings(CitySetup.Pedestrians);
            if (NeedsSetup(settings))
                return;

            CityWorld world = CitySetup.World;
            PopulationProfile profile = world.PopulationProfile;
            EditorGUILayout.LabelField("How many people", EditorStyles.boldLabel);
            float metres = CitySetup.MeasurePaths(CitySetup.Network);
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (CrowdLevel level in System.Enum.GetValues(typeof(CrowdLevel)))
                {
                    int people = CitySetup.SuggestCrowd(level, metres);
                    if (GUILayout.Button($"{level}\n{people}", GUILayout.Height(36f)))
                        _next = () => CitySetup.SetCrowd(people);
                }
            }
            EditorGUILayout.LabelField("These fit the size of your city. Or set it yourself:");
            if (profile != null)
            {
                int people = EditorGUILayout.IntSlider("At the busiest time", profile.MaxPopulation, 0, 1500);
                if (people != profile.MaxPopulation)
                    CitySetup.SetCrowd(people);
                DrawFields(profile, "_activityByHour");
            }
            DrawFields(settings, "_maxPedestrians", "_changesPerSecond", "_hiddenDistance");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Time", EditorStyles.boldLabel);
            Object time = new SerializedObject(world).FindProperty("_timeSettings").objectReferenceValue;
            if (time != null)
                DrawFields(time, "_realMinutesPerDay", "_startHour");
            if (Application.isPlaying)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    _hour = EditorGUILayout.Slider("Go to hour", _hour, 0f, 23.9f);
                    if (GUILayout.Button("Go", GUILayout.Width(40f)))
                        world.Clock.SetHour(_hour);
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Busy areas", EditorStyles.boldLabel);
            foreach (CrowdZone zone in FindObjectsByType<CrowdZone>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                if (!DrawFoldout(zone, zone.name))
                    continue;
                DrawAllFields(zone);
                if (GUILayout.Button("Show in the scene"))
                    ShowInScene(new List<GameObject> { zone.gameObject });
            }
            if (GUILayout.Button("Add a busy or quiet area"))
                _next = AddZone;
        }

        private static void AddZone()
        {
            var zone = new GameObject("Crowd Zone").AddComponent<CrowdZone>();
            Undo.RegisterCreatedObjectUndo(zone.gameObject, "Add Crowd Zone");
            if (SceneView.lastActiveSceneView != null)
                zone.transform.position = SceneView.lastActiveSceneView.pivot;
            Selection.activeGameObject = zone.gameObject;
        }

        private void DrawPeople()
        {
            PedestrianSettings settings = CitySetup.GetSettings(CitySetup.Pedestrians);
            if (NeedsSetup(settings))
                return;

            EditorGUILayout.LabelField("Characters", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Put characters in a folder 'Models' and animations in a folder 'Animations' next to it, for example from Mixamo. "
                + "Choose the folder that holds both. Idle and Walk are needed; the file name tells what each animation is for.", MessageType.Info);
            _characterFolder = (DefaultAsset)EditorGUILayout.ObjectField("Folder", _characterFolder, typeof(DefaultAsset), false);
            string path = _characterFolder != null ? AssetDatabase.GetAssetPath(_characterFolder) : "";
            using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(path) || Application.isPlaying))
            {
                if (GUILayout.Button("Make characters", GUILayout.Height(28f)))
                    _next = () => _message = CharacterMaker.Make(path, settings);
            }
            if (_problem != null)
                EditorGUILayout.HelpBox(_problem, MessageType.Error);
            if (_message != null)
                EditorGUILayout.HelpBox(_message, MessageType.Info);
            DrawFields(settings, "_characters", "_names");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Behaviour", EditorStyles.boldLabel);
            DrawFields(settings, "_walkingSide", "_minSpeed", "_maxSpeed", "_bodyRadius", "_wakeHour", "_bedHour", "_hourVariation",
                "_talkativeness", "_minTalkSeconds", "_maxTalkSeconds", "_maxTalkGroup", "_runSpeed", "_braveShare");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Goals and activities", EditorStyles.boldLabel);
            DrawFields(settings, "_minds");
            if (settings.Minds.Count == 0 && GUILayout.Button("Give people goals"))
                _next = () => PedestrianSystemEditor.AddStarterMind(CitySetup.Pedestrians);
            foreach (NpcMind mind in new HashSet<NpcMind>(settings.Minds))
            {
                if (mind != null)
                    DrawMind(mind);
            }
        }

        private void DrawMind(NpcMind mind)
        {
            if (!DrawFoldout(mind, mind.name))
                return;
            using (new EditorGUI.IndentLevelScope())
            {
                DrawFields(mind, "_needs", "_goals", "_startFacts", "_heldItems", "_talkSatisfies");
                EditorGUILayout.LabelField("Activities", EditorStyles.boldLabel);
                for (int i = 0; i < mind.Actions.Count; i++)
                {
                    NpcAction action = mind.Actions[i];
                    if (action == null || !DrawFoldout(action, action.name))
                        continue;
                    DrawName(action);
                    DrawAllFields(action);
                    int index = i;
                    if (GUILayout.Button($"Take '{action.name}' out of this mind"))
                        _next = () => RemoveAction(mind, index);
                }
                if (GUILayout.Button("New activity"))
                    _next = () => AddAction(mind);
                if (GUILayout.Button("Edit the list of activities"))
                    Selection.activeObject = mind;
            }
        }

        // Useful from the start: it satisfies the first need, so people begin to do it.
        private void AddAction(NpcMind mind)
        {
            var action = CreateAsset<NpcAction>($"{CitySetup.GetFolderOf(mind)}/Actions", "New Activity");
            var data = new SerializedObject(action);
            data.FindProperty("_minSeconds").floatValue = 5f;
            data.FindProperty("_maxSeconds").floatValue = 10f;
            data.FindProperty("_effort").floatValue = 10f;
            if (mind.Goals.Count > 0)
            {
                NpcMind.Goal goal = mind.Goals[0];
                SerializedProperty gives = data.FindProperty("_gives");
                gives.arraySize = 1;
                gives.GetArrayElementAtIndex(0).stringValue = goal.Wants;
                SerializedProperty changes = data.FindProperty("_needChanges");
                changes.arraySize = 1;
                changes.GetArrayElementAtIndex(0).FindPropertyRelative("Need").stringValue = goal.Need;
                changes.GetArrayElementAtIndex(0).FindPropertyRelative("Change").floatValue = -0.5f;
            }
            data.ApplyModifiedPropertiesWithoutUndo();

            var list = new SerializedObject(mind);
            SerializedProperty actions = list.FindProperty("_actions");
            actions.arraySize++;
            actions.GetArrayElementAtIndex(actions.arraySize - 1).objectReferenceValue = action;
            list.ApplyModifiedProperties();
            _open.Add(action);
        }

        private static void RemoveAction(NpcMind mind, int index)
        {
            var list = new SerializedObject(mind);
            SerializedProperty actions = list.FindProperty("_actions");
            // An entry that is not empty is only emptied by the first delete in some Unity versions.
            actions.GetArrayElementAtIndex(index).objectReferenceValue = null;
            actions.DeleteArrayElementAtIndex(index);
            list.ApplyModifiedProperties();
        }

        private void DrawPlaces()
        {
            PedestrianSettings settings = CitySetup.GetSettings(CitySetup.Pedestrians);
            if (NeedsSetup(settings))
                return;

            EditorGUILayout.HelpBox("Benches, shops and stops are found by the names of your objects. For anything else, select the objects in the scene and press 'Use selected'.",
                MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button("Find places by name", GUILayout.Height(28f)))
                    _next = () => _message = PedestrianSystemEditor.FindPlaces(CitySetup.Pedestrians);
            }
            if (_message != null)
                EditorGUILayout.HelpBox(_message, MessageType.Info);

            var places = new List<Place>(FindObjectsByType<Place>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID));
            foreach (PlaceType type in settings.PlaceTypes)
            {
                if (type == null)
                    continue;
                List<Place> here = places.FindAll(place => place.Type == type);
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool isOpen = DrawFoldout(type, $"{type.name.Replace("Place_", "")} ({here.Count})");
                    if (GUILayout.Button("Show", GUILayout.Width(50f)))
                        ShowInScene(here.ConvertAll(place => place.gameObject));
                    if (GUILayout.Button("Use selected", GUILayout.Width(95f)))
                        _next = () => _message = PlaceFinder.Add(CitySetup.Network, type, Selection.gameObjects);
                    if (!isOpen)
                        continue;
                }
                using (new EditorGUI.IndentLevelScope())
                {
                    DrawName(type);
                    DrawAllFields(type);
                }
            }
            if (GUILayout.Button("New kind of place"))
                _next = () => AddPlaceType(settings);
        }

        private void AddPlaceType(PedestrianSettings settings)
        {
            var type = CreateAsset<PlaceType>(CitySetup.GetFolderOf(settings), "Place_New");
            Undo.RecordObject(settings, "Add Place Type");
            settings.PlaceTypes.Add(type);
            EditorUtility.SetDirty(settings);
            _open.Add(type);
        }

        private void DrawEvents()
        {
            PedestrianSettings settings = CitySetup.GetSettings(CitySetup.Pedestrians);
            if (NeedsSetup(settings))
                return;

            EditorGUILayout.HelpBox(Application.isPlaying
                ? "Start and stop events here to try them."
                : "Press Play to try them here. In your game, call StartEvent(), StartEventAt(position) or StopEvent() on the City Event. "
                    + "Put your own rain, fire or stage in its Effect field.", MessageType.Info);
            string folder = CitySetup.GetFolderOf(settings);
            foreach (CityEvent cityEvent in CitySetup.FindEvents())
            {
                CrowdEvent crowdEvent = cityEvent.Event;
                bool isOpen;
                using (new EditorGUILayout.HorizontalScope())
                {
                    isOpen = DrawFoldout(cityEvent, cityEvent.IsRunning ? $"{cityEvent.name} (running)" : cityEvent.name);
                    if (GUILayout.Button("Show", GUILayout.Width(50f)))
                        ShowInScene(new List<GameObject> { cityEvent.gameObject });
                    using (new EditorGUI.DisabledScope(!Application.isPlaying || crowdEvent == null))
                    {
                        if (GUILayout.Button(cityEvent.IsRunning ? "Stop" : "Start", GUILayout.Width(50f)))
                        {
                            if (cityEvent.IsRunning)
                                cityEvent.StopEvent();
                            else
                                cityEvent.StartEvent();
                        }
                        if (crowdEvent != null && !crowdEvent.IsEverywhere && GUILayout.Button("At player", GUILayout.Width(75f)))
                            cityEvent.StartEventAt(CitySetup.FindSpotAhead(9f));
                    }
                }
                if (!isOpen)
                    continue;
                using (new EditorGUI.IndentLevelScope())
                {
                    DrawAllFields(cityEvent);
                    if (crowdEvent == null)
                        continue;
                    EditorGUILayout.LabelField("What people do", EditorStyles.boldLabel);
                    DrawShares(crowdEvent);
                    DrawAllFields(crowdEvent);
                }
            }

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Add rain, explosion and festival"))
                    _next = () => _message = CitySetup.AddStarterEvents(folder);
                if (GUILayout.Button("New event"))
                    _next = () => AddOwnEvent(folder);
            }
        }

        private static void DrawShares(CrowdEvent crowdEvent)
        {
            float total = 0f;
            foreach (CrowdEvent.Response response in crowdEvent.Responses)
                total += response.Share;
            foreach (CrowdEvent.Response response in crowdEvent.Responses)
            {
                float share = total > 0f ? response.Share / total : 0f;
                string text = $"{ObjectNames.NicifyVariableName(response.Behaviour.ToString())} {response.Animation}".Trim();
                EditorGUI.ProgressBar(EditorGUILayout.GetControlRect(), share, $"{text}: {share:P0}");
            }
        }

        private void AddOwnEvent(string folder)
        {
            var crowdEvent = CreateAsset<CrowdEvent>($"{folder}/Events", "My Event");
            crowdEvent.Responses.Add(new CrowdEvent.Response { Behaviour = CrowdBehaviour.StopHere, Share = 50f, MinSeconds = 5f, MaxSeconds = 15f });
            crowdEvent.Responses.Add(new CrowdEvent.Response { Behaviour = CrowdBehaviour.CarryOn, Share = 50f });
            var data = new SerializedObject(crowdEvent);
            data.FindProperty("_radius").floatValue = 30f;
            data.FindProperty("_seconds").floatValue = 20f;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(crowdEvent);
            CityEvent cityEvent = CitySetup.AddEvent(crowdEvent);
            _open.Add(cityEvent);
        }

        private void DrawDevices()
        {
            PedestrianSystem pedestrians = CitySetup.Pedestrians;
            PedestrianSettings settings = CitySetup.GetSettings(pedestrians);
            if (NeedsSetup(settings))
                return;

            EditorGUILayout.HelpBox("The same city runs on PC and on Meta Quest. Only how much of the crowd is drawn differs. Everybody else goes on unseen.", MessageType.Info);
            DrawFields(pedestrians, "_platform", "_viewer");
            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox($"Now: {pedestrians.DrawnCount} of {pedestrians.Count} drawn, {pedestrians.FullDetailCount} in full detail, "
                    + $"using {pedestrians.DrawnShare:P0} of the limits.", MessageType.None);
            }

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Meta Quest", GUILayout.MinWidth(80f));
                if (GUILayout.Button("Quest 2"))
                    _next = () => SetMobile(settings, 7f, 6, 35f, 25, 10f, 72f);
                if (GUILayout.Button("Quest 3 / 3S"))
                    _next = () => SetMobile(settings, 10f, 12, 45f, 40, 12f, 72f);
            }
            DrawFields(settings, "_mobile", "_desktop");
        }

        private static void SetMobile(PedestrianSettings settings, float fullDistance, int full, float visibleDistance, int visible, float rate, float frameRate)
        {
            var data = new SerializedObject(settings);
            SerializedProperty mobile = data.FindProperty("_mobile");
            mobile.FindPropertyRelative("_fullDetailDistance").floatValue = fullDistance;
            mobile.FindPropertyRelative("_maxFullDetail").intValue = full;
            mobile.FindPropertyRelative("_visibleDistance").floatValue = visibleDistance;
            mobile.FindPropertyRelative("_maxVisible").intValue = visible;
            mobile.FindPropertyRelative("_farAnimationRate").floatValue = rate;
            mobile.FindPropertyRelative("_keepFrameRate").floatValue = frameRate;
            data.ApplyModifiedProperties();
        }
    }
}
