using System.Collections.Generic;
using System.IO;
using OneCity.Core;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Builds a simple shop or café that people can walk into. Use it to try things out, or as an example for your own shops.</summary>
    public static class OpenShopMaker
    {
        // Seen from the street side: the front wall is at z = 0 and the room is behind it.
        private const float Left = -4f;
        private const float Right = 2.2f;
        private const float Depth = 5.2f;
        private const float Height = 3f;
        private const float Wall = 0.15f;
        private const float DoorX = -2.6f;
        private const float DoorWidth = 1.5f;
        private const float DoorHeight = 2.3f;
        private const float Popularity = 4f;

        /// <summary>Puts one next to a footpath, where nothing else stands, as near as possible to a point. Returns null if there is no room.</summary>
        /// <param name="size">How big the people are.</param>
        public static GameObject AddBesidePath(PathNetwork network, PlaceType type, Vector3 near, float size, bool isCafe, string folder)
        {
            List<Bounds> taken = FindObstacles();
            float best = float.MaxValue;
            Vector3 position = default;
            Vector3 facing = default;
            for (int i = 0; i < network.LinkCount; i++)
            {
                PathNetwork.Link link = network.GetLink(i);
                Vector3 a = network.GetPosition(link.A);
                Vector3 b = network.GetPosition(link.B);
                float length = Vector3.Distance(a, b);
                if (link.IsCrossing || length < 1f)
                    continue;
                Vector3 along = (b - a) / length;
                var across = new Vector3(along.z, 0f, -along.x);
                for (float at = 1f; at < length; at += 1f)
                {
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Vector3 front = a + along * at + across * (side * (link.Width * 0.5f + 0.8f * size));
                        float distance = (front - near).sqrMagnitude;
                        if (distance >= best || !IsFree(front, -across * side, size, taken) || !IsOffThePaths(network, front, -across * side, size))
                            continue;
                        best = distance;
                        position = front;
                        facing = -across * side;
                    }
                }
            }
            return best < float.MaxValue ? Create(position, facing, type, size, isCafe, folder) : null;
        }

        /// <param name="position">In the middle of the shop window, on the ground.</param>
        /// <param name="facing">From the shop to the footpath.</param>
        public static GameObject Create(Vector3 position, Vector3 facing, PlaceType type, float size, bool isCafe, string folder)
        {
            var shop = new GameObject(isCafe ? "Open Cafe" : "Open Shop");
            Undo.RegisterCreatedObjectUndo(shop, "Add Open Shop");
            shop.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));

            var place = shop.AddComponent<Place>();
            place.Set(type, 2);
            var data = new SerializedObject(place);
            // The line in the street must not stand in front of the door.
            data.FindProperty("_queueOnLeft").boolValue = true;
            data.FindProperty("_popularity").floatValue = Popularity;
            data.ApplyModifiedPropertiesWithoutUndo();
            var inside = shop.AddComponent<PlaceInside>();
            AddWay(inside, isCafe);
            AddStops(inside, isCafe);

            var build = new Builder(shop.transform, folder);
            AddRoom(build);
            AddFurniture(build, isCafe);
            shop.transform.localScale = Vector3.one * size;
            EditorUtility.SetDirty(shop);
            return shop;
        }

        private static void AddWay(PlaceInside inside, bool isCafe)
        {
            inside.Way.AddRange(new[]
            {
                new Vector3(DoorX, 0f, 0.1f), new Vector3(DoorX, 0f, -0.65f), new Vector3(-2.4f, 0f, -2.3f),
                new Vector3(-0.5f, 0f, -2.3f), new Vector3(-0.5f, 0f, -3.3f), new Vector3(-1.9f, 0f, -3.3f)
            });
            if (isCafe)
                inside.Way.Add(new Vector3(-3.2f, 0f, -3.3f));
        }

        private static void AddStops(PlaceInside inside, bool isCafe)
        {
            void Add(InsideStopKind kind, float x, float z, float turn) =>
                inside.Stops.Add(new PlaceInside.Stop { Kind = kind, Position = new Vector3(x, 0f, z), Turn = turn, Animation = "" });

            Add(InsideStopKind.Work, 0.9f, -0.6f, 180f);
            Add(InsideStopKind.Pay, 0.9f, -1.85f, 0f);
            if (isCafe)
            {
                Add(InsideStopKind.Look, -0.6f, -1.75f, 70f);
                Add(InsideStopKind.Sit, -3.2f, -4.1f, 90f);
                Add(InsideStopKind.Sit, -1.7f, -4.1f, 270f);
                Add(InsideStopKind.Sit, -0.8f, -4.1f, 90f);
                Add(InsideStopKind.Sit, 0.7f, -4.1f, 270f);
                return;
            }
            Add(InsideStopKind.Look, -2.4f, -4.15f, 180f);
            Add(InsideStopKind.Look, -1.2f, -4.15f, 180f);
            Add(InsideStopKind.Look, 0f, -4.15f, 180f);
            Add(InsideStopKind.Look, 1.2f, -3.8f, 90f);
            Add(InsideStopKind.Look, -3f, -2.8f, 270f);
        }

        private static void AddRoom(Builder build)
        {
            float width = Right - Left;
            float middle = (Left + Right) * 0.5f;
            build.Box("Floor", "Shop Floor", new Vector3(middle, -0.1f, -Depth * 0.5f), new Vector3(width, 0.22f, Depth));
            build.Box("Back Wall", "Shop Wall", new Vector3(middle, Height * 0.5f, -Depth), new Vector3(width, Height, Wall));
            build.Box("Left Wall", "Shop Wall", new Vector3(Left, Height * 0.5f, -Depth * 0.5f), new Vector3(Wall, Height, Depth));
            build.Box("Right Wall", "Shop Wall", new Vector3(Right, Height * 0.5f, -Depth * 0.5f), new Vector3(Wall, Height, Depth));

            // The front has a door and a wide open window, so that one can look in.
            float doorLeft = DoorX - DoorWidth * 0.5f;
            float doorRight = DoorX + DoorWidth * 0.5f;
            build.Box("Front Left", "Shop Wall", new Vector3((Left + doorLeft) * 0.5f, Height * 0.5f, 0f), new Vector3(doorLeft - Left, Height, Wall));
            build.Box("Front Post", "Shop Wall", new Vector3(doorRight + 0.1f, Height * 0.5f, 0f), new Vector3(0.2f, Height, Wall));
            build.Box("Front Top", "Shop Sign", new Vector3(middle, (Height + DoorHeight) * 0.5f, 0.05f), new Vector3(width, Height - DoorHeight, Wall * 1.5f));
            float windowLeft = doorRight + 0.2f;
            build.Box("Window Sill", "Shop Wall", new Vector3((windowLeft + Right) * 0.5f, 0.4f, 0f), new Vector3(Right - windowLeft, 0.8f, Wall));
        }

        private static void AddFurniture(Builder build, bool isCafe)
        {
            build.Box("Counter", "Shop Wood", new Vector3(0.95f, 0.5f, -1.2f), new Vector3(1.9f, 1f, 0.45f));
            if (isCafe)
            {
                foreach (float x in new[] { -2.45f, -0.05f })
                {
                    build.Box("Table Top", "Shop Wood", new Vector3(x, 0.74f, -4.1f), new Vector3(0.7f, 0.05f, 0.7f));
                    build.Box("Table Leg", "Shop Wood", new Vector3(x, 0.37f, -4.1f), new Vector3(0.08f, 0.72f, 0.08f));
                    AddChair(build, x - 0.75f, -1f);
                    AddChair(build, x + 0.75f, 1f);
                }
                return;
            }
            AddShelf(build, new Vector3(-1.2f, 0f, -4.9f), new Vector3(4f, 1.7f, 0.4f));
            AddShelf(build, new Vector3(1.9f, 0f, -3.6f), new Vector3(0.4f, 1.7f, 1.8f));
            AddShelf(build, new Vector3(-3.7f, 0f, -2.9f), new Vector3(0.4f, 1.7f, 2f));
        }

        private static void AddChair(Builder build, float x, float back)
        {
            build.Box("Chair Seat", "Shop Chair", new Vector3(x, 0.22f, -4.1f), new Vector3(0.42f, 0.44f, 0.42f));
            build.Box("Chair Back", "Shop Chair", new Vector3(x + back * 0.2f, 0.65f, -4.1f), new Vector3(0.05f, 0.45f, 0.42f));
        }

        private static void AddShelf(Builder build, Vector3 foot, Vector3 size)
        {
            build.Box("Shelf", "Shop Wood", foot + Vector3.up * (size.y * 0.5f), size);
            // Coloured goods that stick out a little.
            for (int row = 0; row < 3; row++)
            {
                build.Box("Goods", $"Shop Goods {row + 1}", foot + Vector3.up * (0.45f + row * 0.5f),
                    new Vector3(size.x < size.z ? size.x + 0.08f : size.x * 0.92f, 0.28f, size.x < size.z ? size.z * 0.92f : size.z + 0.08f));
            }
        }

        private static bool IsFree(Vector3 position, Vector3 facing, float size, List<Bounds> taken)
        {
            Bounds room = GetRoom(position, facing, size);
            foreach (Bounds other in taken)
            {
                if (other.max.y > position.y + 0.4f && room.Intersects(other))
                    return false;
            }
            return true;
        }

        // Behind this footpath there may be another one.
        private static bool IsOffThePaths(PathNetwork network, Vector3 position, Vector3 facing, float size)
        {
            Bounds room = GetRoom(position, facing, size);
            for (int i = 0; i < network.LinkCount; i++)
            {
                PathNetwork.Link link = network.GetLink(i);
                Vector3 a = network.GetPosition(link.A);
                Vector3 b = network.GetPosition(link.B);
                int steps = Mathf.CeilToInt(Vector3.Distance(a, b));
                for (int step = 0; step <= steps; step++)
                {
                    Vector3 point = Vector3.Lerp(a, b, step / (float)Mathf.Max(1, steps));
                    point.y = room.center.y;
                    if (room.SqrDistance(point) < link.Width * link.Width * 0.2f)
                        return false;
                }
            }
            return true;
        }

        private static Bounds GetRoom(Vector3 position, Vector3 facing, float size)
        {
            const float margin = 0.2f;
            Quaternion rotation = Quaternion.LookRotation(facing);
            var room = new Bounds(position + rotation * new Vector3(Left - margin, 1f, 0f) * size, Vector3.zero);
            room.Encapsulate(position + rotation * new Vector3(Right + margin, Height, -Depth - margin) * size);
            return room;
        }

        private static List<Bounds> FindObstacles()
        {
            var taken = new List<Bounds>();
            foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (renderer.GetComponentInParent<INotCityGeometry>() == null && !(renderer is ParticleSystemRenderer))
                    taken.Add(renderer.bounds);
            }
            return taken;
        }

        private sealed class Builder
        {
            private readonly Transform _parent;
            private readonly string _folder;

            public Builder(Transform parent, string folder)
            {
                _parent = parent;
                _folder = $"{folder}/Props";
            }

            public void Box(string boxName, string material, Vector3 centre, Vector3 size)
            {
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = boxName;
                box.transform.SetParent(_parent, false);
                box.transform.localPosition = centre;
                box.transform.localScale = size;
                box.GetComponent<Renderer>().sharedMaterial = GetMaterial(material);
            }

            private Material GetMaterial(string materialName)
            {
                string path = $"{_folder}/{materialName}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material != null)
                    return material;
                Directory.CreateDirectory(_folder);
                AssetDatabase.Refresh();
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = GetColour(materialName), enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
                return material;
            }

            private static Color GetColour(string materialName)
            {
                switch (materialName)
                {
                    case "Shop Floor": return new Color(0.75f, 0.68f, 0.58f);
                    case "Shop Wall": return new Color(0.93f, 0.9f, 0.84f);
                    case "Shop Sign": return new Color(0.15f, 0.45f, 0.55f);
                    case "Shop Wood": return new Color(0.5f, 0.33f, 0.2f);
                    case "Shop Chair": return new Color(0.8f, 0.35f, 0.2f);
                    case "Shop Goods 1": return new Color(0.85f, 0.3f, 0.25f);
                    case "Shop Goods 2": return new Color(0.95f, 0.75f, 0.25f);
                    default: return new Color(0.3f, 0.65f, 0.4f);
                }
            }
        }
    }
}
