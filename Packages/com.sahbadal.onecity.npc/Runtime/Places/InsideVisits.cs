using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    // Who is where inside one place while the game runs.
    internal sealed class InsideVisits
    {
        private const float LineSpacing = 0.8f;

        private readonly Vector3[] _way;
        private readonly Vector3[] _stops;
        private readonly Vector3[] _forwards;
        private readonly int[] _nearestWay;
        private readonly int[] _users;
        private readonly List<int>[] _lines;
        private readonly PlaceInside.Stop[] _data;
        private readonly float _size;

        public InsideVisits(PlaceInside inside, float size)
        {
            _size = size;
            _way = new Vector3[inside.Way.Count];
            for (int i = 0; i < _way.Length; i++)
                _way[i] = inside.GetWay(i);

            _data = inside.Stops.ToArray();
            _stops = new Vector3[_data.Length];
            _forwards = new Vector3[_data.Length];
            _nearestWay = new int[_data.Length];
            _users = new int[_data.Length];
            _lines = new List<int>[_data.Length];
            for (int i = 0; i < _data.Length; i++)
            {
                _stops[i] = inside.GetStop(i);
                _forwards[i] = inside.GetStopForward(i);
                _nearestWay[i] = FindNearestWay(_stops[i]);
                _lines[i] = new List<int>();
            }
        }

        public Vector3 GetWay(int index) => _way[index];
        public int GetNearestWay(int stop) => _nearestWay[stop];
        public InsideStopKind GetKind(int stop) => _data[stop].Kind;
        public Vector3 GetForward(int stop) => _forwards[stop];
        public Vector3 GetPosition(int stop) => _stops[stop];

        public string GetAnimation(int stop)
        {
            if (!string.IsNullOrEmpty(_data[stop].Animation))
                return _data[stop].Animation;
            return _data[stop].Kind == InsideStopKind.Pay ? "Buy" : _data[stop].Kind.ToString();
        }

        /// <summary>The stop where the worker with this number stands, or -1.</summary>
        public int FindWorkStop(int worker)
        {
            for (int i = 0; i < _data.Length; i++)
            {
                if (_data[i].Kind == InsideStopKind.Work && worker-- == 0)
                    return i;
            }
            return -1;
        }

        /// <summary>A free stop of this kind, chosen at random, or -1. It is taken at once.</summary>
        public int Take(InsideStopKind kind, int person, int last, System.Random random)
        {
            int choice = -1;
            int found = 0;
            for (int i = 0; i < _data.Length; i++)
            {
                if (_data[i].Kind != kind || _users[i] != 0 || i == last)
                    continue;
                found++;
                if (random.Next(found) == 0)
                    choice = i;
            }
            if (choice >= 0)
                _users[choice] = person;
            return choice;
        }

        /// <summary>The counter with the shortest line, or -1.</summary>
        public int JoinLine(int person)
        {
            int best = -1;
            for (int i = 0; i < _data.Length; i++)
            {
                if (_data[i].Kind == InsideStopKind.Pay && (best < 0 || _lines[i].Count < _lines[best].Count))
                    best = i;
            }
            if (best >= 0)
                _lines[best].Add(person);
            return best;
        }

        /// <summary>0 = at the counter.</summary>
        public int GetLinePosition(int stop, int person) => _lines[stop].IndexOf(person);
        public Vector3 GetLineSpot(int stop, int position) => _stops[stop] - _forwards[stop] * (position * LineSpacing * _size);

        public void Forget(int person)
        {
            for (int i = 0; i < _users.Length; i++)
            {
                if (_users[i] == person)
                    _users[i] = 0;
                _lines[i].Remove(person);
            }
        }

        private int FindNearestWay(Vector3 position)
        {
            int best = 0;
            for (int i = 1; i < _way.Length; i++)
            {
                if ((_way[i] - position).sqrMagnitude < (_way[best] - position).sqrMagnitude)
                    best = i;
            }
            return best;
        }
    }
}
