using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core.Editor
{
    /// <summary>
    /// Many city kits have the road and its footpaths in one piece with one material.
    /// The footpath is then the part that lies a kerb higher than the road beside it.
    /// </summary>
    internal static class MixedSurface
    {
        private const float MinKerb = 0.04f;
        private const float MaxKerb = 0.5f;
        private const float MinUp = 0.6f;
        // A kerb is looked for within one to two of these squares.
        private const float SquareSize = 6f;
        private const float SampleSpacing = 3f;
        private const int MaxSamples = 64;
        private const float MinFootpathShare = 0.03f;
        private const float MaxFootpathShare = 0.8f;

        /// <summary>Adds each triangle to the footpath, the road or the obstacles.</summary>
        public static void Split(IReadOnlyList<Vector3> triangles, CityGeometry city)
        {
            Vector3 up = FindUp(triangles);
            Dictionary<Vector2Int, float> ground = FindGround(triangles, up);
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = triangles[i];
                Vector3 b = triangles[i + 1];
                Vector3 c = triangles[i + 2];
                Vector3 middle = (a + b + c) / 3f;
                float low = GetGround(ground, middle, Vector3.Dot(middle, up));
                float top = Mathf.Max(Vector3.Dot(a, up), Mathf.Max(Vector3.Dot(b, up), Vector3.Dot(c, up))) - low;

                List<Vector3> target;
                if (top > MaxKerb)
                    target = city.Obstacles;
                else if (!IsFlat(a, b, c))
                    continue;
                else
                    target = Vector3.Dot(middle, up) - low > MinKerb ? city.Footpath : city.Road;
                target.Add(a);
                target.Add(b);
                target.Add(c);
            }
        }

        /// <summary>True if this piece looks like a road with footpaths, and not like only one of them.</summary>
        public static bool HasFootpath(IReadOnlyList<Vector3> triangles)
        {
            var parts = new CityGeometry();
            Split(triangles, parts);
            float footpath = MeasureArea(parts.Footpath);
            float total = footpath + MeasureArea(parts.Road);
            return total > 0f && footpath > total * MinFootpathShare && footpath < total * MaxFootpathShare;
        }

        // A road on a slope is as good as a level one, so heights are measured straight away from its surface.
        private static Vector3 FindUp(IReadOnlyList<Vector3> triangles)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                if (!IsFlat(triangles[i], triangles[i + 1], triangles[i + 2]))
                    continue;
                Vector3 normal = Vector3.Cross(triangles[i + 1] - triangles[i], triangles[i + 2] - triangles[i]);
                sum += normal.y >= 0f ? normal : -normal;
            }
            return sum.sqrMagnitude > 0f ? sum.normalized : Vector3.up;
        }

        // The lowest surface in each square. Only what is near counts, so one large piece may go up and down.
        private static Dictionary<Vector2Int, float> FindGround(IReadOnlyList<Vector3> triangles, Vector3 up)
        {
            var ground = new Dictionary<Vector2Int, float>();
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = triangles[i];
                Vector3 b = triangles[i + 1];
                Vector3 c = triangles[i + 2];
                if (!IsFlat(a, b, c))
                    continue;

                float longest = Mathf.Sqrt(Mathf.Max((b - a).sqrMagnitude, Mathf.Max((c - b).sqrMagnitude, (a - c).sqrMagnitude)));
                int steps = Mathf.Clamp(Mathf.CeilToInt(longest / SampleSpacing), 1, MaxSamples);
                for (int u = 0; u <= steps; u++)
                {
                    for (int v = 0; v <= steps - u; v++)
                    {
                        Vector3 point = a + (b - a) * ((float)u / steps) + (c - a) * ((float)v / steps);
                        Vector2Int square = GetSquare(point);
                        float height = Vector3.Dot(point, up);
                        if (!ground.TryGetValue(square, out float lowest) || height < lowest)
                            ground[square] = height;
                    }
                }
            }
            return ground;
        }

        private static float GetGround(Dictionary<Vector2Int, float> ground, Vector3 point, float height)
        {
            Vector2Int square = GetSquare(point);
            float lowest = height;
            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    if (ground.TryGetValue(new Vector2Int(square.x + x, square.y + z), out float found))
                        lowest = Mathf.Min(lowest, found);
                }
            }
            return lowest;
        }

        private static Vector2Int GetSquare(Vector3 point) =>
            new Vector2Int(Mathf.FloorToInt(point.x / SquareSize), Mathf.FloorToInt(point.z / SquareSize));

        private static bool IsFlat(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            return Mathf.Abs(normal.y) > normal.magnitude * MinUp;
        }

        private static float MeasureArea(List<Vector3> triangles)
        {
            float area = 0f;
            for (int i = 0; i < triangles.Count; i += 3)
                area += Vector3.Cross(triangles[i + 1] - triangles[i], triangles[i + 2] - triangles[i]).magnitude * 0.5f;
            return area;
        }
    }
}
