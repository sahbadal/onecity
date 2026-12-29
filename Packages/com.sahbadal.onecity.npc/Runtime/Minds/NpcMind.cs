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

        [SerializeField] private List<Need> _needs = new List<Need>();
        [SerializeField] private List<Goal> _goals = new List<Goal>();
        [SerializeField] private List<NpcAction> _actions = new List<NpcAction>();
        [Tooltip("Facts that some people already have when they appear.")]
        [SerializeField] private List<StartFact> _startFacts = new List<StartFact>();

        [Tooltip("What people can be seen carrying, for example a bag while HasBag is true. They leave it at home when they get there.")]
        [SerializeField] private List<HeldItem> _heldItems = new List<HeldItem>();

        [Tooltip("The need that a chat with others satisfies. May be empty.")]
        [SerializeField] private string _talkSatisfies = "";

        public string TalkSatisfies => _talkSatisfies;
        public IReadOnlyList<Need> Needs => _needs;
        public IReadOnlyList<Goal> Goals => _goals;
        public IReadOnlyList<NpcAction> Actions => _actions;
        public IReadOnlyList<StartFact> StartFacts => _startFacts;
        public IReadOnlyList<HeldItem> HeldItems => _heldItems;
    }
}
