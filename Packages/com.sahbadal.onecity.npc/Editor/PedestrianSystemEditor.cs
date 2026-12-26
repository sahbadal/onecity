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
            {
                string path = AssetDatabase.GetAssetPath(settings);
                string folder = string.IsNullOrEmpty(path) ? SettingsAssets.DefaultFolder : path.Substring(0, path.LastIndexOf('/'));
                List<PlaceType> types = DefaultPlaceTypes.LoadOrCreate(folder);
                settings.PlaceTypes.AddRange(types);
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
            return PlaceFinder.Find(network, settings.PlaceTypes);
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button("Find places in the city", GUILayout.Height(28f)))
                    _message = FindPlaces((PedestrianSystem)target);
            }

            EditorGUILayout.HelpBox(_message ?? "Finds benches, stalls, shops and bus stops by object name. For anything else, add a Place component by hand.", MessageType.Info);
        }
    }
}
