using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core.Editor
{
    /// <summary>Thins the walkable area down to lines one cell wide, then cuts them into chains between ends and junctions.</summary>
    internal sealed class CentreLines
    {
        private const int PrunePasses = 4;

        private readonly SurfaceGrid _grid;
        private readonly bool[] _line;
        private readonly int[] _ring;
        private readonly List<int> _cells = new List<int>();
        private readonly List<int> _neighbours = new List<int>(8);

        private CentreLines(SurfaceGrid grid)
        {
            _grid = grid;
            int w = grid.Width;
            _ring = new[] { w, w + 1, 1, -w + 1, -w, -w - 1, -1, w - 1 };
            _line = new bool[w * grid.Depth];
            for (int i = 0; i < _line.Length; i++)
            {
                if (grid.GetDistance(i) <= 0f)
                    continue;
                _line[i] = true;
                _cells.Add(i);
            }
        }

        public static List<List<int>> Find(SurfaceGrid grid)
        {
            var lines = new CentreLines(grid);
            lines.Thin();
            List<List<int>> chains = lines.Trace();
            for (int pass = 0; pass < PrunePasses && lines.Prune(chains); pass++)
                chains = lines.Trace();
            return chains;
        }

        // Zhang-Suen thinning.
        private void Thin()
        {
            var removed = new List<int>();
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int phase = 0; phase < 2; phase++)
                {
                    removed.Clear();
                    foreach (int cell in _cells)
                    {
                        if (CanRemove(cell, phase))
                            removed.Add(cell);
                    }
                    if (removed.Count == 0)
                        continue;

                    changed = true;
                    foreach (int cell in removed)
                        _line[cell] = false;
                    _cells.RemoveAll(cell => !_line[cell]);
                }
            }
        }

        private bool CanRemove(int cell, int phase)
        {
            int count = 0;
            int changes = 0;
            bool previous = _line[cell + _ring[7]];
            for (int i = 0; i < 8; i++)
            {
                bool current = _line[cell + _ring[i]];
                if (current)
                    count++;
                if (current && !previous)
                    changes++;
                previous = current;
            }

            if (count < 2 || count > 6 || changes != 1)
                return false;

            bool north = _line[cell + _ring[0]];
            bool east = _line[cell + _ring[2]];
            bool south = _line[cell + _ring[4]];
            bool west = _line[cell + _ring[6]];
            return phase == 0
                ? !(north && east && south) && !(east && south && west)
                : !(north && east && west) && !(north && south && west);
        }

        // A diagonal neighbour counts only when no straight neighbour already joins it.
        private void FindNeighbours(int cell)
        {
            _neighbours.Clear();
            for (int i = 0; i < 8; i++)
            {
                if (!_line[cell + _ring[i]])
                    continue;
                bool diagonal = i % 2 == 1;
                if (diagonal && (_line[cell + _ring[i - 1]] || _line[cell + _ring[(i + 1) % 8]]))
                    continue;
                _neighbours.Add(cell + _ring[i]);
            }
        }

        private int Degree(int cell)
        {
            FindNeighbours(cell);
            return _neighbours.Count;
        }

        private List<List<int>> Trace()
        {
            var chains = new List<List<int>>();
            var used = new HashSet<int>();

            foreach (int cell in _cells)
            {
                if (Degree(cell) == 2)
                    continue;
                foreach (int first in _neighbours.ToArray())
                {
                    List<int> chain = Follow(cell, first);
                    // Every chain is found from both ends; keep one.
                    int last = chain[chain.Count - 1];
                    int beforeLast = chain[chain.Count - 2];
                    if (last < cell || (last == cell && beforeLast < first))
                        continue;
                    chains.Add(chain);
                    used.UnionWith(chain);
                }
            }

            foreach (int cell in _cells)
            {
                if (used.Contains(cell) || Degree(cell) != 2)
                    continue;
                List<int> loop = Follow(cell, _neighbours[0]);
                chains.Add(loop);
                used.UnionWith(loop);
            }
            return chains;
        }

        private List<int> Follow(int start, int next)
        {
            var chain = new List<int> { start, next };
            int previous = start;
            int current = next;
            while (current != start && Degree(current) == 2)
            {
                int following = _neighbours[0] == previous ? _neighbours[1] : _neighbours[0];
                previous = current;
                current = following;
                chain.Add(current);
            }
            return chain;
        }

        // Thinning leaves short whiskers that point into the corners of the footpath.
        private bool Prune(List<List<int>> chains)
        {
            bool pruned = false;
            foreach (List<int> chain in chains)
            {
                int start = chain[0];
                int end = chain[chain.Count - 1];
                int startDegree = Degree(start);
                int endDegree = Degree(end);
                if (startDegree == 1 == (endDegree == 1))
                    continue;

                int junction = startDegree == 1 ? end : start;
                float length = 0f;
                for (int i = 1; i < chain.Count; i++)
                    length += Vector3.Distance(_grid.GetCentre(chain[i - 1]), _grid.GetCentre(chain[i]));
                if (length > _grid.GetDistance(junction) * 1.6f + _grid.CellSize * 2f)
                    continue;

                foreach (int cell in chain)
                {
                    if (cell != junction)
                        _line[cell] = false;
                }
                pruned = true;
            }

            if (pruned)
                _cells.RemoveAll(cell => !_line[cell]);
            return pruned;
        }
    }
}
