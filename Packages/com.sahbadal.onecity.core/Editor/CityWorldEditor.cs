using UnityEditor;
using UnityEngine;

namespace OneCity.Core.Editor
{
    [CustomEditor(typeof(CityWorld))]
    public sealed class CityWorldEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            var world = (CityWorld)target;
            if (!Application.isPlaying || !world.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox("Live time and crowd controls appear here in Play mode.", MessageType.Info);
                return;
            }

            CityClock clock = world.Clock;
            EditorGUILayout.LabelField("Live", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Time", clock.ToString());
            EditorGUILayout.LabelField("Target population", world.TargetPopulation.ToString());

            EditorGUI.BeginChangeCheck();
            float hour = EditorGUILayout.Slider("Jump to hour", clock.Hour, 0f, 23.99f);
            if (EditorGUI.EndChangeCheck())
                clock.SetHour(hour);

            clock.Speed = EditorGUILayout.Slider("Speed", clock.Speed, 0f, 50f);
            clock.IsPaused = EditorGUILayout.Toggle("Paused", clock.IsPaused);
        }
    }
}
