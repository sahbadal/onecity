using OneCity.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    [CustomEditor(typeof(CityEvent))]
    public sealed class CityEventEditor : UnityEditor.Editor
    {
        private const string Folder = SettingsAssets.DefaultFolder + "/Events";

        [MenuItem("GameObject/OneCity/City Event", false, 15)]
        private static void CreateFromMenu()
        {
            var gameObject = new GameObject("City Event", typeof(CityEvent));
            Undo.RegisterCreatedObjectUndo(gameObject, "Create City Event");
            if (SceneView.lastActiveSceneView != null)
                gameObject.transform.position = SceneView.lastActiveSceneView.pivot;
            Selection.activeGameObject = gameObject;
        }

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            var city = (CityEvent)target;

            if (city.Event == null)
            {
                EditorGUILayout.HelpBox("Choose a Crowd Event, or make your own with Assets > Create > OneCity > Crowd Event.", MessageType.Info);
                if (GUILayout.Button("Make ready-made events (rain, explosion, festival)", GUILayout.Height(28f)))
                {
                    StarterEvents.LoadOrCreate(Folder);
                    Debug.Log($"[OneCity] The events are in {Folder}. Drag one into the Event field.");
                }
                return;
            }

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button(city.IsRunning ? "Stop" : "Start", GUILayout.Height(28f)))
                {
                    if (city.IsRunning)
                        city.StopEvent();
                    else
                        city.StartEvent();
                }
            }
            if (!Application.isPlaying)
                EditorGUILayout.HelpBox("Press Play to try it. In your game, call StartEvent() and StopEvent() from code or a UnityEvent.", MessageType.Info);
        }
    }
}
