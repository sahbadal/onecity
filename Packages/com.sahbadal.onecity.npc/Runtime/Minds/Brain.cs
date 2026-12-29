using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>One person's needs, facts and current plan.</summary>
    public sealed class Brain
    {
        private const int HistoryLength = 8;
        private const float MinThinkPause = 3f;
        private const float MaxThinkPause = 6f;

        private readonly List<int> _plan = new List<int>();
        private readonly List<int> _history = new List<int>();
        private readonly float[] _needs;
        private ulong _facts;
        private int _step;
        private double _lastHours;
        private double _nextThought;

        public MindModel Mind { get; }

        /// <summary>Index of the goal being worked on, or -1.</summary>
        public int Goal { get; private set; } = -1;

        /// <summary>The most urgent goal that had no possible plan at the last thought, or -1.</summary>
        public int ImpossibleGoal { get; private set; } = -1;

        public IReadOnlyList<int> Plan => _plan;
        public int CurrentStep => _step;
        public bool HasPlan => _step < _plan.Count;

        /// <summary>The last actions that were completed, newest last.</summary>
        public IReadOnlyList<int> History => _history;

        /// <summary>From 0 (satisfied) to 1 (as strong as it gets).</summary>
        public float GetNeed(int index) => _needs[index];
        public IEnumerable<string> GetFacts() => Mind.GetFactNames(_facts);

        /// <summary>What this person carries now, or null.</summary>
        internal IReadOnlyList<GameObject> FindHeldItem()
        {
            for (int i = 0; i < Mind.HeldFacts.Length; i++)
            {
                if ((_facts & Mind.HeldFacts[i]) != 0 && Mind.HeldItems[i].Props.Length > 0)
                    return Mind.HeldItems[i].Props;
            }
            return null;
        }

        internal MindModel.Action CurrentAction => Mind.Actions[_plan[_step]];

        internal Brain(MindModel mind, System.Random random)
        {
            Mind = mind;
            _needs = new float[mind.Needs.Length];
            for (int i = 0; i < mind.StartFacts.Length; i++)
            {
                if (random.NextDouble() < mind.StartFacts[i].Chance)
                    _facts |= mind.StartFactBits[i];
            }
        }

        /// <summary>Call when this person leaves home. What happened there is unknown, so needs start at random.</summary>
        internal void GoOut(double cityHours, System.Random random)
        {
            Drop();
            foreach (ulong held in Mind.HeldFacts)
                _facts &= ~held;
            ImpossibleGoal = -1;
            _lastHours = cityHours;
            _nextThought = 0d;
            for (int i = 0; i < _needs.Length; i++)
                _needs[i] = (float)random.NextDouble() * 0.8f;
        }

        internal bool IsReadyToThink(double time) => !HasPlan && time >= _nextThought;

        /// <summary>Picks the most urgent goal that can be reached and plans for it.</summary>
        internal void Think(double time, Vector3 position, ActionPlanner planner, IPlaceFinder places, System.Random random)
        {
            _nextThought = time + Mathf.Lerp(MinThinkPause, MaxThinkPause, (float)random.NextDouble());
            ImpossibleGoal = -1;
            Drop();
            planner.Mood = random.Next();

            float limit = float.MaxValue;
            while (true)
            {
                int goal = FindMostUrgent(ref limit);
                if (goal < 0)
                    return;

                // "Fed" from an earlier meal does not count for this one.
                ulong wanted = Mind.GoalFacts[goal];
                if (wanted != 0 && planner.TryPlan(Mind, _facts & ~wanted, wanted, position, places, _plan))
                {
                    _facts &= ~wanted;
                    Goal = goal;
                    return;
                }
                if (ImpossibleGoal < 0)
                    ImpossibleGoal = goal;
            }
        }

        internal void CompleteStep()
        {
            MindModel.Action action = CurrentAction;
            _facts = action.Apply(_facts);
            foreach ((int need, float change) in action.NeedChanges)
                _needs[need] = Mathf.Clamp01(_needs[need] + change);

            if (_history.Count == HistoryLength)
                _history.RemoveAt(0);
            _history.Add(_plan[_step]);

            _step++;
            if (!HasPlan)
                Drop();
        }

        internal void EnjoyTalk()
        {
            if (Mind.TalkNeed >= 0)
                _needs[Mind.TalkNeed] = Mathf.Max(0f, _needs[Mind.TalkNeed] - 0.5f);
        }

        internal void Drop()
        {
            _plan.Clear();
            _step = 0;
            Goal = -1;
        }

        internal void LetTimePass(double cityHours)
        {
            float hours = Mathf.Max(0f, (float)(cityHours - _lastHours));
            _lastHours = cityHours;
            for (int i = 0; i < _needs.Length; i++)
                _needs[i] = Mathf.Min(1f, _needs[i] + hours / Mathf.Max(0.1f, Mind.Needs[i].HoursToFull));
        }

        /// <summary>After a jump in city time, so that nobody is suddenly starving.</summary>
        internal void SkipTime(double cityHours) => _lastHours = cityHours;

        // Returns the goal with the highest urgency below the limit, and lowers the limit to it.
        private int FindMostUrgent(ref float limit)
        {
            int best = -1;
            float highest = 0f;
            for (int i = 0; i < Mind.Goals.Length; i++)
            {
                int need = Mind.GoalNeeds[i];
                if (need < 0 || _needs[need] < Mind.Goals[i].StartsAt)
                    continue;
                // The tiny part per index keeps equal goals apart.
                float urgency = _needs[need] * Mind.Goals[i].Importance - i * 0.00001f;
                if (urgency <= highest || urgency >= limit)
                    continue;
                highest = urgency;
                best = i;
            }
            limit = highest;
            return best;
        }
    }
}
