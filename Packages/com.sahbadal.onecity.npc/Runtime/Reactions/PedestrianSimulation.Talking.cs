using System;
using UnityEngine;

namespace OneCity.Npc
{
    public sealed partial class PedestrianSimulation
    {
        private const float MeetingDistance = 2.2f;
        private const float MeetingCheckSeconds = 0.5f;
        private const float MinRoomToTalk = 0.9f;
        private const float ClearOfCorner = 2.5f;

        /// <summary>From 0 (never) to 1 (stops for nearly everyone): how readily people start talking when they meet.</summary>
        public float Talkativeness { get; set; }
        public float MinTalkSeconds { get; set; } = 10f;
        public float MaxTalkSeconds { get; set; } = 40f;
        public int MaxTalkGroup { get; set; } = 4;

        private void LookForCompany(int index)
        {
            ref Pedestrian person = ref _people[index];
            if (Talkativeness <= 0f || _time < person.NextMeeting)
                return;
            person.NextMeeting = _time + MeetingCheckSeconds;
            if (!CanTalk(person))
                return;

            int cellX = _grid.ToCell(person.Position.x);
            int cellZ = _grid.ToCell(person.Position.z);
            for (int x = cellX - 1; x <= cellX + 1; x++)
            {
                for (int z = cellZ - 1; z <= cellZ + 1; z++)
                {
                    for (int other = _grid.First(x, z); other >= 0; other = _grid.Next(other))
                    {
                        if (other == index || !_grid.IsInCell(other, x, z))
                            continue;
                        if (Flat(_people[other].Position - person.Position).sqrMagnitude > MeetingDistance * MeetingDistance * BodySize * BodySize)
                            continue;
                        if (TryTalk(ref person, ref _people[other]))
                            return;
                    }
                }
            }
        }

        private bool TryTalk(ref Pedestrian person, ref Pedestrian other)
        {
            // Joining friends is more tempting than stopping a stranger.
            if (other.Talk != null)
            {
                if (other.Talk.Count >= other.Talk.MaxMembers || other.Talk.EndTime < _time + 5d || _random.NextDouble() > Talkativeness * 0.6f * GetSociability(person))
                    return false;
                StartTalking(ref person, other.Talk);
                return true;
            }

            bool isSamePath = (other.From == person.From && other.To == person.To) || (other.From == person.To && other.To == person.From);
            if (!isSamePath || !CanTalk(other) || _random.NextDouble() > Talkativeness * 0.45f * GetSociability(person) * GetSociability(other))
                return false;
            if (!TryFindRoomToTalk(person, (person.Position + other.Position) * 0.5f, out Vector3 centre, out int maxMembers))
                return false;

            double end = _time + Mathf.Lerp(MinTalkSeconds, MaxTalkSeconds, (float)_random.NextDouble());
            var talk = new Conversation(centre, person.Position, maxMembers, end, BodySize);
            StartTalking(ref person, talk);
            StartTalking(ref other, talk);
            return true;
        }

        private static float GetSociability(in Pedestrian person) => person.Resident?.Sociability ?? 1f;

        private bool CanTalk(in Pedestrian person)
        {
            if (person.Activity != PedestrianActivity.Walking || IsDoingWhileWalking(person) || person.Leader != 0 || person.Friends > 0 || person.IsLeaving || person.IsOnDuty || person.IsFleeing || person.ReactAt > 0d)
                return false;
            if (person.Event != null && (!person.Event.Source.AllowsTalking || IsGoingForEvent(person)))
                return false;
            if (_time < person.TalkAgainAt || _graph.IsCrossing(person.From, person.To) || UsableHalfWidth(person.From, person.To) < MinRoomToTalk)
                return false;
            return IsClearOfCorner(person.Position, person.From) && IsClearOfCorner(person.Position, person.To);
        }

        // Many points only divide a straight footpath, and nobody is in the way there.
        private bool IsClearOfCorner(Vector3 position, int node) =>
            IsStraight(node) || Vector3.Distance(position, _graph.GetPosition(node)) > ClearOfCorner;

        private bool IsStraight(int node)
        {
            if (_graph.Degree(node) != 2)
                return false;
            Vector3 middle = _graph.GetPosition(node);
            Vector3 a = (_graph.GetPosition(_graph.GetNeighbour(node, 0)) - middle).normalized;
            Vector3 b = (_graph.GetPosition(_graph.GetNeighbour(node, 1)) - middle).normalized;
            return Vector3.Dot(a, b) < -0.9f;
        }

        // The group stands at the edge of the footpath, so that others can still pass.
        private bool TryFindRoomToTalk(in Pedestrian person, Vector3 meeting, out Vector3 centre, out int maxMembers)
        {
            Vector3 a = _graph.GetPosition(person.From);
            Vector3 b = _graph.GetPosition(person.To);
            Vector3 along = Flat(b - a);
            float length = along.magnitude;
            along /= length;
            float halfWidth = UsableHalfWidth(person.From, person.To);
            float distance = Vector3.Dot(Flat(meeting - a), along);
            float offset = Vector3.Dot(Flat(meeting - a), Right(along));

            float edge = Mathf.Max(0f, halfWidth - 0.35f * BodySize) * (offset >= 0f ? 1f : -1f);
            centre = Vector3.Lerp(a, b, distance / length) + Right(along) * edge;
            maxMembers = Mathf.Clamp(halfWidth < 1.2f ? 2 : MaxTalkGroup, 2, MaxTalkGroup);
            return IsFreeToStand(-1, centre, 1.6f * BodySize) && !IsNearFixedObstacle(centre, BodySize);
        }

        private bool IsNearFixedObstacle(Vector3 position, float distance)
        {
            int cellX = _fixedGrid.ToCell(position.x);
            int cellZ = _fixedGrid.ToCell(position.z);
            for (int x = cellX - 1; x <= cellX + 1; x++)
            {
                for (int z = cellZ - 1; z <= cellZ + 1; z++)
                {
                    for (int other = _fixedGrid.First(x, z); other >= 0; other = _fixedGrid.Next(other))
                    {
                        float reach = distance + _fixedObstacles[other].Radius;
                        if (Flat(_fixedObstacles[other].Position - position).sqrMagnitude < reach * reach)
                            return true;
                    }
                }
            }
            return false;
        }

        private static void StartTalking(ref Pedestrian person, Conversation talk)
        {
            talk.Join(person.Id, person.Position);
            person.Talk = talk;
            person.Timer = 0f;
            person.Activity = PedestrianActivity.Talking;
        }

        private void KeepTalking(int index, float dt)
        {
            ref Pedestrian person = ref _people[index];
            Conversation talk = person.Talk;
            if (_time >= talk.EndTime || talk.Count < 2)
            {
                if (talk.Count >= 2)
                    person.Brain?.EnjoyTalk();
                StopTalking(ref person);
                return;
            }

            talk.TakeTurns(_time, _random);
            MoveTo(index, talk.GetPosition(person.Id), Flat(talk.Centre - person.Position).normalized, dt);
        }

        // The route is still there, so the person simply walks on.
        private void StopTalking(ref Pedestrian person)
        {
            if (person.Talk == null)
                return;
            person.Talk.Leave(person.Id);
            person.Talk = null;
            person.TalkAgainAt = _time + 20d + _random.NextDouble() * 40d;
            person.Activity = PedestrianActivity.Walking;
            person.BlockedTime = 0f;
            KeepLateral(ref person);
        }
    }
}
