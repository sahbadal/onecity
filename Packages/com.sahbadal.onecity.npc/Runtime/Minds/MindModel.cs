using System;
using System.Collections.Generic;

namespace OneCity.Npc
{
    /// <summary>A mind turned into numbers, so that planning is fast. Each fact becomes one bit.</summary>
    public sealed class MindModel
    {
        private const int MaxFacts = 64;

        private readonly List<string> _facts = new List<string>();
        private readonly List<string> _problems = new List<string>();

        public MindModel(NpcMind mind)
        {
            Name = mind.name;
            Source = mind;
            Needs = Copy(mind.Needs);
            Goals = Copy(mind.Goals);
            GoalNeeds = new int[Goals.Length];
            GoalFacts = new ulong[Goals.Length];

            var actions = new List<Action>();
            foreach (NpcAction source in mind.Actions)
            {
                if (source == null)
                    _problems.Add("The action list has an empty entry. Remove it or assign an action.");
                else
                    actions.Add(CreateAction(source));
            }
            Actions = actions.ToArray();

            StartFacts = Copy(mind.StartFacts);
            StartFactBits = new ulong[StartFacts.Length];
            for (int i = 0; i < StartFacts.Length; i++)
                StartFactBits[i] = ToBit(StartFacts[i].Fact);

            HeldItems = Copy(mind.HeldItems);
            HeldFacts = new ulong[HeldItems.Length];
            for (int i = 0; i < HeldItems.Length; i++)
                HeldFacts[i] = ToBit(HeldItems[i].Fact);

            for (int i = 0; i < Goals.Length; i++)
            {
                GoalFacts[i] = ToBit(Goals[i].Wants);
                GoalNeeds[i] = FindNeed(Goals[i].Need);
                if (GoalNeeds[i] < 0)
                    _problems.Add($"Goal '{Goals[i].Name}' uses the need '{Goals[i].Need}', which is not in the list of needs.");
            }

            TalkNeed = string.IsNullOrWhiteSpace(mind.TalkSatisfies) ? -1 : FindNeed(mind.TalkSatisfies);
            if (TalkNeed < 0 && !string.IsNullOrWhiteSpace(mind.TalkSatisfies))
                _problems.Add($"'Talk Satisfies' names the need '{mind.TalkSatisfies}', which is not in the list of needs.");

            FindUnreachableGoals();
        }

        public string Name { get; }
        internal NpcMind Source { get; }
        public NpcMind.Need[] Needs { get; }
        public NpcMind.Goal[] Goals { get; }
        public NpcMind.StartFact[] StartFacts { get; }

        /// <summary>Mistakes in the setup, in plain words. Empty when all is well.</summary>
        public IReadOnlyList<string> Problems => _problems;

        internal int TalkNeed { get; }
        internal int[] GoalNeeds { get; }
        internal ulong[] GoalFacts { get; }
        internal ulong[] StartFactBits { get; }
        internal Action[] Actions { get; }
        internal NpcMind.HeldItem[] HeldItems { get; }
        internal ulong[] HeldFacts { get; }

        public string GetActionName(int action) => Actions[action].Source.name;

        internal IEnumerable<string> GetFactNames(ulong facts)
        {
            for (int i = 0; i < _facts.Count; i++)
            {
                if ((facts & (1UL << i)) != 0)
                    yield return _facts[i];
            }
        }

        private static T[] Copy<T>(IReadOnlyList<T> source)
        {
            var result = new T[source.Count];
            for (int i = 0; i < result.Length; i++)
                result[i] = source[i];
            return result;
        }

        private Action CreateAction(NpcAction source)
        {
            var needs = new List<(int, float)>();
            foreach (NpcAction.NeedChange change in source.NeedChanges)
            {
                // Actions are shared between minds, so a need this mind does not have is fine.
                int need = FindNeed(change.Need);
                if (need >= 0)
                    needs.Add((need, change.Change));
            }

            return new Action
            {
                Source = source,
                Requires = ToBits(source.Requires),
                Gives = ToBits(source.Gives),
                UsesUp = ToBits(source.UsesUp),
                NeedChanges = needs.ToArray()
            };
        }

        private int FindNeed(string needName) =>
            Array.FindIndex(Needs, need => string.Equals(need.Name?.Trim(), needName?.Trim(), StringComparison.OrdinalIgnoreCase));

        private ulong ToBits(IReadOnlyList<string> facts)
        {
            ulong bits = 0;
            foreach (string fact in facts)
                bits |= ToBit(fact);
            return bits;
        }

        private ulong ToBit(string fact)
        {
            fact = fact?.Trim();
            if (string.IsNullOrEmpty(fact))
                return 0;

            int index = _facts.FindIndex(known => string.Equals(known, fact, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                if (_facts.Count == MaxFacts)
                    throw new InvalidOperationException($"Mind '{Name}' uses more than {MaxFacts} different facts. Split it into several minds.");
                index = _facts.Count;
                _facts.Add(fact);
            }
            return 1UL << index;
        }

        private void FindUnreachableGoals()
        {
            // Everything that could ever become true, if every place exists.
            ulong possible = 0;
            foreach (ulong fact in StartFactBits)
                possible |= fact;

            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (Action action in Actions)
                {
                    if ((action.Requires & ~possible) != 0 || (action.Gives & ~possible) == 0)
                        continue;
                    possible |= action.Gives;
                    changed = true;
                }
            }

            foreach (Action action in Actions)
            {
                foreach (string fact in GetFactNames(action.Requires & ~possible))
                    _problems.Add($"Action '{action.Source.name}' requires '{fact}', but no usable action gives it. Check the spelling.");
            }
            for (int i = 0; i < Goals.Length; i++)
            {
                if (GoalFacts[i] == 0)
                    _problems.Add($"Goal '{Goals[i].Name}' wants nothing. Fill in the fact that it wants.");
                else if ((GoalFacts[i] & possible) == 0)
                    _problems.Add($"Goal '{Goals[i].Name}' wants '{Goals[i].Wants}', but no usable action gives it.");
            }
        }

        internal sealed class Action
        {
            public NpcAction Source;
            public ulong Requires;
            public ulong Gives;
            public ulong UsesUp;
            public (int Need, float Change)[] NeedChanges;

            public ulong Apply(ulong facts) => (facts & ~UsesUp) | Gives;
        }
    }
}
