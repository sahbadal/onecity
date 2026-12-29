using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class DetailPickerTests
    {
        private readonly DetailPicker _picker = new DetailPicker();
        private PedestrianSimulation _people;
        private List<Detail> _details;

        [SetUp]
        public void SetUp()
        {
            var graph = new PathGraph(new[] { Vector3.zero, new Vector3(100f, 0f, 0f) }, new bool[2],
                new[] { new PathNetwork.Link { A = 0, B = 1, Width = 6f } });
            _people = new PedestrianSimulation(graph, WalkingSide.Left, 1f, 1.5f, 0.25f, 3);
            for (int tries = 0; _people.Count < 40 && tries < 2000; tries++)
                _people.TryAddAlongPath(0);
            _details = Enumerable.Repeat(Detail.Hidden, _people.Count).ToList();
        }

        [Test]
        public void Distance_DecidesTheDetail()
        {
            Pick(new CrowdDrawing(20f, 100, 60f, 100, 15f), 0f);

            for (int i = 0; i < _people.Count; i++)
            {
                float distance = _people[i].Position.magnitude;
                Detail expected = distance <= 20f ? Detail.Full : distance <= 60f ? Detail.Low : Detail.Hidden;
                Assert.That(_details[i], Is.EqualTo(expected));
            }
        }

        [Test]
        public void Limits_KeepTheNearestPeople()
        {
            Pick(new CrowdDrawing(200f, 5, 200f, 12, 15f), 0f);

            Assert.That(_details.Count(detail => detail == Detail.Full), Is.EqualTo(5));
            Assert.That(_details.Count(detail => detail == Detail.Low), Is.EqualTo(7));
            float farthestShown = 0f;
            float nearestHidden = float.MaxValue;
            for (int i = 0; i < _people.Count; i++)
            {
                float distance = _people[i].Position.magnitude;
                if (_details[i] == Detail.Hidden)
                    nearestHidden = Mathf.Min(nearestHidden, distance);
                else
                    farthestShown = Mathf.Max(farthestShown, distance);
            }
            Assert.That(farthestShown, Is.LessThan(nearestHidden + 0.001f));
        }

        [Test]
        public void SmallMovesOfTheViewer_ChangeNothing()
        {
            var drawing = new CrowdDrawing(20f, 100, 60f, 100, 15f);
            Pick(drawing, 0f);
            Pick(drawing, -0.5f);
            var before = new List<Detail>(_details);
            for (int i = 0; i < 10; i++)
                Pick(drawing, i % 2 == 0 ? 0f : -0.5f);

            Assert.That(_details.SequenceEqual(before), Is.True);
        }

        private void Pick(CrowdDrawing drawing, float viewerX) => _picker.Pick(_people, new Vector3(viewerX, 0f, 0f), drawing, 1f, _details);
    }
}
