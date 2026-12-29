using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Simple rain, blast and stage, so that the ready-made events can be seen at once. Swap them for your own later.</summary>
    internal static class EventEffects
    {
        private const string RainName = "Rain Drops";
        private const string BlastName = "Blast";
        private const string StageName = "Festival Stage";
        private const string Particles = "Universal Render Pipeline/Particles/Unlit";
        private const string Lit = "Universal Render Pipeline/Lit";

        /// <summary>Adds the look of a ready-made event as a child, switched off. Returns null for other events.</summary>
        public static GameObject Create(string eventName, Transform parent, string folder)
        {
            GameObject effect = null;
            if (eventName == "Rain")
                effect = CreateRain(parent, folder);
            else if (eventName == "Explosion")
                effect = CreateExplosion(parent, folder);
            else if (eventName == "Festival")
                effect = CreateStage(parent, folder);
            if (effect != null)
                effect.SetActive(false);
            return effect;
        }

        public static bool IsOurs(GameObject effect) => effect.name == RainName || effect.name == BlastName || effect.name == StageName;

        private static GameObject CreateRain(Transform parent, string folder)
        {
            ParticleSystem rain = CreateParticles(RainName, parent, GetMaterial(folder, "Rain", Particles, new Color(0.72f, 0.8f, 0.9f)));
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

        private static GameObject CreateExplosion(Transform parent, string folder)
        {
            ParticleSystem blast = CreateParticles(BlastName, parent, GetMaterial(folder, "Blast", Particles, new Color(1f, 0.45f, 0.1f)));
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

        private static GameObject CreateStage(Transform parent, string folder)
        {
            var stage = new GameObject(StageName);
            stage.transform.SetParent(parent, false);
            AddShape(stage.transform, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0f), new Vector3(3.5f, 0.6f, 2.5f), GetMaterial(folder, "Stage", Lit, new Color(0.95f, 0.6f, 0.1f)));
            Color[] colours = { new Color(0.9f, 0.2f, 0.2f), new Color(0.3f, 0.6f, 0.9f), new Color(0.2f, 0.8f, 0.4f), new Color(0.9f, 0.85f, 0.2f) };
            for (int i = 0; i < colours.Length; i++)
            {
                AddShape(stage.transform, PrimitiveType.Sphere, new Vector3(-1.5f + i, 2.4f + i % 2 * 0.4f, 0f), Vector3.one * 0.55f, GetMaterial(folder, $"Balloon {i + 1}", Lit, colours[i]));
            }
            return stage;
        }

        private static void AddShape(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(shape.GetComponent<Collider>());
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

        private static Material GetMaterial(string folder, string materialName, string shader, Color color)
        {
            string path = $"{folder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            material = new Material(Shader.Find(shader)) { color = color };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
