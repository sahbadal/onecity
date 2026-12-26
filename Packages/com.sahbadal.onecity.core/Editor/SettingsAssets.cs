using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Core.Editor
{
    public static class SettingsAssets
    {
        public const string DefaultFolder = "Assets/OneCity/Settings";

        public static T LoadOrCreate<T>(string folder) where T : ScriptableObject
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
