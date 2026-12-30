using System.Collections.Generic;
using OneCity.Core;
using OneCity.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    [CustomEditor(typeof(PedestrianSystem))]
    public sealed class PedestrianSystemEditor : UnityEditor.Editor
    {
        private string _message;

        [MenuItem("GameObject/OneCity/Crowd Zone", false, 13)]
        private static void CreateZone()
        {
            var gameObject = new GameObject("Crowd Zone", typeof(CrowdZone));
            Undo.RegisterCreatedObjectUndo(gameObject, "Create Crowd Zone");
            if (SceneView.lastActiveSceneView != null)
                gameObject.transform.position = SceneView.lastActiveSceneView.pivot;
            Selection.activeGameObject = gameObject;
        }

        /// <summary>Finds benches, shops and similar near the footpaths. Creates the standard place types if there are none.</summary>
        public static string FindPlaces(PedestrianSystem system)
        {
            var data = new SerializedObject(system);
            var network = data.FindProperty("_network").objectReferenceValue as PathNetwork;
            var settings = data.FindProperty("_settings").objectReferenceValue as PedestrianSettings;
            if (network == null || settings == null)
                return "Assign a Path Network and Pedestrian Settings first.";
            if (network.LinkCount == 0)
                return "The Path Network has no footpaths yet. Generate them first.";

            if (settings.PlaceTypes.Count == 0)
                AddPlaceTypes(settings);
            return PlaceFinder.Find(network, settings.PlaceTypes);
        }

        /// <summary>Adds the ready-made kinds of people, with their actions and place types, to the settings.</summary>
        public static string AddStarterMind(PedestrianSystem system)
        {
            var settings = new SerializedObject(system).FindProperty("_settings").objectReferenceValue as PedestrianSettings;
            if (settings == null)
                return "Assign Pedestrian Settings first.";

            AddPlaceTypes(settings);
            foreach (NpcMind mind in StarterMind.LoadOrCreateKinds(GetFolder(settings)))
            {
                if (!settings.Minds.Contains(mind))
                    settings.Minds.Add(mind);
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return "There are now office workers, students, tourists and seniors. Press 'Find places in the city' too, so that they have somewhere to go.";
        }

        internal static void AddPlaceTypes(PedestrianSettings settings)
        {
            List<PlaceType> types = DefaultPlaceTypes.LoadOrCreate(GetFolder(settings));
            for (int i = 0; i < types.Count; i++)
            {
                if (settings.PlaceTypes.Contains(types[i]))
                    continue;
                // The order matters: the first kind that fits the name of an object is used.
                int at = -1;
                for (int next = i + 1; next < types.Count && at < 0; next++)
                    at = settings.PlaceTypes.IndexOf(types[next]);
                settings.PlaceTypes.Insert(at >= 0 ? at : settings.PlaceTypes.Count, types[i]);
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static string GetFolder(Object asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            return string.IsNullOrEmpty(path) ? SettingsAssets.DefaultFolder : path.Substring(0, path.LastIndexOf('/'));
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button("Find places in the city", GUILayout.Height(28f)))
                    _message = FindPlaces((PedestrianSystem)target);
                if (GUILayout.Button("Give people goals", GUILayout.Height(28f)))
                    _message = AddStarterMind((PedestrianSystem)target);
            }

            EditorGUILayout.HelpBox(_message ?? "Finds benches, stalls, shops and bus stops by object name. For anything else, add a Place component by hand.", MessageType.Info);
        }
    }
}
