using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core
{
    /// <summary>Picks out part of the city. An object needs to match only one of these.</summary>
    [Serializable]
    public sealed class SurfaceFilter
    {
        [Tooltip("Words found in the object or material name, separated by commas.")]
        [SerializeField] private string _names = "";
        [SerializeField] private List<Material> _materials = new List<Material>();
        [SerializeField] private LayerMask _layers;

        public SurfaceFilter()
        {
        }

        public SurfaceFilter(string names) => _names = names;

        public string Names => _names;
        public List<Material> Materials => _materials;
        public LayerMask Layers => _layers;
    }
}
