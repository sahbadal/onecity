using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using OneCity.Npc.Editor;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class PlaceTests
    {
        private const float FrameTime = 1f / 72f;

        private readonly List<Object> _created = new List<Object>();
        private PathNetwork _network;
        private PlaceType _type;

        // One straight footpath, 40 m long. The place stands beside its middle.
        [SetUp]
        public void SetUp()
        {
            _network = CreateObject("Network").AddComponent<PathNetwork>();
            int a = _network.AddNode(new Vector3(0f, 0f, 0f), true);
            int b = _network.AddNode(new Vector3(40f, 0f, 0f), true);
            _network.SetLink(a, b, 3f);
            _type = ScriptableObject.CreateInstance<PlaceType>();
            _created.Add(_type);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _created)
                Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void People_UseThePlaceAndThenLeaveIt()
        {
            SetType(seconds: 3f, queue: 2);
            PedestrianSimulation simulation = CreateSimulation(CreatePlace(1), 1);

            Assert.That(RunUntil(simulation, 60f, () => simulation[0].Activity == PedestrianActivity.UsingPlace), Is.True);
            Assert.That(Vector3.Distance(simulation[0].Position, new Vector3(20f, 0f, 1.5f)), Is.LessThan(0.1f));
            Assert.That(RunUntil(simulation, 5f, () => simulation[0].Activity == PedestrianActivity.Walking), Is.True);
        }

        [Test]
        public void Queue_ServesOneAtATimeAndNeverOverfills()
        {
            SetType(seconds: 2f, queue: 3);
            PedestrianSimulation simulation = CreateSimulation(CreatePlace(1), 12);
            int longestQueue = 0;
            int mostUsers = 0;

            for (int frame = 0; frame < 72 * 120; frame++)
            {
                simulation.Step(FrameTime);
                int users = Count(simulation, PedestrianActivity.UsingPlace) + Count(simulation, PedestrianActivity.GoingToSpot);
                mostUsers = Mathf.Max(mostUsers, users);
                longestQueue = Mathf.Max(longestQueue, Count(simulation, PedestrianActivity.Waiting) + users);
            }

            Assert.That(mostUsers, Is.EqualTo(1));
            Assert.That(longestQueue, Is.GreaterThan(1));
            Assert.That(longestQueue, Is.LessThan(5));
        }

        [Test]
        public void ClosedPlace_IsNotUsed()
        {
            SetType(seconds: 2f, queue: 3, open: 9f, close: 17f);
            PedestrianSimulation simulation = CreateSimulation(CreatePlace(1), 10);
            simulation.Hour = 20f;
            Assert.That(RunUntil(simulation, 60f, () => Count(simulation, PedestrianActivity.Walking) < 10), Is.False);
        }

        [Test]
        public void RemovingPeople_FreesTheirPlace()
        {
            SetType(seconds: 1000f, queue: 0);
            PedestrianSimulation simulation = CreateSimulation(CreatePlace(1), 1);
            Assert.That(RunUntil(simulation, 60f, () => simulation[0].Activity == PedestrianActivity.UsingPlace), Is.True);

            simulation.RemoveAt(0);
            simulation.TryAddAtNode(0);
            Assert.That(RunUntil(simulation, 90f, () => simulation[0].Activity == PedestrianActivity.UsingPlace), Is.True);
        }

        [Test]
        public void Leave_WhileUsingAPlace_WalksToAnEntrance()
        {
            SetType(seconds: 1000f, queue: 0);
            PedestrianSimulation simulation = CreateSimulation(CreatePlace(1), 1);
            RunUntil(simulation, 60f, () => simulation[0].Activity == PedestrianActivity.UsingPlace);
            simulation.Leave(0);
            Assert.That(RunUntil(simulation, 60f, () => simulation[0].HasLeft), Is.True);
        }

        [Test]
        public void OpeningHours_CanPassMidnight()
        {
            SetType(seconds: 1f, queue: 0, open: 20f, close: 3f);
            Assert.That(_type.IsOpen(23f), Is.True);
            Assert.That(_type.IsOpen(2f), Is.True);
            Assert.That(_type.IsOpen(12f), Is.False);
        }

        [Test]
        public void CrowdedNodes_ArePickedMoreOften()
        {
            var simulation = new PedestrianSimulation(_network.BuildGraph(), WalkingSide.Left, 1f, 1.5f, 0.25f, 1);
            simulation.SetCrowd(1, 4f);
            int picked = 0;
            for (int i = 0; i < 1000; i++)
                picked += simulation.PickNode();
            Assert.That(picked, Is.GreaterThan(700));
            Assert.That(picked, Is.LessThan(900));
        }

        [Test]
        public void Bench_FacesTheFootpathWithItsLongSide()
        {
            SetType(seconds: 1f, queue: 0, isSeat: true, maxSpots: 3);
            var bench = new Bounds(new Vector3(0f, 0.25f, 0f), new Vector3(2f, 0.5f, 0.5f));
            PlaceLayout layout = PlaceLayout.Create(bench, new Vector3(10f, 0f, 2f), 0f, new Vector3(13f, 0f, 0f), _type);

            Assert.That(layout.Forward.z, Is.EqualTo(-1f).Within(0.01f));
            Assert.That(layout.Position.x, Is.EqualTo(10f).Within(0.01f));
            Assert.That(layout.Spots, Is.EqualTo(3));
        }

        [Test]
        public void Shop_IsUsedAtTheWallNearestToTheFootpath()
        {
            SetType(seconds: 1f, queue: 0, maxSpots: 2);
            var shop = new Bounds(new Vector3(0f, 3f, 0f), new Vector3(10f, 6f, 20f));
            PlaceLayout layout = PlaceLayout.Create(shop, Vector3.zero, 0f, new Vector3(7f, 0f, 4f), _type);

            Assert.That(layout.Position.x, Is.EqualTo(5f).Within(0.01f));
            Assert.That(layout.Position.z, Is.EqualTo(4f).Within(0.01f));
            Assert.That(layout.Forward.x, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void NameMatcher_MatchesWholeWords()
        {
            const string words = "shop, bus stop";
            Assert.That(NameMatcher.Matches("Shop_01", words), Is.True);
            Assert.That(NameMatcher.Matches("CoffeeShop (3)", words), Is.True);
            Assert.That(NameMatcher.Matches("shops", words), Is.True);
            Assert.That(NameMatcher.Matches("SM_Bus Stop_A", words), Is.True);
            Assert.That(NameMatcher.Matches("Workshop", words), Is.False);
            Assert.That(NameMatcher.Matches("Shopping", words), Is.False);
        }

        private GameObject CreateObject(string objectName)
        {
            var gameObject = new GameObject(objectName);
            _created.Add(gameObject);
            return gameObject;
        }

        // Faces the footpath from 2.1 m away, so people stand 1.5 m from the middle of the path.
        private Place CreatePlace(int spots)
        {
            GameObject gameObject = CreateObject("Place");
            gameObject.transform.SetPositionAndRotation(new Vector3(20f, 0f, 2.1f), Quaternion.LookRotation(new Vector3(0f, 0f, -1f)));
            var place = gameObject.AddComponent<Place>();
            place.Set(_type, spots);
            return place;
        }

        private PedestrianSimulation CreateSimulation(Place place, int people)
        {
            PathGraph graph = _network.BuildGraph(new[] { place.transform.position }, 8f, out int[] nodes);
            var simulation = new PedestrianSimulation(graph, WalkingSide.Left, 1f, 1.5f, 0.25f, 1) { VisitChance = 1f };
            simulation.SetPlaces(new[] { place }, nodes);
            for (int i = 0; i < people; i++)
                simulation.TryAddAtNode(i % 2);
            return simulation;
        }

        private void SetType(float seconds, int queue, float open = 0f, float close = 0f, bool isSeat = false, int maxSpots = 1)
        {
            var data = new SerializedObject(_type);
            data.FindProperty("_minSeconds").floatValue = seconds;
            data.FindProperty("_maxSeconds").floatValue = seconds;
            data.FindProperty("_queueLength").intValue = queue;
            data.FindProperty("_openHour").floatValue = open;
            data.FindProperty("_closeHour").floatValue = close;
            data.FindProperty("_isSeat").boolValue = isSeat;
            data.FindProperty("_maxSpots").intValue = maxSpots;
            data.FindProperty("_distance").floatValue = 0.6f;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static bool RunUntil(PedestrianSimulation simulation, float seconds, System.Func<bool> isDone)
        {
            for (float time = 0f; time < seconds; time += FrameTime)
            {
                simulation.Step(FrameTime);
                if (isDone())
                    return true;
            }
            return false;
        }

        private static int Count(PedestrianSimulation simulation, PedestrianActivity activity)
        {
            int count = 0;
            for (int i = 0; i < simulation.Count; i++)
            {
                if (simulation[i].Activity == activity)
                    count++;
            }
            return count;
        }
    }
}
