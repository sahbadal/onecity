using System.IO;
using OneCity.Core.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OneCity.Dev.Editor
{
    public static class DevSceneBuilder
    {
        private const string SceneFolder = "Assets/Dev/Scenes";

        [MenuItem("Tools/OneCity Dev/Build Scene 01 - City Clock")]
        private static void BuildCityClockScene()
        {
            string path = $"{SceneFolder}/01_CityClock.unity";
            if (File.Exists(path) && !EditorUtility.DisplayDialog("Rebuild scene?", $"{path} will be replaced.", "Replace", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera camera = Camera.main;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 22f, -34f), Quaternion.Euler(35f, 0f, 0f));

            Object.FindFirstObjectByType<Light>().gameObject.AddComponent<SunPreview>();

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = Vector3.one * 5f;

            new GameObject("Crowd Preview").AddComponent<CrowdPreview>();
            Selection.activeGameObject = CityWorldCreator.Create("Assets/Dev/Settings").gameObject;

            Directory.CreateDirectory(SceneFolder);
            AssetDatabase.Refresh();
            EditorSceneManager.SaveScene(scene, path);
        }
    }
}
