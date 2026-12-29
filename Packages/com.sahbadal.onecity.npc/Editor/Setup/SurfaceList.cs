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
        public enum Kind
        {
            Other,
            Footpath,
            Road
        }

        public sealed class Surface
        {
            public Material Material;
            public Kind Kind;
            public readonly List<GameObject> Objects = new List<GameObject>();
        }

        public readonly List<Surface> Surfaces = new List<Surface>();

        public int Count(Kind kind)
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

            foreach (Surface surface in Surfaces)
                surface.Kind = Guess(surface, settings);
            // What matters most comes first.
            Surfaces.Sort((a, b) => a.Kind != b.Kind
                ? Rank(a.Kind).CompareTo(Rank(b.Kind))
                : string.Compare(a.Material.name, b.Material.name, StringComparison.OrdinalIgnoreCase));
        }

        public static void Set(Surface surface, Kind kind, AutoFootpath settings)
        {
            Undo.RecordObject(settings, "Choose Surfaces");
            settings.Footpath.Materials.Remove(surface.Material);
            settings.Road.Materials.Remove(surface.Material);
            if (kind == Kind.Footpath)
                settings.Footpath.Materials.Add(surface.Material);
            else if (kind == Kind.Road)
                settings.Road.Materials.Add(surface.Material);
            EditorUtility.SetDirty(settings);
            surface.Kind = kind;
        }

        private static int Rank(Kind kind) => kind == Kind.Footpath ? 0 : kind == Kind.Road ? 1 : 2;

        private static Kind Guess(Surface surface, AutoFootpath settings)
        {
            if (settings != null && settings.Footpath.Materials.Contains(surface.Material))
                return Kind.Footpath;
            if (settings != null && settings.Road.Materials.Contains(surface.Material))
                return Kind.Road;
            if (HasName(surface, settings != null ? settings.Footpath.Names : AutoFootpath.FootpathNames))
                return Kind.Footpath;
            return HasName(surface, settings != null ? settings.Road.Names : AutoFootpath.RoadNames) ? Kind.Road : Kind.Other;
        }

        private static bool HasName(Surface surface, string names)
        {
            foreach (string word in names.Split(','))
            {
                string wanted = word.Trim();
                if (wanted.Length == 0)
                    continue;
                if (Contains(surface.Material.name, wanted) || surface.Objects.TrueForAll(item => Contains(item.name, wanted)))
                    return true;
            }
            return false;
        }

        private static bool Contains(string text, string word) => text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
