using UnityEditor;
using UnityEngine;

namespace OneCity.Core.Editor
{
    [CustomEditor(typeof(PathNetwork))]
    public sealed class PathNetworkEditor : UnityEditor.Editor
    {
        private const string Help =
            "Shift + click ground: add a point, joined to the selected one\n" +
            "Click a point: select it, then drag to move\n" +
            "Ctrl + click a point: join it to the selected one, or cut the path\n" +
            "Delete: remove the selected point";

        private int _selected = -1;
        private float _width = 3f;
        private bool _showData;
        private string _problem;
        private int _partCount;

        private PathNetwork Network => (PathNetwork)target;

        [MenuItem("GameObject/OneCity/Path Network", false, 11)]
        private static void CreateFromMenu()
        {
            var gameObject = new GameObject("Path Network", typeof(PathNetwork));
            Undo.RegisterCreatedObjectUndo(gameObject, "Create Path Network");
            Selection.activeGameObject = gameObject;
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += Check;
            Check();
        }

        private void OnDisable() => Undo.undoRedoPerformed -= Check;

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(Help, MessageType.Info);
            _width = Mathf.Max(0.5f, EditorGUILayout.FloatField("New path width", _width));

            if (_selected >= 0 && _selected < Network.NodeCount)
            {
                EditorGUI.BeginChangeCheck();
                bool entrance = EditorGUILayout.Toggle(
                    new GUIContent($"Point {_selected} is entrance", "A door or street end where people may arrive and leave in plain sight."),
                    Network.IsEntrance(_selected));
                if (EditorGUI.EndChangeCheck())
                {
                    Record("Change Entrance");
                    Network.SetEntrance(_selected, entrance);
                    Changed();
                }
            }

            if (_problem != null)
                EditorGUILayout.HelpBox(_problem, MessageType.Warning);
            if (_partCount > 1 && GUILayout.Button("Fix: join the parts at their closest points"))
            {
                Record("Join Path Parts");
                PathPartJoiner.Join(Network, _width);
                Changed();
            }

            _showData = EditorGUILayout.Foldout(_showData, $"Data ({Network.NodeCount} points, {Network.LinkCount} paths)");
            if (_showData)
                DrawDefaultInspector();
        }

        private void OnSceneGUI()
        {
            Event e = Event.current;
            if (_selected >= Network.NodeCount)
                _selected = -1;

            // Keeps this object selected while Shift + clicking on the ground.
            if (e.shift && e.type == EventType.Layout)
                HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

            DrawNodes(e.control || e.command);

            if (_selected >= 0 && !e.shift && !e.control && !e.command)
                DrawMoveHandle();

            if (e.type == EventType.MouseDown && e.button == 0 && e.shift && !e.alt)
            {
                AddNodeAt(e.mousePosition);
                e.Use();
            }

            HandleDelete(e);
        }

        private void DrawNodes(bool linkMode)
        {
            for (int i = 0; i < Network.NodeCount; i++)
            {
                Vector3 position = Network.GetPosition(i);
                float size = HandleUtility.GetHandleSize(position) * 0.15f;
                Handles.color = i == _selected ? Color.yellow : Network.IsEntrance(i) ? Color.green : Color.cyan;
                if (!Handles.Button(position, Quaternion.identity, size, size, Handles.SphereHandleCap))
                    continue;

                if (linkMode && _selected >= 0 && _selected != i)
                    ToggleLink(_selected, i);
                else
                    _selected = i;
                Repaint();
            }
        }

        private void DrawMoveHandle()
        {
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(Network.GetPosition(_selected), Quaternion.identity);
            if (!EditorGUI.EndChangeCheck())
                return;

            Record("Move Path Point");
            Network.SetPosition(_selected, moved);
            Changed();
        }

        private void AddNodeAt(Vector2 mousePosition)
        {
            if (!HandleUtility.PlaceObject(mousePosition, out Vector3 position, out _))
            {
                Ray ray = HandleUtility.GUIPointToWorldRay(mousePosition);
                var ground = new Plane(Vector3.up, Network.transform.position);
                if (!ground.Raycast(ray, out float distance))
                    return;
                position = ray.GetPoint(distance);
            }

            Record("Add Path Point");
            int added = Network.AddNode(position);
            if (_selected >= 0)
                Network.SetLink(_selected, added, _width);
            _selected = added;
            Changed();
        }

        private void ToggleLink(int a, int b)
        {
            Record("Change Path");
            int link = Network.FindLink(a, b);
            if (link >= 0)
                Network.RemoveLink(link);
            else
                Network.SetLink(a, b, _width);
            Changed();
        }

        private void HandleDelete(Event e)
        {
            bool isDelete = e.commandName == "Delete" || e.commandName == "SoftDelete";
            if (_selected < 0 || !isDelete)
                return;

            if (e.type == EventType.ExecuteCommand)
            {
                Record("Delete Path Point");
                Network.RemoveNode(_selected);
                _selected = -1;
                Changed();
                e.Use();
            }
            else if (e.type == EventType.ValidateCommand)
            {
                e.Use();
            }
        }

        private void Record(string action) => Undo.RecordObject(Network, action);

        private void Changed()
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(Network);
            Check();
            Repaint();
        }

        private void Check()
        {
            _problem = null;
            _partCount = 0;
            if (target == null || Network.NodeCount == 0)
                return;

            PathGraph graph = Network.BuildGraph();
            _partCount = graph.ComponentCount;
            if (_partCount > 1)
                _problem = $"The network is in {_partCount} separate parts. People cannot walk between them.";
            else if (graph.EntranceCount == 0)
                _problem = "There is no entrance. Select a point at a door or street end and tick 'is entrance', or people may vanish in plain sight.";
        }
    }
}
