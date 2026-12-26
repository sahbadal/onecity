using System;
using NUnit.Framework;
using OneCity.Core.Editor;
using UnityEngine;

namespace OneCity.Core.Tests
{
    public class HandEditTests
    {
        private GameObject _object;
        private PathNetwork _network;

        [SetUp]
        public void SetUp()
        {
            _object = new GameObject("Network");
            _network = _object.AddComponent<PathNetwork>();
            Regenerate();
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_object);

        [Test]
        public void Regenerate_WithoutEdits_ChangesNothing()
        {
            Regenerate();
            Assert.That(_network.NodeCount, Is.EqualTo(4));
            Assert.That(_network.LinkCount, Is.EqualTo(3));
        }

        [Test]
        public void MovedNode_StaysWhereItWasPut()
        {
            _network.SetPosition(1, new Vector3(10f, 0f, 4f));
            Regenerate();
            Regenerate();
            Assert.That(_network.NodeCount, Is.EqualTo(4));
            Assert.That(_network.GetPosition(1).z, Is.EqualTo(4f));
        }

        [Test]
        public void AddedNodeAndPath_AreKept()
        {
            int added = _network.AddNode(new Vector3(10f, 0f, 20f), true);
            _network.SetLink(1, added, 2f);
            Regenerate();
            Assert.That(_network.NodeCount, Is.EqualTo(5));
            Assert.That(_network.FindLink(1, 4), Is.GreaterThan(-1));
            Assert.That(_network.IsEntrance(4), Is.True);
        }

        [Test]
        public void RemovedNodeAndPath_DoNotComeBack()
        {
            _network.RemoveLink(_network.FindLink(0, 1));
            _network.RemoveNode(3);
            Regenerate();
            Assert.That(_network.NodeCount, Is.EqualTo(3));
            Assert.That(_network.FindLink(0, 1), Is.EqualTo(-1));
            Assert.That(_network.FindLink(1, 2), Is.GreaterThan(-1));
        }

        [Test]
        public void PathRemovedThenAddedAgain_IsKept()
        {
            _network.RemoveLink(_network.FindLink(0, 1));
            _network.SetLink(0, 1, 2f);
            Regenerate();
            Assert.That(_network.FindLink(0, 1), Is.GreaterThan(-1));
        }

        [Test]
        public void ChangedWidth_IsKept()
        {
            _network.SetLink(1, 2, 7f);
            Regenerate();
            Assert.That(_network.GetLink(_network.FindLink(1, 2)).Width, Is.EqualTo(7f));
        }

        [Test]
        public void Join_ConnectsSeparateParts()
        {
            int a = _network.AddNode(new Vector3(0f, 0f, 50f));
            int b = _network.AddNode(new Vector3(9f, 0f, 50f));
            _network.SetLink(a, b, 3f);
            _network.AddNode(new Vector3(90f, 0f, 0f));

            PathPartJoiner.Join(_network, 3f);

            Assert.That(_network.BuildGraph().ComponentCount, Is.EqualTo(1));
            Assert.That(_network.LinkCount, Is.EqualTo(6));
        }

        // 0 --- 1 --- 2 --- 3, ten metres apart.
        private void Regenerate()
        {
            var nodes = new PathNetwork.Node[4];
            for (int i = 0; i < nodes.Length; i++)
                nodes[i].LocalPosition = new Vector3(i * 10f, 0f, 0f);
            var links = new PathNetwork.Link[3];
            for (int i = 0; i < links.Length; i++)
                links[i] = new PathNetwork.Link { A = i, B = i + 1, Width = 3f };
            _network.ReplaceGenerated(nodes, links, Array.Empty<PathNetwork.Obstacle>());
        }
    }
}
