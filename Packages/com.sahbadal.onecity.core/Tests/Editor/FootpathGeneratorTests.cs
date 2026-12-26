using System;
using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core.Editor;
using UnityEngine;

namespace OneCity.Core.Tests
{
    public class FootpathGeneratorTests
    {
        private CityGeometry _city;
        private List<PathNetwork.Obstacle> _obstacles;

        [SetUp]
        public void SetUp()
        {
            _city = new CityGeometry();
            _obstacles = new List<PathNetwork.Obstacle>();
        }

        [Test]
        public void StraightFootpath_GetsOnePathDownTheMiddle()
        {
            AddFlat(_city.Footpath, 0f, 0f, 30f, 3f, 0f);
            DraftNetwork network = Generate();

            Assert.That(network.Links.Count, Is.EqualTo(1));
            Assert.That(network.Links[0].Width, Is.EqualTo(3f).Within(0.4f));
            Assert.That(network.Nodes[0].z, Is.EqualTo(1.5f).Within(0.2f));
            Assert.That(network.Entrances.Count, Is.EqualTo(2));
        }

        [Test]
        public void FootpathPiecesWithTinyGaps_AreOnePath()
        {
            for (int i = 0; i < 6; i++)
                AddFlat(_city.Footpath, i * 5f, 0f, 4.9f, 3f, 0f);
            Assert.That(CountParts(Generate()), Is.EqualTo(1));
        }

        [Test]
        public void TwoSidesOfARoad_AreJoinedByCrossings()
        {
            AddFlat(_city.Footpath, 0f, 0f, 60f, 3f, 0f);
            AddFlat(_city.Footpath, 0f, 11f, 60f, 3f, 0f);
            DraftNetwork network = Generate();

            Assert.That(CountParts(network), Is.EqualTo(1));
            Assert.That(network.Links.FindAll(link => link.IsCrossing).Count, Is.EqualTo(2));
        }

        [Test]
        public void RoadWiderThanTheLimit_GetsNoCrossing()
        {
            AddFlat(_city.Footpath, 0f, 0f, 60f, 3f, 0f);
            AddFlat(_city.Footpath, 0f, 25f, 60f, 3f, 0f);
            Assert.That(CountParts(Generate()), Is.EqualTo(2));
        }

        [Test]
        public void SlabUnderABuilding_IsUsedOnlyAroundIt()
        {
            AddFlat(_city.Footpath, 0f, 0f, 30f, 30f, 0f);
            AddBox(3f, 3f, 24f, 24f, 10f);
            DraftNetwork network = Generate();

            Assert.That(network.Nodes.Count, Is.GreaterThan(3));
            foreach (Vector3 node in network.Nodes)
                Assert.That(node.x > 3f && node.x < 27f && node.z > 3f && node.z < 27f, Is.False);
        }

        [Test]
        public void LampPost_IsAnObstacleAndDoesNotSplitThePath()
        {
            AddFlat(_city.Footpath, 0f, 0f, 30f, 3f, 0f);
            AddBox(15f, 1.4f, 0.2f, 0.2f, 4f);
            DraftNetwork network = Generate();

            Assert.That(network.Links.Count, Is.EqualTo(1));
            Assert.That(_obstacles.Count, Is.EqualTo(1));
            Assert.That(_obstacles[0].LocalPosition.x, Is.EqualTo(15.1f).Within(0.3f));
        }

        [Test]
        public void RoofHighAbove_DoesNotBlock()
        {
            AddFlat(_city.Footpath, 0f, 0f, 30f, 3f, 0f);
            AddFlat(_city.Obstacles, 10f, 0f, 5f, 3f, 3f);
            Assert.That(CountParts(Generate()), Is.EqualTo(1));
        }

        [Test]
        public void Door_BecomesAnEntrance()
        {
            AddFlat(_city.Footpath, 0f, 0f, 30f, 3f, 0f);
            _city.Doors.Add(new Vector3(12f, 0f, 4f));
            DraftNetwork network = Generate();

            bool found = false;
            foreach (int entrance in network.Entrances)
                found |= Mathf.Abs(network.Nodes[entrance].x - 12f) < 0.1f;
            Assert.That(found, Is.True);
        }

        [Test]
        public void NoFootpath_ExplainsTheProblem() =>
            Assert.Throws<InvalidOperationException>(() => Generate());

        private DraftNetwork Generate()
        {
            var options = new GeneratorOptions { CellSize = 0.25f, MaxRoadWidth = 12f, EntranceSpacing = 30f };
            return FootpathGenerator.Generate(_city, options, _obstacles, (step, amount) => { });
        }

        private static int CountParts(DraftNetwork network)
        {
            network.FindParts(out int count);
            return count;
        }

        private static void AddFlat(List<Vector3> target, float x, float z, float width, float depth, float y) =>
            AddQuad(target, new Vector3(x, y, z), new Vector3(x, y, z + depth), new Vector3(x + width, y, z + depth), new Vector3(x + width, y, z));

        private void AddBox(float x, float z, float width, float depth, float height)
        {
            AddFlat(_city.Obstacles, x, z, width, depth, height);
            var corners = new[] { new Vector3(x, 0f, z), new Vector3(x + width, 0f, z), new Vector3(x + width, 0f, z + depth), new Vector3(x, 0f, z + depth) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = corners[i];
                Vector3 b = corners[(i + 1) % 4];
                AddQuad(_city.Obstacles, a, a + Vector3.up * height, b + Vector3.up * height, b);
            }
        }

        private static void AddQuad(List<Vector3> target, Vector3 a, Vector3 b, Vector3 c, Vector3 d) =>
            target.AddRange(new[] { a, b, c, a, c, d });
    }
}
