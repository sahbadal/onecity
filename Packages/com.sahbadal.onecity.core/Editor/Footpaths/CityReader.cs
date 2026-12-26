using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace OneCity.Core.Editor
{
    /// <summary>Collects footpath, road and obstacle triangles from the open scenes.</summary>
    internal static class CityReader
    {
        public static CityGeometry Read(AutoFootpath settings, Action<string, float> progress)
        {
            var city = new CityGeometry();
            var footpath = new Matcher(settings.Footpath);
            var road = new Matcher(settings.Road);
            HashSet<Renderer> lowDetail = FindLowDetailRenderers();
            MeshRenderer[] renderers = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (i % 200 == 0)
                    progress("Reading the scene", 0.25f * i / renderers.Length);

                MeshRenderer renderer = renderers[i];
                if (!renderer.enabled || lowDetail.Contains(renderer) || CanMove(renderer))
                    continue;
                if (!renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                    continue;

                Material[] materials = renderer.sharedMaterials;
                int subMeshes = filter.sharedMesh.subMeshCount;
                var targets = new List<Vector3>[subMeshes];
                for (int s = 0; s < subMeshes; s++)
                {
                    Material material = materials.Length == 0 ? null : materials[Mathf.Min(s, materials.Length - 1)];
                    targets[s] = footpath.Matches(renderer.gameObject, material) ? city.Footpath
                        : road.Matches(renderer.gameObject, material) ? city.Road
                        : city.Obstacles;
                }
                AddTriangles(filter.sharedMesh, filter.transform.localToWorldMatrix, targets);
            }

            string[] doorWords = Matcher.Split(settings.DoorNames);
            foreach (Transform transform in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                if (Matcher.ContainsAny(transform.name, doorWords))
                    city.Doors.Add(transform.position);
            }
            return city;
        }

        private static HashSet<Renderer> FindLowDetailRenderers()
        {
            var result = new HashSet<Renderer>();
            foreach (LODGroup group in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                LOD[] levels = group.GetLODs();
                for (int i = 1; i < levels.Length; i++)
                    result.UnionWith(levels[i].renderers);
                if (levels.Length > 0)
                    result.ExceptWith(levels[0].renderers);
            }
            return result;
        }

        private static bool CanMove(Component component) =>
            component.GetComponentInParent<Rigidbody>() != null
            || component.GetComponentInParent<CharacterController>() != null
            || component.GetComponentInParent<Animator>() != null
            || component.GetComponentInParent<INotCityGeometry>() != null;

        private static void AddTriangles(Mesh mesh, Matrix4x4 toWorld, List<Vector3>[] targets)
        {
            // This also reads meshes that have Read/Write turned off.
            using Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var vertices = new NativeArray<Vector3>(data[0].vertexCount, Allocator.TempJob);
            data[0].GetVertices(vertices);

            for (int s = 0; s < targets.Length; s++)
            {
                UnityEngine.Rendering.SubMeshDescriptor subMesh = data[0].GetSubMesh(s);
                if (subMesh.topology != MeshTopology.Triangles || subMesh.indexCount == 0)
                    continue;

                using var indices = new NativeArray<int>(subMesh.indexCount, Allocator.TempJob);
                data[0].GetIndices(indices, s);
                for (int i = 0; i < indices.Length; i++)
                    targets[s].Add(toWorld.MultiplyPoint3x4(vertices[indices[i]]));
            }
        }

        private readonly struct Matcher
        {
            private readonly string[] _words;
            private readonly HashSet<Material> _materials;
            private readonly int _layers;

            public Matcher(SurfaceFilter filter)
            {
                _words = Split(filter.Names);
                _materials = new HashSet<Material>(filter.Materials);
                _materials.Remove(null);
                _layers = filter.Layers.value;
            }

            public bool Matches(GameObject gameObject, Material material) =>
                (_layers & (1 << gameObject.layer)) != 0
                || (material != null && (_materials.Contains(material) || ContainsAny(material.name, _words)))
                || ContainsAny(gameObject.name, _words);

            public static string[] Split(string words)
            {
                var result = new List<string>();
                foreach (string word in words.Split(','))
                {
                    if (word.Trim().Length > 0)
                        result.Add(word.Trim());
                }
                return result.ToArray();
            }

            public static bool ContainsAny(string text, string[] words)
            {
                foreach (string word in words)
                {
                    if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
                return false;
            }
        }
    }
}
