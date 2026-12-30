using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>
    /// Put this on the player to talk with people. It reads no keys, so it works with every kind of input:
    /// call Begin, Ask, Say and End from your own keys, buttons or VR controllers.
    /// </summary>
    [AddComponentMenu("OneCity/Player Talk")]
    [DisallowMultipleComponent]
    public sealed class PlayerTalk : MonoBehaviour
    {
        private const float SearchInterval = 0.1f;
        private static readonly SpeechLines.Question[] s_none = new SpeechLines.Question[0];

        [Tooltip("How near someone must be, for people of normal size.")]
        [SerializeField, Min(0.5f)] private float _reach = 2.4f;
        [Tooltip("Where the player looks. Empty = the main camera.")]
        [SerializeField] private Transform _eyes;

        private PedestrianSystem _people;
        private float _nextSearch;

        /// <summary>The person that Begin would talk to, or null. Show your "Press E to talk" for it.</summary>
        public PedestrianBody Nearest { get; private set; }

        /// <summary>The talk that is going on, or null.</summary>
        public NpcTalk Current { get; private set; }

        public bool IsTalking => Current != null;

        /// <summary>Where the person of the current talk stands.</summary>
        public Vector3 PersonPosition => Current?.PersonPosition ?? transform.position;

        /// <summary>What the player can ask.</summary>
        public IReadOnlyList<SpeechLines.Question> Questions => _people != null && _people.Speech != null ? _people.Speech.Questions : (IReadOnlyList<SpeechLines.Question>)s_none;

        public event System.Action<NpcTalk> Started;

        private void Start() => _people = FindFirstObjectByType<PedestrianSystem>();

        private void Update()
        {
            if (_people == null || !_people.isActiveAndEnabled)
                return;
            if (Current != null && Current.IsOver)
                Current = null;
            if (Time.time < _nextSearch)
                return;
            _nextSearch = Time.time + SearchInterval;
            Transform eyes = _eyes != null ? _eyes : Camera.main != null ? Camera.main.transform : transform;
            Nearest = Current == null ? _people.FindSomeoneToTalkTo(transform.position, eyes.forward, _reach) : null;
        }

        /// <summary>Starts to talk with the nearest person. Returns false if nobody is near.</summary>
        public bool Begin()
        {
            if (Current != null || _people == null || Nearest == null)
                return false;
            Current = _people.TalkTo(Nearest, transform);
            if (Current == null)
                return false;
            Nearest = null;
            Started?.Invoke(Current);
            return true;
        }

        /// <summary>Asks one of the Questions, counted from 0.</summary>
        public void Ask(int question)
        {
            if (Current != null && question >= 0 && question < Questions.Count)
                Current.Ask(Questions[question]);
        }

        /// <summary>Says anything. With an AI as PedestrianSystem.Voice people can answer everything.</summary>
        public void Say(string text) => Current?.Say(text);

        public void End()
        {
            Current?.End();
            Current = null;
        }

        // Without a goodbye, because this also happens when the scene closes.
        private void OnDisable()
        {
            Current?.BreakOff();
            Current = null;
        }
    }
}
