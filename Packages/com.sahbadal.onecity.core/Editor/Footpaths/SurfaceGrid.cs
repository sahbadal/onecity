using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Core.Editor
{
    /// <summary>The city seen from above, cut into small square cells.</summary>
    internal sealed class SurfaceGrid
    {
        private const int Border = 2;
        private const int MaxCells = 40_000_000;
        private const int TileSize = 16;
        private const float MinUp = 0.6f;
        private const float StepHeight = 0.3f;
        private const float HeadHeight = 1.8f;
        private const float SmallObstacleSize = 1.6f;
        private const float CoveredShare = 0.7f;

        [Flags]
        private enum Cell : byte
        {
            None = 0,
            Footpath = 1,
            Road = 2,
            Blocked = 4,
            Covered = 8,
            Visited = 16
        }

        private readonly Cell[] _cells;
        private readonly float[] _height;
        private readonly float[] _distance;
        private readonly float _originX;
        private readonly float _originZ;
        private readonly Vector3[] _polygon = new Vector3[8];
        private readonly Vector3[] _clipped = new Vector3[8];

        public SurfaceGrid(Bounds area, float cellSize, float margin)
        {
            double cells;
            while (true)
            {
                Width = Mathf.CeilToInt((area.size.x + margin * 2f) / cellSize) + Border * 2;
                Depth = Mathf.CeilToInt((area.size.z + margin * 2f) / cellSize) + Border * 2;
                cells = (double)Width * Depth;
                if (cells <= MaxCells || cellSize >= 0.5f)
                    break;
                cellSize = Mathf.Min(0.5f, cellSize * 1.25f);
            }

            if (cells > MaxCells)
                throw new InvalidOperationException("The city is too large for one Path Network. Split it into areas, each with its own footpath layer or material.");

            CellSize = cellSize;
            _originX = area.min.x - margin - Border * cellSize;
            _originZ = area.min.z - margin - Border * cellSize;
            _cells = new Cell[Width * Depth];
            _height = new float[_cells.Length];
            _distance = new float[_cells.Length];
            for (int i = 0; i < _height.Length; i++)
                _height[i] = float.NaN;
        }

        public int Width { get; }
        public int Depth { get; }
        public float CellSize { get; }

        /// <summary>Distance from a cell to the nearest edge of the footpath, in metres. 0 = not walkable.</summary>
        public float GetDistance(int cell) => _distance[cell];

        public bool IsBlocked(int cell) => (_cells[cell] & Cell.Blocked) != 0;
        public bool IsRoad(int cell) => (_cells[cell] & Cell.Road) != 0;

        public Vector3 GetCentre(int cell) => new Vector3(
            _originX + (cell % Width + 0.5f) * CellSize, _height[cell], _originZ + (cell / Width + 0.5f) * CellSize);

        public int FindCell(Vector3 position)
        {
            int x = Mathf.FloorToInt((position.x - _originX) / CellSize);
            int z = Mathf.FloorToInt((position.z - _originZ) / CellSize);
            return x < 0 || z < 0 || x >= Width || z >= Depth ? -1 : z * Width + x;
        }

        public void AddRoad(List<Vector3> triangles) => AddSurface(triangles, Cell.Road);
        public void AddFootpath(List<Vector3> triangles) => AddSurface(triangles, Cell.Footpath);

        /// <summary>Marks walls and objects at body height. Call after all roads and footpaths are added.</summary>
        public void AddObstacles(List<Vector3> triangles, float margin)
        {
            CloseSeams();
            SpreadHeights(Mathf.CeilToInt(margin / CellSize));
            BuildHeightTiles(out float[] low, out float[] high, out int tilesX);

            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = triangles[i];
                Vector3 b = triangles[i + 1];
                Vector3 c = triangles[i + 2];
                if (!FindHeightBand(a, b, c, low, high, tilesX, out float bottom, out float top))
                    continue;

                if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) > bottom + HeadHeight)
                    MarkCovered(a, b, c);
                BlockTriangle(a, b, c, bottom + StepHeight, top + HeadHeight);
            }
        }

        /// <summary>Lamp posts and similar become round obstacles instead of splitting the footpath.</summary>
        public void ExtractSmallObstacles(List<PathNetwork.Obstacle> obstacles)
        {
            var group = new List<int>();
            for (int start = 0; start < _cells.Length; start++)
            {
                if ((_cells[start] & (Cell.Blocked | Cell.Visited)) != Cell.Blocked)
                    continue;

                CollectBlocked(start, group);
                int minX = int.MaxValue, maxX = 0, minZ = int.MaxValue, maxZ = 0;
                bool onFootpath = false;
                float height = 0f;
                foreach (int cell in group)
                {
                    minX = Mathf.Min(minX, cell % Width);
                    maxX = Mathf.Max(maxX, cell % Width);
                    minZ = Mathf.Min(minZ, cell / Width);
                    maxZ = Mathf.Max(maxZ, cell / Width);
                    if ((_cells[cell] & Cell.Footpath) == 0)
                        continue;
                    onFootpath = true;
                    height = _height[cell];
                }

                float size = (Mathf.Max(maxX - minX, maxZ - minZ) + 1) * CellSize;
                if (size > SmallObstacleSize)
                    continue;

                foreach (int cell in group)
                    _cells[cell] &= ~Cell.Blocked;
                if (!onFootpath)
                    continue;

                var centre = new Vector3(
                    _originX + ((minX + maxX) * 0.5f + 0.5f) * CellSize, height, _originZ + ((minZ + maxZ) * 0.5f + 0.5f) * CellSize);
                obstacles.Add(new PathNetwork.Obstacle { LocalPosition = centre, Radius = size * 0.5f });
            }
            ClearVisited();
        }

        /// <summary>A footpath slab often continues under a building. Closed, roofed areas are not streets.</summary>
        public void RemoveIndoorAreas()
        {
            var area = new List<int>();
            for (int start = 0; start < _cells.Length; start++)
            {
                if ((_cells[start] & (Cell.Footpath | Cell.Blocked | Cell.Visited)) != Cell.Footpath)
                    continue;

                area.Clear();
                area.Add(start);
                _cells[start] |= Cell.Visited;
                int covered = 0;
                for (int i = 0; i < area.Count; i++)
                {
                    int cell = area[i];
                    if ((_cells[cell] & Cell.Covered) != 0)
                        covered++;
                    VisitWalkable(cell - 1, area);
                    VisitWalkable(cell + 1, area);
                    VisitWalkable(cell - Width, area);
                    VisitWalkable(cell + Width, area);
                }

                if (covered < area.Count * CoveredShare)
                    continue;
                foreach (int cell in area)
                    _cells[cell] &= ~Cell.Footpath;
            }
            ClearVisited();
        }

        public void MeasureDistances()
        {
            const float diagonal = 1.4142f;
            for (int i = 0; i < _cells.Length; i++)
                _distance[i] = (_cells[i] & (Cell.Footpath | Cell.Blocked)) == Cell.Footpath ? float.MaxValue : 0f;

            for (int z = 1; z < Depth - 1; z++)
            {
                for (int x = 1; x < Width - 1; x++)
                {
                    int i = z * Width + x;
                    if (_distance[i] == 0f)
                        continue;
                    float d = Mathf.Min(_distance[i - 1] + 1f, _distance[i - Width] + 1f);
                    d = Mathf.Min(d, Mathf.Min(_distance[i - Width - 1], _distance[i - Width + 1]) + diagonal);
                    _distance[i] = Mathf.Min(_distance[i], d);
                }
            }

            for (int z = Depth - 2; z > 0; z--)
            {
                for (int x = Width - 2; x > 0; x--)
                {
                    int i = z * Width + x;
                    if (_distance[i] == 0f)
                        continue;
                    float d = Mathf.Min(_distance[i + 1] + 1f, _distance[i + Width] + 1f);
                    d = Mathf.Min(d, Mathf.Min(_distance[i + Width - 1], _distance[i + Width + 1]) + diagonal);
                    _distance[i] = Mathf.Min(_distance[i], d);
                }
            }

            for (int i = 0; i < _distance.Length; i++)
            {
                if (_distance[i] > 0f)
                    _distance[i] = (_distance[i] - 0.5f) * CellSize;
            }
        }

        private void AddSurface(List<Vector3> triangles, Cell kind)
        {
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = triangles[i];
                Vector3 b = triangles[i + 1];
                Vector3 c = triangles[i + 2];
                if (!IsFlat(a, b, c))
                    continue;

                ForEachCell(a, b, c, (cell, y) =>
                {
                    bool isFootpath = (_cells[cell] & Cell.Footpath) != 0;
                    _cells[cell] |= kind;
                    if (kind == Cell.Footpath && !isFootpath || float.IsNaN(_height[cell]) || kind == Cell.Footpath && y > _height[cell])
                        _height[cell] = y;
                    else if (kind == Cell.Road && !isFootpath)
                        _height[cell] = Mathf.Max(_height[cell], y);
                });
            }
        }

        private void MarkCovered(Vector3 a, Vector3 b, Vector3 c)
        {
            if (!IsFlat(a, b, c))
                return;
            ForEachCell(a, b, c, (cell, y) =>
            {
                if (y > _height[cell] + HeadHeight)
                    _cells[cell] |= Cell.Covered;
            });
        }

        private static bool IsFlat(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            return Mathf.Abs(normal.y) > normal.magnitude * MinUp;
        }

        private void ForEachCell(Vector3 a, Vector3 b, Vector3 c, Action<int, float> visit)
        {
            float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
            if (Mathf.Abs(area) < 1e-8f)
                return;

            GetCellRange(a, b, c, out int minX, out int maxX, out int minZ, out int maxZ);
            for (int z = minZ; z <= maxZ; z++)
            {
                float pz = _originZ + (z + 0.5f) * CellSize;
                for (int x = minX; x <= maxX; x++)
                {
                    float px = _originX + (x + 0.5f) * CellSize;
                    float u = ((px - a.x) * (c.z - a.z) - (c.x - a.x) * (pz - a.z)) / area;
                    float v = ((b.x - a.x) * (pz - a.z) - (px - a.x) * (b.z - a.z)) / area;
                    if (u >= -0.0001f && v >= -0.0001f && u + v <= 1.0001f)
                        visit(z * Width + x, a.y + (b.y - a.y) * u + (c.y - a.y) * v);
                }
            }
        }

        private void GetCellRange(Vector3 a, Vector3 b, Vector3 c, out int minX, out int maxX, out int minZ, out int maxZ)
        {
            minX = ClampX(Mathf.Min(a.x, Mathf.Min(b.x, c.x)));
            maxX = ClampX(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
            minZ = ClampZ(Mathf.Min(a.z, Mathf.Min(b.z, c.z)));
            maxZ = ClampZ(Mathf.Max(a.z, Mathf.Max(b.z, c.z)));
        }

        private int ClampX(float x) => Mathf.Clamp(Mathf.FloorToInt((x - _originX) / CellSize), Border, Width - Border - 1);
        private int ClampZ(float z) => Mathf.Clamp(Mathf.FloorToInt((z - _originZ) / CellSize), Border, Depth - Border - 1);

        // Modular city kits often leave hairline gaps between footpath pieces.
        private void CloseSeams()
        {
            var seams = new List<int>();
            for (int z = 1; z < Depth - 1; z++)
            {
                for (int x = 1; x < Width - 1; x++)
                {
                    int i = z * Width + x;
                    if ((_cells[i] & Cell.Footpath) == 0 && (IsSeam(i - 1, i + 1) || IsSeam(i - Width, i + Width)))
                        seams.Add(i);
                }
            }

            foreach (int i in seams)
            {
                int from = (_cells[i - 1] & _cells[i + 1] & Cell.Footpath) != 0 ? i - 1 : i - Width;
                _height[i] = _height[from];
            }
            foreach (int i in seams)
                _cells[i] |= Cell.Footpath;
        }

        private bool IsSeam(int a, int b) =>
            (_cells[a] & _cells[b] & Cell.Footpath) != 0 && Mathf.Abs(_height[a] - _height[b]) < StepHeight;

        private void SpreadHeights(int steps)
        {
            var current = new List<int>();
            var next = new List<int>();
            for (int i = 0; i < _height.Length; i++)
            {
                if (!float.IsNaN(_height[i]))
                    current.Add(i);
            }

            for (int step = 0; step < steps && current.Count > 0; step++)
            {
                next.Clear();
                foreach (int i in current)
                {
                    int x = i % Width;
                    int z = i / Width;
                    if (x < Border || z < Border || x >= Width - Border || z >= Depth - Border)
                        continue;
                    Spread(i, i - 1, next);
                    Spread(i, i + 1, next);
                    Spread(i, i - Width, next);
                    Spread(i, i + Width, next);
                }
                (current, next) = (next, current);
            }
        }

        private void Spread(int from, int to, List<int> next)
        {
            if (!float.IsNaN(_height[to]))
                return;
            _height[to] = _height[from];
            next.Add(to);
        }

        private void BuildHeightTiles(out float[] low, out float[] high, out int tilesX)
        {
            tilesX = Width / TileSize + 1;
            int count = tilesX * (Depth / TileSize + 1);
            low = new float[count];
            high = new float[count];
            for (int i = 0; i < count; i++)
            {
                low[i] = float.MaxValue;
                high[i] = float.MinValue;
            }

            for (int i = 0; i < _height.Length; i++)
            {
                if (float.IsNaN(_height[i]))
                    continue;
                int tile = i / Width / TileSize * tilesX + i % Width / TileSize;
                low[tile] = Mathf.Min(low[tile], _height[i]);
                high[tile] = Mathf.Max(high[tile], _height[i]);
            }
        }

        private bool FindHeightBand(Vector3 a, Vector3 b, Vector3 c, float[] low, float[] high, int tilesX, out float bottom, out float top)
        {
            GetCellRange(a, b, c, out int minX, out int maxX, out int minZ, out int maxZ);
            bottom = float.MaxValue;
            top = float.MinValue;
            for (int z = minZ / TileSize; z <= maxZ / TileSize; z++)
            {
                for (int x = minX / TileSize; x <= maxX / TileSize; x++)
                {
                    bottom = Mathf.Min(bottom, low[z * tilesX + x]);
                    top = Mathf.Max(top, high[z * tilesX + x]);
                }
            }
            return bottom <= top;
        }

        private void BlockTriangle(Vector3 a, Vector3 b, Vector3 c, float bottom, float top)
        {
            // Only the part between knee and head matters, which keeps tall walls cheap.
            _polygon[0] = a;
            _polygon[1] = b;
            _polygon[2] = c;
            int count = Clip(_polygon, 3, _clipped, bottom, 1f);
            count = Clip(_clipped, count, _polygon, -top, -1f);
            for (int i = 2; i < count; i++)
                SampleTriangle(_polygon[0], _polygon[i - 1], _polygon[i]);
        }

        private static int Clip(Vector3[] source, int count, Vector3[] result, float limit, float sign)
        {
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 from = source[i];
                Vector3 to = source[(i + 1) % count];
                float fromSide = from.y * sign - limit;
                float toSide = to.y * sign - limit;
                if (fromSide >= 0f)
                    result[kept++] = from;
                if (fromSide >= 0f != toSide >= 0f)
                    result[kept++] = Vector3.Lerp(from, to, fromSide / (fromSide - toSide));
            }
            return kept;
        }

        private void SampleTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            // Start at the corner opposite the shortest side, so thin triangles need few samples.
            float ab = (b - a).sqrMagnitude;
            float bc = (c - b).sqrMagnitude;
            float ca = (a - c).sqrMagnitude;
            if (ab < bc && ab < ca)
                (a, b, c) = (c, a, b);
            else if (ca < bc)
                (a, b, c) = (b, c, a);

            float spacing = CellSize * 0.5f;
            int rows = Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max((b - a).sqrMagnitude, (c - a).sqrMagnitude)) / spacing) + 1;
            for (int row = 0; row <= rows; row++)
            {
                Vector3 left = Vector3.Lerp(a, b, (float)row / rows);
                Vector3 right = Vector3.Lerp(a, c, (float)row / rows);
                int columns = Mathf.CeilToInt(Vector3.Distance(left, right) / spacing) + 1;
                for (int column = 0; column <= columns; column++)
                    BlockPoint(Vector3.Lerp(left, right, (float)column / columns));
            }
        }

        private void BlockPoint(Vector3 point)
        {
            int cell = FindCell(point);
            if (cell < 0)
                return;
            float above = point.y - _height[cell];
            if (above > StepHeight && above < HeadHeight)
                _cells[cell] |= Cell.Blocked;
        }

        private void CollectBlocked(int start, List<int> group)
        {
            group.Clear();
            group.Add(start);
            _cells[start] |= Cell.Visited;
            for (int i = 0; i < group.Count; i++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        int cell = group[i] + z * Width + x;
                        if (cell < 0 || cell >= _cells.Length || (_cells[cell] & (Cell.Blocked | Cell.Visited)) != Cell.Blocked)
                            continue;
                        _cells[cell] |= Cell.Visited;
                        group.Add(cell);
                    }
                }
            }
        }

        private void VisitWalkable(int cell, List<int> area)
        {
            if ((_cells[cell] & (Cell.Footpath | Cell.Blocked | Cell.Visited)) != Cell.Footpath)
                return;
            _cells[cell] |= Cell.Visited;
            area.Add(cell);
        }

        private void ClearVisited()
        {
            for (int i = 0; i < _cells.Length; i++)
                _cells[i] &= ~Cell.Visited;
        }
    }
}
