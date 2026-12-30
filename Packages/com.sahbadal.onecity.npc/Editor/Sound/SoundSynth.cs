using System;
using System.IO;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Calculates simple sounds, so that a city is not silent before you have recordings of your own.</summary>
    internal sealed class SoundSynth
    {
        public const int Rate = 22050;

        private readonly System.Random _random;

        public SoundSynth(int seed) => _random = new System.Random(seed);

        private float Noise => (float)_random.NextDouble() * 2f - 1f;
        private float Between(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        // A soft thud of the heel, then the sole on the ground.
        public float[] Step(float hardness)
        {
            float[] sound = Create(0.22f);
            float thud = Between(75f, 100f);
            float smooth = 0f;
            float rough = 0f;
            for (int i = 0; i < sound.Length; i++)
            {
                float t = i / (float)Rate;
                smooth += (Noise - smooth) * 0.35f;
                rough += (smooth - rough) * 0.12f;
                float heel = Mathf.Exp(-t * 55f) * Mathf.Sin(2f * Mathf.PI * thud * t * (1f - t));
                float after = t - 0.045f;
                float sole = after > 0f ? Mathf.Exp(-after * 42f) * Mathf.Clamp01(after * 300f) : 0f;
                sound[i] = heel * 0.8f + (smooth - rough) * (Mathf.Exp(-t * 90f) * hardness + sole * 0.7f);
            }
            return Finish(sound, 0.75f, 0.03f);
        }

        // Many quiet drops over a steady hiss.
        public float[] Rain(float seconds)
        {
            float[] sound = Create(seconds + 1f);
            float low = 0f;
            float lower = 0f;
            for (int i = 0; i < sound.Length; i++)
            {
                low += (Noise - low) * 0.55f;
                lower += (low - lower) * 0.08f;
                sound[i] = (low - lower) * 0.35f;
            }
            for (int drop = 0; drop < seconds * 260f; drop++)
            {
                int start = _random.Next(sound.Length);
                float pitch = Between(1200f, 4200f);
                float loud = Between(0.04f, 0.3f) * Between(0.2f, 1f);
                for (int i = 0; i < Rate / 90 && start + i < sound.Length; i++)
                {
                    float t = i / (float)Rate;
                    sound[start + i] += Mathf.Sin(2f * Mathf.PI * pitch * t) * Mathf.Exp(-t * 520f) * loud;
                }
            }
            return Finish(MakeLoop(sound, 1f), 0.6f, 0f);
        }

        public float[] Bang()
        {
            float[] sound = Create(3.2f);
            float low = 0f;
            float lower = 0f;
            float phase = 0f;
            for (int i = 0; i < sound.Length; i++)
            {
                float t = i / (float)Rate;
                float open = Mathf.Lerp(0.5f, 0.015f, Mathf.Clamp01(t * 2.2f));
                low += (Noise - low) * open;
                lower += (low - lower) * open;
                phase += 2f * Mathf.PI * Mathf.Lerp(95f, 32f, Mathf.Clamp01(t * 3f)) / Rate;
                float crack = Noise * Mathf.Exp(-t * 60f) * 0.8f;
                sound[i] = (float)Math.Tanh(crack + lower * 6f * Mathf.Exp(-t * 1.7f) + Mathf.Sin(phase) * 1.3f * Mathf.Exp(-t * 3.2f));
            }
            return Finish(sound, 0.95f, 0.4f);
        }

        // Far traffic and air, always changing a little.
        public float[] CityHum(float seconds)
        {
            float[] sound = Create(seconds + 2f);
            float deep = 0f;
            float deeper = 0f;
            float air = 0f;
            float drift = Between(0f, 6f);
            for (int i = 0; i < sound.Length; i++)
            {
                float t = i / (float)Rate;
                deep += (Noise - deep) * 0.03f;
                deeper += (deep - deeper) * 0.03f;
                air += (Noise - air) * 0.16f;
                float swell = 0.75f + 0.25f * Mathf.Sin(t * 0.9f + drift) * Mathf.Sin(t * 0.37f);
                sound[i] = deeper * 7f * swell + (air - deep) * 0.1f;
            }
            for (int bird = 0; bird < seconds * 0.6f; bird++)
                AddChirp(sound, _random.Next(sound.Length), Between(2600f, 4300f), Between(0.03f, 0.08f));
            return Finish(MakeLoop(sound, 2f), 0.5f, 0f);
        }

        private void AddChirp(float[] sound, int start, float pitch, float loud)
        {
            int notes = _random.Next(2, 5);
            for (int note = 0; note < notes; note++)
            {
                float phase = 0f;
                int first = start + note * Rate / 8;
                for (int i = 0; i < Rate / 14 && first + i < sound.Length; i++)
                {
                    float part = i / (Rate / 14f);
                    phase += 2f * Mathf.PI * pitch * (1f + 0.18f * Mathf.Sin(part * Mathf.PI)) / Rate;
                    sound[first + i] += Mathf.Sin(phase) * Mathf.Sin(part * Mathf.PI) * loud;
                }
            }
        }

        // Crickets over a low hum.
        public float[] Night(float seconds)
        {
            float[] sound = Create(seconds + 2f);
            float deep = 0f;
            for (int i = 0; i < sound.Length; i++)
            {
                deep += (Noise - deep) * 0.015f;
                sound[i] = deep * 1.6f;
            }
            for (int cricket = 0; cricket < 4; cricket++)
            {
                float pitch = Between(3700f, 4900f);
                float loud = Between(0.02f, 0.06f);
                float pause = Between(0.55f, 0.95f);
                for (float at = Between(0f, pause); at < seconds + 1.7f; at += pause * Between(0.95f, 1.05f))
                {
                    for (int pulse = 0; pulse < 3; pulse++)
                    {
                        int first = (int)((at + pulse * 0.045f) * Rate);
                        for (int i = 0; i < Rate / 34 && first + i < sound.Length; i++)
                            sound[first + i] += Mathf.Sin(2f * Mathf.PI * pitch * i / Rate) * Mathf.Sin(i * 34f / Rate * Mathf.PI) * loud;
                    }
                }
            }
            return Finish(MakeLoop(sound, 2f), 0.4f, 0f);
        }

        // Vowels as resonances of the mouth: first, second and third.
        private static readonly float[][] s_vowels =
        {
            new[] { 730f, 1090f, 2440f }, new[] { 530f, 1840f, 2480f }, new[] { 390f, 1990f, 2550f },
            new[] { 570f, 840f, 2410f }, new[] { 440f, 1020f, 2240f }, new[] { 640f, 1190f, 2390f }
        };

        /// <summary>Speech without words: syllables with the melody of a sentence.</summary>
        public float[] Mumble(bool isWoman, float seconds, float liveliness = 1f)
        {
            float[] sound = Create(seconds);
            float basePitch = isWoman ? Between(195f, 225f) : Between(105f, 128f);
            float mouth = isWoman ? 1.16f : 1f;
            var resonators = new[] { new Resonator(), new Resonator(), new Resonator() };
            float phase = 0f;
            float time = 0f;
            int from = _random.Next(s_vowels.Length);
            while (time < seconds - 0.12f)
            {
                float length = Between(0.11f, 0.23f);
                bool isPause = time > 0.4f && _random.Next(8) == 0;
                int to = _random.Next(s_vowels.Length);
                bool hisses = _random.Next(4) == 0;
                float accent = Between(0.65f, 1f);
                float lift = Between(-0.08f, 0.16f) * liveliness;
                int first = (int)(time * Rate);
                int count = (int)(length * Rate);
                for (int i = 0; i < count && first + i < sound.Length; i++)
                {
                    float part = i / (float)count;
                    float done = (first + i) / (float)sound.Length;
                    float pitch = basePitch * (1.12f - 0.24f * done + lift * Mathf.Sin(part * Mathf.PI)) * (1f + 0.008f * Mathf.Sin((first + i) * 0.0016f));
                    phase = Mathf.Repeat(phase + pitch / Rate, 1f);
                    // The vocal cords open slowly and close fast.
                    float cords = phase < 0.62f ? Mathf.Sin(phase / 0.62f * Mathf.PI * 0.5f) : -1.4f * (1f - phase) / 0.38f;
                    float breath = Noise * (hisses && part < 0.28f ? 0.55f : 0.035f);
                    float open = isPause ? 0f : Mathf.Clamp01(part * 7f) * Mathf.Clamp01((1f - part) * 4.5f) * accent;
                    float source = (cords * (hisses && part < 0.25f ? 0.15f : 1f) + breath) * open;
                    float blend = Mathf.SmoothStep(0f, 1f, part * 1.6f);
                    float sum = 0f;
                    for (int r = 0; r < resonators.Length; r++)
                        sum += resonators[r].Next(source, Mathf.Lerp(s_vowels[from][r], s_vowels[to][r], blend) * mouth, 70f + 45f * r) * (r == 0 ? 1f : r == 1 ? 0.6f : 0.28f);
                    sound[first + i] = sum;
                }
                from = to;
                time += length;
            }
            return Finish(sound, 0.7f, 0.06f);
        }

        /// <summary>One frightened "aah".</summary>
        public float[] Shout(bool isWoman)
        {
            float[] sound = Create(Between(0.7f, 1f));
            float high = isWoman ? Between(520f, 640f) : Between(280f, 350f);
            var resonators = new[] { new Resonator(), new Resonator(), new Resonator() };
            float phase = 0f;
            for (int i = 0; i < sound.Length; i++)
            {
                float part = i / (float)sound.Length;
                float pitch = high * (0.75f + 0.35f * Mathf.Sin(Mathf.Clamp01(part * 1.7f) * Mathf.PI * 0.62f) - part * 0.18f) * (1f + 0.02f * Mathf.Sin(i * 0.0021f));
                phase = Mathf.Repeat(phase + pitch / Rate, 1f);
                float source = (phase * 2f - 1f + Noise * 0.22f) * Mathf.Clamp01(part * 14f) * Mathf.Clamp01((1f - part) * 3f);
                sound[i] = resonators[0].Next(source, 900f, 130f) + resonators[1].Next(source, 1500f, 150f) * 0.8f + resonators[2].Next(source, 2900f, 220f) * 0.5f;
                sound[i] = (float)Math.Tanh(sound[i] * 0.5f);
            }
            return Finish(sound, 0.85f, 0.05f);
        }

        /// <summary>Many people talking at the same time, none of them close.</summary>
        public float[] CrowdMurmur(float seconds, int people)
        {
            float[] sound = Create(seconds + 1.5f);
            for (int person = 0; person < people; person++)
            {
                float loud = Between(0.25f, 1f);
                for (float at = -Between(0f, 2f); at < seconds + 1.5f;)
                {
                    float[] words = Mumble(_random.Next(2) == 0, Between(1.2f, 3f), 1.3f);
                    int first = (int)(at * Rate);
                    for (int i = Mathf.Max(0, -first); i < words.Length && first + i < sound.Length; i++)
                        sound[first + i] += words[i] * loud;
                    at += words.Length / (float)Rate + Between(0.2f, 1.6f);
                }
            }
            // Walls far away: every voice comes back blurred, and the sharp parts get lost.
            float[] delays = { 0.031f, 0.047f, 0.073f, 0.109f };
            float dull = 0f;
            for (int i = 0; i < sound.Length; i++)
            {
                float echo = 0f;
                foreach (float delay in delays)
                {
                    int before = i - (int)(delay * Rate);
                    if (before >= 0)
                        echo += sound[before] * 0.2f;
                }
                dull += (sound[i] * 0.6f + echo - dull) * 0.42f;
                sound[i] = dull;
            }
            return Finish(MakeLoop(sound, 1.5f), 0.7f, 0f);
        }

        /// <summary>A cheerful tune with drums and hand claps.</summary>
        public float[] Festival()
        {
            const float beat = 60f / 118f;
            const int beats = 32;
            float[] sound = Create(beats * beat);
            // Our own melody, in steps of a major scale.
            int[] tune = { 0, 2, 4, 7, 4, 5, 4, 2, 0, 2, 4, 5, 4, 2, 0, -1, 0, 4, 7, 9, 7, 5, 4, 5, 7, 5, 4, 2, 4, 2, 0, 0 };
            int[] scale = { 0, 2, 4, 5, 7, 9, 11 };
            int[] chords = { 0, 3, 4, 0, 5, 3, 4, 0 };
            for (int i = 0; i < beats * 2; i++)
            {
                if (i % 2 == 0 || i % 8 == 3)
                    AddPluck(sound, i * beat * 0.5f, ToPitch(tune[i / 2], scale, 523f), 0.34f, 5f);
                if (i % 8 == 0)
                {
                    foreach (int note in new[] { 0, 2, 4 })
                        AddPluck(sound, i * beat * 0.5f, ToPitch(chords[i / 8] + note - 7, scale, 523f), 0.12f, 1.6f);
                }
                AddDrum(sound, i * beat * 0.5f, i % 4 == 0 ? 78f : i % 4 == 3 ? 150f : 0f, 0.55f);
                if (i % 4 == 2)
                    AddClap(sound, i * beat * 0.5f, 0.35f);
            }
            return Finish(sound, 0.75f, 0f);
        }

        private static float ToPitch(int step, int[] scale, float root)
        {
            int octave = Mathf.FloorToInt(step / (float)scale.Length);
            return root * Mathf.Pow(2f, octave + scale[step - octave * scale.Length] / 12f);
        }

        private static void AddPluck(float[] sound, float at, float pitch, float loud, float fade)
        {
            int first = (int)(at * Rate);
            for (int i = 0; i < Rate; i++)
            {
                float t = i / (float)Rate;
                float tone = Mathf.Sin(2f * Mathf.PI * pitch * t) + 0.45f * Mathf.Sin(4f * Mathf.PI * pitch * t) * Mathf.Exp(-t * 4f)
                    + 0.2f * Mathf.Sin(6f * Mathf.PI * pitch * t) * Mathf.Exp(-t * 8f);
                // The end rings on into the beginning, so the loop has no gap.
                sound[(first + i) % sound.Length] += tone * Mathf.Clamp01(t * 400f) * Mathf.Exp(-t * fade) * loud * Mathf.Clamp01((1f - t) * 10f);
            }
        }

        private void AddDrum(float[] sound, float at, float pitch, float loud)
        {
            if (pitch <= 0f)
                return;
            int first = (int)(at * Rate);
            float phase = 0f;
            for (int i = 0; i < Rate / 3; i++)
            {
                float t = i / (float)Rate;
                phase += 2f * Mathf.PI * pitch * (1f + 0.9f * Mathf.Exp(-t * 45f)) / Rate;
                sound[(first + i) % sound.Length] += (Mathf.Sin(phase) * Mathf.Exp(-t * 13f) + Noise * 0.25f * Mathf.Exp(-t * 180f)) * loud;
            }
        }

        private void AddClap(float[] sound, float at, float loud)
        {
            int first = (int)(at * Rate);
            float low = 0f;
            for (int i = 0; i < Rate / 6; i++)
            {
                float t = i / (float)Rate;
                low += (Noise - low) * 0.5f;
                float hands = Mathf.Exp(-t * 26f) * (t < 0.03f ? 0.4f + 0.6f * Mathf.Repeat(1f - t * 100f, 1f) : 1f);
                sound[(first + i) % sound.Length] += low * hands * loud;
            }
        }

        private static float[] Create(float seconds) => new float[Mathf.CeilToInt(seconds * Rate)];

        // The end fades into the beginning, so that nothing is heard where the loop starts again.
        private static float[] MakeLoop(float[] sound, float overlap)
        {
            int fade = (int)(overlap * Rate);
            var result = new float[sound.Length - fade];
            Array.Copy(sound, result, result.Length);
            for (int i = 0; i < fade; i++)
            {
                float part = i / (float)fade;
                result[i] = sound[i] * Mathf.Sqrt(part) + sound[result.Length + i] * Mathf.Sqrt(1f - part);
            }
            return result;
        }

        /// <param name="fadeOut">Seconds at the end. 0 for loops.</param>
        private static float[] Finish(float[] sound, float loudness, float fadeOut)
        {
            float mean = 0f;
            foreach (float sample in sound)
                mean += sample / sound.Length;
            float highest = 0.0001f;
            for (int i = 0; i < sound.Length; i++)
            {
                sound[i] -= mean;
                highest = Mathf.Max(highest, Mathf.Abs(sound[i]));
            }
            int fade = (int)(fadeOut * Rate);
            for (int i = 0; i < sound.Length; i++)
                sound[i] *= loudness / highest * (fade > 0 ? Mathf.Clamp01((sound.Length - i) / (float)fade) : 1f);
            return sound;
        }

        /// <summary>16 bit, one channel.</summary>
        public static void WriteWav(string path, float[] sound)
        {
            using var writer = new BinaryWriter(File.Create(path));
            int bytes = sound.Length * 2;
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + bytes);
            writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(Rate);
            writer.Write(Rate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(bytes);
            foreach (float sample in sound)
                writer.Write((short)(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
        }

        // Lets one tone of the mouth ring.
        private sealed class Resonator
        {
            private float _last;
            private float _before;

            public float Next(float input, float pitch, float width)
            {
                float decay = Mathf.Exp(-Mathf.PI * width / Rate);
                float turn = 2f * decay * Mathf.Cos(2f * Mathf.PI * pitch / Rate);
                float output = input * (1f - decay) + turn * _last - decay * decay * _before;
                _before = _last;
                _last = output;
                return output;
            }
        }
    }
}
