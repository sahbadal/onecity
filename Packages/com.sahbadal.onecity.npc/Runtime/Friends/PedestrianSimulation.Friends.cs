using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    // Friends and families: one leads, one or two walk beside. The leader does the thinking for all.
    public sealed partial class PedestrianSimulation
    {
        private const float FriendSpacing = 0.7f;
        private const float LoseFriendDistance = 18f;
        private const float FriendCatchUp = 1.2f;
        private const float MaxFriendPace = 1.6f;

        private readonly List<int> _friendRoute = new List<int>();

        /// <summary>Adds someone who walks with the person at this index. Returns false if there is no room for it.</summary>
        internal bool TryAddFriend(int leaderIndex, Resident resident)
        {
            if (leaderIndex < 0 || leaderIndex >= Count)
                return false;
            Pedestrian leader = _people[leaderIndex];
            if (leader.Leader != 0 || leader.Activity != PedestrianActivity.Walking || !TryAdd(leader.From, 0f, resident))
                return false;

            ref Pedestrian friend = ref _people[Count - 1];
            friend.Leader = leader.Id;
            friend.LeaderIndex = leaderIndex;
            friend.FriendSide = _people[leaderIndex].Friends % 2 == 0 ? 1f : -1f;
            _people[leaderIndex].Friends++;
            friend.From = leader.From;
            friend.To = leader.To;
            friend.Forward = leader.Forward;
            friend.Position = leader.Position + Right(leader.Forward) * (friend.FriendSide * FriendSpacing * BodySize);
            friend.Velocity = leader.Velocity;
            KeepLateral(ref friend);
            return true;
        }

        // Friends do not step out of each other's way.
        private static bool AreFriends(in Pedestrian a, in Pedestrian b)
        {
            int groupA = a.Leader != 0 ? a.Leader : a.Id;
            int groupB = b.Leader != 0 ? b.Leader : b.Id;
            return groupA == groupB;
        }

        /// <summary>Someone who walks with this person, or null.</summary>
        internal Resident FindFriend(int index)
        {
            ref readonly Pedestrian person = ref _people[index];
            for (int i = 0; i < Count && (person.Leader != 0 || person.Friends > 0); i++)
            {
                if (_people[i].Id == person.Leader || _people[i].Leader == person.Id)
                    return _people[i].Resident;
            }
            return null;
        }

        private bool IsFriendInside(in Pedestrian person) => person.LeaderIndex < Count && _people[person.LeaderIndex].Id == person.Leader
            && _people[person.LeaderIndex].Activity == PedestrianActivity.Inside;

        private bool TryFindLeader(ref Pedestrian person, out int index)
        {
            index = person.LeaderIndex;
            if (index < Count && _people[index].Id == person.Leader)
                return true;
            for (index = 0; index < Count; index++)
            {
                if (_people[index].Id != person.Leader)
                    continue;
                person.LeaderIndex = index;
                return true;
            }
            return false;
        }

        private void LeaveFriends(ref Pedestrian person)
        {
            if (person.Leader == 0)
                return;
            if (TryFindLeader(ref person, out int leader))
                _people[leader].Friends--;
            person.Leader = 0;
            if (person.Activity != PedestrianActivity.Accompanying)
                return;
            person.Activity = PedestrianActivity.Walking;
            person.BlockedTime = 0f;
            KeepLateral(ref person);
        }

        // Called before each move of someone who walks with a friend. Returns true if the move is done.
        private bool FollowFriend(int index, float dt)
        {
            ref Pedestrian person = ref _people[index];
            bool isBusy = person.Activity != PedestrianActivity.Walking && person.Activity != PedestrianActivity.Accompanying;
            bool isLost = !TryFindLeader(ref person, out int leaderIndex);
            if (!isLost)
            {
                ref readonly Pedestrian found = ref _people[leaderIndex];
                isLost = found.HasLeft || (found.IsInside && found.Activity != PedestrianActivity.Inside) || found.IsFleeing || found.IsLeaving || found.IsOnDuty || person.IsFleeing || person.IsLeaving
                    || IsGoingForEvent(person) || Vector3.Distance(found.Position, person.Position) > LoseFriendDistance * BodySize;
            }
            if (isLost)
            {
                bool wasAccompanying = person.Activity == PedestrianActivity.Accompanying;
                LeaveFriends(ref person);
                if (wasAccompanying)
                    WalkOn(ref person);
                else if (!isBusy && !person.IsFleeing)
                    PlanFrom(ref person, person.To);
                return false;
            }
            if (isBusy)
                return false;

            ref readonly Pedestrian leader = ref _people[leaderIndex];
            if (leader.Activity != PedestrianActivity.Walking)
            {
                bool isOnSamePath = (person.From == leader.From && person.To == leader.To) || (person.From == leader.To && person.To == leader.From);
                if (person.Activity == PedestrianActivity.Accompanying || isOnSamePath)
                {
                    StandWithFriend(index, leader, dt);
                    return true;
                }
                // Still around the corner. Going there straight would lead across the road.
                AdjustPace(ref person, leader);
                return false;
            }

            if (person.Activity == PedestrianActivity.Accompanying)
            {
                person.Activity = PedestrianActivity.Walking;
                person.BlockedTime = 0f;
                TakeSamePath(ref person, leader);
            }
            else if (person.From == leader.To && person.To == leader.From)
            {
                TakeSamePath(ref person, leader);
            }
            AdjustPace(ref person, leader);
            return false;
        }

        private void TakeSamePath(ref Pedestrian person, in Pedestrian leader)
        {
            person.From = leader.From;
            person.To = leader.To;
            KeepLateral(ref person);
        }

        // Beside the friend where the footpath is wide enough, otherwise just behind.
        private void AdjustPace(ref Pedestrian person, in Pedestrian leader)
        {
            if (person.From != leader.From || person.To != leader.To)
            {
                // One corner behind.
                person.FriendPace = leader.PreferredSpeed * FriendCatchUp;
                person.FriendLateral = person.Lateral;
                return;
            }

            Vector3 a = _graph.GetPosition(person.From);
            Vector3 along = Flat(_graph.GetPosition(person.To) - a).normalized;
            float halfWidth = UsableHalfWidth(person.From, person.To);
            float spacing = FriendSpacing * BodySize;
            float behind = 0.1f * BodySize;
            float lateral = leader.Lateral + person.FriendSide * spacing;
            if (Mathf.Abs(lateral) > halfWidth)
                lateral = leader.Lateral - person.FriendSide * spacing;
            if (Mathf.Abs(lateral) > halfWidth || leader.Friends > 1 && lateral * person.FriendSide < leader.Lateral * person.FriendSide)
            {
                lateral = leader.Lateral;
                behind = (person.FriendSide > 0f ? 1f : 2f) * BodySize;
            }
            // Making room for others brings them close together, so one lets the other go first.
            else if (Mathf.Abs(person.Lateral - leader.Lateral) < spacing * 0.6f)
            {
                behind = BodySize;
            }

            float gap = Vector3.Dot(Flat(leader.Position - person.Position), along) - behind;
            person.FriendLateral = Mathf.Clamp(lateral, -halfWidth, halfWidth);
            person.FriendPace = Mathf.Clamp(leader.Speed + gap * 1.2f, 0f, leader.PreferredSpeed * MaxFriendPace);

            // Right in front of the friend: walks on, because waiting there would stop them both.
            Vector3 toPerson = Flat(person.Position - leader.Position);
            float ahead = Vector3.Dot(toPerson, along);
            if (ahead > 0f && Mathf.Abs(Vector3.Dot(toPerson, Right(along))) < BodyWidth * BodySize && ahead < 2f * BodySize)
                person.FriendPace = leader.PreferredSpeed;
        }

        // At a corner: the same way as the friend.
        private void FollowAroundCorner(ref Pedestrian person, int node)
        {
            if (!TryFindLeader(ref person, out int leaderIndex))
                return;
            ref readonly Pedestrian leader = ref _people[leaderIndex];
            int next = -1;
            if (leader.From == node)
                next = leader.To;
            else if (leader.To == node && leader.RouteIndex + 1 < leader.Route.Count)
                next = leader.Route[leader.RouteIndex + 1];
            else if (leader.To != node && _graph.AreConnected(node, leader.To) && _graph.TryFindRoute(node, leader.To, _friendRoute) && _friendRoute.Count > 1)
                next = _friendRoute[1];
            // The friend has stopped on the path that ends here.
            else if (leader.To == node && leader.Activity != PedestrianActivity.Walking)
                next = leader.From;
            // Otherwise the friend is still coming to this corner and it is not clear yet where to go.
            if (next < 0 || next == node)
            {
                // Nobody walks on past the end of the footpath meanwhile.
                Vector3 end = _graph.GetPosition(node);
                bool isPast = Vector3.Dot(Flat(person.Position - end), Flat(end - _graph.GetPosition(person.From))) > 0f;
                if (!isPast || Flat(person.Position - end).sqrMagnitude < BodySize * BodySize)
                    return;
                (person.From, person.To) = (person.To, person.From);
                KeepLateral(ref person);
                return;
            }
            person.From = node;
            person.To = next;
            KeepLateral(ref person);
        }

        // On the footpath near the friend, who sits, buys something or talks.
        private void StandWithFriend(int index, in Pedestrian leader, float dt)
        {
            ref Pedestrian person = ref _people[index];
            Vector3 friend = leader.Activity == PedestrianActivity.Inside ? _places[leader.Place].Door : leader.Activity == PedestrianActivity.Talking || leader.Activity == PedestrianActivity.Waiting ? leader.Position : leader.Target;
            if (person.Activity != PedestrianActivity.Accompanying || Flat(friend - person.FriendSpot).sqrMagnitude > 1f * BodySize)
            {
                person.Activity = PedestrianActivity.Accompanying;
                person.Timer = 0f;
                person.FriendSpot = friend;
                FindSpotNearFriend(ref person, leader, friend);
            }
            person.Timer += dt;
            person.Facing = Flat(friend - person.Position).normalized;
            if (person.Facing.sqrMagnitude < 0.5f)
                person.Facing = person.Forward;
            MoveTo(index, person.Target, person.Facing, dt);
        }

        private void FindSpotNearFriend(ref Pedestrian person, in Pedestrian leader, Vector3 friend)
        {
            Vector3 a = _graph.GetPosition(leader.From);
            Vector3 b = _graph.GetPosition(leader.To);
            float length = Mathf.Max(0.1f, Flat(b - a).magnitude);
            Vector3 along = Flat(b - a) / length;
            Vector3 right = Right(along);
            float halfWidth = UsableHalfWidth(leader.From, leader.To);
            float distance = Mathf.Clamp(Vector3.Dot(Flat(friend - a), along), 0f, length);
            float offset = Mathf.Clamp(Vector3.Dot(Flat(friend - a), right), -halfWidth, halfWidth);

            person.Target = person.Position;
            for (int attempt = 0; attempt < PickAttempts; attempt++)
            {
                float side = attempt % 2 == 0 ? person.FriendSide : -person.FriendSide;
                float away = (0.8f + 0.2f * attempt) * BodySize;
                float at = Mathf.Clamp(distance + side * away, 0f, length);
                Vector3 spot = Vector3.Lerp(a, b, at / length) + right * offset;
                if (Flat(spot - friend).sqrMagnitude < 0.3f * BodySize * BodySize || !IsFreeToStand(person.Id, spot, 0.6f * BodySize))
                    continue;
                person.Target = spot;
                return;
            }
        }
    }
}
