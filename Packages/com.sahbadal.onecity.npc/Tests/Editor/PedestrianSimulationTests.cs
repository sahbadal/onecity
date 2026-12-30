using NUnit.Framework;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class PedestrianSimulationTests
    {
        private const float FrameTime = 1f / 72f;
        private const float Radius = 0.25f;
        private const float PathWidth = 3f;
        private const float BlockSize = 15f;
        private const int GridSize = 4;

        private PedestrianSimulation _simulation;

        [SetUp]
        public void SetUp() =>
            _simulation = new PedestrianSimulation(CreateStreetGrid(), WalkingSide.Left, 1f, 1.6f, Radius, 3);

        [Test]
        public void Crowd_StaysOnFootpathsAndKeepsMoving()
        {
            AddPeople(80);
            float walked = 0f;

            for (int frame = 0; frame < 72 * 30; frame++)
            {
                _simulation.Step(FrameTime);
                for (int i = 0; i < _simulation.Count; i++)
                {
                    walked += _simulation[i].Speed * FrameTime;
                    Assert.That(DistanceFromStreet(_simulation[i].Position), Is.LessThan(PathWidth * 0.5f));
                }
            }

            Assert.That(walked / 80f / 30f, Is.GreaterThan(0.8f), "Average speed is too low; people are getting stuck.");
        }

        [Test]
        public void Crowd_RarelyOverlaps()
        {
            AddPeople(80);
            int checks = 0;
            int overlaps = 0;

            for (int frame = 0; frame < 72 * 30; frame++)
            {
                _simulation.Step(FrameTime);
                if (frame < 72 || frame % 36 != 0)
                    continue;

                for (int i = 0; i < _simulation.Count; i++)
                {
                    checks++;
                    for (int j = i + 1; j < _simulation.Count; j++)
                    {
                        if (Vector3.Distance(_simulation[i].Position, _simulation[j].Position) < Radius * 1.6f)
                            overlaps++;
                    }
                }
            }

            Assert.That(overlaps, Is.LessThan(checks / 100));
        }

        [Test]
        public void Obstacle_IsWalkedAround()
        {
            AddPeople(60);
            var player = new Vector3(BlockSize * 0.5f, 0f, BlockSize);
            _simulation.AddObstacle(player, 0.35f);

            for (int frame = 0; frame < 72 * 30; frame++)
            {
                _simulation.Step(FrameTime);
                if (frame < 72)
                    continue;
                for (int i = 0; i < _simulation.Count; i++)
                    Assert.That(Vector3.Distance(_simulation[i].Position, player), Is.GreaterThan(0.45f));
            }
        }

        [Test]
        public void Movement_IsNeverJerky()
        {
            AddPeople(120);
            var velocity = new Vector3[_simulation.Count];
            int sudden = 0;
            for (int frame = 0; frame < 72 * 30; frame++)
            {
                _simulation.Step(FrameTime);
                for (int i = 0; i < _simulation.Count; i++)
                {
                    float change = (_simulation[i].Velocity - velocity[i]).magnitude;
                    velocity[i] = _simulation[i].Velocity;
                    if (frame == 0)
                        continue;
                    // Only touching someone stops a person faster than usual.
                    Assert.That(change, Is.LessThan(0.4f));
                    sudden += change > 0.08f ? 1 : 0;
                }
            }
            Assert.That(sudden / (72f * 30f * _simulation.Count), Is.LessThan(0.002f));
        }

        [Test]
        public void NobodyStandsStillForLong()
        {
            AddPeople(120);
            var still = new float[_simulation.Count];
            for (int frame = 0; frame < 72 * 60; frame++)
            {
                _simulation.Step(FrameTime);
                for (int i = 0; i < _simulation.Count; i++)
                {
                    still[i] = _simulation[i].Speed < 0.1f ? still[i] + FrameTime : 0f;
                    Assert.That(still[i], Is.LessThan(8f));
                }
            }
        }

        [Test]
        public void Leave_EndsAtAnEntrance()
        {
            _simulation.TryAddAtNode(GridSize * GridSize - 1);
            _simulation.Leave(0);

            for (int frame = 0; frame < 72 * 120 && !_simulation[0].HasLeft; frame++)
                _simulation.Step(FrameTime);

            Assert.That(_simulation[0].HasLeft, Is.True);
            Assert.That(Vector3.Distance(_simulation[0].Position, Vector3.zero), Is.LessThan(PathWidth));
        }

        [Test]
        public void RemoveAt_KeepsCountsCorrect()
        {
            AddPeople(3);
            _simulation.Leave(0);
            _simulation.Leave(2);
            _simulation.RemoveAt(0);

            Assert.That(_simulation.Count, Is.EqualTo(2));
            Assert.That(_simulation.LeavingCount, Is.EqualTo(1));
            Assert.That(_simulation[0].IsLeaving, Is.True);
        }

        private void AddPeople(int count)
        {
            for (int i = 0; i < count; i++)
                _simulation.TryAddAlongPath(i % (GridSize * GridSize));
        }

        // The only entrance is node 0, at the origin.
        private static PathGraph CreateStreetGrid()
        {
            var positions = new Vector3[GridSize * GridSize];
            var links = new System.Collections.Generic.List<PathNetwork.Link>();
            for (int i = 0; i < positions.Length; i++)
            {
                int x = i % GridSize;
                int z = i / GridSize;
                positions[i] = new Vector3(x * BlockSize, 0f, z * BlockSize);
                if (x + 1 < GridSize)
                    links.Add(new PathNetwork.Link { A = i, B = i + 1, Width = PathWidth });
                if (z + 1 < GridSize)
                    links.Add(new PathNetwork.Link { A = i, B = i + GridSize, Width = PathWidth });
            }

            var entrances = new bool[positions.Length];
            entrances[0] = true;
            return new PathGraph(positions, entrances, links);
        }

        private static float DistanceFromStreet(Vector3 position)
        {
            float x = Mathf.Abs(position.x - Mathf.Round(position.x / BlockSize) * BlockSize);
            float z = Mathf.Abs(position.z - Mathf.Round(position.z / BlockSize) * BlockSize);
            return Mathf.Min(x, z);
        }
    }
}
