using System;
using System.Collections.Generic;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc
{
    // Keeps life around the player wherever that is. People far away go home unseen, and others come out near the player, also unseen.
    internal sealed class CrowdAround
    {
        private const int Attempts = 24;
        private const float MoveBeforeUpdate = 4f;
        private const float FarShare = 1.15f;
        private const float TooManyShare = 1.6f;
        private const int TooManyExtra = 6;

        private readonly PathGraph _graph;
        private readonly System.Random _random;
        private readonly List<Stretch> _near = new List<Stretch>();
        private Vector3 _centre;
        private float _radius = -1f;
        private float _metres;

        private struct Stretch
        {
            public int From;
            public int To;
            public float Start;
        }

        /// <summary>A point on a footpath.</summary>
        internal struct Spot
        {
            public int From;
            public int To;
            public float Fraction;
            public Vector3 Position;
        }

        public CrowdAround(PathGraph graph, System.Random random)
        {
            _graph = graph;
            _random = random;
        }

        /// <summary>Metres of footpath around the player.</summary>
        public float Metres => _metres;

        public void SetCentre(Vector3 centre, float radius)
        {
            if (Mathf.Approximately(radius, _radius) && (centre - _centre).sqrMagnitude < MoveBeforeUpdate * MoveBeforeUpdate)
                return;
            _centre = centre;
            _radius = radius;
            _near.Clear();
            _metres = 0f;
            for (int node = 0; node < _graph.NodeCount; node++)
            {
                for (int i = 0; i < _graph.Degree(node); i++)
                {
                    int next = _graph.GetNeighbour(node, i);
                    if (next > node && !_graph.IsCrossing(node, next))
                        AddPart(node, next);
                }
            }
        }

        // Only the part of the path that lies inside the circle.
        private void AddPart(int from, int to)
        {
            Vector3 a = _graph.GetPosition(from);
            Vector3 b = _graph.GetPosition(to);
            float length = Vector3.Distance(a, b);
            if (length < 0.01f)
                return;
            Vector3 along = (b - a) / length;
            float middle = Vector3.Dot(_centre - a, along);
            float aside = (_centre - a - along * middle).magnitude;
            if (aside >= _radius)
                return;
            float half = Mathf.Sqrt(_radius * _radius - aside * aside);
            float start = Mathf.Max(0f, middle - half);
            float end = Mathf.Min(length, middle + half);
            if (end <= start)
                return;
            _near.Add(new Stretch { From = from, To = to, Start = _metres });
            _metres += end - start;
        }

        /// <param name="population">How many people the whole city has out now.</param>
        /// <param name="share">How many of them should be around the player.</param>
        /// <param name="spacing">Never more than one person for so many metres of footpath.</param>
        public int GetWanted(int population, float share, float spacing) =>
            Mathf.Min(Mathf.RoundToInt(population * share), Mathf.FloorToInt(_metres / Mathf.Max(1f, spacing)));

        public int CountNear(PedestrianSimulation people)
        {
            int near = 0;
            for (int i = 0; i < people.Count; i++)
            {
                if (IsFree(people[i]) && !people[i].IsInside && IsNear(people[i].Position, 1f))
                    near++;
            }
            return near;
        }

        public bool IsTooMany(int near, int wanted) => near > wanted * TooManyShare + TooManyExtra;

        /// <summary>A random point near the player for someone to come from.</summary>
        /// <param name="isHidden">Null = anywhere.</param>
        public bool TryFindSpot(Func<Vector3, bool> isHidden, out Spot spot)
        {
            spot = default;
            for (int attempt = 0; attempt < Attempts && _metres > 0f; attempt++)
            {
                float at = (float)_random.NextDouble() * _metres;
                Stretch stretch = _near[FindStretch(at)];
                Vector3 a = _graph.GetPosition(stretch.From);
                Vector3 b = _graph.GetPosition(stretch.To);
                float length = Vector3.Distance(a, b);
                // "Start" is where the stretch begins on the line of all stretches.
                float first = Mathf.Max(0f, Vector3.Dot(_centre - a, (b - a) / length) - GetHalf(a, b, length));
                float fraction = Mathf.Clamp01((first + at - stretch.Start) / length);
                spot = new Spot { From = stretch.From, To = stretch.To, Fraction = fraction, Position = Vector3.Lerp(a, b, fraction) };
                if (_random.Next(2) == 0)
                    spot = new Spot { From = spot.To, To = spot.From, Fraction = 1f - fraction, Position = spot.Position };
                if (isHidden == null || isHidden(spot.Position))
                    return true;
            }
            return false;
        }

        /// <summary>Someone who can go without being missed, or -1.</summary>
        /// <param name="nearOnes">True: one of the people around the player. False: one of those far away.</param>
        public int FindSpare(PedestrianSimulation people, bool nearOnes, Func<Vector3, bool> isHidden)
        {
            int best = -1;
            float farthest = 0f;
            for (int attempt = 0; attempt < Attempts && people.Count > 0; attempt++)
            {
                int index = _random.Next(people.Count);
                ref readonly Pedestrian person = ref people[index];
                if (!IsFree(person) || person.IsIndoors || person.IsWithPlayer || person.WaitsFor != 0 || person.GuestOf != null
                    || person.Event != null && person.EventGoal != CrowdBehaviour.CarryOn)
                    continue;
                float distance = (person.Position - _centre).sqrMagnitude;
                if (IsNear(person.Position, FarShare) != nearOnes || distance <= farthest || !isHidden(person.Position))
                    continue;
                farthest = distance;
                best = index;
            }
            return best;
        }

        private float GetHalf(Vector3 a, Vector3 b, float length)
        {
            Vector3 along = (b - a) / length;
            float middle = Vector3.Dot(_centre - a, along);
            float aside = (_centre - a - along * middle).magnitude;
            return Mathf.Sqrt(Mathf.Max(0f, _radius * _radius - aside * aside));
        }

        private int FindStretch(float at)
        {
            int low = 0;
            int high = _near.Count - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (_near[middle].Start <= at)
                    low = middle;
                else
                    high = middle - 1;
            }
            return low;
        }

        private bool IsNear(Vector3 position, float share) => (position - _centre).sqrMagnitude < _radius * _radius * share * share;

        private static bool IsFree(in Pedestrian person) => !person.IsOnDuty && !person.IsLeaving && !person.HasLeft;
    }
}
