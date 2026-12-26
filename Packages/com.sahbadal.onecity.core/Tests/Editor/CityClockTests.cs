using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace OneCity.Core.Tests
{
    public class CityClockTests
    {
        // With 24 real minutes per day, one real minute is one city hour.
        private static CityClock CreateClock(float startHour) => new CityClock(24f, startHour, 1);

        [Test]
        public void Advance_OneRealMinute_MovesOneHour()
        {
            CityClock clock = CreateClock(8f);
            clock.Advance(60f);
            Assert.That(clock.Hour, Is.EqualTo(9f).Within(0.001f));
        }

        [Test]
        public void Advance_ManySmallFrames_MatchesOneBigStep()
        {
            CityClock clock = CreateClock(8f);
            for (int i = 0; i < 72 * 60; i++)
                clock.Advance(1f / 72f);
            Assert.That(clock.Hour, Is.EqualTo(9f).Within(0.001f));
        }

        [Test]
        public void Advance_PastMidnight_RaisesEveryHourAndTheNewDay()
        {
            CityClock clock = CreateClock(22.5f);
            var hours = new List<int>();
            var days = new List<int>();
            clock.HourChanged += hours.Add;
            clock.DayChanged += days.Add;

            clock.Advance(180f);

            Assert.That(hours, Is.EqualTo(new[] { 23, 0, 1 }));
            Assert.That(days, Is.EqualTo(new[] { 2 }));
            Assert.That(clock.ToString(), Is.EqualTo("Day 2 01:30"));
        }

        [Test]
        public void Advance_WhenPausedOrSpeedIsZero_DoesNotMove()
        {
            CityClock clock = CreateClock(8f);
            clock.IsPaused = true;
            clock.Advance(60f);
            clock.IsPaused = false;
            clock.Speed = 0f;
            clock.Advance(60f);
            Assert.That(clock.Hour, Is.EqualTo(8f));
        }

        [Test]
        public void Speed_MultipliesTime()
        {
            CityClock clock = CreateClock(8f);
            clock.Speed = 3f;
            clock.Advance(60f);
            Assert.That(clock.Hour, Is.EqualTo(11f).Within(0.001f));
        }

        [Test]
        public void SetTime_RaisesOnlyTimeJumped()
        {
            CityClock clock = CreateClock(8f);
            int jumps = 0;
            int hours = 0;
            clock.TimeJumped += () => jumps++;
            clock.HourChanged += _ => hours++;

            clock.SetTime(3, 20f);

            Assert.That(clock.ToString(), Is.EqualTo("Day 3 20:00"));
            Assert.That(jumps, Is.EqualTo(1));
            Assert.That(hours, Is.Zero);
        }

        [Test]
        public void SetTime_InsideHourEvent_IsKept()
        {
            CityClock clock = CreateClock(22.5f);
            clock.HourChanged += hour =>
            {
                if (hour == 23)
                    clock.SetTime(5, 7f);
            };

            clock.Advance(180f);

            Assert.That(clock.ToString(), Is.EqualTo("Day 5 07:00"));
        }

        [Test]
        public void InvalidValues_Throw()
        {
            CityClock clock = CreateClock(8f);
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetHour(24f));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetTime(-1, 8f));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Speed = -1f);
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.RealMinutesPerDay = 0f);
        }
    }
}
