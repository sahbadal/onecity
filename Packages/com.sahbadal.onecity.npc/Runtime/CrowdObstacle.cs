using System.Collections.Generic;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Put this on the player, or anything else that pedestrians should walk around.</summary>
    [AddComponentMenu("OneCity/Crowd Obstacle")]
    public sealed class CrowdObstacle : MonoBehaviour, INotCityGeometry
    {
        private static readonly List<CrowdObstacle> s_active = new List<CrowdObstacle>();

        [SerializeField, Min(0.05f)] private float _radius = 0.35f;

        [Tooltip("On for the player: people look at it and greet it.")]
        [SerializeField] private bool _attractsAttention = true;

        public bool AttractsAttention => _attractsAttention;
        public static IReadOnlyList<CrowdObstacle> Active => s_active;

        public float Radius
        {
            get => _radius;
            set => _radius = Mathf.Max(0.05f, value);
        }

        private void OnEnable() => s_active.Add(this);
        private void OnDisable() => s_active.Remove(this);
    }
}
