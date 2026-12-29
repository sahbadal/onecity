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
            var sorter = new SurfaceSorter(settings);
            var mixed = new List<Vector3>();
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
                    SurfaceKind kind = IsPost(renderer.bounds) ? SurfaceKind.Other : sorter.Sort(renderer.gameObject, material);
                    targets[s] = kind == SurfaceKind.Footpath ? city.Footpath
                        : kind == SurfaceKind.Road ? city.Road
                        : kind == SurfaceKind.RoadAndFootpath ? mixed
                        : city.Obstacles;
                }
                AddTriangles(filter.sharedMesh, filter.transform.localToWorldMatrix, targets);
                if (mixed.Count == 0)
                    continue;
                MixedSurface.Split(mixed, city);
                mixed.Clear();
            }

            string[] doorWords = SurfaceSorter.Matcher.Split(settings.DoorNames);
            foreach (Transform transform in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                if (SurfaceSorter.Matcher.ContainsAny(transform.name, doorWords))
                    city.Doors.Add(transform.position);
            }
            return city;
        }

        /// <summary>True if the roads seem to have their footpaths built in. Looks at a few of the largest pieces.</summary>
        public static bool HasFootpathInRoad(AutoFootpath settings)
        {
            const int enough = 24;
            var sorter = new SurfaceSorter(settings);
            HashSet<Renderer> lowDetail = FindLowDetailRenderers();
            var roads = new List<MeshRenderer>();
            foreach (MeshRenderer renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                if (renderer.enabled && !lowDetail.Contains(renderer) && !CanMove(renderer) && !IsPost(renderer.bounds)
                    && Array.Exists(renderer.sharedMaterials, material => sorter.Sort(renderer.gameObject, material) == SurfaceKind.Road))
                {
                    roads.Add(renderer);
                }
            }
            roads.Sort((a, b) => (b.bounds.size.x * b.bounds.size.z).CompareTo(a.bounds.size.x * a.bounds.size.z));

            int mixed = 0;
            int looked = Mathf.Min(enough, roads.Count);
            for (int i = 0; i < looked; i++)
            {
                if (!roads[i].TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                    continue;
                var triangles = new List<Vector3>();
                var targets = new List<Vector3>[filter.sharedMesh.subMeshCount];
                for (int s = 0; s < targets.Length; s++)
                    targets[s] = triangles;
                AddTriangles(filter.sharedMesh, filter.transform.localToWorldMatrix, targets);
                if (MixedSurface.HasFootpath(triangles))
                    mixed++;
            }
            return mixed * 3 > looked;
        }

        // "Street Light" and "Road Sign" are not streets or roads.
        private static bool IsPost(Bounds bounds) =>
            bounds.size.y > 1f && bounds.size.y > Mathf.Max(bounds.size.x, bounds.size.z) * 0.7f;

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
    }
}
