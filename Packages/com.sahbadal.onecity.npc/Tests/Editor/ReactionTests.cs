using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class ReactionTests
    {
        private const float FrameTime = 1f / 72f;
        private const float BlockSize = 20f;
        private const int GridSize = 4;

        private PedestrianSimulation _simulation;

        [SetUp]
        public void SetUp() =>
            _simulation = new PedestrianSimulation(CreateStreetGrid(false), WalkingSide.Left, 1f, 1.6f, 0.25f, 5);

        [Test]
        public void PeopleWhoMeet_TalkInGroupsAndThenWalkOn()
        {
            _simulation.Talkativeness = 1f;
            _simulation.MinTalkSeconds = 6f;
            _simulation.MaxTalkSeconds = 10f;
            AddPeople(80);

            int mostTalking = 0;
            var talkTime = new float[_simulation.Count];
            for (int frame = 0; frame < 72 * 90; frame++)
            {
                _simulation.Step(FrameTime);
                int talking = 0;
                for (int i = 0; i < _simulation.Count; i++)
                {
                    bool isTalking = _simulation[i].Activity == PedestrianActivity.Talking;
                    talkTime[i] = isTalking ? talkTime[i] + FrameTime : 0f;
                    Assert.That(talkTime[i], Is.LessThan(11f));
                    if (isTalking)
                        talking++;
                }
                mostTalking = Mathf.Max(mostTalking, talking);
            }
            Assert.That(mostTalking, Is.GreaterThan(5));
        }

        [Test]
        public void NobodyTalksOnACrossing()
        {
            _simulation = new PedestrianSimulation(CreateStreetGrid(true), WalkingSide.Left, 1f, 1.6f, 0.25f, 5) { Talkativeness = 1f };
            AddPeople(60);
            for (int frame = 0; frame < 72 * 40; frame++)
            {
                _simulation.Step(FrameTime);
                Assert.That(Count(PedestrianActivity.Talking), Is.Zero);
            }
        }

        [Test]
        public void Danger_MakesPeopleRunAway()
        {
            _simulation.BraveShare = 0f;
            AddPeople(160);
            Vector3 danger = new Vector3(BlockSize, 0f, BlockSize);
            Run(5f);
            int before = CountNear(danger, 10f);
            _simulation.AddDanger(danger, 18f, 10f);
            Run(1.5f);

            bool isRunning = false;
            for (int i = 0; i < _simulation.Count; i++)
                isRunning |= _simulation[i].IsFleeing && _simulation[i].Speed > 2f;
            Assert.That(isRunning, Is.True);

            Run(6f);
            Assert.That(before, Is.GreaterThan(5));
            Assert.That(CountNear(danger, 10f), Is.LessThan(before / 2));
        }

        [Test]
        public void AfterDanger_LifeGoesOn()
        {
            AddPeople(60);
            _simulation.AddDanger(new Vector3(BlockSize, 0f, BlockSize), 20f, 2f);
            Run(60f);
            for (int i = 0; i < _simulation.Count; i++)
            {
                Assert.That(_simulation[i].IsFleeing, Is.False);
                Assert.That(_simulation[i].Activity, Is.EqualTo(PedestrianActivity.Walking));
            }
        }

        [Test]
        public void BravePeople_WatchTheDanger()
        {
            _simulation.BraveShare = 1f;
            AddPeople(60);
            Vector3 danger = new Vector3(BlockSize, 0f, BlockSize);
            _simulation.AddDanger(danger, 25f, 2f);
            Run(5f);

            int watching = 0;
            for (int i = 0; i < _simulation.Count; i++)
            {
                // Those still stepping aside do not look yet.
                if (_simulation[i].Activity != PedestrianActivity.Watching || _simulation[i].Speed > 0.05f)
                    continue;
                watching++;
                Vector3 toDanger = (danger - _simulation[i].Position).normalized;
                Assert.That(Vector3.Dot(_simulation[i].Forward, toDanger), Is.GreaterThan(0.5f));
            }
            Assert.That(watching, Is.GreaterThan(3));
        }

        [Test]
        public void LeavingWhileTalking_FreesTheOthers()
        {
            _simulation.Talkativeness = 1f;
            AddPeople(80);
            int talker = -1;
            for (int frame = 0; frame < 72 * 60 && talker < 0; frame++)
            {
                _simulation.Step(FrameTime);
                talker = FindTalker();
            }
            Assert.That(talker, Is.GreaterThan(-1));

            while ((talker = FindTalker()) >= 0)
                _simulation.RemoveAt(talker);
            Run(5f);
            Assert.That(_simulation.Count, Is.GreaterThan(0));
        }

        private int FindTalker()
        {
            for (int i = 0; i < _simulation.Count; i++)
            {
                if (_simulation[i].Activity == PedestrianActivity.Talking)
                    return i;
            }
            return -1;
        }

        private void Run(float seconds)
        {
            for (float time = 0f; time < seconds; time += FrameTime)
                _simulation.Step(FrameTime);
        }

        private int Count(PedestrianActivity activity)
        {
            int count = 0;
            for (int i = 0; i < _simulation.Count; i++)
            {
                if (_simulation[i].Activity == activity)
                    count++;
            }
            return count;
        }

        private int CountNear(Vector3 position, float distance)
        {
            int count = 0;
            for (int i = 0; i < _simulation.Count; i++)
            {
                if (Vector3.Distance(_simulation[i].Position, position) < distance)
                    count++;
            }
            return count;
        }

        private void AddPeople(int count)
        {
            for (int i = 0; i < count; i++)
                _simulation.TryAddAlongPath(i % (GridSize * GridSize));
        }

        private static PathGraph CreateStreetGrid(bool isCrossing)
        {
            var positions = new Vector3[GridSize * GridSize];
            var links = new List<PathNetwork.Link>();
            for (int i = 0; i < positions.Length; i++)
            {
                int x = i % GridSize;
                int z = i / GridSize;
                positions[i] = new Vector3(x * BlockSize, 0f, z * BlockSize);
                if (x + 1 < GridSize)
                    links.Add(new PathNetwork.Link { A = i, B = i + 1, Width = 3f, IsCrossing = isCrossing });
                if (z + 1 < GridSize)
                    links.Add(new PathNetwork.Link { A = i, B = i + GridSize, Width = 3f, IsCrossing = isCrossing });
            }
            return new PathGraph(positions, new bool[positions.Length], links);
        }
    }
}
