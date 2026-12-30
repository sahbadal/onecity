using System;
using System.Collections.Generic;
using OneCity.Core;
using OneCity.Core.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneCity.Npc.Editor
{
    /// <summary>One window for everything: setting up a city, and changing it afterwards.</summary>
    public sealed partial class CitySetupWindow : EditorWindow
    {
        private static readonly string[] s_pages = { "Start", "Crowd", "People", "Places", "Events", "Speech", "Sound", "Devices", "Check" };

        [SerializeField] private int _page;
        [SerializeField] private Vector2 _scroll;
        [SerializeField] private SetupOptions _options = new SetupOptions();
        [SerializeField] private bool _showsSurfaces;

        private readonly HashSet<Object> _open = new HashSet<Object>();
        private readonly Dictionary<Object, SerializedObject> _data = new Dictionary<Object, SerializedObject>();
        private readonly SurfaceList _surfaces = new SurfaceList();
        private List<string> _report = new List<string>();
        private List<SetupCheck.Finding> _findings;
        private string _problem;
        private Action _next;

        [MenuItem("Window/OneCity/Setup", false, 0)]
        public static void Open()
        {
            var window = GetWindow<CitySetupWindow>("OneCity Setup");
            window.minSize = new Vector2(430f, 420f);
        }

        private void OnEnable()
        {
            _surfaces.Read(FindFootpathSettings());
            _findings = null;
        }

        private void OnFocus() => _findings = null;

        private void OnHierarchyChange()
        {
            _findings = null;
            Repaint();
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying)
                Repaint();
        }

        private void OnGUI()
        {
            DrawHeader();
            int page = GUILayout.Toolbar(_page, s_pages, GUILayout.Height(26f));
            if (page != _page)
            {
                _page = page;
                _scroll = Vector2.zero;
                _findings = null;
                _problem = null;
                _message = null;
                GUI.FocusControl(null);
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.Space();
            switch (_page)
            {
                case 0: DrawStart(); break;
                case 1: DrawCrowd(); break;
                case 2: DrawPeople(); break;
                case 3: DrawPlaces(); break;
                case 4: DrawEvents(); break;
                case 5: DrawSpeech(); break;
                case 6: DrawSound(); break;
                case 7: DrawDevices(); break;
                default: DrawCheck(); break;
            }
            EditorGUILayout.Space();
            EditorGUILayout.EndScrollView();
            RunNext();
        }

        // Work that changes the scene waits until the page is drawn, because it changes what the page would show.
        private void RunNext()
        {
            if (_next == null || Event.current.type == EventType.Layout)
                return;
            Action next = _next;
            _next = null;
            try
            {
                _problem = null;
                next();
            }
            catch (InvalidOperationException exception)
            {
                _problem = exception.Message;
            }
            _findings = null;
            _data.Clear();
            _surfaces.Read(FindFootpathSettings());
            AssetDatabase.SaveAssets();
            Repaint();
            GUIUtility.ExitGUI();
        }

        private void DrawHeader()
        {
            PathNetwork network = CitySetup.Network;
            PedestrianSystem pedestrians = CitySetup.Pedestrians;
            bool isReady = CitySetup.World != null && pedestrians != null && network != null && network.LinkCount > 0;
            string text = "This scene is not set up yet.";
            if (Application.isPlaying && isReady)
                text = $"{CitySetup.World.Clock}    {pedestrians.Count} people out, {pedestrians.DrawnCount} drawn";
            else if (isReady)
                text = $"Ready: {CitySetup.MeasurePaths(network):N0} m of footpath, {CitySetup.World.PopulationProfile?.MaxPopulation ?? 0} people at most. Press Play to see it.";
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        private void DrawStart()
        {
            EditorGUILayout.HelpBox("Open your city scene, choose what you want and press the button. Your own objects are not changed, and one Undo takes everything back.",
                MessageType.Info);

            DrawSurfaces();
            EditorGUILayout.Space();

            bool hasCity = CitySetup.World != null;
            using (new EditorGUI.DisabledScope(hasCity))
                _options.Crowd = (CrowdLevel)EditorGUILayout.EnumPopup("How busy", _options.Crowd);
            _options.AddGoals = EditorGUILayout.Toggle("Goals and activities", _options.AddGoals);
            _options.AddPlaces = EditorGUILayout.Toggle("Find benches and shops", _options.AddPlaces);
            _options.AddEvents = EditorGUILayout.Toggle("Rain and other events", _options.AddEvents);
            _options.MarkPlayer = EditorGUILayout.Toggle("React to the player", _options.MarkPlayer);
            _options.AddSpeech = EditorGUILayout.Toggle("Talk with the player", _options.AddSpeech);
            _options.AddSound = EditorGUILayout.Toggle("Sound", _options.AddSound);
            using (new EditorGUI.DisabledScope(CitySetup.Pedestrians != null))
            {
                string folder = CitySetup.GetFolder(_options.Folder);
                string typed = EditorGUILayout.TextField("Settings folder", folder);
                if (typed != folder)
                    _options.Folder = typed;
            }

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button(hasCity ? "Complete my city" : "Set up my city", GUILayout.Height(40f)))
                    _next = () => _report = CitySetup.Run(_options);
                if (CitySetup.Network != null && GUILayout.Button("Make the footpaths again"))
                    _next = RebuildFootpaths;
                if ((hasCity || CitySetup.Network != null) && GUILayout.Button("Take OneCity out of this scene")
                    && EditorUtility.DisplayDialog("Take OneCity out?", "People, places, footpaths and events are removed from this scene. Your city and the settings files stay.",
                        "Take out", "Cancel"))
                {
                    _next = () => _report = new List<string> { $"Removed {CitySetup.RemoveFromScene()} objects." };
                }
            }

            if (_problem != null)
                EditorGUILayout.HelpBox($"{_problem} Open 'What is what' above and choose what is Footpath. If road and footpath are one piece, choose Road And Footpath.", MessageType.Error);
            foreach (string line in _report)
                EditorGUILayout.HelpBox(line, MessageType.None);
            if (_report.Count > 0 && _problem == null && GUILayout.Button("Check for problems"))
                _page = s_pages.Length - 1;
        }

        private void DrawSurfaces()
        {
            int footpaths = _surfaces.Count(SurfaceKind.Footpath);
            int mixed = _surfaces.Count(SurfaceKind.RoadAndFootpath);
            int roads = _surfaces.Count(SurfaceKind.Road);
            _showsSurfaces = EditorGUILayout.Foldout(_showsSurfaces || footpaths + mixed + roads == 0,
                $"What is what: {footpaths} footpath, {roads} road and {mixed} road-with-footpath materials", true);
            if (footpaths + mixed + roads == 0)
                EditorGUILayout.HelpBox("No footpath or road was recognised by name. Choose them in this list. 'Show' selects the objects in the scene.", MessageType.Warning);
            else if (footpaths + mixed == 0)
                EditorGUILayout.HelpBox("No footpath was recognised by name. The setup will look for raised edges along the roads. If that is not right, choose the footpath in this list.", MessageType.Info);
            if (!_showsSurfaces)
                return;

            if (_surfaces.Surfaces.Count == 0)
                EditorGUILayout.HelpBox("There are no meshes with materials in this scene.", MessageType.Warning);
            foreach (SurfaceList.Surface surface in _surfaces.Surfaces)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(new GUIContent(surface.Material.name, $"{surface.Objects.Count} objects"), GUILayout.MinWidth(120f));
                    if (GUILayout.Button("Show", GUILayout.Width(50f)))
                        ShowInScene(surface.Objects);
                    var kind = (SurfaceKind)EditorGUILayout.EnumPopup(surface.Kind, GUILayout.Width(140f));
                    if (kind == surface.Kind)
                        continue;
                    SurfaceList.Surface chosen = surface;
                    _next = () => SurfaceList.Set(chosen, kind, CitySetup.GetOrCreateNetwork().GetComponent<AutoFootpath>());
                }
            }
            if (GUILayout.Button("Read the scene again"))
                _surfaces.Read(FindFootpathSettings());
        }

        private void RebuildFootpaths()
        {
            _report = new List<string> { CitySetup.GenerateFootpaths(CitySetup.GetOrCreateNetwork()) };
        }

        private static AutoFootpath FindFootpathSettings()
        {
            PathNetwork network = CitySetup.Network;
            return network != null ? network.GetComponent<AutoFootpath>() : null;
        }

        private static void ShowInScene(List<GameObject> objects)
        {
            Selection.objects = objects.ToArray();
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.FrameSelected();
        }

        private void DrawCheck()
        {
            _findings ??= SetupCheck.Run();
            if (_findings.Count == 0)
                EditorGUILayout.HelpBox("Everything looks good.", MessageType.Info);

            foreach (SetupCheck.Finding finding in _findings)
            {
                EditorGUILayout.HelpBox(finding.Text, finding.Kind);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (finding.Target != null && GUILayout.Button("Show", GUILayout.Width(70f)))
                    {
                        Selection.activeObject = finding.Target is Component component ? component.gameObject : finding.Target;
                        EditorGUIUtility.PingObject(finding.Target);
                    }
                    using (new EditorGUI.DisabledScope(Application.isPlaying))
                    {
                        if (finding.Fix != null && GUILayout.Button(finding.FixName, GUILayout.Width(120f)))
                            _next = finding.Fix;
                    }
                }
            }
            if (GUILayout.Button("Check again"))
                _findings = null;
        }

        private bool NeedsSetup(PedestrianSettings settings)
        {
            if (settings != null && CitySetup.World != null)
                return false;
            EditorGUILayout.HelpBox("Set up the city on the Start page first.", MessageType.Info);
            return true;
        }

        /// <summary>A heading that opens and closes. Remembered per asset.</summary>
        private bool DrawFoldout(Object item, string title)
        {
            bool wasOpen = _open.Contains(item);
            bool isOpen = EditorGUILayout.Foldout(wasOpen, title, true);
            if (isOpen && !wasOpen)
                _open.Add(item);
            else if (!isOpen && wasOpen)
                _open.Remove(item);
            return isOpen;
        }

        // The same fields as in the Inspector, so that everything can be changed here.
        private void DrawFields(Object target, params string[] names)
        {
            SerializedObject data = GetData(target);
            foreach (string field in names)
                EditorGUILayout.PropertyField(data.FindProperty(field), true);
            data.ApplyModifiedProperties();
        }

        // Kept while the window is open, because lists lose their state with a new one in every frame.
        private SerializedObject GetData(Object target)
        {
            if (!_data.TryGetValue(target, out SerializedObject data))
                _data.Add(target, data = new SerializedObject(target));
            data.Update();
            return data;
        }

        private void DrawAllFields(Object target)
        {
            SerializedObject data = GetData(target);
            SerializedProperty property = data.GetIterator();
            for (bool enter = true; property.NextVisible(enter); enter = false)
            {
                if (property.name != "m_Script")
                    EditorGUILayout.PropertyField(property, true);
            }
            data.ApplyModifiedProperties();
        }

        private static T CreateAsset<T>(string folder, string assetName) where T : ScriptableObject
        {
            System.IO.Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var asset = CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{assetName}.asset"));
            return asset;
        }

        private static string DrawName(Object asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            string typed = EditorGUILayout.DelayedTextField("Name", asset.name);
            if (typed != asset.name && typed.Trim().Length > 0)
                AssetDatabase.RenameAsset(path, typed.Trim());
            return typed;
        }
    }
}
