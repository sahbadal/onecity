using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    public enum PedestrianActivity
    {
        Walking,
        Waiting,
        GoingToSpot,
        UsingPlace
    }

    public struct Pedestrian
    {
        public Vector3 Position { get; internal set; }
        public Vector3 Forward { get; internal set; }
        public float Speed { get; internal set; }
        public bool IsLeaving { get; internal set; }
        public bool HasLeft { get; internal set; }

        public PedestrianActivity Activity { get; internal set; }

        /// <summary>Index of the place this person is going to or using, or -1.</summary>
        public int Place { get; internal set; }

        internal int Id;
        internal int Spot;
        internal float Timer;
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
