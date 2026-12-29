using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class CrowdEventTests
    {
        private const float FrameTime = 1f / 72f;

        private readonly List<Object> _created = new List<Object>();
        private PathNetwork _network;
        private PedestrianSimulation _simulation;

        // A straight footpath, 80 m long, in four parts.
        [SetUp]
        public void SetUp()
        {
            _network = CreateObject("Network").AddComponent<PathNetwork>();
            for (int i = 0; i <= 4; i++)
            {
                int node = _network.AddNode(new Vector3(i * 20f, 0f, 0f), i == 0 || i == 4);
                if (i > 0)
                    _network.SetLink(node - 1, node, 4f);
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _created)
                Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void Shares_DecideHowManyDoWhat()
        {
            CreatePeople(60);
            CrowdEvent rain = CreateEvent(0f, 1, Response(CrowdBehaviour.CarryOn, 75f), Response(CrowdBehaviour.StopHere, 25f));
            _simulation.StartEvent(rain, Vector3.zero, 0f);
            Run(8f);

            int stopped = Count(PedestrianActivity.Reacting);
            Assert.That(stopped, Is.GreaterThan(4));
            Assert.That(stopped, Is.LessThan(28));
            for (int i = 0; i < _simulation.Count; i++)
                Assert.That(_simulation[i].CurrentEvent == rain, Is.True);
        }

        [Test]
        public void WhenItIsOver_EverybodyWalksOn()
        {
            CreatePeople(40);
            RunningEvent running = _simulation.StartEvent(CreateEvent(0f, 1, Response(CrowdBehaviour.StopHere, 1f)), Vector3.zero, 0f);
            Run(10f);
            Assert.That(Count(PedestrianActivity.Reacting), Is.EqualTo(_simulation.Count));

            _simulation.StopEvent(running);
            Run(7f);
            Assert.That(Count(PedestrianActivity.Walking), Is.EqualTo(_simulation.Count));
            for (int i = 0; i < _simulation.Count; i++)
                Assert.That(_simulation[i].CurrentEvent == null, Is.True);
        }

        [Test]
        public void Shelter_TakesAsManyAsFitAndGivesThemBack()
        {
            CreatePeople(20, CreateShelter(ShelterKind.GoInside, 6));
            RunningEvent rain = _simulation.StartEvent(CreateEvent(0f, 1, Response(CrowdBehaviour.TakeShelter, 1f)), Vector3.zero, 0f);
            Run(90f);
            Assert.That(CountInside(), Is.EqualTo(6));

            _simulation.StopEvent(rain);
            Run(8f);
            Assert.That(CountInside(), Is.EqualTo(0));

            _simulation.StartEvent(CreateEvent(0f, 1, Response(CrowdBehaviour.TakeShelter, 1f)), Vector3.zero, 0f);
            Run(90f);
            Assert.That(CountInside(), Is.EqualTo(6));
        }

        [Test]
        public void LocalEvent_LeavesOthersAlone()
        {
            CreatePeople(40);
            _simulation.StartEvent(CreateEvent(15f, 1, Response(CrowdBehaviour.StopHere, 1f)), Vector3.zero, 4f);
            Run(2f);
            for (int i = 0; i < _simulation.Count; i++)
            {
                if (_simulation[i].Position.x > 25f)
                    Assert.That(_simulation[i].CurrentEvent == null, Is.True);
            }
            Run(15f);
            Assert.That(Count(PedestrianActivity.Reacting), Is.EqualTo(0));
        }

        [Test]
        public void ImportantEvent_ComesFirst_ThenTheOtherGoesOn()
        {
            CreatePeople(20);
            CrowdEvent rain = CreateEvent(0f, 1, Response(CrowdBehaviour.CarryOn, 1f));
            CrowdEvent blast = CreateEvent(200f, 9, Response(CrowdBehaviour.RunAway, 1f));
            _simulation.StartEvent(rain, Vector3.zero, 0f);
            Run(6f);
            _simulation.StartEvent(blast, new Vector3(40f, 0f, 0f), 2f);
            Run(4f);
            int running = 0;
            for (int i = 0; i < _simulation.Count; i++)
                running += _simulation[i].IsFleeing || _simulation[i].Activity == PedestrianActivity.Watching ? 1 : 0;
            Assert.That(running, Is.GreaterThan(_simulation.Count / 2));

            Run(60f);
            for (int i = 0; i < _simulation.Count; i++)
                Assert.That(_simulation[i].CurrentEvent == rain, Is.True);
        }

        [Test]
        public void Festival_DrawsPeopleToIt()
        {
            CreatePeople(30);
            var centre = new Vector3(40f, 0f, 0f);
            int before = CountNear(centre, 20f);
            _simulation.StartEvent(CreateEvent(100f, 1, Response(CrowdBehaviour.Gather, 1f)), centre, 0f);
            Run(80f);
            Assert.That(CountNear(centre, 20f), Is.GreaterThan(before));
            Assert.That(Count(PedestrianActivity.Reacting), Is.GreaterThan(5));
        }

        private void CreatePeople(int count, params Place[] places)
        {
            var fronts = new List<Vector3>();
            foreach (Place place in places)
                fronts.Add(place.transform.position);
            PathGraph graph = _network.BuildGraph(fronts, 8f, out int[] nodes);
            _simulation = new PedestrianSimulation(graph, WalkingSide.Left, 1.1f, 1.5f, 0.25f, 7) { Hour = 12f };
            _simulation.SetPlaces(places, nodes);
            for (int i = 0; i < count; i++)
                _simulation.TryAddAlongPath(i % graph.NodeCount);
        }

        private Place CreateShelter(ShelterKind kind, int room)
        {
            var type = ScriptableObject.CreateInstance<PlaceType>();
            _created.Add(type);
            var typeData = new SerializedObject(type);
            typeData.FindProperty("_shelter").intValue = (int)kind;
            typeData.FindProperty("_shelterRoom").intValue = room;
            typeData.ApplyModifiedPropertiesWithoutUndo();

            GameObject item = CreateObject("Shelter");
            item.transform.position = new Vector3(40f, 0f, 3f);
            item.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var place = item.AddComponent<Place>();
            var data = new SerializedObject(place);
            data.FindProperty("_type").objectReferenceValue = type;
            data.ApplyModifiedPropertiesWithoutUndo();
            return place;
        }

        private CrowdEvent CreateEvent(float radius, int importance, params CrowdEvent.Response[] responses)
        {
            var source = ScriptableObject.CreateInstance<CrowdEvent>();
            _created.Add(source);
            var data = new SerializedObject(source);
            data.FindProperty("_radius").floatValue = radius;
            data.FindProperty("_importance").intValue = importance;
            data.FindProperty("_reactionSeconds").floatValue = 1f;
            data.ApplyModifiedPropertiesWithoutUndo();
            source.Responses.AddRange(responses);
            return source;
        }

        private static CrowdEvent.Response Response(CrowdBehaviour behaviour, float share) =>
            new CrowdEvent.Response { Behaviour = behaviour, Share = share };

        private GameObject CreateObject(string objectName)
        {
            var item = new GameObject(objectName);
            _created.Add(item);
            return item;
        }

        private int Count(PedestrianActivity activity)
        {
            int count = 0;
            for (int i = 0; i < _simulation.Count; i++)
                count += _simulation[i].Activity == activity ? 1 : 0;
            return count;
        }

        private int CountInside()
        {
            int count = 0;
            for (int i = 0; i < _simulation.Count; i++)
                count += _simulation[i].IsInside ? 1 : 0;
            return count;
        }

        private int CountNear(Vector3 centre, float distance)
        {
            int count = 0;
            for (int i = 0; i < _simulation.Count; i++)
                count += Vector3.Distance(_simulation[i].Position, centre) < distance ? 1 : 0;
            return count;
        }

        private void Run(float seconds)
        {
            for (float time = 0f; time < seconds; time += FrameTime)
                _simulation.Step(FrameTime);
        }
    }
}
