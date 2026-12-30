using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    [CustomEditor(typeof(PlaceInside))]
    public sealed class PlaceInsideEditor : UnityEditor.Editor
    {
        private const float StepBack = 1.5f;

        public override void OnInspectorGUI()
        {
            var inside = (PlaceInside)target;
            EditorGUILayout.HelpBox("The blue line is the way through the shop, and its first point is the door. Move the points in the Scene view. "
                + "Pink: shelves and chairs. Yellow: the counter; the line of people stands behind it. Green: a worker.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Longer way"))
                    AddWay(inside);
                foreach (InsideStopKind kind in System.Enum.GetValues(typeof(InsideStopKind)))
                {
                    if (GUILayout.Button($"+ {kind}"))
                        AddStop(inside, kind);
                }
            }
            DrawDefaultInspector();
            PlaceType type = inside.TryGetComponent(out Place place) ? place.Type : null;
            if (inside.Way.Count == 0)
                EditorGUILayout.HelpBox("There is no way yet, so people cannot go in. Press 'Longer way' for the door.", MessageType.Warning);
            else if (type != null && type.InsideRoom == 0)
                EditorGUILayout.HelpBox($"'{type.name}' lets nobody in. Set its Inside Room.", MessageType.Warning);
        }

        private void OnSceneGUI()
        {
            var inside = (PlaceInside)target;
            for (int i = 0; i < inside.Way.Count; i++)
            {
                if (TryMove(inside, inside.Way[i], out Vector3 moved))
                    inside.Way[i] = moved;
            }
            for (int i = 0; i < inside.Stops.Count; i++)
            {
                if (!TryMove(inside, inside.Stops[i].Position, out Vector3 moved))
                    continue;
                PlaceInside.Stop stop = inside.Stops[i];
                stop.Position = moved;
                inside.Stops[i] = stop;
            }
        }

        private static bool TryMove(PlaceInside inside, Vector3 local, out Vector3 moved)
        {
            EditorGUI.BeginChangeCheck();
            Vector3 position = Handles.PositionHandle(inside.transform.TransformPoint(local), inside.transform.rotation);
            moved = inside.transform.InverseTransformPoint(position);
            if (!EditorGUI.EndChangeCheck())
                return false;
            Undo.RecordObject(inside, "Move Inside Point");
            PrefabUtility.RecordPrefabInstancePropertyModifications(inside);
            return true;
        }

        private static void AddWay(PlaceInside inside)
        {
            Undo.RecordObject(inside, "Longer Way");
            inside.Way.Add(inside.Way.Count == 0 ? Vector3.zero : inside.Way[inside.Way.Count - 1] + Vector3.back * StepBack);
            EditorUtility.SetDirty(inside);
        }

        private static void AddStop(PlaceInside inside, InsideStopKind kind)
        {
            Undo.RecordObject(inside, "Add Stop");
            Vector3 last = inside.Way.Count > 0 ? inside.Way[inside.Way.Count - 1] : Vector3.zero;
            inside.Stops.Add(new PlaceInside.Stop { Kind = kind, Position = last + Vector3.right, Turn = 180f, Animation = "" });
            EditorUtility.SetDirty(inside);
        }
    }
}
