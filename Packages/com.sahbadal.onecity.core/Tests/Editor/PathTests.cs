using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace OneCity.Core.Tests
{
    public class PathTests
    {
        private GameObject _object;
        private PathNetwork _network;

        // 0 --- 1 --- 2      5 (alone)
        // |           |
        // 3 --------- 4      The way 0-3-4-2 is longer than 0-1-2.
        [SetUp]
        public void SetUp()
        {
            _object = new GameObject("Network");
            _network = _object.AddComponent<PathNetwork>();
            _network.AddNode(new Vector3(0f, 0f, 0f), true);
            _network.AddNode(new Vector3(5f, 0f, 0f));
            _network.AddNode(new Vector3(10f, 0f, 0f));
            _network.AddNode(new Vector3(0f, 0f, -10f));
            _network.AddNode(new Vector3(10f, 0f, -10f));
            _network.AddNode(new Vector3(50f, 0f, 0f), true);
            _network.SetLink(0, 1, 3f);
            _network.SetLink(1, 2, 2f);
            _network.SetLink(0, 3, 3f);
            _network.SetLink(3, 4, 3f);
            _network.SetLink(4, 2, 3f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_object);

        [Test]
        public void Route_TakesTheShortestWay()
        {
            var route = new List<int>();
            Assert.That(_network.BuildGraph().TryFindRoute(0, 2, route), Is.True);
            Assert.That(route, Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public void Route_ReusesGraphForManySearches()
        {
            PathGraph graph = _network.BuildGraph();
            var route = new List<int>();
            graph.TryFindRoute(0, 2, route);
            graph.TryFindRoute(3, 1, route);
            Assert.That(route, Is.EqualTo(new[] { 3, 0, 1 }));
            graph.TryFindRoute(4, 4, route);
            Assert.That(route, Is.EqualTo(new[] { 4 }));
        }

        [Test]
        public void Route_ToUnconnectedNode_Fails()
        {
            PathGraph graph = _network.BuildGraph();
            Assert.That(graph.TryFindRoute(0, 5, new List<int>()), Is.False);
            Assert.That(graph.ComponentCount, Is.EqualTo(2));
        }

        [Test]
        public void EntranceWithoutPath_IsIgnored()
        {
            PathGraph graph = _network.BuildGraph();
            Assert.That(graph.EntranceCount, Is.EqualTo(1));
            Assert.That(graph.GetEntrance(0), Is.EqualTo(0));
        }

        [Test]
        public void SetLink_Twice_OnlyChangesWidth()
        {
            _network.SetLink(2, 1, 4f);
            Assert.That(_network.LinkCount, Is.EqualTo(5));
            Assert.That(_network.BuildGraph().GetWidth(1, 2), Is.EqualTo(4f));
        }

        [Test]
        public void RemoveNode_KeepsOtherPathsCorrect()
        {
            _network.RemoveNode(1);
            var route = new List<int>();
            _network.BuildGraph().TryFindRoute(0, 1, route);
            Assert.That(_network.LinkCount, Is.EqualTo(3));
            Assert.That(route, Is.EqualTo(new[] { 0, 2, 3, 1 }));
        }
    }
}
