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
                         synth.Shout(true), synth.CrowdMurmur(2f, 4), synth.Festival()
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

        private static SoundUse Guess(string fileName) => SoundNames.Guess(fileName, out _, out _, out _);
    }
}
