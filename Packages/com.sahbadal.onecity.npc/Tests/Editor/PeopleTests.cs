using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class PeopleTests
    {
        private const float FrameTime = 1f / 72f;

        private readonly List<Object> _created = new List<Object>();
        private PathNetwork _network;
        private PedestrianSimulation _simulation;

        // A block of footpaths, 60 m by 40 m.
        [SetUp]
        public void SetUp()
        {
            var item = new GameObject("Network");
            _created.Add(item);
            _network = item.AddComponent<PathNetwork>();
            int a = _network.AddNode(Vector3.zero, true);
            int b = _network.AddNode(new Vector3(60f, 0f, 0f), true);
            int c = _network.AddNode(new Vector3(60f, 0f, 40f), true);
            int d = _network.AddNode(new Vector3(0f, 0f, 40f), true);
            _network.SetLink(a, b, 4f);
            _network.SetLink(b, c, 4f);
            _network.SetLink(c, d, 4f);
            _network.SetLink(d, a, 4f);
            _simulation = new PedestrianSimulation(_network.BuildGraph(), WalkingSide.Left, 1.1f, 1.5f, 0.25f, 3);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _created)
                Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void Friends_StayTogetherAroundCorners()
        {
            _simulation.TryAddAtNode(0);
            Assert.That(_simulation.TryAddFriend(0, null), Is.True);
            Run(5f);
            for (int second = 0; second < 180; second++)
            {
                Run(1f);
                Assert.That(Vector3.Distance(_simulation[0].Position, _simulation[1].Position), Is.LessThan(5f));
            }
        }

        // Big people in a busy street. They used to stop in front of every group and lamp post.
        [Test]
        public void BusyStreet_NobodyStopsForLong()
        {
            const float size = 1.75f;
            _simulation = new PedestrianSimulation(_network.BuildGraph(), WalkingSide.Left, 1.1f * size, 1.5f * size, 0.25f * size, 3) { BodySize = size };
            for (int i = 0; i < 60; i++)
                _simulation.TryAddAlongPath(i % 4);
            Run(5f);
            int slow = 0;
            int all = 0;
            for (int second = 0; second < 120; second++)
            {
                Run(1f);
                for (int i = 0; i < _simulation.Count; i++)
                {
                    all++;
                    slow += _simulation[i].Speed < 0.4f ? 1 : 0;
                }
            }
            Assert.That(slow / (float)all, Is.LessThan(0.02f));
        }

        [Test]
        public void KindsGetTheCharactersThatSuitThem()
        {
            var characters = new List<GameObject>();
            foreach (string character in new[] { "Male_Senior", "Female_Student", "Remy" })
                characters.Add(Keep(new GameObject(character) { name = character }));
            var settings = Keep(ScriptableObject.CreateInstance<PedestrianSettings>());
            var minds = new List<MindModel>();
            foreach (string kind in new[] { "Mind_Senior", "Mind_Student" })
            {
                var mind = Keep(ScriptableObject.CreateInstance<NpcMind>());
                mind.name = kind;
                minds.Add(new MindModel(mind));
            }
            var roster = new Roster(_network.BuildGraph(), new Place[0], new int[0], settings, minds, 3, new System.Random(2), characters);
            for (int i = 0; i < 100; i++)
            {
                Assert.That(roster[i].Character == (roster[i].Kind == "Mind_Senior" ? 1 : 0), Is.False);
                Assert.That(roster[i].IsWoman, Is.EqualTo(roster[i].Character == 1));
                Assert.That(new List<string>(settings.WomenNames).Contains(roster[i].Name), Is.EqualTo(roster[i].IsWoman));
            }
        }

        private T Keep<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }

        [Test]
        public void FriendOfSomeoneWhoLeft_WalksOnAlone()
        {
            _simulation.TryAddAtNode(0);
            _simulation.TryAddFriend(0, null);
            Run(5f);
            _simulation.RemoveAt(0);
            Vector3 before = _simulation[0].Position;
            Run(10f);
            Assert.That(Vector3.Distance(_simulation[0].Position, before), Is.GreaterThan(3f));
        }

        [Test]
        public void Danger_MakesFriendsRun()
        {
            _simulation.BraveShare = 0f;
            _simulation.TryAddAtNode(0);
            _simulation.TryAddFriend(0, null);
            Run(5f);
            _simulation.AddDanger(_simulation[0].Position + Vector3.forward, 20f, 3f);
            Run(2f);
            Assert.That(_simulation[0].IsFleeing, Is.True);
            Assert.That(_simulation[1].IsFleeing, Is.True);
        }

        [Test]
        public void Guests_GoStraightToTheEvent()
        {
            var festival = ScriptableObject.CreateInstance<CrowdEvent>();
            _created.Add(festival);
            var data = new SerializedObject(festival);
            data.FindProperty("_radius").floatValue = 12f;
            data.FindProperty("_extraPeople").intValue = 5;
            data.ApplyModifiedPropertiesWithoutUndo();
            festival.Responses.Add(new CrowdEvent.Response { Behaviour = CrowdBehaviour.Gather, Share = 1f });
            var place = new Vector3(60f, 0f, 40f);
            _simulation.StartEvent(festival, place, 0f);
            Assert.That(_simulation.ExtraPeople, Is.EqualTo(5));

            for (int i = 0; i < 5; i++)
            {
                _simulation.TryAddAtNode(0);
                _simulation.Invite(_simulation.Count - 1, _simulation.FindEventWithoutGuests());
            }
            Assert.That(_simulation.FindEventWithoutGuests() == null, Is.True);
            Run(120f);
            for (int i = 0; i < _simulation.Count; i++)
                Assert.That(Vector3.Distance(_simulation[i].Position, place), Is.LessThan(20f));
        }

        private void Run(float seconds)
        {
            for (float time = 0f; time < seconds; time += FrameTime)
                _simulation.Step(FrameTime);
        }
    }
}
