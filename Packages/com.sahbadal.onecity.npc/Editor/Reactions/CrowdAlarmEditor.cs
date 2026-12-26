using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    [CustomEditor(typeof(CrowdAlarm))]
    public sealed class CrowdAlarmEditor : UnityEditor.Editor
    {
        [MenuItem("GameObject/OneCity/Crowd Alarm", false, 14)]
        private static void CreateFromMenu()
        {
            var gameObject = new GameObject("Crowd Alarm", typeof(CrowdAlarm));
            Undo.RegisterCreatedObjectUndo(gameObject, "Create Crowd Alarm");
            if (SceneView.lastActiveSceneView != null)
                gameObject.transform.position = SceneView.lastActiveSceneView.pivot;
            Selection.activeGameObject = gameObject;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Set off", GUILayout.Height(28f)))
                    ((CrowdAlarm)target).SetOff();
            }

            if (!Application.isPlaying)
                EditorGUILayout.HelpBox("Press Play to try it. In your game, call SetOff() from code or a UnityEvent.", MessageType.Info);
        }
    }
}
