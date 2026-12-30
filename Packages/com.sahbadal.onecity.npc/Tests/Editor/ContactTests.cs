using NUnit.Framework;
using OneCity.Core;
using OneCity.Npc.Editor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class ContactTests
    {
        private const float FrameTime = 1f / 72f;

        private GameObject _item;
        private PedestrianSimulation _simulation;

        [SetUp]
        public void SetUp()
        {
            _item = new GameObject("Street");
            var network = _item.AddComponent<PathNetwork>();
            network.AddNode(Vector3.zero, true);
            network.AddNode(new Vector3(0f, 0f, 60f), true);
            network.SetLink(0, 1, 3f);
            _simulation = new PedestrianSimulation(network.BuildGraph(), WalkingSide.Left, 1.2f, 1.2f, 0.25f, 5);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_item);

        [Test]
        public void PlayerWhoRunsIntoSomeone_IsNoticedAndMakesThemAngrierEachTime()
        {
            _simulation.TryAddAtNode(0);
            Run(2f);
            int last = 0;
            for (int i = 0; i < 4; i++)
            {
                _simulation.Contacts.Clear();
                BumpIntoFirst();
                Assert.That(_simulation.Contacts.Count, Is.EqualTo(1));
                Assert.That(_simulation.Contacts[0].Kind == ContactKind.PlayerDidIt, Is.True);
                Assert.That(_simulation.Contacts[0].Count, Is.EqualTo(last + 1));
                last = _simulation.Contacts[0].Count;
                Run(3f);
            }
        }

        [Test]
        public void SomeoneWhoWasBumped_StopsLooksAndWalksOn()
        {
            _simulation.TryAddAtNode(0);
            Run(2f);
            BumpIntoFirst();
            Run(1f);
            Assert.That(_simulation[0].Speed, Is.LessThan(0.05f));
            Assert.That(_simulation.TryGetLookTarget(0, out _), Is.True);
            Run(3f);
            Assert.That(_simulation[0].Speed, Is.GreaterThan(0.8f));
        }

        [Test]
        public void PlayerWhoStandsStill_IsNotTouched()
        {
            for (int i = 0; i < 6; i++)
                _simulation.TryAddAtNode(i % 2);
            var player = new Vector3(0f, 0f, 30f);
            for (int frame = 0; frame < 72 * 60; frame++)
            {
                _simulation.ClearObstacles();
                _simulation.AddObstacle(player, 0.35f, Vector3.zero, true);
                _simulation.Step(FrameTime);
                for (int i = 0; i < _simulation.Count; i++)
                    Assert.That(Vector3.Distance(_simulation[i].Position, player), Is.GreaterThan(0.45f));
            }
        }

        [Test]
        public void BusyStreet_NobodyIsInsideAnybodyElse()
        {
            for (int i = 0; i < 40; i++)
                _simulation.TryAddAlongPath(i % 2);
            Run(5f);
            int touching = 0;
            for (int second = 0; second < 90; second++)
            {
                Run(1f);
                for (int i = 0; i < _simulation.Count; i++)
                {
                    for (int k = i + 1; k < _simulation.Count; k++)
                        touching += Vector3.Distance(_simulation[i].Position, _simulation[k].Position) < 0.25f ? 1 : 0;
                }
            }
            Assert.That(touching, Is.LessThan(4));
        }

        [Test]
        public void ComplaintsGetWorse()
        {
            SpeechLines speech = StarterSpeech.Create();
            var random = new System.Random(2);
            string first = speech.Pick(SpeechLines.Bump, new System.Collections.Generic.HashSet<string> { "playerdidit", "first" }, random);
            string angry = speech.Pick(SpeechLines.Bump, new System.Collections.Generic.HashSet<string> { "playerdidit", "angry", "student", "withfriend" }, random);
            Assert.That(first != null && angry != null, Is.True);
            Assert.That(speech.Lines.Exists(line => line.Text == angry && line.When.Contains("Angry")), Is.True);
        }

        private void BumpIntoFirst()
        {
            Vector3 person = _simulation[0].Position;
            _simulation.ClearObstacles();
            _simulation.AddObstacle(person + new Vector3(0.6f, 0f, 0f), 0.35f, new Vector3(-2f, 0f, 0f), true);
            _simulation.Step(FrameTime);
            _simulation.ClearObstacles();
        }

        private void Run(float seconds)
        {
            for (float time = 0f; time < seconds; time += FrameTime)
                _simulation.Step(FrameTime);
        }
    }
}
