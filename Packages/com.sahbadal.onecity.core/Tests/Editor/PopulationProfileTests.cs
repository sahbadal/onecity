using NUnit.Framework;
using UnityEngine;

namespace OneCity.Core.Tests
{
    public class PopulationProfileTests
    {
        private PopulationProfile _profile;

        [SetUp]
        public void SetUp()
        {
            _profile = ScriptableObject.CreateInstance<PopulationProfile>();
            _profile.MaxPopulation = 100;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_profile);

        [Test]
        public void DefaultCurve_EveningIsBusierThanNight()
        {
            Assert.That(_profile.GetPopulation(18.5f), Is.EqualTo(100));
            Assert.That(_profile.GetPopulation(4f), Is.LessThan(10));
        }

        [Test]
        public void Multiplier_ScalesPopulationAndNeverGoesNegative()
        {
            _profile.ActivityByHour = AnimationCurve.Constant(0f, 24f, 0.5f);
            Assert.That(_profile.GetPopulation(12f, 2f), Is.EqualTo(100));
            Assert.That(_profile.GetPopulation(12f, -1f), Is.Zero);
        }

        [Test]
        public void CurveAboveOne_IsLimitedToMaxPopulation()
        {
            _profile.ActivityByHour = AnimationCurve.Constant(0f, 24f, 5f);
            Assert.That(_profile.GetPopulation(12f), Is.EqualTo(100));
        }
    }
}
