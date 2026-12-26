using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core.Editor
{
    internal static class PathPartJoiner
    {
        /// <summary>Links separate parts at their closest points until everything is connected.</summary>
        public static void Join(PathNetwork network, float width)
        {
            PathGraph graph = network.BuildGraph();
            int count = network.NodeCount;
            if (count == 0)
                return;

            // Grows one connected group, always adding the part nearest to it.
            var joined = new bool[count];
            var nearest = new int[count];
            var distance = new float[count];
            for (int i = 0; i < count; i++)
                distance[i] = float.MaxValue;

            var added = new List<int>();
            AddPart(graph, 0, joined, added);
            while (true)
            {
                foreach (int source in added)
                {
                    Vector3 position = network.GetPosition(source);
                    for (int i = 0; i < count; i++)
                    {
                        float d = joined[i] ? float.MaxValue : (network.GetPosition(i) - position).sqrMagnitude;
                        if (d >= distance[i])
                            continue;
                        distance[i] = d;
                        nearest[i] = source;
                    }
                }

                int next = -1;
                for (int i = 0; i < count; i++)
                {
                    if (!joined[i] && (next < 0 || distance[i] < distance[next]))
                        next = i;
                }
                if (next < 0)
                    return;

                network.SetLink(nearest[next], next, width);
                AddPart(graph, next, joined, added);
            }
        }

        private static void AddPart(PathGraph graph, int node, bool[] joined, List<int> added)
        {
            added.Clear();
            for (int i = 0; i < joined.Length; i++)
            {
                if (joined[i] || !graph.AreConnected(node, i))
                    continue;
                joined[i] = true;
                added.Add(i);
            }
        }
    }
}
