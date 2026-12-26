using UnityEngine;

namespace OneCity.Npc
{
    internal static class DayTime
    {
        /// <summary>Works past midnight too: 22 to 4 contains 1. The same start and end means all day.</summary>
        public static bool IsBetween(float hour, float start, float end)
        {
            if (Mathf.Approximately(start, end))
                return true;
            return start < end ? hour >= start && hour < end : hour >= start || hour < end;
        }

        /// <summary>Brings any hour back into 0 to 24.</summary>
        public static float Wrap(float hour) => Mathf.Repeat(hour, 24f);
    }
}
