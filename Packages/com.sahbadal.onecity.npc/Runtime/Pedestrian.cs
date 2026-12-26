using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    public struct Pedestrian
    {
        public Vector3 Position { get; internal set; }
        public Vector3 Forward { get; internal set; }
        public float Speed { get; internal set; }
        public bool IsLeaving { get; internal set; }
        public bool HasLeft { get; internal set; }

        internal List<int> Route;
        internal int RouteIndex;
        internal int From;
        internal int To;
        internal float PreferredSpeed;
        internal float Lane;
        internal float Lateral;
        internal float BlockedTime;
    }
}
