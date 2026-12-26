using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Core.Editor
{
    public static class CityWorldCreator
    {
        private const string DefaultSettingsFolder = "Assets/OneCity/Settings";

        [MenuItem("GameObject/OneCity/City World", false, 10)]
        private static void CreateFromMenu() => Selection.activeGameObject = Create(DefaultSettingsFolder).gameObject;

        /// <summary>Adds a City World to the open scene. Existing settings in the folder are reused.</summary>
        public static CityWorld Create(string settingsFolder)
        {
            var time = LoadOrCreate<CityTimeSettings>(settingsFolder);
            var population = LoadOrCreate<PopulationProfile>(settingsFolder);

            var gameObject = new GameObject("City World");
            var world = gameObject.AddComponent<CityWorld>();

            var serialized = new SerializedObject(world);
            serialized.FindProperty("_timeSettings").objectReferenceValue = time;
            serialized.FindProperty("_populationProfile").objectReferenceValue = population;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Undo.RegisterCreatedObjectUndo(gameObject, "Create City World");
            return world;
        }

        private static T LoadOrCreate<T>(string folder) where T : ScriptableObject
        {
            string path = $"{folder}/{typeof(T).Name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;

            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }
}
