using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    // Who is using, waiting at, or on the way to one place while the game runs.
    internal sealed class PlaceVisits
    {
        private const int Free = 0;

        private readonly Vector3[] _spots;
        private readonly Vector3[] _queueSpots;
        private readonly int[] _users;
        private readonly List<int> _queue = new List<int>();
        private readonly Vector3[] _workerSpots;
        private readonly int[] _sheltered;
        private readonly List<int> _customers = new List<int>();
        private readonly float _size;
        private int _expected;
        private int _workersPresent;

        public PlaceVisits(Place place, int node, float size)
        {
            Type = place.Type;
            _size = size;
            Node = node;
            SpotForward = place.GetSpotForward();
            QueueForward = place.GetQueueForward();
            WorkerForward = place.GetWorkerForward();
            Door = place.transform.position;
            Popularity = place.Type.Popularity * place.Popularity;
            if (place.TryGetComponent(out PlaceInside inside) && inside.Way.Count > 0)
            {
                Inside = new InsideVisits(inside, size);
                Door = Inside.GetWay(0);
            }

            _sheltered = new int[place.Type.Shelter == ShelterKind.None ? 0 : place.Type.ShelterRoom];
            _workerSpots = new Vector3[Mathf.Max(1, place.Type.Workers)];
            for (int i = 0; i < _workerSpots.Length; i++)
                _workerSpots[i] = place.GetWorkerSpot(i, size);

            _users = new int[place.Spots];
            _spots = new Vector3[place.Spots];
            for (int i = 0; i < _spots.Length; i++)
                _spots[i] = place.GetSpot(i, size);

            _queueSpots = new Vector3[Mathf.Max(1, place.Type.QueueLength)];
            for (int i = 0; i < _queueSpots.Length; i++)
                _queueSpots[i] = place.GetQueueSpot(i, size);
        }

        public PlaceType Type { get; }

        /// <summary>True when somebody has the job of opening this place.</summary>
        public bool HasStaff { get; set; }
        public Vector3 WorkerForward { get; }
        public int Node { get; }
        public Vector3 SpotForward { get; }
        public Vector3 QueueForward { get; }
        public bool HasRoom => _expected < _spots.Length + Type.QueueLength + Type.InsideRoom;

        /// <summary>Null when people cannot be seen in there.</summary>
        public InsideVisits Inside { get; }
        public Vector3 Door { get; }
        public float Popularity { get; }
        public bool HasRoomInside => _customers.Count < Type.InsideRoom;
        public void Enter(int person) => _customers.Add(person);

        public Vector3 GetSpot(int index) => _spots[index];
        public Vector3 GetQueueSpot(int position) => _queueSpots[Mathf.Clamp(position, 0, _queueSpots.Length - 1)];

        public bool IsOpen(float hour) => Type.IsOpen(hour) && (!HasStaff || _workersPresent > 0);
        public Vector3 GetWorkerSpot(int index) => _workerSpots[index % _workerSpots.Length];
        public int WorkersPresent => _workersPresent;
        public void StartWork() => _workersPresent++;
        public void EndWork() => _workersPresent--;

        public bool HasShelter => System.Array.IndexOf(_sheltered, Free) >= 0;

        public int TakeShelter(int person)
        {
            int spot = System.Array.IndexOf(_sheltered, Free);
            _sheltered[spot] = person;
            return spot;
        }

        public void LeaveShelter(int person)
        {
            int spot = System.Array.IndexOf(_sheltered, person);
            if (spot >= 0)
                _sheltered[spot] = Free;
        }

        /// <summary>Close together in front of the place, or at its door for those who go inside.</summary>
        public Vector3 GetShelterSpot(int index)
        {
            const int perRow = 4;
            float spacing = 0.6f * _size;
            Vector3 front = (_spots[0] + _spots[_spots.Length - 1]) * 0.5f;
            if (Type.Shelter == ShelterKind.GoInside)
                return front;
            var right = new Vector3(SpotForward.z, 0f, -SpotForward.x);
            return front + right * ((index % perRow - (perRow - 1) * 0.5f) * spacing) - SpotForward * (index / perRow * spacing);
        }

        public void Expect() => _expected++;
        public void Arrive(int person) => _queue.Add(person);
        public int GetQueuePosition(int person) => _queue.IndexOf(person);

        /// <summary>Someone else who uses this place now, or 0.</summary>
        public int FindOtherUser(int person)
        {
            foreach (int user in _users)
            {
                if (user != Free && user != person)
                    return user;
            }
            return Free;
        }

        public bool TryTakeSpot(int person, out int spot)
        {
            spot = -1;
            if (_queue.Count == 0 || _queue[0] != person)
                return false;

            spot = System.Array.IndexOf(_users, Free);
            if (spot < 0)
                return false;

            _users[spot] = person;
            _queue.RemoveAt(0);
            return true;
        }

        public void Forget(int person)
        {
            _expected--;
            _queue.Remove(person);
            _customers.Remove(person);
            Inside?.Forget(person);
            int spot = System.Array.IndexOf(_users, person);
            if (spot >= 0)
                _users[spot] = Free;
        }
    }
}
