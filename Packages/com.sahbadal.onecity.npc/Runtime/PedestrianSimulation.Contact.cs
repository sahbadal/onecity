using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    internal enum ContactKind
    {
        [Tooltip("The player walked into someone.")]
        PlayerDidIt,
        PersonDidIt,
        [Tooltip("The player ran past much too close.")]
        Nearly,
        [Tooltip("The player stands in someone's way.")]
        InTheWay,
        EachOther
    }

    internal readonly struct Contact
    {
        public readonly int Person;
        public readonly ContactKind Kind;
        public readonly int Count;

        public Contact(int person, ContactKind kind, int count)
        {
            Person = person;
            Kind = kind;
            Count = count;
        }
    }

    // Bodies are solid: nobody walks through anybody, and people notice when someone bumps into them.
    public sealed partial class PedestrianSimulation
    {
        private const float BodyWidth = 0.46f;
        private const float SlimWidth = 0.3f;
        private const float SeparateSpeed = 1.6f;
        private const float StopHard = 14f;
        private const float FirmStance = 0.25f;
        private const float BumpReach = 0.1f;
        private const float BumpSpeed = 0.6f;
        private const float StaggerSpeed = 1.3f;
        private const float StareSeconds = 1.8f;
        private const float BumpPause = 2.5f;
        private const float ForgiveSeconds = 25f;
        private const float RunPastSpeed = 3f;
        private const float RunPastReach = 0.6f;
        private const float WaitBehindSeconds = 1.2f;

        private NeighbourGrid _bodyGrid = new NeighbourGrid(BodyWidth * 1.5f);
        private readonly List<Contact> _contacts = new List<Contact>();

        /// <summary>What has happened since they were last cleared.</summary>
        internal List<Contact> Contacts => _contacts;

        private void KeepApart(float dt)
        {
            _bodyGrid.Clear(Count);
            for (int i = 0; i < Count; i++)
            {
                if (!_people[i].IsInside && !_people[i].HasLeft)
                    _bodyGrid.Add(i, _people[i].Position);
            }

            for (int i = 0; i < Count; i++)
            {
                if (_people[i].IsInside || _people[i].HasLeft)
                    continue;
                int cellX = _bodyGrid.ToCell(_people[i].Position.x);
                int cellZ = _bodyGrid.ToCell(_people[i].Position.z);
                for (int x = cellX - 1; x <= cellX + 1; x++)
                {
                    for (int z = cellZ - 1; z <= cellZ + 1; z++)
                    {
                        for (int other = _bodyGrid.First(x, z); other >= 0; other = _bodyGrid.Next(other))
                        {
                            // Each pair once.
                            if (other > i && _bodyGrid.IsInCell(other, x, z))
                                KeepApart(ref _people[i], ref _people[other], dt);
                        }
                    }
                }
                MeetObstacles(ref _people[i], dt);
            }
        }

        private void KeepApart(ref Pedestrian a, ref Pedestrian b, float dt)
        {
            Vector3 toB = b.Position - a.Position;
            if (Mathf.Abs(toB.y) > BodySize || a.IsIndoors != b.IsIndoors)
                return;
            toB.y = 0f;
            float width = Mathf.Lerp(BodyWidth, SlimWidth, Mathf.Max(GetSqueeze(a), GetSqueeze(b))) * BodySize;
            float distance = toB.magnitude;
            if (distance >= width)
                return;

            Vector3 direction = distance > 0.001f ? toB / distance : Right(a.Forward);
            float closing = Vector3.Dot(a.Velocity - b.Velocity, direction);
            float easeA = GetEase(a);
            float easeB = GetEase(b);
            float total = easeA + easeB;
            if (total <= 0f)
                return;
            StopAgainst(ref a, direction, dt);
            StopAgainst(ref b, -direction, dt);
            float apart = GetWayApart(width - distance, dt);
            a.Position -= direction * (apart * easeA / total);
            b.Position += direction * (apart * easeB / total);

            if (closing > BumpSpeed * 2f * BodySize && a.Activity == PedestrianActivity.Walking && b.Activity == PedestrianActivity.Walking && !AreFriends(a, b))
                Report(ref a, ContactKind.EachOther);
        }

        // How easily someone is moved aside. Whoever sits stays where he is.
        private float GetEase(in Pedestrian person)
        {
            if (IsSeated(person))
                return 0f;
            bool isOnTheMove = person.Activity == PedestrianActivity.Walking || person.Activity == PedestrianActivity.GoingToSpot
                || person.Activity == PedestrianActivity.Accompanying || person.Activity == PedestrianActivity.Waiting
                || (person.Activity == PedestrianActivity.Inside && person.Stage != InsideStage.AtStop);
            return isOnTheMove && !person.IsWithPlayer ? 1f : FirmStance;
        }

        // Takes away only the part of the speed that leads into the other body.
        private void StopAgainst(ref Pedestrian person, Vector3 towards, float dt)
        {
            float into = Vector3.Dot(person.Velocity, towards);
            if (into > 0f)
                person.Velocity -= towards * Mathf.Min(into, StopHard * BodySize * dt);
        }

        // Gently at first and firmly when they are deep in each other.
        private float GetWayApart(float overlap, float dt) => Mathf.Min(overlap, Mathf.Min(overlap * 14f, SeparateSpeed * BodySize * 2f) * dt);

        private void MeetObstacles(ref Pedestrian person, float dt)
        {
            foreach (Obstacle obstacle in _obstacles)
            {
                Vector3 toObstacle = obstacle.Position - person.Position;
                if (Mathf.Abs(toObstacle.y) > 2f * BodySize)
                    continue;
                toObstacle.y = 0f;
                float touch = BodyWidth * 0.5f * BodySize + obstacle.Radius;
                float distance = toObstacle.magnitude;
                if (distance > touch + RunPastReach * BodySize)
                    continue;

                Vector3 direction = distance > 0.001f ? toObstacle / distance : person.Forward;
                if (obstacle.IsPlayer)
                    NoticeContact(ref person, obstacle, direction, distance - touch);
                if (distance >= touch || IsSeated(person))
                    continue;
                StopAgainst(ref person, direction, dt);
                float ease = GetEase(person) < 1f ? 0.5f : 1f;
                person.Position -= direction * (GetWayApart(touch - distance, dt) * ease);
            }
        }

        private void NoticeContact(ref Pedestrian person, in Obstacle player, Vector3 direction, float gap)
        {
            if (person.IsWithPlayer || person.IsFleeing || person.ReactAt > 0d)
                return;
            person.PlayerPosition = player.Position;
            float playerComes = -Vector3.Dot(player.Velocity, direction);
            float personComes = Vector3.Dot(person.Velocity, direction);
            if (gap < BumpReach * BodySize)
            {
                if (playerComes > BumpSpeed * BodySize)
                {
                    if (!Report(ref person, ContactKind.PlayerDidIt))
                        return;
                    if (!IsSeated(person))
                        person.Velocity -= direction * (StaggerSpeed * BodySize);
                    person.StareUntil = _time + StareSeconds;
                    return;
                }
                if (personComes > BumpSpeed * BodySize && person.Activity == PedestrianActivity.Walking)
                    Report(ref person, ContactKind.PersonDidIt);
                else if (person.Activity == PedestrianActivity.Walking && person.BlockedTime > WaitBehindSeconds && Vector3.Dot(person.Forward, direction) > 0.5f)
                    Report(ref person, ContactKind.InTheWay);
                return;
            }
            float speed = Flat(player.Velocity).magnitude;
            if (speed > RunPastSpeed * BodySize && playerComes > -speed * 0.5f && Report(ref person, ContactKind.Nearly))
                person.NextContact = _time + BumpPause * 4f;
        }

        // Returns false if this person has just complained.
        private bool Report(ref Pedestrian person, ContactKind kind)
        {
            if (_time < person.NextContact)
                return false;
            if (_time > person.LastBump + ForgiveSeconds)
                person.BumpCount = 0;
            person.NextContact = _time + BumpPause;
            if (kind == ContactKind.PlayerDidIt)
            {
                person.LastBump = _time;
                person.BumpCount++;
            }
            _contacts.Add(new Contact(person.Id, kind, person.BumpCount));
            return true;
        }

        private bool IsStaring(in Pedestrian person) => _time < person.StareUntil;
    }
}
