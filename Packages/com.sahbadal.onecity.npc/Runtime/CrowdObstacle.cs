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

        private Vector3 _last;
        private bool _hasLast;

        /// <summary>Measured, so that it works for every kind of movement.</summary>
        public Vector3 Velocity { get; private set; }

        public bool AttractsAttention => _attractsAttention;
        public static IReadOnlyList<CrowdObstacle> Active => s_active;

        public float Radius
        {
            get => _radius;
            set => _radius = Mathf.Max(0.05f, value);
        }

        internal void Measure(float dt)
        {
            const float fastest = 40f;
            const float smoothing = 12f;
            Vector3 position = transform.position;
            if (dt > 0f)
            {
                Vector3 now = _hasLast ? (position - _last) / dt : Vector3.zero;
                // Farther than that in one frame is a jump to another place.
                Velocity = now.sqrMagnitude > fastest * fastest ? Vector3.zero : Vector3.Lerp(Velocity, now, smoothing * dt);
            }
            _last = position;
            _hasLast = true;
        }

        private void OnEnable()
        {
            _hasLast = false;
            s_active.Add(this);
        }

        private void OnDisable() => s_active.Remove(this);
    }
}
