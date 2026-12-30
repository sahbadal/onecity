using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>One thing a person can do, such as buying food. People chain actions together to reach a goal.</summary>
    [CreateAssetMenu(menuName = "OneCity/NPC Action", fileName = "NpcAction")]
    public sealed class NpcAction : ScriptableObject
    {
        [Serializable]
        public struct NeedChange
        {
            public string Need;
            [Tooltip("Less than 0 satisfies the need. -1 = completely.")]
            [Range(-1f, 1f)] public float Change;
        }

        [Header("Facts, in your own words, such as HasFood")]
        [Tooltip("Must be true before this can start.")]
        [SerializeField] private List<string> _requires = new List<string>();
        [Tooltip("Become true when this is done.")]
        [SerializeField] private List<string> _gives = new List<string>();
        [Tooltip("Stop being true when this is done.")]
        [SerializeField] private List<string> _usesUp = new List<string>();

        [Header("Doing it")]
        [Tooltip("Where it is done. Empty = anywhere, at the side of the footpath.")]
        [SerializeField] private PlaceType _place;
        [Tooltip("0 and 0 = the time set in the Place Type.")]
        [SerializeField, Min(0f)] private float _minSeconds;
        [SerializeField, Min(0f)] private float _maxSeconds;
        [Tooltip("Animator bool that is on while doing it. Empty = the one in the Place Type.")]
        [SerializeField] private string _animation = "";

        [Tooltip("Things to hold while doing it, for example a phone. Each person gets one of them.")]
        [SerializeField] private GameObject[] _props = new GameObject[0];
        [Tooltip("Done while walking on, without stopping. Leave the place empty for this.")]
        [SerializeField] private bool _whileWalking;
        [Tooltip("While walking only: 1 = as always, 2.5 = jogging. People out with friends do not run.")]
        [SerializeField, Range(0.3f, 4f)] private float _pace = 1f;

        [Header("Choosing it")]
        [Tooltip("How unattractive this is, in metres: 50 means people would rather walk 50 m further than do it.")]
        [SerializeField, Min(0f)] private float _effort = 1f;
        [SerializeField] private List<NeedChange> _needChanges = new List<NeedChange>();

        public IReadOnlyList<string> Requires => _requires;
        public IReadOnlyList<string> Gives => _gives;
        public IReadOnlyList<string> UsesUp => _usesUp;
        public PlaceType Place => _place;
        public bool HasOwnTime => _maxSeconds > 0f;
        public float MinSeconds => Mathf.Min(_minSeconds, _maxSeconds);
        public float MaxSeconds => _maxSeconds;
        public string Animation => _animation;
        public IReadOnlyList<GameObject> Props => _props;
        public bool WhileWalking => _whileWalking && _place == null;
        public float Pace => _pace;
        public float Effort => _effort;
        public IReadOnlyList<NeedChange> NeedChanges => _needChanges;
    }
}
