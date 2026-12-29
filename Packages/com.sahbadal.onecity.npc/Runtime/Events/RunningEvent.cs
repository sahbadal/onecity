using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    // One event while it lasts, as the simulation sees it.
    internal sealed class RunningEvent
    {
        public readonly CrowdEvent Source;
        public readonly Vector3 Position;
        public readonly double StartTime;
        public readonly double EndTime;
        public readonly int Slot;

        /// <summary>Where people who come to see it can stand.</summary>
        public readonly List<int> Nodes = new List<int>();
        public int RoomLeft;
        public bool IsOver;

        public RunningEvent(CrowdEvent source, Vector3 position, double startTime, double endTime, int slot)
        {
            Source = source;
            Position = position;
            StartTime = startTime;
            EndTime = endTime;
            Slot = slot;
        }

        public ulong Bit => 1UL << Slot;

        public bool Reaches(Vector3 point, float share) =>
            Source.IsEverywhere || Vector3.Distance(point, Position) <= Source.Radius * share;

        public CrowdEvent.Response PickResponse(System.Random random)
        {
            float total = 0f;
            foreach (CrowdEvent.Response response in Source.Responses)
                total += response.Share;

            float choice = (float)random.NextDouble() * total;
            foreach (CrowdEvent.Response response in Source.Responses)
            {
                choice -= response.Share;
                if (choice < 0f)
                    return response;
            }
            return null;
        }
    }
}
