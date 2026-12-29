using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace OneCity.Npc
{
    /// <summary>Makes a Crowd Event happen at this place. Can be started from code, a UnityEvent, an animation or a timeline.</summary>
    [AddComponentMenu("OneCity/City Event")]
    public sealed class CityEvent : MonoBehaviour
    {
        private static readonly List<CityEvent> s_running = new List<CityEvent>();

        [SerializeField] private CrowdEvent _event;
        [SerializeField] private bool _startAtOnce;

        [Tooltip("Switched on while the event lasts, for example rain or fire.")]
        [SerializeField] private GameObject _effect;

        [SerializeField] private UnityEvent _started = new UnityEvent();
        [SerializeField] private UnityEvent _stopped = new UnityEvent();

        private float _endTime;

        internal static event Action<CityEvent> WasStarted;
        internal static event Action<CityEvent> WasStopped;
        internal static IReadOnlyList<CityEvent> Running => s_running;

        public CrowdEvent Event => _event;
        public bool IsRunning { get; private set; }

        private void Awake()
        {
            if (_effect != null)
                _effect.SetActive(false);
        }

        private void OnEnable()
        {
            if (_startAtOnce)
                StartEvent();
        }

        private void OnDisable() => StopEvent();

        private void Update()
        {
            if (IsRunning && Time.time >= _endTime)
                StopEvent();
        }

        /// <summary>Starts it. If it is already running, it starts anew.</summary>
        public void StartEvent()
        {
            if (_event == null)
            {
                Debug.LogWarning($"[OneCity] '{name}' has no Crowd Event. Assign one in its Inspector.", this);
                return;
            }

            StopEvent();
            IsRunning = true;
            _endTime = _event.Seconds > 0f ? Time.time + _event.Seconds : float.MaxValue;
            s_running.Add(this);
            if (_effect != null)
                _effect.SetActive(true);
            WasStarted?.Invoke(this);
            _started.Invoke();
        }

        /// <summary>Moves it there first, for example to where a bomb lands.</summary>
        public void StartEventAt(Vector3 position)
        {
            transform.position = position;
            StartEvent();
        }

        public void StopEvent()
        {
            if (!IsRunning)
                return;
            IsRunning = false;
            s_running.Remove(this);
            if (_effect != null)
                _effect.SetActive(false);
            WasStopped?.Invoke(this);
            _stopped.Invoke();
        }

        private void OnDrawGizmosSelected()
        {
            if (_event == null || _event.IsEverywhere)
                return;
            Gizmos.color = new Color(1f, 0.6f, 0.1f);
            Gizmos.DrawWireSphere(transform.position, _event.Radius);
        }
    }
}
