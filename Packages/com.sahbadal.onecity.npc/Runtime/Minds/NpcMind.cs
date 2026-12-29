using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>What a kind of person needs, wants and can do. Make one per personality.</summary>
    [CreateAssetMenu(menuName = "OneCity/NPC Mind", fileName = "NpcMind")]
    public sealed class NpcMind : ScriptableObject
    {
        [Serializable]
        public struct Need
        {
            public string Name;
            [Tooltip("City hours until the need goes from nothing to its strongest.")]
            [Min(0.1f)] public float HoursToFull;
        }

        [Serializable]
        public struct Goal
        {
            public string Name;
            [Tooltip("The need that makes this goal important.")]
            public string Need;
            [Tooltip("The fact that must become true, given by one of the actions.")]
            public string Wants;
            [Tooltip("Ignored while the need is weaker than this.")]
            [Range(0f, 1f)] public float StartsAt;
            [Tooltip("When several needs are strong, the more important goal goes first.")]
            [Min(0f)] public float Importance;
        }

        [Serializable]
        public struct StartFact
        {
            public string Fact;
            [Range(0f, 1f)] public float Chance;
        }

        [Serializable]
        public sealed class HeldItem
        {
            [Tooltip("While this fact is true, the person carries one of the things.")]
            public string Fact = "";
            public GameObject[] Props = new GameObject[0];
        }

        [Header("Who")]
        [Tooltip("How common these people are, compared with the other minds in the settings.")]
        [SerializeField, Min(0f)] private float _share = 1f;
        [Tooltip("Only these characters. Empty = any character of the settings.")]
        [SerializeField] private GameObject[] _characters = new GameObject[0];
        [Tooltip("1 = as fast as others, 0.7 = slow, 1.2 = always in a hurry.")]
        [SerializeField, Range(0.4f, 1.6f)] private float _pace = 1f;
        [Tooltip("How readily they stop for a chat. 0 = never, 1 = as others, 2 = twice as readily.")]
        [SerializeField, Range(0f, 3f)] private float _sociability = 1f;
        [Tooltip("How often they go out with one or two friends.")]
        [SerializeField, Range(0f, 1f)] private float _groupChance = 0.25f;
        [Tooltip("On: shops and offices take their workers from these people.")]
        [SerializeField] private bool _canWork = true;
        [Tooltip("Hours that they get up and go to bed later than others. Less than 0 = earlier.")]
        [SerializeField, Range(-6f, 6f)] private float _wakeShift;
        [SerializeField, Range(-6f, 6f)] private float _bedShift;

        [Header("What they want and do")]
        [SerializeField] private List<Need> _needs = new List<Need>();
        [SerializeField] private List<Goal> _goals = new List<Goal>();
        [SerializeField] private List<NpcAction> _actions = new List<NpcAction>();
        [Tooltip("Facts that some people already have when they appear.")]
        [SerializeField] private List<StartFact> _startFacts = new List<StartFact>();

        [Tooltip("What people can be seen carrying, for example a bag while HasBag is true. They leave it at home when they get there.")]
        [SerializeField] private List<HeldItem> _heldItems = new List<HeldItem>();

        [Tooltip("The need that a chat with others satisfies. May be empty.")]
        [SerializeField] private string _talkSatisfies = "";

        public float Share => _share;
        public IReadOnlyList<GameObject> Characters => _characters;
        public float Pace => _pace;
        public float Sociability => _sociability;
        public float GroupChance => _groupChance;
        public bool CanWork => _canWork;
        public float WakeShift => _wakeShift;
        public float BedShift => _bedShift;
        public string TalkSatisfies => _talkSatisfies;
        public IReadOnlyList<Need> Needs => _needs;
        public IReadOnlyList<Goal> Goals => _goals;
        public IReadOnlyList<NpcAction> Actions => _actions;
        public IReadOnlyList<StartFact> StartFacts => _startFacts;
        public IReadOnlyList<HeldItem> HeldItems => _heldItems;
    }
}
