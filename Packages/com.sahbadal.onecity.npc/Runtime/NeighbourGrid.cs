using UnityEngine;

namespace OneCity.Npc
{
    // Sorts positions into square cells so each person only checks what is nearby, not the whole city.
    internal sealed class NeighbourGrid
    {
        private readonly float _cellSize;
        private int[] _first = new int[128];
        private int[] _next = new int[64];
        private int[] _cellX = new int[64];
        private int[] _cellZ = new int[64];

        public NeighbourGrid(float cellSize)
        {
            _cellSize = cellSize;
            Clear(0);
        }

        public int ToCell(float value) => Mathf.FloorToInt(value / _cellSize);
        public int First(int x, int z) => _first[Bucket(x, z)];
        public int Next(int index) => _next[index];

        // Different cells can share a bucket, so callers must check this.
        public bool IsInCell(int index, int x, int z) => _cellX[index] == x && _cellZ[index] == z;

        public void Clear(int count)
        {
            if (_next.Length < count)
            {
                int size = Mathf.NextPowerOfTwo(count);
                _next = new int[size];
                _cellX = new int[size];
                _cellZ = new int[size];
                _first = new int[size * 2];
            }

            for (int i = 0; i < _first.Length; i++)
                _first[i] = -1;
        }

        public void Add(int index, Vector3 position)
        {
            int x = ToCell(position.x);
            int z = ToCell(position.z);
            int bucket = Bucket(x, z);
            _cellX[index] = x;
            _cellZ[index] = z;
            _next[index] = _first[bucket];
            _first[bucket] = index;
        }

        private int Bucket(int x, int z) => unchecked((x * 73856093) ^ (z * 19349663)) & (_first.Length - 1);
    }
}
