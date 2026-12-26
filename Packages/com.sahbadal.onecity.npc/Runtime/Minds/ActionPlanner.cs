using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    internal interface IPlaceFinder
    {
        /// <summary>Finds a good, open place with room. Returns its index, or -1.</summary>
        int FindPlace(PlaceType type, Vector3 near, out Vector3 position);
    }

    /// <summary>Goal Oriented Action Planning: finds the cheapest chain of actions that makes the wanted fact true.</summary>
    internal sealed class ActionPlanner
    {
        private const int MaxSteps = 192;

        private readonly Step[] _steps = new Step[MaxSteps];
        private int _count;

        public bool TryPlan(MindModel mind, ulong facts, ulong wanted, Vector3 position, IPlaceFinder places, List<int> plan)
        {
            plan.Clear();
            _count = 0;
            Add(facts, 0f, -1, -1, position);

            while (true)
            {
                int current = TakeCheapest();
                if (current < 0)
                    return false;

                Step step = _steps[current];
                if ((step.Facts & wanted) == wanted)
                {
                    for (int i = current; _steps[i].Parent >= 0; i = _steps[i].Parent)
                        plan.Add(_steps[i].Action);
                    plan.Reverse();
                    return plan.Count > 0;
                }

                for (int i = 0; i < mind.Actions.Length; i++)
                {
                    MindModel.Action action = mind.Actions[i];
                    ulong result = action.Apply(step.Facts);
                    if ((step.Facts & action.Requires) != action.Requires || result == step.Facts || IsKnown(result, step.Cost))
                        continue;

                    Vector3 where = step.Position;
                    float cost = step.Cost + action.Source.Effort + 0.01f;
                    if (action.Source.Place != null)
                    {
                        if (places.FindPlace(action.Source.Place, step.Position, out where) < 0)
                            continue;
                        cost += Vector3.Distance(step.Position, where);
                    }
                    Add(result, cost, current, i, where);
                }
            }
        }

        private void Add(ulong facts, float cost, int parent, int action, Vector3 position)
        {
            if (_count == MaxSteps)
                return;
            _steps[_count++] = new Step { Facts = facts, Cost = cost, Parent = parent, Action = action, Position = position };
        }

        private int TakeCheapest()
        {
            int best = -1;
            for (int i = 0; i < _count; i++)
            {
                if (!_steps[i].IsDone && (best < 0 || _steps[i].Cost < _steps[best].Cost))
                    best = i;
            }
            if (best >= 0)
                _steps[best].IsDone = true;
            return best;
        }

        private bool IsKnown(ulong facts, float cost)
        {
            for (int i = 0; i < _count; i++)
            {
                if (_steps[i].Facts == facts && _steps[i].Cost <= cost)
                    return true;
            }
            return false;
        }

        private struct Step
        {
            public ulong Facts;
            public float Cost;
            public int Parent;
            public int Action;
            public Vector3 Position;
            public bool IsDone;
        }
    }
}
