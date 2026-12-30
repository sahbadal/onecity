using System.Collections.Generic;
using OneCity.Core;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    public sealed partial class CitySetupWindow
    {
        [SerializeField] private DefaultAsset _characterFolder;
        [SerializeField] private RuntimeAnimatorController _ownController;
        [SerializeField] private float _hour = 12f;
        [SerializeField] private DefaultAsset _soundFolder;
        [SerializeField] private bool _makesEqual = true;

        private const string OwnControllerHelp =
            "Your controller is used as it is. It gets a float 'Speed' in metres per second, and if it has them: a float 'Offset' from 0 to 1, "
            + "and a bool for each activity, for example Sit, Talk, Listen, Greet, Phone, Drink, Scared, Hide, Cheer. The names are those in the activities, places and events.";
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
            EditorGUILayout.LabelField("Around the player", EditorStyles.boldLabel);
            DrawFields(settings, "_nearPlayer", "_nearDistance", "_nearSpacing");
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

            EditorGUILayout.LabelField("Size", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (float size in new[] { 1f, 1.25f, 1.5f, 1.75f, 2f })
                {
                    if (GUILayout.Button($"{size:0.##}x"))
                        _next = () => SetPeopleSize(settings, size);
                }
            }
            DrawFields(settings, "_peopleSize");
            EditorGUILayout.LabelField("Larger people fit a city that is built larger than life. Compare them with a door or a bench.");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Characters", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Put characters in a folder 'Models' and animations in a folder 'Animations' next to it, for example from Mixamo. "
                + "Choose the folder that holds both. Idle and Walk are needed; the file name tells what each animation is for.", MessageType.Info);
            _characterFolder = (DefaultAsset)EditorGUILayout.ObjectField("Folder", _characterFolder, typeof(DefaultAsset), false);
            _ownController = (RuntimeAnimatorController)EditorGUILayout.ObjectField("Own animator (optional)", _ownController, typeof(RuntimeAnimatorController), false);
            if (_ownController != null)
                EditorGUILayout.HelpBox(OwnControllerHelp, MessageType.Info);
            string path = _characterFolder != null ? AssetDatabase.GetAssetPath(_characterFolder) : "";
            using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(path) || Application.isPlaying))
            {
                if (GUILayout.Button("Make characters", GUILayout.Height(28f)))
                    _next = () => _message = CharacterMaker.Make(path, settings, _ownController);
            }
            if (_problem != null)
                EditorGUILayout.HelpBox(_problem, MessageType.Error);
            if (_message != null)
                EditorGUILayout.HelpBox(_message, MessageType.Info);
            DrawFields(settings, "_characters");
            EditorGUILayout.LabelField("Finished prefabs with their own Animator can be dragged straight into this list.");
            DrawFields(settings, "_clothColours", "_clothNames", "_names", "_womenNames", "_womenCharacters");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Behaviour", EditorStyles.boldLabel);
            DrawFields(settings, "_walkingSide", "_minSpeed", "_maxSpeed", "_bodyRadius", "_solidPeople", "_wakeHour", "_bedHour", "_hourVariation",
                "_talkativeness", "_minTalkSeconds", "_maxTalkSeconds", "_maxTalkGroup", "_runSpeed", "_braveShare");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Kinds of people, their goals and activities", EditorStyles.boldLabel);
            DrawFields(settings, "_minds");
            if (GUILayout.Button("Use office workers, students, tourists and seniors"))
                _next = () => UseReadyMadeKinds(settings);
            if (settings.Minds.Count > 0 && GUILayout.Button("New kind of person"))
                _next = () => AddKind(settings);
            foreach (NpcMind mind in new HashSet<NpcMind>(settings.Minds))
            {
                if (mind != null)
                    DrawMind(mind);
            }
        }

        private static void SetPeopleSize(PedestrianSettings settings, float size)
        {
            var data = new SerializedObject(settings);
            data.FindProperty("_peopleSize").floatValue = size;
            data.ApplyModifiedProperties();
        }

        private void UseReadyMadeKinds(PedestrianSettings settings)
        {
            Undo.RecordObject(settings, "Use Kinds Of People");
            settings.Minds.Clear();
            _message = PedestrianSystemEditor.AddStarterMind(CitySetup.Pedestrians);
        }

        // Starts as a copy, because an empty mind does nothing.
        private void AddKind(PedestrianSettings settings)
        {
            NpcMind source = settings.Minds.Find(mind => mind != null);
            if (source == null)
                return;
            NpcMind kind = Instantiate(source);
            AssetDatabase.CreateAsset(kind, AssetDatabase.GenerateUniqueAssetPath($"{CitySetup.GetFolderOf(source)}/Mind_New.asset"));
            Undo.RecordObject(settings, "Add Kind Of Person");
            settings.Minds.Add(kind);
            EditorUtility.SetDirty(settings);
            _open.Add(kind);
        }

        private void DrawMind(NpcMind mind)
        {
            if (!DrawFoldout(mind, mind.name))
                return;
            using (new EditorGUI.IndentLevelScope())
            {
                DrawName(mind);
                DrawFields(mind, "_share", "_characters", "_pace", "_sociability", "_groupChance", "_canWork", "_wakeShift", "_bedShift", "_needs", "_goals", "_startFacts", "_heldItems", "_talkSatisfies");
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

            EditorGUILayout.HelpBox("Benches, shops and stops are found by the names of your objects. For anything else, select the objects in the scene and press 'Use selected'.\n"
                + "People go into shops and cafés and come out again. If yours have a real inside, add a Place Inside to the Place, and people walk around in there. An open shop is an example of it.",
                MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button("Find places by name", GUILayout.Height(28f)))
                    _next = () => _message = PedestrianSystemEditor.FindPlaces(CitySetup.Pedestrians);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add an open shop"))
                        _next = () => AddOpenShop(false);
                    if (GUILayout.Button("Add an open café"))
                        _next = () => AddOpenShop(true);
                }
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

        private void AddOpenShop(bool isCafe)
        {
            SceneView view = SceneView.lastActiveSceneView;
            _message = CitySetup.AddOpenShop(isCafe, view != null ? view.pivot : Vector3.zero);
            if (view != null && Selection.activeGameObject != null)
                view.FrameSelected();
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

        private void DrawSpeech()
        {
            PedestrianSettings settings = CitySetup.GetSettings(CitySetup.Pedestrians);
            if (NeedsSetup(settings))
                return;

            EditorGUILayout.HelpBox("The player goes to someone, starts to talk and asks questions. The answers fit who the person is and what they do, need and see at that moment. "
                + "People also say something in passing. Player Talk on the player has Begin(), Ask(number), Say(text) and End(): call them from your keys, buttons or VR controllers.", MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button(settings.Speech == null ? "Let people talk" : "Let the player of this scene talk", GUILayout.Height(28f)))
                    _next = () => _message = CitySetup.AddSpeech(CitySetup.GetFolderOf(settings));
            }
            if (_message != null)
                EditorGUILayout.HelpBox(_message, MessageType.Info);
            DrawFields(settings, "_speech", "_showsSpeech");
            if (settings.Speech == null)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("What the player can ask, and what people say", EditorStyles.boldLabel);
            DrawFields(settings.Speech, "_remarksPerMinute", "_reactionChance", "_questions", "_lines");
            EditorGUILayout.HelpBox("'When' limits a line to people for whom it is true, for example: Rain, Senior, Hunger. You can use the names of your own events, "
                + "places, needs, activities and kinds of people, and: Morning, Afternoon, Evening, Night, Man, Woman, Walking, Sitting, Working, Waiting, Talking, Scared, Crossing, "
                + "With Friend, Going To Work, Going Home, Has Job, Doing, On The Way, Fine.\n\n"
                + "For answers from an AI, give PedestrianSystem.Voice your own INpcVoice. It receives the question together with a description of the person and the moment.", MessageType.None);
        }

        private void DrawSound()
        {
            PedestrianSettings settings = CitySetup.GetSettings(CitySetup.Pedestrians);
            if (NeedsSetup(settings))
                return;

            EditorGUILayout.HelpBox("Put your own recordings in one folder and choose it here. The file names tell what they are for:\n"
                + "footstep, footstep run - crowd - city day, night - rain, explosion, festival, or the name of your own event - man talk, woman talk - "
                + "man hello, woman scream, angry, sorry, bye.\nSeveral files for the same thing are played in turn. The simple sounds are only there so that the city is not silent.", MessageType.Info);
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                _soundFolder = (DefaultAsset)EditorGUILayout.ObjectField("Folder", _soundFolder, typeof(DefaultAsset), false);
                _makesEqual = EditorGUILayout.Toggle(new GUIContent("Make them equally loud", "Uses levelled copies. Your files are not changed."), _makesEqual);
                string path = _soundFolder != null ? AssetDatabase.GetAssetPath(_soundFolder) : "";
                using (new EditorGUI.DisabledScope(!AssetDatabase.IsValidFolder(path)))
                {
                    if (GUILayout.Button("Use the sounds in this folder", GUILayout.Height(28f)))
                        _next = () => UseSounds(settings, path);
                }
                if (GUILayout.Button(settings.Sounds == null ? "Make simple sounds" : "Make simple sounds for what is still silent"))
                    _next = () => _message = CitySetup.AddSimpleSounds();
            }
            if (_message != null)
                EditorGUILayout.HelpBox(_message, MessageType.Info);
            DrawFields(settings, "_sounds");
            if (settings.Sounds != null)
                DrawAllFields(settings.Sounds);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Events", EditorStyles.boldLabel);
            foreach (CrowdEvent crowdEvent in CitySetup.FindCrowdEvents())
            {
                if (!DrawFoldout(crowdEvent, crowdEvent.name))
                    continue;
                using (new EditorGUI.IndentLevelScope())
                    DrawFields(crowdEvent, "_sound", "_soundLoops", "_soundVolume");
            }
        }

        private void UseSounds(PedestrianSettings settings, string path)
        {
            if (settings.Sounds == null)
                CitySetup.AddSimpleSounds();
            _message = CrowdSoundMaker.UseFolder(path, settings.Sounds, CitySetup.FindCrowdEvents(), _makesEqual);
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
