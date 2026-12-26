using System;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Scares the people around it when set off: an explosion, a shot, a loud horn.</summary>
    [AddComponentMenu("OneCity/Crowd Alarm")]
    public sealed class CrowdAlarm : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float _radius = 18f;

        [Tooltip("How long people stay away. Use a high number for something like a fire.")]
        [SerializeField, Min(1f)] private float _seconds = 6f;
        [SerializeField] private bool _onEnable;

        internal static event Action<CrowdAlarm> WasSetOff;

        public float Radius => _radius;
        public float Seconds => _seconds;

        /// <summary>Can also be called from a UnityEvent, an animation event or a timeline signal.</summary>
        public void SetOff() => WasSetOff?.Invoke(this);

        private void OnEnable()
        {
            if (_onEnable)
                SetOff();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.25f, 0.2f);
            Gizmos.DrawWireSphere(transform.position, _radius);
        }
    }
}
