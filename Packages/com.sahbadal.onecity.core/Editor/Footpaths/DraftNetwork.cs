using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core.Editor
{
    /// <summary>A path network that is still being worked on.</summary>
    internal sealed class DraftNetwork
    {
        public struct Link
        {
            public int A;
            public int B;
            public float Width;
            public bool IsCrossing;
        }

        public readonly List<Vector3> Nodes = new List<Vector3>();
        public readonly List<Link> Links = new List<Link>();
        public readonly HashSet<int> Entrances = new HashSet<int>();

        private readonly List<List<int>> _nodeLinks = new List<List<int>>();
        private readonly Dictionary<int, float> _cost = new Dictionary<int, float>();
        private readonly SortedSet<(float Cost, int Node)> _open = new SortedSet<(float, int)>();

        public int AddNode(Vector3 position)
        {
            Nodes.Add(position);
            _nodeLinks.Add(new List<int>());
            return Nodes.Count - 1;
        }

        public IReadOnlyList<int> LinksOf(int node) => _nodeLinks[node];
        public int Other(int link, int node) => Links[link].A == node ? Links[link].B : Links[link].A;

        public bool AreLinked(int a, int b)
        {
            foreach (int link in _nodeLinks[a])
            {
                if (Other(link, a) == b)
                    return true;
            }
            return false;
        }

        public void AddLink(int a, int b, float width, bool isCrossing = false)
        {
            if (a == b || AreLinked(a, b))
                return;
            Links.Add(new Link { A = a, B = b, Width = width, IsCrossing = isCrossing });
            _nodeLinks[a].Add(Links.Count - 1);
            _nodeLinks[b].Add(Links.Count - 1);
        }

        /// <summary>Returns the node at this place on a link. Adds one unless an end is close enough.</summary>
        public int NodeOnLink(int index, Vector3 position, float reuseDistance)
        {
            Link link = Links[index];
            if (Vector3.Distance(Nodes[link.A], position) <= reuseDistance)
                return link.A;
            if (Vector3.Distance(Nodes[link.B], position) <= reuseDistance)
                return link.B;

            int middle = AddNode(position);
            int oldEnd = link.B;
            link.B = middle;
            Links[index] = link;
            _nodeLinks[oldEnd].Remove(index);
            _nodeLinks[middle].Add(index);
            AddLink(middle, oldEnd, link.Width, link.IsCrossing);
            return middle;
        }

        public Vector3 ClosestPoint(int index, Vector3 position)
        {
            Vector3 a = Nodes[Links[index].A];
            Vector3 along = Nodes[Links[index].B] - a;
            float x = position.x - a.x;
            float z = position.z - a.z;
            float flatLength = along.x * along.x + along.z * along.z;
            float t = flatLength > 0f ? Mathf.Clamp01((x * along.x + z * along.z) / flatLength) : 0f;
            return a + along * t;
        }

        /// <summary>True if one node can be reached from the other within this walking distance.</summary>
        public bool IsWithin(int start, int goal, float maxDistance)
        {
            _cost.Clear();
            _open.Clear();
            _cost[start] = 0f;
            _open.Add((0f, start));
            while (_open.Count > 0)
            {
                (float cost, int node) = _open.Min;
                _open.Remove((cost, node));
                if (node == goal)
                    return true;
                foreach (int link in _nodeLinks[node])
                {
                    int other = Other(link, node);
                    float next = cost + Vector3.Distance(Nodes[node], Nodes[other]);
                    if (next > maxDistance || (_cost.TryGetValue(other, out float known) && known <= next))
                        continue;
                    _cost[other] = next;
                    _open.Add((next, other));
                }
            }
            return false;
        }

        /// <summary>Gives every node the number of the connected part it belongs to.</summary>
        public int[] FindParts(out int count)
        {
            var part = new int[Nodes.Count];
            for (int i = 0; i < part.Length; i++)
                part[i] = -1;

            count = 0;
            var stack = new Stack<int>();
            for (int i = 0; i < part.Length; i++)
            {
                if (part[i] >= 0)
                    continue;
                part[i] = count;
                stack.Push(i);
                while (stack.Count > 0)
                {
                    int node = stack.Pop();
                    foreach (int link in _nodeLinks[node])
                    {
                        int other = Other(link, node);
                        if (part[other] >= 0)
                            continue;
                        part[other] = count;
                        stack.Push(other);
                    }
                }
                count++;
            }
            return part;
        }

        /// <summary>A copy in which nodes are renumbered. Nodes mapped to -1 are dropped and nodes mapped together become one.</summary>
        public DraftNetwork Remap(int[] map, List<Vector3> positions)
        {
            var result = new DraftNetwork();
            foreach (Vector3 position in positions)
                result.AddNode(position);
            foreach (Link link in Links)
            {
                if (map[link.A] >= 0 && map[link.B] >= 0)
                    result.AddLink(map[link.A], map[link.B], link.Width, link.IsCrossing);
            }
            foreach (int entrance in Entrances)
            {
                if (map[entrance] >= 0)
                    result.Entrances.Add(map[entrance]);
            }
            return result;
        }
    }
}
