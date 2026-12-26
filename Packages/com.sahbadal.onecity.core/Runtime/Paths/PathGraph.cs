using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core
{
    /// <summary>Read-only, fast version of a PathNetwork. Finding a route allocates no memory. Main thread only.</summary>
    public sealed class PathGraph
    {
        private const float MinLinkLength = 0.05f;

        private readonly Vector3[] _positions;
        private readonly int[] _entrances;
        private readonly int[] _component;

        // Neighbours of node n are stored from _firstEdge[n] up to _firstEdge[n + 1].
        private readonly int[] _firstEdge;
        private readonly int[] _edgeTarget;
        private readonly float[] _edgeLength;
        private readonly float[] _edgeWidth;
        private readonly bool[] _edgeIsCrossing;

        private readonly float[] _cost;
        private readonly int[] _cameFrom;
        private readonly int[] _visitedInSearch;
        private readonly bool[] _closed;
        private readonly List<HeapItem> _open = new List<HeapItem>();
        private int _search;

        public PathGraph(Vector3[] positions, bool[] isEntrance, IReadOnlyList<PathNetwork.Link> links)
        {
            int count = positions.Length;
            _positions = positions;
            _firstEdge = new int[count + 1];
            _cost = new float[count];
            _cameFrom = new int[count];
            _visitedInSearch = new int[count];
            _closed = new bool[count];

            var valid = new List<PathNetwork.Link>();
            foreach (PathNetwork.Link link in links)
            {
                if (FlatDistance(positions[link.A], positions[link.B]) < MinLinkLength)
                    continue;
                valid.Add(link);
                _firstEdge[link.A + 1]++;
                _firstEdge[link.B + 1]++;
            }

            for (int i = 0; i < count; i++)
                _firstEdge[i + 1] += _firstEdge[i];

            _edgeTarget = new int[valid.Count * 2];
            _edgeLength = new float[valid.Count * 2];
            _edgeWidth = new float[valid.Count * 2];
            _edgeIsCrossing = new bool[valid.Count * 2];
            var next = (int[])_firstEdge.Clone();
            foreach (PathNetwork.Link link in valid)
            {
                float length = Vector3.Distance(positions[link.A], positions[link.B]);
                AddEdge(next[link.A]++, link.B, length, link);
                AddEdge(next[link.B]++, link.A, length, link);
            }

            var entrances = new List<int>();
            for (int i = 0; i < count; i++)
            {
                if (isEntrance[i] && Degree(i) > 0)
                    entrances.Add(i);
            }
            _entrances = entrances.ToArray();

            _component = FindComponents();
        }

        public int NodeCount => _positions.Length;
        public int EntranceCount => _entrances.Length;

        /// <summary>Number of separate, unconnected parts. A healthy network has 1.</summary>
        public int ComponentCount { get; private set; }

        public Vector3 GetPosition(int node) => _positions[node];
        public int GetEntrance(int index) => _entrances[index];
        public int Degree(int node) => _firstEdge[node + 1] - _firstEdge[node];
        public int GetNeighbour(int node, int index) => _edgeTarget[_firstEdge[node] + index];
        public bool AreConnected(int a, int b) => _component[a] == _component[b];

        public float GetWidth(int from, int to) => _edgeWidth[FindEdge(from, to)];

        /// <summary>True if this path leads across a road.</summary>
        public bool IsCrossing(int from, int to) => _edgeIsCrossing[FindEdge(from, to)];

        /// <summary>Fills the route with nodes from start to goal, both included.</summary>
        public bool TryFindRoute(int start, int goal, List<int> route)
        {
            route.Clear();
            if (!AreConnected(start, goal))
                return false;

            _search++;
            _open.Clear();
            Visit(start, 0f, -1);
            Push(new HeapItem(start, 0f));

            while (_open.Count > 0)
            {
                int node = Pop();
                if (_closed[node])
                    continue;
                if (node == goal)
                {
                    for (int n = goal; n >= 0; n = _cameFrom[n])
                        route.Add(n);
                    route.Reverse();
                    return true;
                }

                _closed[node] = true;
                for (int edge = _firstEdge[node]; edge < _firstEdge[node + 1]; edge++)
                {
                    int target = _edgeTarget[edge];
                    float cost = _cost[node] + _edgeLength[edge];
                    bool seen = _visitedInSearch[target] == _search;
                    if (seen && (_closed[target] || cost >= _cost[target]))
                        continue;

                    Visit(target, cost, node);
                    Push(new HeapItem(target, cost + Vector3.Distance(_positions[target], _positions[goal])));
                }
            }

            return false;
        }

        private int FindEdge(int from, int to)
        {
            for (int edge = _firstEdge[from]; edge < _firstEdge[from + 1]; edge++)
            {
                if (_edgeTarget[edge] == to)
                    return edge;
            }
            throw new ArgumentException($"Nodes {from} and {to} are not linked.");
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        private void AddEdge(int edge, int target, float length, PathNetwork.Link link)
        {
            _edgeTarget[edge] = target;
            _edgeLength[edge] = length;
            _edgeWidth[edge] = link.Width;
            _edgeIsCrossing[edge] = link.IsCrossing;
        }

        private void Visit(int node, float cost, int from)
        {
            _visitedInSearch[node] = _search;
            _closed[node] = false;
            _cost[node] = cost;
            _cameFrom[node] = from;
        }

        private int[] FindComponents()
        {
            var component = new int[NodeCount];
            for (int i = 0; i < component.Length; i++)
                component[i] = -1;

            var stack = new Stack<int>();
            for (int i = 0; i < component.Length; i++)
            {
                if (component[i] >= 0)
                    continue;

                component[i] = ComponentCount;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int node = stack.Pop();
                    for (int edge = _firstEdge[node]; edge < _firstEdge[node + 1]; edge++)
                    {
                        int target = _edgeTarget[edge];
                        if (component[target] >= 0)
                            continue;
                        component[target] = ComponentCount;
                        stack.Push(target);
                    }
                }
                ComponentCount++;
            }
            return component;
        }

        private void Push(HeapItem item)
        {
            int child = _open.Count;
            _open.Add(item);
            while (child > 0)
            {
                int parent = (child - 1) / 2;
                if (_open[parent].Priority <= item.Priority)
                    break;
                _open[child] = _open[parent];
                child = parent;
            }
            _open[child] = item;
        }

        private int Pop()
        {
            int result = _open[0].Node;
            int last = _open.Count - 1;
            HeapItem item = _open[last];
            _open.RemoveAt(last);
            if (last == 0)
                return result;

            int parent = 0;
            while (true)
            {
                int child = parent * 2 + 1;
                if (child >= last)
                    break;
                if (child + 1 < last && _open[child + 1].Priority < _open[child].Priority)
                    child++;
                if (_open[child].Priority >= item.Priority)
                    break;
                _open[parent] = _open[child];
                parent = child;
            }
            _open[parent] = item;
            return result;
        }

        private readonly struct HeapItem
        {
            public readonly int Node;
            public readonly float Priority;

            public HeapItem(int node, float priority)
            {
                Node = node;
                Priority = priority;
            }
        }
    }
}
