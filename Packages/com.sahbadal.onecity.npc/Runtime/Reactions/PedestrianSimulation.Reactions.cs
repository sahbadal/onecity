using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    public sealed partial class PedestrianSimulation
    {
        private const float MinFleeSeconds = 5f;
        private const float MaxFleeSeconds = 10f;
        private const float MinWatchSeconds = 5f;
        private const float MaxWatchSeconds = 12f;

        private readonly List<Danger> _dangers = new List<Danger>();
        private int _lastDanger;

        /// <summary>Metres per second when running away.</summary>
        public float RunSpeed { get; set; } = 3.5f;

        /// <summary>From 0 to 1: how many people stop and watch a danger from a distance instead of running.</summary>
        public float BraveShare { get; set; } = 0.25f;

        /// <summary>1 is normal. Higher makes everybody walk faster and talk less, for example in the rain.</summary>
        public float Hurry { get; set; } = 1f;

        /// <summary>Scares people within the radius, and those who come near while it lasts.</summary>
        public void AddDanger(Vector3 position, float radius, float seconds) =>
            _dangers.Add(new Danger(++_lastDanger, position, radius, _time + Mathf.Max(1f, seconds)));

        private float GetPace(in Pedestrian person) =>
            person.IsFleeing ? RunSpeed * Mathf.Lerp(0.8f, 1.1f, person.Lane)
            : person.Leader != 0 && person.Activity == PedestrianActivity.Walking ? person.FriendPace
            : person.PreferredSpeed * Hurry * (person.Response?.Pace ?? 1f) * GetActionPace(person);

        // For example jogging. With friends everybody walks.
        private static float GetActionPace(in Pedestrian person) =>
            person.Friends == 0 && IsDoingWhileWalking(person) ? person.Brain.CurrentAction.Source.Pace : 1f;

        private void ForgetOldDangers()
        {
            for (int i = _dangers.Count - 1; i >= 0; i--)
            {
                if (_dangers[i].EndTime < _time)
                    _dangers.RemoveAt(i);
            }
        }

        private void NoticeDanger(ref Pedestrian person)
        {
            if (person.IsIndoors || person.HasLeft)
                return;

            if (person.ReactAt > 0d)
            {
                if (_time >= person.ReactAt)
                    React(ref person);
                return;
            }

            if (person.IsFleeing || person.Activity == PedestrianActivity.Watching)
                return;

            foreach (Danger danger in _dangers)
            {
                float distance = Vector3.Distance(danger.Position, person.Position);
                // Someone who has already reacted does so again only when coming close.
                float reach = danger.Id > person.LastDanger ? danger.Radius : danger.Radius * 0.6f;
                if (distance > reach)
                    continue;

                person.LastDanger = danger.Id;
                person.DangerPosition = danger.Position;
                person.DangerRadius = danger.Radius;
                // Sound and surprise travel, so the crowd reacts as a wave and not all at once.
                person.ReactAt = _time + 0.1d + distance / danger.Radius * 0.5d + _random.NextDouble() * 0.35d;
                return;
            }
        }

        private void React(ref Pedestrian person)
        {
            person.ReactAt = 0d;
            LeavePlayer(ref person);
            LetGoOfEvent(ref person);
            LeaveFriends(ref person);
            StopTalking(ref person);
            person.Brain?.Drop();

            bool isFarEnough = Vector3.Distance(person.Position, person.DangerPosition) > person.DangerRadius * 0.45f;
            bool isBrave = isFarEnough && _random.NextDouble() < BraveShare;
            if (isBrave)
            {
                bool wasWalking = person.Activity == PedestrianActivity.Walking;
                ForgetPlace(ref person);
                Watch(ref person, wasWalking);
                return;
            }
            Flee(ref person);
        }

        private void Flee(ref Pedestrian person)
        {
            person.Brain?.Drop();
            bool wasWalking = person.Activity == PedestrianActivity.Walking;
            ForgetPlace(ref person);
            person.Activity = PedestrianActivity.Walking;
            person.IsFleeing = true;
            person.BlockedTime = 0f;
            person.FleeUntil = _time + Mathf.Lerp(MinFleeSeconds, MaxFleeSeconds, (float)_random.NextDouble());

            if (!wasWalking)
                RunTo(ref person, person.Node, FindWayOut(person, person.Node));
            else if (DistanceToDanger(person, person.From) > DistanceToDanger(person, person.To))
                RunTo(ref person, person.To, person.From);
            else
                RunTo(ref person, person.From, person.To);
        }

        private void RunTo(ref Pedestrian person, int from, int to)
        {
            person.From = from;
            person.To = to;
            person.Route.Clear();
            person.Route.Add(to);
            person.RouteIndex = 0;
            KeepLateral(ref person);
        }

        // Called at every corner while running.
        private void KeepRunning(ref Pedestrian person, int node)
        {
            bool isSafe = DistanceToDanger(person, node) > person.DangerRadius;
            if (_time >= person.FleeUntil && isSafe)
            {
                person.IsFleeing = false;
                ContinueFrom(ref person, node);
                return;
            }

            int next = FindWayOut(person, node);
            if (DistanceToDanger(person, next) > DistanceToDanger(person, node))
            {
                RunTo(ref person, node, next);
                return;
            }

            // Every way leads back towards the danger, so wait here.
            person.IsFleeing = false;
            Watch(ref person, true);
        }

        private int FindWayOut(in Pedestrian person, int node)
        {
            int best = _graph.GetNeighbour(node, 0);
            for (int i = 1; i < _graph.Degree(node); i++)
            {
                int candidate = _graph.GetNeighbour(node, i);
                if (DistanceToDanger(person, candidate) > DistanceToDanger(person, best))
                    best = candidate;
            }
            return best;
        }

        private float DistanceToDanger(in Pedestrian person, int node) =>
            Vector3.Distance(_graph.GetPosition(node), person.DangerPosition);

        private void Watch(ref Pedestrian person, bool stepAside)
        {
            if (stepAside)
                FindSpotAtEdge(ref person);
            else
                person.Target = person.Position;

            person.Facing = Flat(person.DangerPosition - person.Target).normalized;
            person.Timer = -Mathf.Lerp(MinWatchSeconds, MaxWatchSeconds, (float)_random.NextDouble());
            person.Activity = PedestrianActivity.Watching;
        }

        private void KeepWatching(int index, float dt)
        {
            ref Pedestrian person = ref _people[index];
            MoveTo(index, person.Target, person.Facing, dt);
            if (person.Timer >= 0f)
                WalkOn(ref person);
        }

        private readonly struct Danger
        {
            public readonly int Id;
            public readonly Vector3 Position;
            public readonly float Radius;
            public readonly double EndTime;

            public Danger(int id, Vector3 position, float radius, double endTime)
            {
                Id = id;
                Position = position;
                Radius = Mathf.Max(0.1f, radius);
                EndTime = endTime;
            }
        }
    }
}
