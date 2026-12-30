using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Core;
using OneCity.Npc.Editor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public sealed class SpeechTests
    {
        private readonly System.Random _random = new System.Random(3);

        [Test]
        public void LineThatFitsBestWins()
        {
            SpeechLines speech = Create(("Greeting", "", "Hello"), ("Greeting", "Rain", "Wet"), ("Greeting", "Rain, Senior", "Old and wet"));
            Assert.That(speech.Pick("Greeting", Facts(), _random), Is.EqualTo("Hello"));
            Assert.That(speech.Pick("Greeting", Facts("rain"), _random), Is.EqualTo("Wet"));
            Assert.That(speech.Pick("greeting", Facts("rain", "senior"), _random), Is.EqualTo("Old and wet"));
        }

        [Test]
        public void LineThatMustNotBeTrueIsLeftOut()
        {
            SpeechLines speech = Create(("Remark", "Walking, !With Friend", "Alone"));
            Assert.That(speech.Pick("Remark", Facts("walking"), _random), Is.EqualTo("Alone"));
            Assert.That(speech.Pick("Remark", Facts("walking", "withfriend"), _random) == null, Is.True);
        }

        [Test]
        public void NobodyRepeatsTheLastLine()
        {
            SpeechLines speech = Create(("Greeting", "", "Hello"), ("Greeting", "Rain", "Wet"));
            Assert.That(speech.Pick("Greeting", Facts("rain"), _random, "Wet"), Is.EqualTo("Hello"));
            Assert.That(Create(("Greeting", "", "Hello")).Pick("Greeting", Facts(), _random, "Hello"), Is.EqualTo("Hello"));
        }

        [Test]
        public void MenAndWomenSpeakDifferently()
        {
            var values = new Dictionary<string, string> { ["name"] = "Riya" };
            Assert.That(SpeechLines.Fill("{name} ja {raha|rahi} hoon", true, values), Is.EqualTo("Riya ja rahi hoon"));
            Assert.That(SpeechLines.Fill("ja {raha|rahi} hoon", false, values), Is.EqualTo("ja raha hoon"));
        }

        [Test]
        public void TypedQuestionIsUnderstood()
        {
            SpeechLines speech = StarterSpeech.Create();
            Assert.That(speech.FindTopic("Arre bhai, kaise ho aap?"), Is.EqualTo("HowAreYou"));
            Assert.That(speech.FindTopic("tum kahan ja rahe ho"), Is.EqualTo("WhereAreYouGoing"));
            Assert.That(speech.FindTopic("KYA KAR RAHE HO"), Is.EqualTo("WhatAreYouDoing"));
            Assert.That(speech.FindTopic("2 + 2 = ?"), Is.EqualTo(SpeechLines.Unknown));
        }

        [Test]
        public void EveryQuestionHasAnAnswerForEverybody()
        {
            SpeechLines speech = StarterSpeech.Create();
            foreach (SpeechLines.Question question in speech.Questions)
                Assert.That(speech.Pick(question.Topic, Facts(), _random) != null, Is.True, question.Topic);
            foreach (string topic in new[] { SpeechLines.Greeting, SpeechLines.Goodbye, SpeechLines.Unknown })
                Assert.That(speech.Pick(topic, Facts(), _random) != null, Is.True, topic);
        }

        [Test]
        public void PersonStandsStillForThePlayerAndWalksOnAfterwards()
        {
            PedestrianSimulation simulation = CreateStreet(1);
            Vector3 player = simulation[0].Position + new Vector3(1.5f, 0f, 0f);
            Run(simulation, 2f, () => simulation.TalkWithPlayer(0, player, true));
            Vector3 stopped = simulation[0].Position;
            Assert.That(simulation[0].Speed, Is.LessThan(0.01f));
            Assert.That(Vector3.Dot(simulation[0].Forward, (player - stopped).normalized), Is.GreaterThan(0.95f));
            Assert.That(simulation.GetAnimation(0, out _), Is.EqualTo("Talk"));

            Run(simulation, 15f, () => simulation.TalkWithPlayer(0, player, false));
            Assert.That(Vector3.Distance(simulation[0].Position, stopped), Is.LessThan(0.01f));
            Assert.That(simulation.GetAnimation(0, out _), Is.EqualTo("Listen"));

            simulation.StopTalkWithPlayer(0);
            Run(simulation, 3f, null);
            Assert.That(Vector3.Distance(simulation[0].Position, stopped), Is.GreaterThan(1f));
        }

        [Test]
        public void FriendsWaitDuringTheTalk()
        {
            PedestrianSimulation simulation = CreateStreet(1);
            simulation.TryAddFriend(0, new Resident());
            Run(simulation, 1f, null);
            Vector3 player = simulation[1].Position + new Vector3(1.5f, 0f, 0f);
            Run(simulation, 12f, () => simulation.TalkWithPlayer(1, player, false));
            Assert.That(Vector3.Distance(simulation[0].Position, simulation[1].Position), Is.LessThan(2.5f));
            simulation.StopTalkWithPlayer(1);
            Run(simulation, 3f, null);
            Assert.That(simulation[0].Speed, Is.GreaterThan(0.5f));
        }

        [Test]
        public void DangerEndsTheTalk()
        {
            PedestrianSimulation simulation = CreateStreet(1);
            simulation.BraveShare = 0f;
            simulation.TalkWithPlayer(0, simulation[0].Position + Vector3.right, false);
            simulation.AddDanger(simulation[0].Position + Vector3.right, 15f, 5f);
            Run(simulation, 1.5f, null);
            Assert.That(simulation[0].IsWithPlayer, Is.False);
            Assert.That(simulation[0].IsFleeing, Is.True);
        }

        [Test]
        public void ObjectNamesBecomeReadable()
        {
            Assert.That(PedestrianSystem.Tidy("Building_Coffee Shop_03 (1)"), Is.EqualTo("Coffee Shop"));
        }

        private static PedestrianSimulation CreateStreet(int people)
        {
            var item = new GameObject("Street");
            var network = item.AddComponent<PathNetwork>();
            network.AddNode(Vector3.zero, true);
            network.AddNode(new Vector3(0f, 0f, 60f), true);
            network.SetLink(0, 1, 3f);
            var simulation = new PedestrianSimulation(network.BuildGraph(), WalkingSide.Left, 1.2f, 1.2f, 0.25f, 5);
            Object.DestroyImmediate(item);
            for (int i = 0; i < people; i++)
                simulation.TryAddAtNode(0, new Resident());
            return simulation;
        }

        private static void Run(PedestrianSimulation simulation, float seconds, System.Action eachStep)
        {
            for (int i = 0; i < seconds * 72f; i++)
            {
                eachStep?.Invoke();
                simulation.Step(1f / 72f);
            }
        }

        private static HashSet<string> Facts(params string[] facts) => new HashSet<string>(facts);

        private static SpeechLines Create(params (string Topic, string When, string Text)[] lines)
        {
            var speech = ScriptableObject.CreateInstance<SpeechLines>();
            foreach ((string topic, string when, string text) in lines)
                speech.Lines.Add(new SpeechLines.Line { Topic = topic, When = when, Text = text });
            return speech;
        }
    }
}
