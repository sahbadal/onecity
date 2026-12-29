using System;
using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class MindTests
    {
        private const float FrameTime = 1f / 72f;

        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();
        private PathNetwork _network;
        private PlaceType _stallType;
        private Place _stall;
        private NpcAction _getMoney;
        private NpcAction _buy;
        private NpcAction _eat;

        // One straight footpath, 40 m long, with a food stall beside its middle.
        [SetUp]
        public void SetUp()
        {
            _network = CreateObject("Network").AddComponent<PathNetwork>();
            _network.SetLink(_network.AddNode(Vector3.zero, true), _network.AddNode(new Vector3(40f, 0f, 0f), true), 3f);

            _stallType = Create<PlaceType>();
            Edit(_stallType, data => SetTime(data, 1f));
            _stall = CreateObject("Stall").AddComponent<Place>();
            _stall.transform.SetPositionAndRotation(new Vector3(20f, 0f, 2f), Quaternion.LookRotation(new Vector3(0f, 0f, -1f)));
            _stall.Set(_stallType, 1);

            _getMoney = CreateAction("GetMoney", null, "", "HasMoney", "");
            _buy = CreateAction("Buy", _stallType, "HasMoney", "HasFood", "HasMoney");
            _eat = CreateAction("Eat", null, "HasFood", "Fed", "HasFood", "Hunger");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object item in _created)
                UnityEngine.Object.DestroyImmediate(item);
            _created.Clear();
        }

        [Test]
        public void HungryPerson_GetsMoneyThenBuysThenEats()
        {
            PedestrianSimulation simulation = CreateSimulation(CreateMind(_eat, _buy, _getMoney));
            Brain brain = simulation[0].Brain;

            Assert.That(RunUntil(simulation, 180f, () => brain.History.Count >= 3), Is.True);
            Assert.That(NamesOf(brain), Is.EqualTo("GetMoney, Buy, Eat"));
            Assert.That(brain.GetNeed(0), Is.LessThan(0.01f));
        }

        [Test]
        public void ClosedStall_MakesTheGoalImpossible()
        {
            Edit(_stallType, data =>
            {
                data.FindProperty("_openHour").floatValue = 9f;
                data.FindProperty("_closeHour").floatValue = 17f;
            });
            PedestrianSimulation simulation = CreateSimulation(CreateMind(_eat, _buy, _getMoney), 22f);
            Brain brain = simulation[0].Brain;

            Assert.That(RunUntil(simulation, 90f, () => brain.ImpossibleGoal == 0), Is.True);
            Assert.That(brain.History.Count, Is.Zero);
        }

        [Test]
        public void CheaperWay_IsChosen()
        {
            NpcAction expensive = CreateAction("AskFriend", null, "", "HasFood", "");
            Edit(expensive, data => data.FindProperty("_effort").floatValue = 500f);
            PedestrianSimulation simulation = CreateSimulation(CreateMind(expensive, _eat, _buy, _getMoney));
            Brain brain = simulation[0].Brain;

            Assert.That(RunUntil(simulation, 90f, () => brain.HasPlan), Is.True);
            Assert.That(brain.Plan.Count, Is.EqualTo(3));
        }

        [Test]
        public void Leaving_DropsThePlan()
        {
            PedestrianSimulation simulation = CreateSimulation(CreateMind(_eat, _buy, _getMoney));
            Brain brain = simulation[0].Brain;
            RunUntil(simulation, 90f, () => brain.HasPlan);
            simulation.Leave(0);

            Assert.That(brain.HasPlan, Is.False);
            Assert.That(RunUntil(simulation, 90f, () => simulation[0].HasLeft), Is.True);
        }

        [Test]
        public void TimeJump_DoesNotMakePeopleHungry()
        {
            PedestrianSimulation simulation = CreateSimulation(CreateMind(_eat));
            Brain brain = simulation[0].Brain;
            float before = brain.GetNeed(0);
            simulation.SkipTime(500d);
            RunUntil(simulation, 40f, () => false);
            Assert.That(brain.GetNeed(0), Is.EqualTo(before).Within(0.01f));
        }

        [Test]
        public void MisspelledFact_IsReported()
        {
            NpcAction wrong = CreateAction("Wrong", null, "HasMony", "HasFood", "");
            var model = new MindModel(CreateMind(_eat, wrong, _getMoney));
            Assert.That(string.Join(" ", model.Problems).Contains("HasMony"), Is.True);
        }

        [Test]
        public void GoodMind_HasNoProblems() =>
            Assert.That(new MindModel(CreateMind(_eat, _buy, _getMoney)).Problems.Count, Is.Zero);

        [Test]
        public void WalkingAction_IsDoneWithoutStopping()
        {
            NpcAction text = CreateAction("Text", null, "", "Fed", "", "Hunger");
            Edit(text, data =>
            {
                SetTime(data, 6f);
                data.FindProperty("_whileWalking").boolValue = true;
            });
            PedestrianSimulation simulation = CreateSimulation(CreateMind(text));
            Brain brain = simulation[0].Brain;

            bool hasStopped = false;
            bool isDone = RunUntil(simulation, 120f, () =>
            {
                hasStopped |= simulation[0].Activity != PedestrianActivity.Walking;
                return brain.History.Count > 0;
            });
            Assert.That(isDone, Is.True);
            Assert.That(hasStopped, Is.False);
        }

        [Test]
        public void BoughtFood_IsCarriedUntilItIsEaten()
        {
            GameObject snack = CreateObject("Snack");
            NpcMind mind = CreateMind(_eat, _buy, _getMoney);
            Edit(mind, data =>
            {
                SerializedProperty item = Append(data.FindProperty("_heldItems"));
                item.FindPropertyRelative("Fact").stringValue = "HasFood";
                Append(item.FindPropertyRelative("Props")).objectReferenceValue = snack;
            });
            PedestrianSimulation simulation = CreateSimulation(mind);
            Brain brain = simulation[0].Brain;

            Assert.That(simulation.GetProp(0, out _) == null, Is.True);
            RunUntil(simulation, 180f, () => brain.History.Count == 2);
            Assert.That(simulation.GetProp(0, out _) == snack, Is.True);
            RunUntil(simulation, 60f, () => brain.History.Count == 3);
            Assert.That(simulation.GetProp(0, out _) == null, Is.True);
        }

        private PedestrianSimulation CreateSimulation(NpcMind mind, float hour = 12f)
        {
            PathGraph graph = _network.BuildGraph(new[] { _stall.transform.position }, 8f, out int[] nodes);
            var simulation = new PedestrianSimulation(graph, WalkingSide.Left, 1f, 1.5f, 0.25f, 2) { Hour = hour };
            simulation.SetPlaces(new[] { _stall }, nodes);
            var resident = new Resident { Brain = new Brain(new MindModel(mind), new System.Random(1)) };
            simulation.TryAddAtNode(0, resident);
            return simulation;
        }

        private NpcMind CreateMind(params NpcAction[] actions)
        {
            var mind = Create<NpcMind>();
            Edit(mind, data =>
            {
                SerializedProperty need = Append(data.FindProperty("_needs"));
                need.FindPropertyRelative("Name").stringValue = "Hunger";
                need.FindPropertyRelative("HoursToFull").floatValue = 5f;

                SerializedProperty goal = Append(data.FindProperty("_goals"));
                goal.FindPropertyRelative("Name").stringValue = "Eat";
                goal.FindPropertyRelative("Need").stringValue = "Hunger";
                goal.FindPropertyRelative("Wants").stringValue = "Fed";
                goal.FindPropertyRelative("StartsAt").floatValue = 0f;
                goal.FindPropertyRelative("Importance").floatValue = 1f;

                foreach (NpcAction action in actions)
                    Append(data.FindProperty("_actions")).objectReferenceValue = action;
            });
            return mind;
        }

        private NpcAction CreateAction(string actionName, PlaceType place, string requires, string gives, string usesUp, string satisfies = "")
        {
            var action = Create<NpcAction>();
            action.name = actionName;
            Edit(action, data =>
            {
                data.FindProperty("_place").objectReferenceValue = place;
                SetTime(data, 1f);
                AddFact(data, "_requires", requires);
                AddFact(data, "_gives", gives);
                AddFact(data, "_usesUp", usesUp);
                if (satisfies.Length == 0)
                    return;
                SerializedProperty change = Append(data.FindProperty("_needChanges"));
                change.FindPropertyRelative("Need").stringValue = satisfies;
                change.FindPropertyRelative("Change").floatValue = -1f;
            });
            return action;
        }

        private static void AddFact(SerializedObject data, string list, string fact)
        {
            if (fact.Length > 0)
                Append(data.FindProperty(list)).stringValue = fact;
        }

        private static void SetTime(SerializedObject data, float seconds)
        {
            data.FindProperty("_minSeconds").floatValue = seconds;
            data.FindProperty("_maxSeconds").floatValue = seconds;
        }

        private static SerializedProperty Append(SerializedProperty list)
        {
            list.arraySize++;
            return list.GetArrayElementAtIndex(list.arraySize - 1);
        }

        private static void Edit(UnityEngine.Object target, Action<SerializedObject> change)
        {
            var data = new SerializedObject(target);
            change(data);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private T Create<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _created.Add(asset);
            return asset;
        }

        private GameObject CreateObject(string objectName)
        {
            var gameObject = new GameObject(objectName);
            _created.Add(gameObject);
            return gameObject;
        }

        private static string NamesOf(Brain brain)
        {
            var names = new List<string>();
            for (int i = 0; i < 3; i++)
                names.Add(brain.Mind.GetActionName(brain.History[i]));
            return string.Join(", ", names);
        }

        private static bool RunUntil(PedestrianSimulation simulation, float seconds, Func<bool> isDone)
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
