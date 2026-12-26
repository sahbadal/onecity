using System;

namespace OneCity.Core
{
    public sealed class CityClock
    {
        private const double SecondsPerHour = 3600d;
        private const double SecondsPerDay = 86400d;
        private const float LastMomentOfDay = 23.99999f;

        private double _seconds;
        private float _realMinutesPerDay;
        private float _speed = 1f;
        private int _jumpCount;

        public CityClock(float realMinutesPerDay = 24f, float startHour = 8f, int startDay = 1)
        {
            RealMinutesPerDay = realMinutesPerDay;
            _seconds = ToSeconds(startDay, startHour);
        }

        public event Action<int> HourChanged;
        public event Action<int> DayChanged;

        /// <summary>Raised by SetTime. HourChanged and DayChanged are not raised for a jump.</summary>
        public event Action TimeJumped;

        public bool IsPaused { get; set; }

        public int Day => (int)Math.Floor(_seconds / SecondsPerDay);

        public int WholeHour => (int)Math.Floor(SecondsToday / SecondsPerHour);

        public int Minute => (int)Math.Floor(SecondsToday / 60d) % 60;

        /// <summary>Time of day from 0 up to, but never reaching, 24.</summary>
        public float Hour => Math.Min((float)(SecondsToday / SecondsPerHour), LastMomentOfDay);

        public float RealMinutesPerDay
        {
            get => _realMinutesPerDay;
            set
            {
                if (!(value > 0f) || float.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), "RealMinutesPerDay must be greater than 0.");
                _realMinutesPerDay = value;
            }
        }

        public float Speed
        {
            get => _speed;
            set
            {
                if (!(value >= 0f) || float.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), "Speed cannot be negative. Use 0 or IsPaused to stop time.");
                _speed = value;
            }
        }

        private double SecondsToday => _seconds - Day * SecondsPerDay;

        public void Advance(float realDeltaSeconds)
        {
            if (IsPaused || !(realDeltaSeconds > 0f))
                return;

            double target = _seconds + realDeltaSeconds * _speed * SecondsPerDay / (_realMinutesPerDay * 60d);
            int jumpsBefore = _jumpCount;

            // Stop at every hour so a long frame or fast speed never skips an event.
            double nextHour = (Math.Floor(_seconds / SecondsPerHour) + 1d) * SecondsPerHour;
            while (nextHour <= target)
            {
                int previousDay = Day;
                _seconds = nextHour;

                if (Day != previousDay)
                    DayChanged?.Invoke(Day);
                if (_jumpCount != jumpsBefore)
                    return;

                HourChanged?.Invoke(WholeHour);
                if (_jumpCount != jumpsBefore)
                    return;

                nextHour += SecondsPerHour;
            }

            _seconds = target;
        }

        public void SetTime(int day, float hour)
        {
            _seconds = ToSeconds(day, hour);
            _jumpCount++;
            TimeJumped?.Invoke();
        }

        public void SetHour(float hour) => SetTime(Day, hour);

        public override string ToString() => $"Day {Day} {WholeHour:00}:{Minute:00}";

        private static double ToSeconds(int day, float hour)
        {
            if (day < 0)
                throw new ArgumentOutOfRangeException(nameof(day), "Day cannot be negative.");
            if (!(hour >= 0f && hour < 24f))
                throw new ArgumentOutOfRangeException(nameof(hour), "Hour must be from 0 up to, but not including, 24.");
            return day * SecondsPerDay + hour * SecondsPerHour;
        }
    }
}
