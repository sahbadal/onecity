namespace OneCity.Npc
{
    /// <summary>
    /// Someone who lives in the city. Residents exist all the time, also while they are at home and not simulated,
    /// so the same person comes back every day with the same face, home and job.
    /// </summary>
    public sealed class Resident
    {
        public string Name { get; internal set; } = "";
        public bool IsWoman { get; internal set; }

        /// <summary>Always the same number for one person, for example to choose clothes.</summary>
        public int Look { get; internal set; }

        /// <summary>The kind of person, which is the name of the mind.</summary>
        public string Kind => Brain?.Mind.Name ?? "";

        /// <summary>Which character prefab this person uses.</summary>
        public int Character { get; internal set; }

        /// <summary>The graph node of the home entrance, or -1.</summary>
        public int Home { get; internal set; } = -1;

        /// <summary>Index of the place where this person works, or -1.</summary>
        public int Job { get; internal set; } = -1;
        public string JobName { get; internal set; } = "";
        public float WorkStart { get; internal set; }
        public float WorkEnd { get; internal set; }
        public float WakeHour { get; internal set; } = 7f;
        public float BedHour { get; internal set; } = 23f;
        public Brain Brain { get; internal set; }

        /// <summary>True while this person is in the simulation. False means at home.</summary>
        public bool IsOutside { get; internal set; }

        /// <summary>Walking distance from home to work, in metres.</summary>
        internal float Commute;

        // From 0 to 1, between the limits set in the Pedestrian Settings.
        internal float Pace;
        internal float PaceFactor = 1f;
        internal float Sociability = 1f;
        internal float GroupChance;
        internal float Lane;

        public bool HasJob => Job >= 0;
        public bool IsAwake(float hour) => DayTime.IsBetween(hour, WakeHour, BedHour);
    }
}
