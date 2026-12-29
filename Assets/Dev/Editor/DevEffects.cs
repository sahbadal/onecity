using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Dev.Editor
{
    // Simple looks for the demo events. Games bring their own.
    internal static class DevEffects
    {
        private const string Folder = "Assets/Dev/Materials";

        public static GameObject Create(string eventName, Transform parent, Func<string, Color, Material> getMaterial)
        {
            switch (eventName)
            {
                case "Rain": return CreateRain(parent);
                case "Explosion": return CreateExplosion(parent);
                default: return CreateStage(parent, getMaterial);
            }
        }

        private static GameObject CreateRain(Transform parent)
        {
            ParticleSystem rain = CreateParticles("Rain drops", parent, GetMaterial("Rain", new Color(0.72f, 0.8f, 0.9f)));
            // Particles leave along the forward axis, so that points down.
            rain.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rain.gameObject.AddComponent<FollowCamera>();

            ParticleSystem.MainModule main = rain.main;
            main.startSpeed = 16f;
            main.startLifetime = 1f;
            main.startSize = 0.02f;
            main.maxParticles = 3000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = rain.emission;
            emission.rateOverTime = 2500f;
            ParticleSystem.ShapeModule shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 36f, 1f);

            var renderer = rain.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1f;
            renderer.velocityScale = 0.03f;
            return rain.gameObject;
        }

        private static GameObject CreateExplosion(Transform parent)
        {
            ParticleSystem blast = CreateParticles("Blast", parent, GetMaterial("Blast", new Color(1f, 0.45f, 0.1f)));
            blast.transform.localPosition = Vector3.up;
            ParticleSystem.MainModule main = blast.main;
            main.loop = false;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 10f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.9f);
            main.gravityModifier = 0.6f;
            ParticleSystem.EmissionModule emission = blast.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)90) });
            ParticleSystem.ShapeModule shape = blast.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.5f;
            return blast.gameObject;
        }

        private static GameObject CreateStage(Transform parent, Func<string, Color, Material> getMaterial)
        {
            var stage = new GameObject("Stage");
            stage.transform.SetParent(parent, false);
            AddShape(stage.transform, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0f), new Vector3(3.5f, 0.6f, 2.5f), getMaterial("Stall", new Color(0.95f, 0.6f, 0.1f)));
            string[] names = { "Player", "Shop", "ATM", "BusStop" };
            for (int i = 0; i < names.Length; i++)
            {
                AddShape(stage.transform, PrimitiveType.Sphere, new Vector3(-1.5f + i, 2.4f + i % 2 * 0.4f, 0f), Vector3.one * 0.55f, getMaterial(names[i], Color.white));
            }
            return stage;
        }

        private static void AddShape(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            UnityEngine.Object.DestroyImmediate(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static ParticleSystem CreateParticles(string objectName, Transform parent, Material material)
        {
            var item = new GameObject(objectName);
            item.transform.SetParent(parent, false);
            var particles = item.AddComponent<ParticleSystem>();
            item.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return particles;
        }

        private static Material GetMaterial(string materialName, Color color)
        {
            string path = $"{Folder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
