using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Dev.Editor
{
    // A small city with bent streets, slopes and blocks of different sizes.
    internal sealed class WarpedCity
    {
        public const string Road = "Road";
        public const string Footpath = "Footpath";
        public const string Building = "Building";
        public const string Lamp = "Lamp";
        public const string Grass = "Grass";

        private const float RoadWidth = 8f;
        private const float KerbHeight = 0.15f;
        private const int BlockCells = 12;
        private const int MarketBlock = 5;

        private static readonly float[] s_columns = { 24f, 34f, 20f, 28f };
        private static readonly float[] s_rows = { 22f, 32f, 26f };

        public sealed class Part
        {
            public string Kind;
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<int> Triangles = new List<int>();
        }

        public readonly struct Prop
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            public readonly Vector3 Size;

            public Prop(string name, Vector3 position, Quaternion rotation, Vector3 size)
            {
                Name = name;
                Position = position;
                Rotation = rotation;
                Size = size;
            }
        }

        public readonly List<Part> Parts = new List<Part>();
        public readonly List<Prop> Props = new List<Prop>();

        /// <summary>The middle of the block with the food stalls.</summary>
        public Vector3 MarketCentre { get; private set; }

        private readonly System.Random _random = new System.Random(4);
        private int _blockNumber;

        public WarpedCity()
        {
            float width = Total(s_columns);
            float depth = Total(s_rows);
            AddSheet(Road, new Rect(-width * 0.5f - RoadWidth, -depth * 0.5f - RoadWidth, width + RoadWidth * 2f, depth + RoadWidth * 2f), 60, 0f, 0f);

            float x = -width * 0.5f;
            for (int column = 0; column < s_columns.Length; column++)
            {
                float z = -depth * 0.5f;
                for (int row = 0; row < s_rows.Length; row++)
                {
                    var block = new Rect(x, z, s_columns[column], s_rows[row]);
                    if (column == 1 && row == 1)
                        AddPark(block);
                    else
                        AddBlock(block);
                    AddLamps(block);
                    z += s_rows[row] + RoadWidth;
                }
                x += s_columns[column] + RoadWidth;
            }
        }

        private static float Total(float[] sizes)
        {
            float total = RoadWidth * (sizes.Length - 1);
            foreach (float size in sizes)
                total += size;
            return total;
        }

        private static Vector3 Warp(float x, float z, float height) => new Vector3(
            x + Mathf.Sin(z * 0.05f) * 5f,
            Mathf.Sin(x * 0.03f + z * 0.02f) * 1.2f + height,
            z + Mathf.Sin(x * 0.045f) * 6f);

        private void AddBlock(Rect block)
        {
            AddSheet(Footpath, block, BlockCells, KerbHeight, 0f);
            float footpath = Mathf.Lerp(2.5f, 4.5f, (float)_random.NextDouble());
            float height = Mathf.Lerp(5f, 14f, (float)_random.NextDouble());
            AddBox(Building, block.x + footpath, block.y + footpath, block.width - footpath * 2f, block.height - footpath * 2f, height, 8);

            // Along the front wall: food stalls at the market, a shop window elsewhere.
            float wall = block.y + footpath;
            float middle = block.x + block.width * 0.5f;
            if (_blockNumber == MarketBlock)
            {
                MarketCentre = Warp(middle, block.y + block.height * 0.5f, 0f);
                for (int i = -1; i <= 1; i++)
                    AddProp("Food Stall", middle + i * 6f, wall - 0.3f, new Vector3(1.8f, 1.2f, 0.6f));
            }
            else
            {
                AddProp("Shop Window", middle, wall, new Vector3(4f, 2.4f, 0.2f));
            }

            if (_blockNumber % 3 == 0)
                AddProp("Office Door", block.x + block.width * 0.22f, wall, new Vector3(1.4f, 2.3f, 0.2f));

            // Along the back wall: a kiosk and two benches.
            float back = block.y + block.height - footpath;
            AddProp("Kiosk", middle, back + 0.3f, new Vector3(1.6f, 1.6f, 0.6f));
            AddProp("Bench", middle - 5f, back + 0.3f, new Vector3(1.8f, 0.45f, 0.5f));
            AddProp("Bench", middle + 5f, back + 0.3f, new Vector3(1.8f, 0.45f, 0.5f));

            if (_blockNumber % 4 == 2)
                AddProp("ATM", block.x + block.width * 0.8f, wall - 0.2f, new Vector3(0.7f, 1.8f, 0.4f));
            if (_blockNumber % 3 == 1)
                AddProp("Bus Stop", block.x + block.width * 0.3f, block.y + 0.5f, new Vector3(0.3f, 2.5f, 0.1f));
            _blockNumber++;
        }

        private void AddProp(string name, float x, float z, Vector3 size)
        {
            Vector3 ground = Warp(x, z, KerbHeight);
            Vector3 along = Warp(x + 0.5f, z, KerbHeight) - Warp(x - 0.5f, z, KerbHeight);
            along.y = 0f;
            Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up));
            Props.Add(new Prop(name, ground + Vector3.up * (size.y * 0.5f), rotation, size));
        }

        private void AddPark(Rect block)
        {
            const float ring = 3f;
            AddSheet(Footpath, block, BlockCells * 2, KerbHeight, ring);
            var lawn = new Rect(block.x + ring, block.y + ring, block.width - ring * 2f, block.height - ring * 2f);
            AddSheet(Grass, lawn, BlockCells, KerbHeight, 0f);
            for (float x = lawn.x + 3f; x < lawn.x + lawn.width - 2f; x += 5f)
            {
                AddProp("Bench", x, lawn.y + 0.4f, new Vector3(1.8f, 0.45f, 0.5f));
                AddProp("Bench", x, lawn.y + lawn.height - 0.4f, new Vector3(1.8f, 0.45f, 0.5f));
            }
        }

        private void AddLamps(Rect block)
        {
            const float inset = 0.7f;
            for (float x = block.x + 5f; x < block.x + block.width - 3f; x += 9f)
            {
                AddBox(Lamp, x, block.y + inset, 0.2f, 0.2f, 4f, 1);
                AddBox(Lamp, x, block.y + block.height - inset, 0.2f, 0.2f, 4f, 1);
            }
        }

        // hole > 0 leaves the middle open, that far from the edge.
        private void AddSheet(string kind, Rect area, int cells, float height, float hole)
        {
            var part = new Part { Kind = kind };
            List<float> xs = Steps(area.x, area.width, cells, hole);
            List<float> zs = Steps(area.y, area.height, cells, hole);

            foreach (float z in zs)
            {
                foreach (float x in xs)
                    part.Vertices.Add(Warp(x, z, height));
            }

            for (int z = 0; z + 1 < zs.Count; z++)
            {
                for (int x = 0; x + 1 < xs.Count; x++)
                {
                    float middleX = (xs[x] + xs[x + 1]) * 0.5f;
                    float middleZ = (zs[z] + zs[z + 1]) * 0.5f;
                    bool isInHole = hole > 0f && middleX > area.x + hole && middleX < area.x + area.width - hole
                        && middleZ > area.y + hole && middleZ < area.y + area.height - hole;
                    if (isInHole)
                        continue;
                    int corner = z * xs.Count + x;
                    AddQuad(part, corner, corner + xs.Count, corner + xs.Count + 1, corner + 1);
                }
            }

            if (height > 0f)
                AddSkirt(part, xs.Count, zs.Count, height);
            Parts.Add(part);
        }

        private static List<float> Steps(float start, float size, int cells, float hole)
        {
            var steps = new List<float>();
            for (int i = 0; i <= cells; i++)
                steps.Add(start + size * i / cells);
            if (hole > 0f)
            {
                steps.Add(start + hole);
                steps.Add(start + size - hole);
                steps.Sort();
            }
            return steps;
        }

        private static void AddSkirt(Part part, int countX, int countZ, float height)
        {
            for (int x = 0; x + 1 < countX; x++)
            {
                AddWall(part, x, x + 1, height);
                AddWall(part, countX * countZ - 1 - x, countX * countZ - 2 - x, height);
            }
            for (int z = 0; z + 1 < countZ; z++)
            {
                AddWall(part, (z + 1) * countX, z * countX, height);
                AddWall(part, (z + 1) * countX - 1, (z + 2) * countX - 1, height);
            }
        }

        private static void AddWall(Part part, int from, int to, float height)
        {
            int first = part.Vertices.Count;
            part.Vertices.Add(part.Vertices[from] + Vector3.up * -height);
            part.Vertices.Add(part.Vertices[from]);
            part.Vertices.Add(part.Vertices[to]);
            part.Vertices.Add(part.Vertices[to] + Vector3.up * -height);
            AddQuad(part, first, first + 1, first + 2, first + 3);
        }

        private void AddBox(string kind, float x, float z, float width, float depth, float height, int cells)
        {
            var part = new Part { Kind = kind };
            List<float> xs = Steps(x, width, cells, 0f);
            List<float> zs = Steps(z, depth, cells, 0f);
            foreach (float rowZ in zs)
            {
                foreach (float columnX in xs)
                    part.Vertices.Add(Warp(columnX, rowZ, height));
            }
            for (int row = 0; row < cells; row++)
            {
                for (int column = 0; column < cells; column++)
                {
                    int corner = row * xs.Count + column;
                    AddQuad(part, corner, corner + xs.Count, corner + xs.Count + 1, corner + 1);
                }
            }
            AddSkirt(part, xs.Count, zs.Count, height);
            Parts.Add(part);
        }

        private static void AddQuad(Part part, int a, int b, int c, int d) =>
            part.Triangles.AddRange(new[] { a, b, c, a, c, d });
    }
}
