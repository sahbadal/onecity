using System.Collections.Generic;
using NUnit.Framework;
using OneCity.Npc.Editor;
using UnityEngine;

namespace OneCity.Npc.Tests
{
    public class SoundTests
    {
        [Test]
        public void FileNamesTellWhatASoundIsFor()
        {
            Assert.That(Guess("footstep_concrete_03") == SoundUse.Step, Is.True);
            Assert.That(Guess("Footstep Run 2") == SoundUse.RunStep, Is.True);
            Assert.That(Guess("market-crowd-loop") == SoundUse.Crowd, Is.True);
            Assert.That(Guess("Night Crickets") == SoundUse.Night, Is.True);
            Assert.That(Guess("city_traffic") == SoundUse.Day, Is.True);
            Assert.That(Guess("Woman Talk 1") == SoundUse.Talk, Is.True);
            Assert.That(Guess("take 0042") == SoundUse.Unknown, Is.True);
        }

        [Test]
        public void VoicesKnowWhoSpeaksAndWhen()
        {
            Assert.That(SoundNames.Guess("Woman_Scream", out string topic, out string when, out bool isWoman) == SoundUse.Voice, Is.True);
            Assert.That(topic, Is.EqualTo(SpeechLines.Reaction));
            Assert.That(when, Is.EqualTo("Explosion, Woman"));
            Assert.That(isWoman, Is.True);
            SoundNames.Guess("male hello", out topic, out when, out isWoman);
            Assert.That(topic, Is.EqualTo(SpeechLines.Greeting));
            Assert.That(when, Is.EqualTo("Man"));
            Assert.That(isWoman, Is.False);
        }

        [Test]
        public void EventsFindTheirSound()
        {
            Assert.That(SoundNames.IsFor("heavy_rain_loop", "Rain"), Is.True);
            Assert.That(SoundNames.IsFor("bomb-blast", "Explosion"), Is.True);
            Assert.That(SoundNames.IsFor("Parade drums", "Parade"), Is.True);
            Assert.That(SoundNames.IsFor("footstep", "Rain"), Is.False);
        }

        [Test]
        public void SimpleSounds_AreLoudEnoughAndNeverTooLoud()
        {
            var synth = new SoundSynth(3);
            foreach (float[] sound in new[]
                     {
                         synth.Step(1f), synth.Rain(2f), synth.Bang(), synth.CityHum(3f), synth.Night(3f), synth.Mumble(true, 1.5f), synth.Mumble(false, 1.5f),
                         synth.CrowdMurmur(2f, 4), synth.Festival()
                     })
            {
                float highest = 0f;
                foreach (float sample in sound)
                {
                    Assert.That(float.IsNaN(sample), Is.False);
                    highest = Mathf.Max(highest, Mathf.Abs(sample));
                }
                Assert.That(highest, Is.GreaterThan(0.3f));
                Assert.That(highest, Is.LessThan(1.01f));
            }
        }

        [Test]
        public void Loops_HaveNoJumpWhereTheyStartAgain()
        {
            var synth = new SoundSynth(3);
            foreach (float[] sound in new[] { synth.CityHum(3f), synth.CrowdMurmur(2f, 4) })
                Assert.That(Mathf.Abs(sound[0] - sound[sound.Length - 1]), Is.LessThan(0.15f));
        }

        [Test]
        public void QuietRecordings_GetLouderAndLoudOnesQuieter()
        {
            var quiet = new float[1000];
            var loud = new float[1000];
            for (int i = 0; i < quiet.Length; i++)
            {
                quiet[i] = Mathf.Sin(i * 0.3f) * 0.05f;
                loud[i] = Mathf.Sin(i * 0.3f) * 0.9f;
            }
            Assert.That(SoundLeveller.FindGain(quiet, false) * 0.05f, Is.GreaterThan(0.9f));
            Assert.That(SoundLeveller.FindGain(quiet, false) * 0.05f, Is.LessThan(0.95f));
            Assert.That(SoundLeveller.FindGain(loud, true), Is.LessThan(0.3f));
            Assert.That(SoundLeveller.FindGain(new float[10], true), Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void Step_StartsAtOnceAndIsShort()
        {
            var data = new float[44100 * 2];
            for (int i = 10000; i < data.Length; i++)
                data[i] = 0.5f;
            float[] step = SoundLeveller.CutStep(data, 1, 44100);
            Assert.That(Mathf.Abs(step[0]), Is.GreaterThan(0.4f));
            Assert.That(step.Length, Is.LessThan(44100));
            Assert.That(Mathf.Abs(step[step.Length - 1]), Is.LessThan(0.01f));
        }

        [Test]
        public void OnlyTheNearestFewAreHeard()
        {
            var nearest = new NearestFew();
            nearest.Next(2);
            foreach (float distance in new[] { 9f, 4f, 25f, 1f })
                nearest.Add(distance);
            nearest.Next(2);
            Assert.That(nearest.IsAmong(1f), Is.True);
            Assert.That(nearest.IsAmong(4f), Is.True);
            Assert.That(nearest.IsAmong(9f), Is.False);
            nearest.Next(0);
            nearest.Next(0);
            Assert.That(nearest.IsAmong(0f), Is.False);
        }

        private static SoundUse Guess(string fileName) => SoundNames.Guess(fileName, out _, out _, out _);
    }
}
