using System;
using System.Collections.Generic;
using OneCity.Core;
using OneCity.Core.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OneCity.Npc.Editor
{
    /// <summary>The materials in the scene, so that someone can say which are footpath and which are road when the names do not tell.</summary>
    internal sealed class SurfaceList
    {
        public sealed class Surface
        {
            public Material Material;
            public SurfaceKind Kind;
            public readonly List<GameObject> Objects = new List<GameObject>();
        }

        public readonly List<Surface> Surfaces = new List<Surface>();

        public int Count(SurfaceKind kind)
        {
            int count = 0;
            foreach (Surface surface in Surfaces)
                count += surface.Kind == kind ? 1 : 0;
            return count;
        }

        /// <param name="settings">May be null before the first setup.</param>
        public void Read(AutoFootpath settings)
        {
            Surfaces.Clear();
            var known = new Dictionary<Material, Surface>();
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null)
                        continue;
                    if (!known.TryGetValue(material, out Surface surface))
                    {
                        surface = new Surface { Material = material };
                        known.Add(material, surface);
                        Surfaces.Add(surface);
                    }
                    if (surface.Objects.Count == 0 || surface.Objects[surface.Objects.Count - 1] != renderer.gameObject)
                        surface.Objects.Add(renderer.gameObject);
                }
            }

            var sorter = settings != null
                ? new SurfaceSorter(settings)
                : new SurfaceSorter(new SurfaceFilter(AutoFootpath.FootpathNames), new SurfaceFilter(AutoFootpath.RoadNames), new SurfaceFilter());
            foreach (Surface surface in Surfaces)
                surface.Kind = FindKind(surface, sorter);
            // What matters most comes first.
            Surfaces.Sort((a, b) => a.Kind != b.Kind
                ? Rank(a.Kind).CompareTo(Rank(b.Kind))
                : string.Compare(a.Material.name, b.Material.name, StringComparison.OrdinalIgnoreCase));
        }

        public static void Set(Surface surface, SurfaceKind kind, AutoFootpath settings)
        {
            Undo.RecordObject(settings, "Choose Surfaces");
            settings.Footpath.Materials.Remove(surface.Material);
            settings.Road.Materials.Remove(surface.Material);
            settings.RoadWithFootpath.Materials.Remove(surface.Material);
            SurfaceFilter filter = kind == SurfaceKind.Footpath ? settings.Footpath
                : kind == SurfaceKind.Road ? settings.Road
                : kind == SurfaceKind.RoadAndFootpath ? settings.RoadWithFootpath
                : null;
            filter?.Materials.Add(surface.Material);
            EditorUtility.SetDirty(settings);
            surface.Kind = kind;
        }

        private static int Rank(SurfaceKind kind) => kind == SurfaceKind.Footpath ? 0 : kind == SurfaceKind.RoadAndFootpath ? 1 : kind == SurfaceKind.Road ? 2 : 3;

        // What most of its objects are.
        private static SurfaceKind FindKind(Surface surface, SurfaceSorter sorter)
        {
            var counts = new int[Enum.GetValues(typeof(SurfaceKind)).Length];
            foreach (GameObject item in surface.Objects)
                counts[(int)sorter.Sort(item, surface.Material)]++;
            int best = 0;
            for (int i = 1; i < counts.Length; i++)
            {
                if (counts[i] > counts[best])
                    best = i;
            }
            return (SurfaceKind)best;
        }
    }
}
