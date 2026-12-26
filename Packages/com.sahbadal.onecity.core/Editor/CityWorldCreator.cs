using UnityEditor;
using UnityEngine;

namespace OneCity.Core.Editor
{
    public static class CityWorldCreator
    {
        [MenuItem("GameObject/OneCity/City World", false, 10)]
        private static void CreateFromMenu() => Selection.activeGameObject = Create(SettingsAssets.DefaultFolder).gameObject;

        /// <summary>Adds a City World to the open scene. Existing settings in the folder are reused.</summary>
        public static CityWorld Create(string settingsFolder)
        {
            var time = SettingsAssets.LoadOrCreate<CityTimeSettings>(settingsFolder);
            var population = SettingsAssets.LoadOrCreate<PopulationProfile>(settingsFolder);

            var gameObject = new GameObject("City World");
            var world = gameObject.AddComponent<CityWorld>();

            var serialized = new SerializedObject(world);
            serialized.FindProperty("_timeSettings").objectReferenceValue = time;
            serialized.FindProperty("_populationProfile").objectReferenceValue = population;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(gameObject, "Create City World");
            return world;
        }
    }
}
