using System.Collections.Generic;
using OneCity.Core;
using OneCity.Core.Editor;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Creates Places for benches, stalls and shops by looking at object names. City objects are not changed.</summary>
    public static class PlaceFinder
    {
        private const float MaxPathDistance = 8f;
        // Smaller things are not shops but, for example, a "Coffee Shop Chair".
        private const float MinShopSize = 1.5f;
        internal const string ParentName = "Places";
        private const string FurnitureNames = "chair, table, stool, sofa, sign, signboard, board, lamp, menu, umbrella";

        /// <summary>Returns a short summary. Places that already exist are left as they are.</summary>
        public static string Find(PathNetwork network, IReadOnlyList<PlaceType> types)
        {
            HashSet<Transform> known = FindKnown(out Transform parent);
            var settings = network.GetComponent<AutoFootpath>();
            SurfaceSorter sorter = settings != null ? new SurfaceSorter(settings) : null;
            var counts = new Dictionary<PlaceType, int>();
            int tooFar = 0;
            foreach (Transform transform in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                PlaceType type = FindType(transform, types);
                if (type == null || known.Contains(transform) || IsFurniture(transform.name, type) || IsInsideMatch(transform, type) || IsGroup(transform, type))
                    continue;
                if (transform.GetComponentInParent<Place>() != null || !TryGetBounds(transform, out Bounds bounds))
                    continue;
                if (IsSurface(transform, sorter) || (type.WorkInside && Mathf.Max(bounds.size.x, bounds.size.z) < MinShopSize))
                    continue;
                if (!TryCreate(network, transform, bounds, type, ref parent))
                {
                    tooFar++;
                    continue;
                }
                counts.TryGetValue(type, out int count);
                counts[type] = count + 1;
            }

            return Describe(counts, tooFar);
        }

        /// <summary>Makes these city objects places of one kind, whatever their names are. Returns a short summary.</summary>
        public static string Add(PathNetwork network, PlaceType type, IReadOnlyList<GameObject> objects)
        {
            HashSet<Transform> known = FindKnown(out Transform parent);
            var counts = new Dictionary<PlaceType, int>();
            int tooFar = 0;
            foreach (GameObject item in objects)
            {
                if (known.Contains(item.transform) || !TryGetBounds(item.transform, out Bounds bounds))
                    continue;
                if (!TryCreate(network, item.transform, bounds, type, ref parent))
                {
                    tooFar++;
                    continue;
                }
                counts.TryGetValue(type, out int count);
                counts[type] = count + 1;
            }
            return Describe(counts, tooFar);
        }

        private static HashSet<Transform> FindKnown(out Transform parent)
        {
            var known = new HashSet<Transform>();
            parent = null;
            foreach (Place place in Object.FindObjectsByType<Place>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (place.Source == null)
                    continue;
                known.Add(place.Source);
                parent = place.transform.parent;
            }
            return known;
        }

        // Returns false if no footpath is near.
        private static bool TryCreate(PathNetwork network, Transform source, Bounds bounds, PlaceType type, ref Transform parent)
        {
            float yaw = source.eulerAngles.y;
            Vector3 centre = source.position + Quaternion.Euler(0f, yaw, 0f) * bounds.center;
            float reach = MaxPathDistance + Mathf.Max(bounds.extents.x, bounds.extents.z);
            if (!TryFindPath(network, centre, reach, out Vector3 path))
                return false;

            if (parent == null)
            {
                parent = new GameObject(ParentName).transform;
                Undo.RegisterCreatedObjectUndo(parent.gameObject, "Find Places");
            }
            Create(parent, source, type, PlaceLayout.Create(bounds, source.position, yaw, path, type));
            return true;
        }

        private static string Describe(Dictionary<PlaceType, int> counts, int tooFar)
        {
            string text = counts.Count == 0 ? "No new places found." : "Added:";
            foreach (KeyValuePair<PlaceType, int> pair in counts)
                text += $" {pair.Value} {pair.Key.name.Replace("Place_", "")},";
            text = text.TrimEnd(',');
            if (tooFar > 0)
                text += $" Skipped {tooFar} that are too far from a footpath.";
            return text;
        }

        private static void Create(Transform parent, Transform source, PlaceType type, PlaceLayout layout)
        {
            var gameObject = new GameObject(source.name);
            gameObject.transform.SetParent(parent, false);
            gameObject.transform.SetPositionAndRotation(layout.Position, Quaternion.LookRotation(layout.Forward));
            gameObject.AddComponent<Place>().Set(type, layout.Spots, source);
            Undo.RegisterCreatedObjectUndo(gameObject, "Find Places");
        }

        // A "Coffee Shop Chair" is not a shop, however big it is.
        internal static bool IsFurniture(string objectName, PlaceType type) => type.WorkInside && NameMatcher.Matches(objectName, FurnitureNames);

        // A piece of road called "Road Lane Bus Stop" is not the bus stop itself.
        private static bool IsSurface(Transform transform, SurfaceSorter sorter) =>
            sorter != null && transform.TryGetComponent(out MeshRenderer renderer)
            && sorter.Sort(transform.gameObject, renderer.sharedMaterial) != SurfaceKind.Other;

        private static PlaceType FindType(Transform transform, IReadOnlyList<PlaceType> types)
        {
            foreach (PlaceType type in types)
            {
                if (type != null && NameMatcher.Matches(transform.name, type.ObjectNames))
                    return type;
            }
            return null;
        }

        // "Bench_01" may contain "Bench_LOD0"; only the outer one is the bench.
        private static bool IsInsideMatch(Transform transform, PlaceType type)
        {
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
            {
                if (NameMatcher.Matches(parent.name, type.ObjectNames) && !IsGroup(parent, type))
                    return true;
            }
            return false;
        }

        // A parent called "Benches" that only holds many benches is not a bench itself.
        private static bool IsGroup(Transform transform, PlaceType type)
        {
            if (transform.GetComponent<LODGroup>() != null || transform.GetComponent<MeshRenderer>() != null)
                return false;
            int matches = 0;
            foreach (Transform child in transform)
            {
                if (NameMatcher.Matches(child.name, type.ObjectNames))
                    matches++;
            }
            return matches > 1;
        }

        // Bounds around the object's own position, turned with it but not scaled.
        private static bool TryGetBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            Matrix4x4 toRoot = Matrix4x4.TRS(root.position, Quaternion.Euler(0f, root.eulerAngles.y, 0f), Vector3.one).inverse;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null)
                    continue;
                Matrix4x4 matrix = toRoot * filter.transform.localToWorldMatrix;
                Bounds mesh = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                    Vector3 point = matrix.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, corner));
                    if (!found)
                        bounds = new Bounds(point, Vector3.zero);
                    found = true;
                    bounds.Encapsulate(point);
                }
            }
            return found;
        }

        internal static bool TryFindPath(PathNetwork network, Vector3 position, float maxDistance, out Vector3 nearest)
        {
            nearest = default;
            float best = maxDistance;
            for (int i = 0; i < network.LinkCount; i++)
            {
                PathNetwork.Link link = network.GetLink(i);
                if (link.IsCrossing)
                    continue;
                Vector3 a = network.GetPosition(link.A);
                Vector3 along = network.GetPosition(link.B) - a;
                float t = Mathf.Clamp01(Vector3.Dot(position - a, along) / Mathf.Max(0.0001f, along.sqrMagnitude));
                Vector3 point = a + along * t;
                float distance = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(position.x, position.z));
                if (distance >= best)
                    continue;
                best = distance;
                nearest = point;
            }
            return best < maxDistance;
        }
    }
}
