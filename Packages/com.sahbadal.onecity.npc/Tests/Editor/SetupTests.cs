using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using OneCity.Npc.Editor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class SetupTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _created)
                Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void Crowd_GrowsWithTheCityAndTheLevel()
        {
            int village = CitySetup.SuggestCrowd(CrowdLevel.Normal, 600f);
            int town = CitySetup.SuggestCrowd(CrowdLevel.Normal, 3000f);
            Assert.That(village, Is.EqualTo(50));
            Assert.That(town, Is.EqualTo(250));
            Assert.That(CitySetup.SuggestCrowd(CrowdLevel.Quiet, 3000f), Is.LessThan(town));
            Assert.That(CitySetup.SuggestCrowd(CrowdLevel.Packed, 3000f), Is.GreaterThan(town));
        }

        [Test]
        public void Crowd_HasLimits()
        {
            Assert.That(CitySetup.SuggestCrowd(CrowdLevel.Quiet, 0f), Is.EqualTo(10));
            Assert.That(CitySetup.SuggestCrowd(CrowdLevel.Packed, 1000000f), Is.EqualTo(1500));
        }

        [Test]
        public void Paths_AreMeasuredWithoutCrossings()
        {
            var gameObject = new GameObject("Network");
            _created.Add(gameObject);
            var network = gameObject.AddComponent<PathNetwork>();
            int a = network.AddNode(Vector3.zero, true);
            int b = network.AddNode(new Vector3(30f, 0f, 0f), true);
            int c = network.AddNode(new Vector3(30f, 0f, 40f), true);
            network.SetLink(a, b, 3f);
            network.SetLink(b, c, 3f);
            Assert.That(CitySetup.MeasurePaths(network), Is.EqualTo(70f).Within(0.01f));
        }
    }
}
