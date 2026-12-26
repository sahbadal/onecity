using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    // Finds places of one type near a point without checking the whole city.
    internal sealed class PlaceIndex
    {
        private const float CellSize = 40f;
        private const int MaxRings = 8;

        private readonly Dictionary<(int, int), List<int>> _cells = new Dictionary<(int, int), List<int>>();

        public void Add(int place, Vector3 position)
        {
            (int, int) cell = (ToCell(position.x), ToCell(position.z));
            if (!_cells.TryGetValue(cell, out List<int> places))
                _cells.Add(cell, places = new List<int>());
            places.Add(place);
        }

        /// <summary>Adds places from near to far. Stops one ring after the first find, as that ring can hold a nearer one.</summary>
        public void FindNear(Vector3 position, System.Predicate<int> isUsable, List<int> found)
        {
            found.Clear();
            int centreX = ToCell(position.x);
            int centreZ = ToCell(position.z);
            int lastRing = MaxRings;
            for (int ring = 0; ring <= lastRing; ring++)
            {
                for (int x = -ring; x <= ring; x++)
                {
                    int step = Mathf.Abs(x) == ring ? 1 : ring * 2;
                    for (int z = -ring; z <= ring; z += Mathf.Max(1, step))
                    {
                        if (!_cells.TryGetValue((centreX + x, centreZ + z), out List<int> places))
                            continue;
                        foreach (int place in places)
                        {
                            if (isUsable(place))
                                found.Add(place);
                        }
                    }
                }
                if (found.Count > 0)
                    lastRing = Mathf.Min(lastRing, ring + 1);
            }
        }

        private static int ToCell(float value) => Mathf.FloorToInt(value / CellSize);
    }
}
