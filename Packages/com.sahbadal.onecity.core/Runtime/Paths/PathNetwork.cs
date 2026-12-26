using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core
{
    /// <summary>Footpaths drawn in the scene as nodes joined by links. Build a PathGraph from it to find routes.</summary>
    [AddComponentMenu("OneCity/Path Network")]
    public sealed class PathNetwork : MonoBehaviour
    {
        [Serializable]
        public struct Node
        {
            public Vector3 LocalPosition;
            public bool IsEntrance;
        }

        [Serializable]
        public struct Link
        {
            public int A;
            public int B;
            public float Width;
        }

        [SerializeField] private List<Node> _nodes = new List<Node>();
        [SerializeField] private List<Link> _links = new List<Link>();

        public int NodeCount => _nodes.Count;
        public int LinkCount => _links.Count;

        public Link GetLink(int index) => _links[index];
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
            _nodes[node] = value;
        }

        public void SetEntrance(int node, bool isEntrance)
        {
            Node value = _nodes[node];
            value.IsEntrance = isEntrance;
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
                _links.Add(link);
            else
                _links[index] = link;
        }

        public int FindLink(int a, int b) =>
            _links.FindIndex(link => (link.A == a && link.B == b) || (link.A == b && link.B == a));

        public void RemoveLink(int index) => _links.RemoveAt(index);

        public void RemoveNode(int node)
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

        public PathGraph BuildGraph()
        {
            var positions = new Vector3[_nodes.Count];
            var entrances = new bool[_nodes.Count];
            for (int i = 0; i < positions.Length; i++)
            {
                positions[i] = GetPosition(i);
                entrances[i] = _nodes[i].IsEntrance;
            }

            return new PathGraph(positions, entrances, _links);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            foreach (Link link in _links)
            {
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
        }
    }
}
