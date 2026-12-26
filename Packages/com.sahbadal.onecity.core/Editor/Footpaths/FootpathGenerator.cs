using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core.Editor
{
    /// <summary>City geometry as loose triangles: every three points make one.</summary>
    internal sealed class CityGeometry
    {
        public readonly List<Vector3> Footpath = new List<Vector3>();
        public readonly List<Vector3> Road = new List<Vector3>();
        public readonly List<Vector3> Obstacles = new List<Vector3>();
        public readonly List<Vector3> Doors = new List<Vector3>();
    }

    internal struct GeneratorOptions
    {
        public float CellSize;
        public float MaxRoadWidth;
        public float EntranceSpacing;
    }

    internal static class FootpathGenerator
    {
        private const float StraightTolerance = 0.35f;
        private const float MinPathWidth = 0.7f;
        private const float MinPartLength = 5f;
        private const float DoorDistance = 8f;
        private const float WallDistance = 3f;
        private const float CrossingDetour = 2f;

        public static DraftNetwork Generate(CityGeometry city, GeneratorOptions options, List<PathNetwork.Obstacle> obstacles, Action<string, float> progress)
        {
            if (city.Footpath.Count == 0)
                throw new InvalidOperationException("No footpath was found.");

            var area = new Bounds(city.Footpath[0], Vector3.zero);
            foreach (Vector3 point in city.Footpath)
                area.Encapsulate(point);

            progress("Reading surfaces", 0.3f);
            var grid = new SurfaceGrid(area, options.CellSize, options.MaxRoadWidth);
            grid.AddRoad(city.Road);
            grid.AddFootpath(city.Footpath);

            progress("Reading buildings and objects", 0.4f);
            grid.AddObstacles(city.Obstacles, options.MaxRoadWidth);
            grid.ExtractSmallObstacles(obstacles);
            grid.RemoveIndoorAreas();
            grid.MeasureDistances();

            progress("Finding the middle of footpaths", 0.6f);
            DraftNetwork network = BuildFromChains(grid, CentreLines.Find(grid));
            network = MergeCloseNodes(network, grid);
            network = DropSmallParts(network);

            progress("Placing crossings", 0.8f);
            AddCrossings(network, grid, options.MaxRoadWidth);

            progress("Placing entrances", 0.9f);
            AddEntrances(network, grid, city.Doors, options.EntranceSpacing);
            return network;
        }

        private static DraftNetwork BuildFromChains(SurfaceGrid grid, List<List<int>> chains)
        {
            var network = new DraftNetwork();
            var nodeAtCell = new Dictionary<int, int>();
            var points = new List<Vector3>();
            var keep = new List<int>();

            foreach (List<int> chain in chains)
            {
                points.Clear();
                foreach (int cell in chain)
                    points.Add(grid.GetCentre(cell));

                keep.Clear();
                keep.Add(0);
                bool isLoop = chain[0] == chain[chain.Count - 1];
                bool isSecondLink = !isLoop && nodeAtCell.TryGetValue(chain[0], out int a)
                    && nodeAtCell.TryGetValue(chain[chain.Count - 1], out int b) && network.AreLinked(a, b);
                if (isLoop)
                {
                    int third = chain.Count / 3;
                    Simplify(points, 0, third, keep);
                    Simplify(points, third, third * 2, keep);
                    Simplify(points, third * 2, points.Count - 1, keep);
                }
                else if (isSecondLink)
                {
                    Simplify(points, 0, points.Count / 2, keep);
                    Simplify(points, points.Count / 2, points.Count - 1, keep);
                }
                else
                {
                    Simplify(points, 0, points.Count - 1, keep);
                }

                for (int i = 1; i < keep.Count; i++)
                {
                    int from = GetNode(network, nodeAtCell, chain[keep[i - 1]], points[keep[i - 1]]);
                    int to = GetNode(network, nodeAtCell, chain[keep[i]], points[keep[i]]);
                    network.AddLink(from, to, 1f);
                }
            }
            return network;
        }

        private static int GetNode(DraftNetwork network, Dictionary<int, int> nodeAtCell, int cell, Vector3 position)
        {
            if (!nodeAtCell.TryGetValue(cell, out int node))
            {
                node = network.AddNode(position);
                nodeAtCell.Add(cell, node);
            }
            return node;
        }

        // Douglas-Peucker: keeps only the points where the line really bends. Adds everything after "first".
        private static void Simplify(List<Vector3> points, int first, int last, List<int> keep)
        {
            var ranges = new Stack<(int First, int Last)>();
            ranges.Push((first, last));
            while (ranges.Count > 0)
            {
                (int start, int end) = ranges.Pop();
                float worst = StraightTolerance;
                int bend = -1;
                for (int i = start + 1; i < end; i++)
                {
                    float distance = DistanceToLine(points[i], points[start], points[end]);
                    if (distance <= worst)
                        continue;
                    worst = distance;
                    bend = i;
                }

                if (bend < 0)
                {
                    if (end != start)
                        keep.Add(end);
                    continue;
                }
                ranges.Push((bend, end));
                ranges.Push((start, bend));
            }
        }

        private static float DistanceToLine(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 along = b - a;
            float length = along.sqrMagnitude;
            float t = length > 0f ? Mathf.Clamp01(Vector3.Dot(point - a, along) / length) : 0f;
            return Vector3.Distance(point, a + along * t);
        }

        private static DraftNetwork MergeCloseNodes(DraftNetwork network, SurfaceGrid grid)
        {
            var parent = new int[network.Nodes.Count];
            for (int i = 0; i < parent.Length; i++)
                parent[i] = i;

            foreach (DraftNetwork.Link link in network.Links)
            {
                float reach = Mathf.Min(DistanceAt(grid, network.Nodes[link.A]), DistanceAt(grid, network.Nodes[link.B]));
                float limit = Mathf.Clamp(reach * 0.7f, 0.5f, 2.5f);
                bool isEnd = network.LinksOf(link.A).Count == 1 || network.LinksOf(link.B).Count == 1;
                if (!isEnd && Vector3.Distance(network.Nodes[link.A], network.Nodes[link.B]) < limit)
                    parent[Root(parent, link.A)] = Root(parent, link.B);
            }

            var positions = new List<Vector3>();
            var counts = new List<int>();
            var indexOfRoot = new Dictionary<int, int>();
            var map = new int[parent.Length];
            for (int i = 0; i < parent.Length; i++)
            {
                int root = Root(parent, i);
                if (!indexOfRoot.TryGetValue(root, out int index))
                {
                    index = positions.Count;
                    indexOfRoot.Add(root, index);
                    positions.Add(Vector3.zero);
                    counts.Add(0);
                }
                positions[index] += network.Nodes[i];
                counts[index]++;
                map[i] = index;
            }
            for (int i = 0; i < positions.Count; i++)
                positions[i] /= counts[i];

            DraftNetwork merged = network.Remap(map, positions);
            for (int i = 0; i < merged.Links.Count; i++)
            {
                DraftNetwork.Link link = merged.Links[i];
                link.Width = MeasureWidth(grid, merged.Nodes[link.A], merged.Nodes[link.B]);
                merged.Links[i] = link;
            }
            return merged;
        }

        private static int Root(int[] parent, int node)
        {
            while (parent[node] != node)
                node = parent[node] = parent[parent[node]];
            return node;
        }

        private static float DistanceAt(SurfaceGrid grid, Vector3 position)
        {
            int cell = grid.FindCell(position);
            return cell < 0 ? 0f : grid.GetDistance(cell);
        }

        // Uses a narrow part of the path rather than its average, so people do not walk off the edge.
        private static float MeasureWidth(SurfaceGrid grid, Vector3 a, Vector3 b)
        {
            int samples = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / grid.CellSize));
            var distances = new List<float>(samples + 1);
            for (int i = 0; i <= samples; i++)
                distances.Add(DistanceAt(grid, Vector3.Lerp(a, b, (float)i / samples)));
            distances.Sort();
            return Mathf.Max(MinPathWidth, distances[distances.Count / 10] * 2f);
        }

        private static DraftNetwork DropSmallParts(DraftNetwork network)
        {
            int[] part = network.FindParts(out int count);
            var length = new float[count];
            foreach (DraftNetwork.Link link in network.Links)
                length[part[link.A]] += Vector3.Distance(network.Nodes[link.A], network.Nodes[link.B]);

            var map = new int[part.Length];
            var positions = new List<Vector3>();
            for (int i = 0; i < map.Length; i++)
            {
                map[i] = length[part[i]] < MinPartLength ? -1 : positions.Count;
                if (map[i] >= 0)
                    positions.Add(network.Nodes[i]);
            }
            return network.Remap(map, positions);
        }

        private static void AddCrossings(DraftNetwork network, SurfaceGrid grid, float maxRoadWidth)
        {
            int[] part = network.FindParts(out _);
            var candidates = new List<(float Length, int Node, Vector3 Target)>();
            int linkCount = network.Links.Count;

            for (int node = 0; node < network.Nodes.Count; node++)
            {
                if (!IsCorner(network, node))
                    continue;

                Vector3 from = network.Nodes[node];
                for (int link = 0; link < linkCount; link++)
                {
                    DraftNetwork.Link target = network.Links[link];
                    if (target.A == node || target.B == node)
                        continue;
                    Vector3 to = network.ClosestPoint(link, from);
                    float reach = maxRoadWidth + DistanceAt(grid, from) + target.Width * 0.5f;
                    if ((to - from).sqrMagnitude > reach * reach)
                        continue;
                    if (IsRoadBetween(grid, from, to, maxRoadWidth, part[node] == part[target.A]))
                        candidates.Add((Vector3.Distance(from, to), node, to));
                }
            }

            candidates.Sort((a, b) => a.Length.CompareTo(b.Length));
            foreach ((float length, int node, Vector3 target) in candidates)
            {
                int link = FindLinkAt(network, target);
                if (link < 0 || network.Links[link].A == node || network.Links[link].B == node)
                    continue;

                // Skip it when an earlier, shorter crossing already serves this place.
                DraftNetwork.Link targetLink = network.Links[link];
                float limit = length * CrossingDetour;
                if (network.IsWithin(node, targetLink.A, limit - Vector3.Distance(target, network.Nodes[targetLink.A]))
                    || network.IsWithin(node, targetLink.B, limit - Vector3.Distance(target, network.Nodes[targetLink.B])))
                    continue;

                float width = Mathf.Clamp(Mathf.Min(WidestAt(network, node), targetLink.Width), 1.5f, 4f);
                network.AddLink(node, network.NodeOnLink(link, target, 2f), width, true);
            }
        }

        private static float WidestAt(DraftNetwork network, int node)
        {
            float width = 0f;
            foreach (int link in network.LinksOf(node))
                width = Mathf.Max(width, network.Links[link].Width);
            return width;
        }

        private static bool IsCorner(DraftNetwork network, int node)
        {
            IReadOnlyList<int> links = network.LinksOf(node);
            if (links.Count != 2)
                return links.Count > 0;
            Vector3 a = (network.Nodes[network.Other(links[0], node)] - network.Nodes[node]).normalized;
            Vector3 b = (network.Nodes[network.Other(links[1], node)] - network.Nodes[node]).normalized;
            return Vector3.Dot(a, b) > -0.9f;
        }

        private static bool IsRoadBetween(SurfaceGrid grid, Vector3 from, Vector3 to, float maxRoadWidth, bool mustBeRoad)
        {
            int samples = Mathf.CeilToInt(Vector3.Distance(from, to) / grid.CellSize);
            int outside = 0;
            int road = 0;
            for (int i = 0; i <= samples; i++)
            {
                int cell = grid.FindCell(Vector3.Lerp(from, to, (float)i / samples));
                if (cell < 0 || grid.IsBlocked(cell))
                    return false;
                if (grid.GetDistance(cell) > 0f)
                    continue;
                outside++;
                if (grid.IsRoad(cell))
                    road++;
            }

            float gap = outside * grid.CellSize;
            return gap >= 1f && gap <= maxRoadWidth && (!mustBeRoad || road >= outside * 0.6f);
        }

        private static int FindLinkAt(DraftNetwork network, Vector3 position)
        {
            int best = -1;
            float bestDistance = 0.01f;
            for (int i = 0; i < network.Links.Count; i++)
            {
                if (network.Links[i].IsCrossing)
                    continue;
                float distance = (network.ClosestPoint(i, position) - position).sqrMagnitude;
                if (distance >= bestDistance)
                    continue;
                bestDistance = distance;
                best = i;
            }
            return best;
        }

        private static void AddEntrances(DraftNetwork network, SurfaceGrid grid, List<Vector3> doors, float spacing)
        {
            for (int node = 0; node < network.Nodes.Count; node++)
            {
                if (network.LinksOf(node).Count == 1)
                    network.Entrances.Add(node);
            }

            foreach (Vector3 door in doors)
            {
                int best = -1;
                float bestDistance = DoorDistance;
                for (int i = 0; i < network.Links.Count; i++)
                {
                    float distance = Vector3.Distance(network.ClosestPoint(i, door), door);
                    if (network.Links[i].IsCrossing || distance >= bestDistance)
                        continue;
                    bestDistance = distance;
                    best = i;
                }
                if (best >= 0)
                    network.Entrances.Add(network.NodeOnLink(best, network.ClosestPoint(best, door), 1f));
            }

            if (spacing <= 0f)
                return;

            int linkCount = network.Links.Count;
            for (int i = 0; i < linkCount; i++)
            {
                DraftNetwork.Link link = network.Links[i];
                Vector3 a = network.Nodes[link.A];
                Vector3 b = network.Nodes[link.B];
                Vector3 middle = (a + b) * 0.5f;
                if (link.IsCrossing || Vector3.Distance(a, b) < 6f || !IsBesideWall(grid, middle, b - a, link.Width))
                    continue;
                if (!HasEntranceNear(network, middle, spacing))
                    network.Entrances.Add(network.NodeOnLink(i, middle, 0f));
            }
        }

        private static bool HasEntranceNear(DraftNetwork network, Vector3 position, float distance)
        {
            foreach (int entrance in network.Entrances)
            {
                if (Vector3.Distance(network.Nodes[entrance], position) < distance)
                    return true;
            }
            return false;
        }

        private static bool IsBesideWall(SurfaceGrid grid, Vector3 position, Vector3 along, float width)
        {
            Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
            for (float distance = 0f; distance <= width * 0.5f + WallDistance; distance += grid.CellSize)
            {
                int left = grid.FindCell(position - side * distance);
                int right = grid.FindCell(position + side * distance);
                if ((left >= 0 && grid.IsBlocked(left)) || (right >= 0 && grid.IsBlocked(right)))
                    return true;
            }
            return false;
        }
    }
}
