using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Works out where the front of an object is and how many people fit there.</summary>
    internal struct PlaceLayout
    {
        public Vector3 Position;
        public Vector3 Forward;
        public int Spots;

        /// <param name="bounds">Size of the object in its own space, before turning by "yaw".</param>
        /// <param name="path">The nearest point on a footpath. The front faces it.</param>
        public static PlaceLayout Create(Bounds bounds, Vector3 origin, float yaw, Vector3 path, PlaceType type)
        {
            const float clearlyLonger = 1.3f;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 centre = origin + rotation * bounds.center;
            Vector3 toPath = Quaternion.Euler(0f, -yaw, 0f) * (path - centre);

            bool faceAlongX = Mathf.Abs(toPath.x) / Mathf.Max(0.1f, bounds.extents.x) > Mathf.Abs(toPath.z) / Mathf.Max(0.1f, bounds.extents.z);
            // People sit on the long side of a bench, wherever the footpath is.
            if (type.IsSeat && bounds.size.x > bounds.size.z * clearlyLonger)
                faceAlongX = false;
            else if (type.IsSeat && bounds.size.z > bounds.size.x * clearlyLonger)
                faceAlongX = true;

            float depth = faceAlongX ? bounds.extents.x : bounds.extents.z;
            float halfWidth = faceAlongX ? bounds.extents.z : bounds.extents.x;
            float sideways = faceAlongX ? toPath.z : toPath.x;
            float sign = (faceAlongX ? toPath.x : toPath.z) >= 0f ? 1f : -1f;

            int fits = Mathf.FloorToInt(halfWidth * 2f / type.SpotSpacing);
            int spots = Mathf.Clamp(type.IsSeat ? fits : type.MaxSpots, 1, type.MaxSpots);
            float room = Mathf.Max(0f, halfWidth - spots * type.SpotSpacing * 0.5f);
            float offset = type.IsSeat ? 0f : Mathf.Clamp(sideways, -room, room);

            Vector3 local = faceAlongX ? new Vector3(sign * depth, 0f, offset) : new Vector3(offset, 0f, sign * depth);
            Vector3 position = centre + rotation * local;
            position.y = path.y;
            return new PlaceLayout
            {
                Position = position,
                Forward = rotation * (faceAlongX ? new Vector3(sign, 0f, 0f) : new Vector3(0f, 0f, sign)),
                Spots = spots
            };
        }
    }
}
