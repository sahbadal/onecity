using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    // A few people standing in a circle. The circle grows when someone joins, so there is always room.
    internal sealed class Conversation
    {
        private const float MinTurn = 2f;
        private const float MaxTurn = 5f;

        private readonly List<int> _members = new List<int>();
        private readonly float _startAngle;
        private readonly float _size;
        private double _nextTurn;
        private int _speaker;

        public Conversation(Vector3 centre, Vector3 firstMember, int maxMembers, double endTime, float size = 1f)
        {
            _size = size;
            Centre = centre;
            MaxMembers = maxMembers;
            EndTime = endTime;
            _startAngle = AngleOf(firstMember);
        }

        public Vector3 Centre { get; }
        public int MaxMembers { get; }
        public double EndTime { get; }
        public int Count => _members.Count;
        public int Speaker => _members.Count > 0 ? _members[_speaker % _members.Count] : -1;

        /// <summary>The one the speaker looks at.</summary>
        public int Listener => _members.Count > 0 ? _members[(_speaker + 1) % _members.Count] : -1;

        public void Join(int person, Vector3 position)
        {
            if (_members.Count == 0)
            {
                _members.Add(person);
                return;
            }

            // Takes the gap nearest to where the newcomer stands, so nobody has to walk through the circle.
            float share = Mathf.Repeat(AngleOf(position) - _startAngle, Mathf.PI * 2f) / (Mathf.PI * 2f);
            int slot = Mathf.Clamp(Mathf.RoundToInt(share * (_members.Count + 1)), 1, _members.Count);
            _members.Insert(slot, person);
        }

        public void Leave(int person) => _members.Remove(person);

        public Vector3 GetPosition(int person)
        {
            int slot = Mathf.Max(0, _members.IndexOf(person));
            float angle = _startAngle + Mathf.PI * 2f * slot / Mathf.Max(2, _members.Count);
            float radius = (0.4f + 0.1f * Mathf.Max(2, _members.Count)) * _size;
            return Centre + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
        }

        public void TakeTurns(double time, System.Random random)
        {
            if (time < _nextTurn || _members.Count == 0)
                return;
            _nextTurn = time + Mathf.Lerp(MinTurn, MaxTurn, (float)random.NextDouble());
            _speaker = random.Next(_members.Count);
        }

        private float AngleOf(Vector3 position) => Mathf.Atan2(position.x - Centre.x, position.z - Centre.z);
    }
}
