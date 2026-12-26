using System;
using UnityEditor;

namespace OneCity.Npc.Editor
{
    [CustomEditor(typeof(NpcMind))]
    public sealed class NpcMindEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            try
            {
                var model = new MindModel((NpcMind)target);
                if (model.Problems.Count == 0)
                    EditorGUILayout.HelpBox("Everything fits together: every goal can be reached.", MessageType.Info);
                foreach (string problem in model.Problems)
                    EditorGUILayout.HelpBox(problem, MessageType.Warning);
            }
            catch (InvalidOperationException exception)
            {
                EditorGUILayout.HelpBox(exception.Message, MessageType.Error);
            }
        }
    }
}
