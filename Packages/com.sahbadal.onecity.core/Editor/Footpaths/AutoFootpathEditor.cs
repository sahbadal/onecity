using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OneCity.Core.Editor
{
    [CustomEditor(typeof(AutoFootpath))]
    public sealed class AutoFootpathEditor : UnityEditor.Editor
    {
        private string _message;
        private MessageType _messageType;

        [MenuItem("GameObject/OneCity/Auto Footpath", false, 11)]
        private static void CreateFromMenu()
        {
            var gameObject = new GameObject("Path Network", typeof(PathNetwork), typeof(AutoFootpath));
            Undo.RegisterCreatedObjectUndo(gameObject, "Create Auto Footpath");
            Selection.activeGameObject = gameObject;
        }

        /// <summary>Rebuilds the paths. Points and paths changed by hand are kept. Returns a short summary.</summary>
        public static string Generate(AutoFootpath settings)
        {
            void Progress(string step, float amount) => EditorUtility.DisplayProgressBar("OneCity Auto Footpath", step, amount);

            try
            {
                CityGeometry city = CityReader.Read(settings, Progress);
                var options = new GeneratorOptions
                {
                    CellSize = settings.Detail,
                    MaxRoadWidth = settings.MaxRoadWidth,
                    EntranceSpacing = settings.EntranceSpacing
                };
                var obstacles = new List<PathNetwork.Obstacle>();
                DraftNetwork draft = FootpathGenerator.Generate(city, options, obstacles, Progress);
                Apply(settings.GetComponent<PathNetwork>(), draft, obstacles);

                int crossings = draft.Links.FindAll(link => link.IsCrossing).Count;
                return $"Created {draft.Nodes.Count} points, {draft.Links.Count - crossings} paths, {crossings} crossings and {draft.Entrances.Count} entrances. "
                    + $"{obstacles.Count} small objects on the footpath will be walked around.";
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>
        /// For city kits whose roads have footpaths built in. If no footpath is known but such roads are found,
        /// they are chosen in the settings. Returns true if that was done.
        /// </summary>
        public static bool ChooseRoadsWithFootpath(AutoFootpath settings)
        {
            if (!CityReader.HasFootpathInRoad(settings))
                return false;
            var data = new SerializedObject(settings);
            data.FindProperty("_roadWithFootpath").FindPropertyRelative("_names").stringValue = settings.Road.Names;
            SerializedProperty chosen = data.FindProperty("_roadWithFootpath").FindPropertyRelative("_materials");
            foreach (Material material in settings.Road.Materials)
            {
                chosen.arraySize++;
                chosen.GetArrayElementAtIndex(chosen.arraySize - 1).objectReferenceValue = material;
            }
            data.ApplyModifiedProperties();
            return true;
        }

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            var settings = (AutoFootpath)target;
            if (GUILayout.Button("Use materials of selected objects as footpath"))
                UseSelectedMaterials(settings);

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                if (GUILayout.Button("Generate", GUILayout.Height(32f)))
                    GenerateAndReport(settings);
                if (GUILayout.Button("Start again without my hand edits") && EditorUtility.DisplayDialog(
                        "Remove hand edits?", "Every point and path you added, moved or removed by hand will be lost.", "Remove and generate", "Cancel"))
                {
                    var network = settings.GetComponent<PathNetwork>();
                    Undo.RecordObject(network, "Generate Footpaths");
                    network.Clear();
                    GenerateAndReport(settings);
                }
            }

            if (_message != null)
                EditorGUILayout.HelpBox(_message, _messageType);
        }

        private void GenerateAndReport(AutoFootpath settings)
        {
            try
            {
                _message = Generate(settings);
                _messageType = MessageType.Info;
            }
            catch (InvalidOperationException exception)
            {
                _message = exception.Message + " Select a footpath object, lock this Inspector, and use the button above, or set a layer or name.";
                _messageType = MessageType.Error;
            }
        }

        private static void Apply(PathNetwork network, DraftNetwork draft, List<PathNetwork.Obstacle> obstacles)
        {
            Transform space = network.transform;
            var nodes = new List<PathNetwork.Node>(draft.Nodes.Count);
            for (int i = 0; i < draft.Nodes.Count; i++)
            {
                nodes.Add(new PathNetwork.Node
                {
                    LocalPosition = space.InverseTransformPoint(draft.Nodes[i]),
                    IsEntrance = draft.Entrances.Contains(i)
                });
            }

            var links = new List<PathNetwork.Link>(draft.Links.Count);
            foreach (DraftNetwork.Link link in draft.Links)
                links.Add(new PathNetwork.Link { A = link.A, B = link.B, Width = link.Width, IsCrossing = link.IsCrossing });

            for (int i = 0; i < obstacles.Count; i++)
            {
                PathNetwork.Obstacle obstacle = obstacles[i];
                obstacle.LocalPosition = space.InverseTransformPoint(obstacle.LocalPosition);
                obstacles[i] = obstacle;
            }

            Undo.RecordObject(network, "Generate Footpaths");
            network.ReplaceGenerated(nodes, links, obstacles);
            EditorUtility.SetDirty(network);
            PrefabUtility.RecordPrefabInstancePropertyModifications(network);
        }

        private void UseSelectedMaterials(AutoFootpath settings)
        {
            Undo.RecordObject(settings, "Set Footpath Materials");
            int added = 0;
            foreach (GameObject selected in Selection.gameObjects)
            {
                foreach (MeshRenderer renderer in selected.GetComponentsInChildren<MeshRenderer>())
                {
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        if (material == null || settings.Footpath.Materials.Contains(material))
                            continue;
                        settings.Footpath.Materials.Add(material);
                        added++;
                    }
                }
            }

            EditorUtility.SetDirty(settings);
            _message = added > 0
                ? $"Added {added} materials."
                : "No new material found. Lock this Inspector with the small padlock at the top, select a footpath object in the scene, then press this button.";
            _messageType = MessageType.Info;
        }
    }
}
