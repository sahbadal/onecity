using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core.Editor
{
    public enum SurfaceKind
    {
        Other,
        Footpath,
        Road,
        RoadAndFootpath
    }

    /// <summary>Decides what each piece of the city is, from the filters in an Auto Footpath.</summary>
    public sealed class SurfaceSorter
    {
        private readonly Matcher _footpath;
        private readonly Matcher _road;
        private readonly Matcher _mixed;

        public SurfaceSorter(AutoFootpath settings) : this(settings.Footpath, settings.Road, settings.RoadWithFootpath)
        {
        }

        public SurfaceSorter(SurfaceFilter footpath, SurfaceFilter road, SurfaceFilter mixed)
        {
            _footpath = new Matcher(footpath);
            _road = new Matcher(road);
            _mixed = new Matcher(mixed);
        }

        /// <summary>Materials that someone chose by hand count for more than names.</summary>
        public SurfaceKind Sort(GameObject gameObject, Material material)
        {
            if (_footpath.Matches(gameObject, material))
                return SurfaceKind.Footpath;
            if (_mixed.HasMaterial(material))
                return SurfaceKind.RoadAndFootpath;
            if (_road.HasMaterial(material))
                return SurfaceKind.Road;
            if (_mixed.Matches(gameObject, material))
                return SurfaceKind.RoadAndFootpath;
            return _road.Matches(gameObject, material) ? SurfaceKind.Road : SurfaceKind.Other;
        }

        internal readonly struct Matcher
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

            public bool HasMaterial(Material material) => material != null && _materials.Contains(material);

            public bool Matches(GameObject gameObject, Material material) =>
                (_layers & (1 << gameObject.layer)) != 0
                || HasMaterial(material)
                || (material != null && ContainsAny(material.name, _words))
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
