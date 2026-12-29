using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Makes simple umbrellas in a few colours, so that rain works without any models.</summary>
    internal static class UmbrellaMaker
    {
        private const int Segments = 8;
        private const float CanopyRadius = 0.62f;
        private const float RimHeight = 0.66f;
        private const float TopHeight = 0.92f;

        private static readonly (string Name, Color Color)[] s_colours =
        {
            ("Black", new Color(0.07f, 0.07f, 0.08f)), ("Blue", new Color(0.12f, 0.25f, 0.55f)), ("Red", new Color(0.65f, 0.1f, 0.12f))
        };

        public static GameObject[] LoadOrCreate(string folder)
        {
            var umbrellas = new GameObject[s_colours.Length];
            for (int i = 0; i < umbrellas.Length; i++)
            {
                string path = $"{folder}/Umbrella {s_colours[i].Name}.prefab";
                umbrellas[i] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (umbrellas[i] == null)
                    umbrellas[i] = Create(folder, path, s_colours[i].Name, s_colours[i].Color);
            }
            return umbrellas;
        }

        private static GameObject Create(string folder, string path, string colourName, Color colour)
        {
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            var umbrella = new GameObject($"Umbrella {colourName}", typeof(MeshFilter), typeof(MeshRenderer), typeof(CarriedProp));
            try
            {
                umbrella.GetComponent<MeshFilter>().sharedMesh = GetMesh($"{folder}/Umbrella.asset");
                umbrella.GetComponent<MeshRenderer>().sharedMaterials = new[]
                {
                    GetMaterial($"{folder}/Umbrella {colourName}.mat", colour),
                    GetMaterial($"{folder}/Umbrella Stick.mat", new Color(0.25f, 0.25f, 0.27f))
                };
                return PrefabUtility.SaveAsPrefabAsset(umbrella, path);
            }
            finally
            {
                Object.DestroyImmediate(umbrella);
            }
        }

        private static Material GetMaterial(string path, Color colour)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour, enableInstancing = true };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // The hand holds it at the origin.
        private static Mesh GetMesh(string path)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null)
                return mesh;

            var vertices = new List<Vector3>();
            var canopy = new List<int>();
            var stick = new List<int>();
            for (int i = 0; i < Segments; i++)
            {
                Vector3 a = OnCircle(i);
                Vector3 b = OnCircle(i + 1);
                var top = new Vector3(0f, TopHeight, 0f);
                Vector3 middleA = a * (CanopyRadius * 0.55f) + Vector3.up * Mathf.Lerp(RimHeight, TopHeight, 0.72f);
                Vector3 middleB = b * (CanopyRadius * 0.55f) + Vector3.up * Mathf.Lerp(RimHeight, TopHeight, 0.72f);
                Vector3 rimA = a * CanopyRadius + Vector3.up * RimHeight;
                Vector3 rimB = b * CanopyRadius + Vector3.up * RimHeight;
                // Visible from above and from below.
                AddFace(vertices, canopy, top, middleB, middleA);
                AddFace(vertices, canopy, top, middleA, middleB);
                AddFace(vertices, canopy, middleA, middleB, rimB, rimA);
                AddFace(vertices, canopy, rimA, rimB, middleB, middleA);
            }

            const float half = 0.011f;
            var low = new Vector3(0f, -0.12f, 0f);
            var high = new Vector3(0f, TopHeight + 0.05f, 0f);
            Vector3[] corners = { new Vector3(-half, 0f, -half), new Vector3(half, 0f, -half), new Vector3(half, 0f, half), new Vector3(-half, 0f, half) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i];
                Vector3 b = corners[(i + 1) % 4];
                AddFace(vertices, stick, low + a, high + a, high + b, low + b);
            }

            mesh = new Mesh { name = "Umbrella" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(canopy, 0);
            mesh.SetTriangles(stick, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Vector3 OnCircle(int index)
        {
            float angle = index * Mathf.PI * 2f / Segments;
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        private static void AddFace(List<Vector3> vertices, List<int> triangles, params Vector3[] corners)
        {
            int first = vertices.Count;
            vertices.AddRange(corners);
            for (int i = 2; i < corners.Length; i++)
            {
                triangles.Add(first);
                triangles.Add(first + i - 1);
                triangles.Add(first + i);
            }
        }
    }
}
