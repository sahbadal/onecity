using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class DailyLifeTests
    {
        private const float FrameTime = 1f / 72f;

        private readonly List<Object> _created = new List<Object>();
        private PathNetwork _network;
        private PlaceType _type;
        private PedestrianSimulation _simulation;
        private Resident _worker;

        // One straight footpath, 40 m long. Homes at both ends, a stall at the middle, open from 9 to 17.
        [SetUp]
        public void SetUp()
        {
            _network = CreateObject("Network").AddComponent<PathNetwork>();
            _network.SetLink(_network.AddNode(Vector3.zero, true), _network.AddNode(new Vector3(40f, 0f, 0f), true), 3f);
            CreateStall(false);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _created)
                Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void Stall_OpensWhenItsWorkerArrives()
        {
            _simulation.Hour = 10f;
            Assert.That(_simulation.IsOpen(0), Is.False);

            _simulation.TryAddAtNode(0, _worker);
            Assert.That(RunUntil(60f, () => _simulation[0].Activity == PedestrianActivity.Working), Is.True);
            Assert.That(_simulation.IsOpen(0), Is.True);
        }

        [Test]
        public void Worker_StopsAfterHoursAndGoesHome()
        {
            _simulation.Hour = 16f;
            _simulation.TryAddAtWork(_worker);
            Assert.That(_simulation[0].Activity, Is.EqualTo(PedestrianActivity.Working));

            _simulation.Hour = 18f;
            _simulation.Step(FrameTime);
            Assert.That(_simulation[0].IsOnDuty, Is.False);
            Assert.That(_simulation.IsOpen(0), Is.False);

            _simulation.Leave(0);
            Assert.That(RunUntil(90f, () => _simulation[0].HasLeft), Is.True);
            Assert.That(_simulation[0].Position.x, Is.LessThan(3f));
        }

        [Test]
        public void RemovedWorker_ClosesTheStallAndIsAtHome()
        {
            _simulation.Hour = 12f;
            _simulation.TryAddAtWork(_worker);
            Assert.That(_worker.IsOutside, Is.True);

            _simulation.RemoveAt(0);
            Assert.That(_worker.IsOutside, Is.False);
            Assert.That(_simulation.IsOpen(0), Is.False);
        }

        [Test]
        public void Worker_LeavesHomeEarlierWhenTheDayIsShort()
        {
            _simulation.Hour = 8.5f;
            _simulation.CityHoursPerSecond = 0f;
            Assert.That(_simulation.ShouldWork(_worker), Is.False);
            _simulation.CityHoursPerSecond = 1f / 30f;
            Assert.That(_simulation.ShouldWork(_worker), Is.True);
        }

        [Test]
        public void IndoorWorker_IsHiddenAndInNobodysWay()
        {
            CreateStall(true);
            _simulation.Hour = 12f;
            _simulation.TryAddAtWork(_worker);
            _simulation.Step(FrameTime);
            Assert.That(_simulation[0].IsInside, Is.True);

            _simulation.Hour = 18f;
            _simulation.Step(FrameTime);
            Assert.That(_simulation[0].IsInside, Is.False);
        }

        [Test]
        public void Roster_CreatesWorkersAndFreePeopleWhoKeepTheirDetails()
        {
            var settings = ScriptableObject.CreateInstance<PedestrianSettings>();
            _created.Add(settings);
            Place place = CreatePlace();
            PathGraph graph = _network.BuildGraph(new[] { place.transform.position }, 8f, out int[] nodes);
            var roster = new Roster(graph, new[] { place }, nodes, settings, new MindModel[0], 4, new System.Random(1));

            Assert.That(roster.WorkerCount, Is.EqualTo(2));
            Assert.That(roster[0].JobName, Is.EqualTo("Stall"));
            Assert.That(roster[0].Home, Is.GreaterThan(-1));
            Assert.That(roster[0].WorkStart, Is.LessThan(9f));

            for (int i = 0; i < 50; i++)
            {
                Resident free = roster.PickFree(12f, resident => resident.HasJob);
                Assert.That(free.HasJob, Is.False);
                Assert.That(free.IsAwake(12f), Is.True);
            }
            Assert.That(roster.PickFree(4f, resident => resident.HasJob), Is.Not.Null);
        }

        private void CreateStall(bool workInside)
        {
            _type = ScriptableObject.CreateInstance<PlaceType>();
            _created.Add(_type);
            var data = new SerializedObject(_type);
            data.FindProperty("_openHour").floatValue = 9f;
            data.FindProperty("_closeHour").floatValue = 17f;
            data.FindProperty("_workers").intValue = 2;
            data.FindProperty("_workInside").boolValue = workInside;
            data.ApplyModifiedPropertiesWithoutUndo();

            Place place = CreatePlace();
            PathGraph graph = _network.BuildGraph(new[] { place.transform.position }, 8f, out int[] nodes);
            _simulation = new PedestrianSimulation(graph, WalkingSide.Left, 1f, 1.5f, 0.25f, 1);
            _simulation.SetPlaces(new[] { place }, nodes);
            _worker = new Resident { Job = 0, Home = 0, WorkStart = 9f, WorkEnd = 17f, Commute = 28f };
            _simulation.AddStaff(_worker);
        }

        private Place CreatePlace()
        {
            var place = CreateObject("Stall").AddComponent<Place>();
            place.name = "Stall";
            place.transform.SetPositionAndRotation(new Vector3(20f, 0f, 2f), Quaternion.LookRotation(new Vector3(0f, 0f, -1f)));
            place.Set(_type, 1);
            return place;
        }

        private GameObject CreateObject(string objectName)
        {
            var gameObject = new GameObject(objectName);
            _created.Add(gameObject);
            return gameObject;
        }

        private bool RunUntil(float seconds, System.Func<bool> isDone)
        {
            for (float time = 0f; time < seconds; time += FrameTime)
            {
                _simulation.Step(FrameTime);
                if (isDone())
                    return true;
            }
            return false;
        }
    }
}
