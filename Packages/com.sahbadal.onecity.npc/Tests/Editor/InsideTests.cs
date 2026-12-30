using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class InsideTests
    {
        private const float FrameTime = 1f / 36f;

        private readonly List<Object> _created = new List<Object>();
        private PathGraph _graph;
        private int[] _placeNodes;
        private Place _shop;
        private PlaceType _type;

        // A street of 40 m with a shop beside the middle of it.
        [SetUp]
        public void SetUp()
        {
            var item = Keep(new GameObject("Network"));
            var network = item.AddComponent<PathNetwork>();
            network.AddNode(Vector3.zero, true);
            network.AddNode(new Vector3(40f, 0f, 0f), true);
            network.SetLink(0, 1, 3f);

            _type = Keep(ScriptableObject.CreateInstance<PlaceType>());
            var data = new SerializedObject(_type);
            data.FindProperty("_insideRoom").intValue = 4;
            data.FindProperty("_insideShare").floatValue = 1f;
            data.FindProperty("_minInsideSeconds").floatValue = 10f;
            data.FindProperty("_maxInsideSeconds").floatValue = 12f;
            data.FindProperty("_minSeconds").floatValue = 3f;
            data.FindProperty("_maxSeconds").floatValue = 4f;
            data.ApplyModifiedPropertiesWithoutUndo();

            GameObject shop = Keep(new GameObject("Shop"));
            shop.transform.position = new Vector3(20f, 0f, 3f);
            shop.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, -1f));
            _shop = shop.AddComponent<Place>();
            _shop.Set(_type, 1);
            _graph = network.BuildGraph(new List<Vector3> { shop.transform.position }, 8f, out _placeNodes);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _created)
                Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void ClosedShop_HidesVisitorsForAWhile()
        {
            PedestrianSimulation simulation = Create(1);
            Assert.That(RunUntil(simulation, 120f, () => simulation[0].IsInside), Is.True);
            Assert.That(simulation[0].IsIndoors, Is.True);
            Run(simulation, 14f);
            Assert.That(simulation[0].IsInside, Is.False);
        }

        [Test]
        public void OpenShop_VisitorsWalkToTheCounterAndLeaveThroughTheDoor()
        {
            AddInside();
            PedestrianSimulation simulation = Create(1);
            Assert.That(RunUntil(simulation, 120f, () => simulation[0].IsIndoors), Is.True);
            Assert.That(simulation[0].IsInside, Is.False);
            // The street is at z = 0 and the back of the shop at z = 9.
            Assert.That(RunUntil(simulation, 40f, () => simulation[0].Position.z > 6f), Is.True);
            Vector3 last = simulation[0].Position;
            Assert.That(RunUntil(simulation, 120f, () =>
            {
                if (simulation[0].IsIndoors)
                    last = simulation[0].Position;
                return !simulation[0].IsIndoors;
            }), Is.True);
            Assert.That(Vector3.Distance(last, new Vector3(20f, 0f, 3f)), Is.LessThan(0.5f));
        }

        [Test]
        public void OpenShop_NoMoreVisitorsThanThereIsRoomFor()
        {
            AddInside();
            PedestrianSimulation simulation = Create(20);
            for (int second = 0; second < 240; second++)
            {
                Run(simulation, 1f);
                int inside = 0;
                for (int i = 0; i < simulation.Count; i++)
                    inside += simulation[i].IsIndoors ? 1 : 0;
                Assert.That(inside, Is.LessThan(5));
            }
        }

        [Test]
        public void SomeoneInside_GoesHomeThroughTheDoorAndIgnoresDangerOutside()
        {
            AddInside();
            PedestrianSimulation simulation = Create(1);
            RunUntil(simulation, 160f, () => simulation[0].Position.z > 6f);
            simulation.AddDanger(new Vector3(20f, 0f, 0f), 30f, 1f);
            Run(simulation, 1.5f);
            Assert.That(simulation[0].IsFleeing, Is.False);

            simulation.Leave(0);
            Vector3 last = simulation[0].Position;
            float longestStep = 0f;
            bool isOut = RunUntil(simulation, 60f, () =>
            {
                longestStep = Mathf.Max(longestStep, Vector3.Distance(last, simulation[0].Position));
                last = simulation[0].Position;
                return !simulation[0].IsIndoors;
            });
            Assert.That(isOut, Is.True);
            Assert.That(longestStep, Is.LessThan(0.2f));
            Assert.That(simulation[0].Position.z, Is.LessThan(3.6f));
        }

        private void AddInside()
        {
            var inside = _shop.gameObject.AddComponent<PlaceInside>();
            inside.Way.AddRange(new[] { Vector3.zero, new Vector3(0f, 0f, -2f), new Vector3(2f, 0f, -4f) });
            inside.Stops.Add(new PlaceInside.Stop { Kind = InsideStopKind.Look, Position = new Vector3(1f, 0f, -5f), Turn = 180f });
            inside.Stops.Add(new PlaceInside.Stop { Kind = InsideStopKind.Look, Position = new Vector3(3f, 0f, -5f), Turn = 180f });
            inside.Stops.Add(new PlaceInside.Stop { Kind = InsideStopKind.Pay, Position = new Vector3(2f, 0f, -1.5f), Turn = 0f });
        }

        private PedestrianSimulation Create(int people)
        {
            var simulation = new PedestrianSimulation(_graph, WalkingSide.Left, 1.2f, 1.4f, 0.25f, 5) { VisitChance = 1f };
            simulation.SetPlaces(new[] { _shop }, _placeNodes);
            for (int i = 0; i < people; i++)
                simulation.TryAddAlongPath(i % 2);
            return simulation;
        }

        private T Keep<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }

        private static void Run(PedestrianSimulation simulation, float seconds) => RunUntil(simulation, seconds, () => false);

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
    }
}
