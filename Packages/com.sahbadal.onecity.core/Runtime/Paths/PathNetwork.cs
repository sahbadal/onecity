using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core
{
    /// <summary>Footpaths in the scene as nodes joined by links. Build a PathGraph from it to find routes.</summary>
    [AddComponentMenu("OneCity/Path Network")]
    public sealed class PathNetwork : MonoBehaviour
    {
        private const float SamePlace = 1.5f;
        private const float ReattachDistance = 5f;

        [Serializable]
        public struct Node
        {
            public Vector3 LocalPosition;
            public bool IsEntrance;

            // Generated nodes remember where they were made, so a hand edit survives the next Generate.
            [HideInInspector] public bool IsGenerated;
            [HideInInspector] public bool IsEdited;
            [HideInInspector] public Vector3 GeneratedPosition;
        }

        [Serializable]
        public struct Link
        {
            public int A;
            public int B;
            public float Width;
            public bool IsCrossing;
            [HideInInspector] public bool IsGenerated;
        }

        /// <summary>A lamp post, tree or similar that stands on the footpath.</summary>
        [Serializable]
        public struct Obstacle
        {
            public Vector3 LocalPosition;
            public float Radius;
        }

        [Serializable]
        private struct RemovedLink
        {
            public Vector3 A;
            public Vector3 B;
        }

        [SerializeField] private List<Node> _nodes = new List<Node>();
        [SerializeField] private List<Link> _links = new List<Link>();
        [SerializeField] private List<Obstacle> _obstacles = new List<Obstacle>();
        [SerializeField, HideInInspector] private List<Vector3> _removedNodes = new List<Vector3>();
        [SerializeField, HideInInspector] private List<RemovedLink> _removedLinks = new List<RemovedLink>();

        public int NodeCount => _nodes.Count;
        public int LinkCount => _links.Count;
        public int ObstacleCount => _obstacles.Count;

        public Link GetLink(int index) => _links[index];
        public float GetObstacleRadius(int index) => _obstacles[index].Radius;
        public Vector3 GetObstaclePosition(int index) => transform.TransformPoint(_obstacles[index].LocalPosition);
        public bool IsEntrance(int node) => _nodes[node].IsEntrance;
        public Vector3 GetPosition(int node) => transform.TransformPoint(_nodes[node].LocalPosition);

        /// <param name="isEntrance">A door or street end where people may appear and leave in plain sight.</param>
        public int AddNode(Vector3 worldPosition, bool isEntrance = false)
        {
            _nodes.Add(new Node { LocalPosition = transform.InverseTransformPoint(worldPosition), IsEntrance = isEntrance });
            return _nodes.Count - 1;
        }

        public void SetPosition(int node, Vector3 worldPosition)
        {
            Node value = _nodes[node];
            value.LocalPosition = transform.InverseTransformPoint(worldPosition);
            value.IsEdited = true;
            _nodes[node] = value;
        }

        public void SetEntrance(int node, bool isEntrance)
        {
            Node value = _nodes[node];
            value.IsEntrance = isEntrance;
            value.IsEdited = true;
            _nodes[node] = value;
        }

        /// <summary>Joins two nodes. If they are already joined, only the width changes.</summary>
        public void SetLink(int a, int b, float width)
        {
            if (a == b || a < 0 || b < 0 || a >= _nodes.Count || b >= _nodes.Count)
                throw new ArgumentException($"Cannot link node {a} to node {b}. Use two different nodes that exist.");
            if (!(width > 0f))
                throw new ArgumentOutOfRangeException(nameof(width), "Path width must be greater than 0.");

            var link = new Link { A = a, B = b, Width = width };
            int index = FindLink(a, b);
            if (index < 0)
            {
                _links.Add(link);
                _removedLinks.RemoveAll(removed => Joins(removed, Anchor(a), Anchor(b)));
                return;
            }

            link.IsCrossing = _links[index].IsCrossing;
            _links[index] = link;
        }

        public int FindLink(int a, int b) =>
            _links.FindIndex(link => (link.A == a && link.B == b) || (link.A == b && link.B == a));

        public void RemoveLink(int index)
        {
            Link link = _links[index];
            if (link.IsGenerated)
                _removedLinks.Add(new RemovedLink { A = Anchor(link.A), B = Anchor(link.B) });
            _links.RemoveAt(index);
        }

        public void RemoveNode(int node)
        {
            if (_nodes[node].IsGenerated)
                _removedNodes.Add(Anchor(node));
            DeleteNode(node);
        }

        /// <summary>Swaps in newly generated paths. Everything added, moved or removed by hand is kept.</summary>
        public void ReplaceGenerated(IReadOnlyList<Node> nodes, IReadOnlyList<Link> links, IReadOnlyList<Obstacle> obstacles)
        {
            List<Node> oldNodes = _nodes;
            List<Link> oldLinks = _links;
            _nodes = new List<Node>(nodes.Count);
            _links = new List<Link>(links.Count);
            _obstacles = new List<Obstacle>(obstacles);

            foreach (Node node in nodes)
                _nodes.Add(new Node { LocalPosition = node.LocalPosition, IsEntrance = node.IsEntrance, IsGenerated = true, GeneratedPosition = node.LocalPosition });
            foreach (Link link in links)
                _links.Add(new Link { A = link.A, B = link.B, Width = link.Width, IsCrossing = link.IsCrossing, IsGenerated = true });

            int generatedCount = _nodes.Count;
            var map = new int[oldNodes.Count];
            for (int i = 0; i < map.Length; i++)
                map[i] = CarryOver(oldNodes[i], generatedCount);

            foreach (Link link in oldLinks)
            {
                int a = map[link.A];
                int b = map[link.B];
                if (link.IsGenerated || a < 0 || b < 0 || a == b)
                    continue;

                var kept = new Link { A = a, B = b, Width = link.Width, IsCrossing = link.IsCrossing };
                int existing = FindLink(a, b);
                if (existing < 0)
                    _links.Add(kept);
                else
                    _links[existing] = kept;
            }

            _links.RemoveAll(link => link.IsGenerated && _removedLinks.Exists(removed => Joins(removed, Anchor(link.A), Anchor(link.B))));
            for (int i = _nodes.Count - 1; i >= 0; i--)
            {
                Node node = _nodes[i];
                if (node.IsGenerated && !node.IsEdited && _removedNodes.Exists(removed => IsSamePlace(removed, node.GeneratedPosition)))
                    DeleteNode(i);
            }
        }

        /// <summary>Removes all paths, and forgets every change made by hand.</summary>
        public void Clear()
        {
            _nodes.Clear();
            _links.Clear();
            _obstacles.Clear();
            _removedNodes.Clear();
            _removedLinks.Clear();
        }

        public PathGraph BuildGraph() => BuildGraph(Array.Empty<Vector3>(), 0f, out _);

        /// <summary>Also adds a node on the nearest footpath for every stop. A stop too far from any footpath gets -1.</summary>
        public PathGraph BuildGraph(IReadOnlyList<Vector3> stops, float maxDistance, out int[] stopNodes)
        {
            var positions = new List<Vector3>(_nodes.Count + stops.Count);
            var entrances = new List<bool>(_nodes.Count + stops.Count);
            for (int i = 0; i < _nodes.Count; i++)
            {
                positions.Add(GetPosition(i));
                entrances.Add(_nodes[i].IsEntrance);
            }

            var links = new List<Link>(_links);
            stopNodes = new int[stops.Count];
            for (int i = 0; i < stops.Count; i++)
            {
                stopNodes[i] = AddStop(stops[i], maxDistance, positions, links);
                if (positions.Count > entrances.Count)
                    entrances.Add(false);
            }

            return new PathGraph(positions.ToArray(), entrances.ToArray(), links);
        }

        private static int AddStop(Vector3 stop, float maxDistance, List<Vector3> positions, List<Link> links)
        {
            int nearest = -1;
            Vector3 point = default;
            float best = maxDistance;
            for (int i = 0; i < links.Count; i++)
            {
                if (links[i].IsCrossing)
                    continue;
                Vector3 a = positions[links[i].A];
                Vector3 along = positions[links[i].B] - a;
                float length = along.sqrMagnitude;
                Vector3 candidate = a + along * (length > 0f ? Mathf.Clamp01(Vector3.Dot(stop - a, along) / length) : 0f);
                float distance = Vector3.Distance(candidate, stop);
                if (distance >= best)
                    continue;
                best = distance;
                nearest = i;
                point = candidate;
            }

            if (nearest < 0)
                return -1;

            const float reuseDistance = 0.5f;
            Link link = links[nearest];
            if (Vector3.Distance(positions[link.A], point) < reuseDistance)
                return link.A;
            if (Vector3.Distance(positions[link.B], point) < reuseDistance)
                return link.B;

            positions.Add(point);
            int added = positions.Count - 1;
            links[nearest] = new Link { A = link.A, B = added, Width = link.Width };
            links.Add(new Link { A = added, B = link.B, Width = link.Width });
            return added;
        }

        private static bool IsSamePlace(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < SamePlace * SamePlace;

        private static bool Joins(RemovedLink removed, Vector3 a, Vector3 b) =>
            (IsSamePlace(removed.A, a) && IsSamePlace(removed.B, b)) || (IsSamePlace(removed.A, b) && IsSamePlace(removed.B, a));

        private Vector3 Anchor(int node) => _nodes[node].IsGenerated ? _nodes[node].GeneratedPosition : _nodes[node].LocalPosition;

        // Returns the index of an old node in the new network, or -1 if nothing is there any more.
        private int CarryOver(Node old, int generatedCount)
        {
            if (!old.IsGenerated)
            {
                _nodes.Add(old);
                return _nodes.Count - 1;
            }

            int match = FindNearest(old.GeneratedPosition, generatedCount, old.IsEdited ? SamePlace : ReattachDistance);
            if (!old.IsEdited)
                return match;

            if (match < 0)
            {
                _nodes.Add(old);
                return _nodes.Count - 1;
            }

            Node node = _nodes[match];
            node.LocalPosition = old.LocalPosition;
            node.IsEntrance = old.IsEntrance;
            node.IsEdited = true;
            _nodes[match] = node;
            return match;
        }

        private int FindNearest(Vector3 generatedPosition, int count, float maxDistance)
        {
            int nearest = -1;
            float best = maxDistance * maxDistance;
            for (int i = 0; i < count; i++)
            {
                float distance = (_nodes[i].GeneratedPosition - generatedPosition).sqrMagnitude;
                if (distance >= best)
                    continue;
                best = distance;
                nearest = i;
            }
            return nearest;
        }

        private void DeleteNode(int node)
        {
            _nodes.RemoveAt(node);
            _links.RemoveAll(link => link.A == node || link.B == node);

            for (int i = 0; i < _links.Count; i++)
            {
                Link link = _links[i];
                if (link.A > node) link.A--;
                if (link.B > node) link.B--;
                _links[i] = link;
            }
        }

        private void OnDrawGizmos()
        {
            foreach (Link link in _links)
            {
                Gizmos.color = link.IsCrossing ? new Color(1f, 0.75f, 0.2f, 0.9f) : new Color(0.2f, 0.8f, 1f, 0.8f);
                Vector3 a = GetPosition(link.A);
                Vector3 b = GetPosition(link.B);
                Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized) * (link.Width * 0.5f);
                Gizmos.DrawLine(a + side, b + side);
                Gizmos.DrawLine(a - side, b - side);
            }

            for (int i = 0; i < _nodes.Count; i++)
            {
                Gizmos.color = _nodes[i].IsEntrance ? new Color(0.3f, 1f, 0.4f) : new Color(0.2f, 0.8f, 1f);
                Gizmos.DrawSphere(GetPosition(i), 0.2f);
            }

            Gizmos.color = new Color(1f, 0.3f, 0.3f);
            for (int i = 0; i < _obstacles.Count; i++)
                Gizmos.DrawWireSphere(GetObstaclePosition(i), _obstacles[i].Radius);
        }
    }
}
