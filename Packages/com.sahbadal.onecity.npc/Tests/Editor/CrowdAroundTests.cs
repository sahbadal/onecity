using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class CrowdAroundTests
    {
        private const float Radius = 50f;

        private PathGraph _graph;
        private PedestrianSimulation _simulation;
        private CrowdAround _around;

        // One street of 400 m.
        [SetUp]
        public void SetUp()
        {
            var item = new GameObject("Street");
            var network = item.AddComponent<PathNetwork>();
            for (int i = 0; i <= 4; i++)
            {
                network.AddNode(new Vector3(i * 100f, 0f, 0f), true);
                if (i > 0)
                    network.SetLink(i - 1, i, 3f);
            }
            _graph = network.BuildGraph();
            Object.DestroyImmediate(item);
            _simulation = new PedestrianSimulation(_graph, WalkingSide.Left, 1.2f, 1.4f, 0.25f, 5);
            _around = new CrowdAround(_graph, new System.Random(4));
        }

        [Test]
        public void OnlyFootpathsInsideTheCircleCount()
        {
            _around.SetCentre(new Vector3(200f, 0f, 0f), Radius);
            Assert.That(_around.Metres, Is.EqualTo(100f).Within(0.5f));
            _around.SetCentre(new Vector3(0f, 0f, 0f), Radius);
            Assert.That(_around.Metres, Is.EqualTo(50f).Within(0.5f));
            _around.SetCentre(new Vector3(0f, 0f, 300f), Radius);
            Assert.That(_around.Metres, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void SmallStreetDoesNotGetFull()
        {
            _around.SetCentre(new Vector3(200f, 0f, 0f), Radius);
            Assert.That(_around.GetWanted(300, 0.6f, 10f), Is.EqualTo(10));
            Assert.That(_around.GetWanted(10, 0.6f, 10f), Is.EqualTo(6));
        }

        [Test]
        public void NewPeopleComeNearThePlayerAndOutOfSight()
        {
            var player = new Vector3(230f, 0f, 0f);
            _around.SetCentre(player, Radius);
            for (int i = 0; i < 50; i++)
            {
                Assert.That(_around.TryFindSpot(position => position.x < player.x - 10f, out CrowdAround.Spot spot), Is.True);
                Assert.That(spot.Position.x, Is.LessThan(player.x - 9.9f));
                Assert.That(spot.Position.x, Is.GreaterThan(player.x - Radius - 0.1f));
                Assert.That(_simulation.TryAddAt(spot, null), Is.True);
                Assert.That(Vector3.Distance(_simulation[i].Position, spot.Position), Is.LessThan(2f));
            }
            Assert.That(_around.CountNear(_simulation), Is.GreaterThan(45));
        }

        [Test]
        public void OnlyPeopleFarAwayAreSpare()
        {
            for (int i = 0; i < 20; i++)
                _simulation.TryAddAlongPath(i % 4);
            _around.SetCentre(new Vector3(0f, 0f, 0f), Radius);
            int spare = _around.FindSpare(_simulation, false, position => true);
            Assert.That(spare >= 0, Is.True);
            Assert.That(_simulation[spare].Position.x, Is.GreaterThan(Radius));
            Assert.That(_around.FindSpare(_simulation, false, position => false), Is.EqualTo(-1));
        }
    }
}
