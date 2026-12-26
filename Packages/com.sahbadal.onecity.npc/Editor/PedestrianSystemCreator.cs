using OneCity.Core;
using OneCity.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    public static class PedestrianSystemCreator
    {
        [MenuItem("GameObject/OneCity/Pedestrian System", false, 12)]
        private static void CreateFromMenu()
        {
            var network = Object.FindFirstObjectByType<PathNetwork>();
            Selection.activeGameObject = Create(network, SettingsAssets.DefaultFolder).gameObject;
        }

        public static PedestrianSystem Create(PathNetwork network, string settingsFolder)
        {
            var settings = SettingsAssets.LoadOrCreate<PedestrianSettings>(settingsFolder);
            var gameObject = new GameObject("Pedestrian System");
            var system = gameObject.AddComponent<PedestrianSystem>();

            var serialized = new SerializedObject(system);
            serialized.FindProperty("_network").objectReferenceValue = network;
            serialized.FindProperty("_settings").objectReferenceValue = settings;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(gameObject, "Create Pedestrian System");
            return system;
        }
    }
}
