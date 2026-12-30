using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>
    /// Recordings from different places are never equally loud. This makes copies that are, so that footsteps are not lost
    /// and crickets do not shout. The original files are not changed.
    /// </summary>
    internal static class SoundLeveller
    {
        private const float LoopLoudness = 0.1f;
        private const float LongestStep = 0.6f;
        private const float HighestPeak = 0.92f;
        private const float MostGain = 40f;
        private const float Silence = 0.02f;
        private const float Close = 0.8f;

        /// <summary>Returns the clip to use: a levelled copy, or the clip itself if it is fine or cannot be read.</summary>
        /// <param name="isLoop">Judged by how loud it is on the whole, and not by its loudest moment.</param>
        public static AudioClip Level(AudioClip clip, string folder, bool isLoop, bool isStep)
        {
            if (!clip.LoadAudioData())
                return clip;
            var data = new float[clip.samples * clip.channels];
            if (data.Length == 0 || !clip.GetData(data, 0))
                return clip;

            float gain = FindGain(data, isLoop);
            bool isWrong = gain < Close || gain > 1f / Close;
            if (isStep)
                data = CutStep(data, clip.channels, clip.frequency);
            if (!isWrong && !isStep)
                return clip;

            Directory.CreateDirectory(folder);
            for (int i = 0; i < data.Length; i++)
                data[i] *= gain;
            string path = $"{folder}/{clip.name}.wav";
            SoundSynth.WriteWav(path, data, clip.frequency, clip.channels);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var levelled = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            return levelled != null ? levelled : clip;
        }

        internal static float FindGain(float[] data, bool isLoop)
        {
            float peak = 0f;
            double sum = 0d;
            foreach (float sample in data)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                sum += sample * sample;
            }
            if (peak < 0.0001f)
                return 1f;
            float gain = HighestPeak / peak;
            if (isLoop)
                gain = Mathf.Min(gain, LoopLoudness / Mathf.Sqrt((float)(sum / data.Length)));
            return Mathf.Min(gain, MostGain);
        }

        // Silence before the step would make it late, and more than one step would sound like a crowd of its own.
        internal static float[] CutStep(float[] data, int channels, int frequency)
        {
            float peak = 0f;
            foreach (float sample in data)
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            int first = 0;
            while (first < data.Length && Mathf.Abs(data[first]) < peak * Silence)
                first++;
            first -= first % channels;
            int length = Mathf.Min(data.Length - first, (int)(LongestStep * frequency) * channels);
            var result = new float[length];
            System.Array.Copy(data, first, result, 0, length);
            // The end fades out, or the cut would click.
            int fade = Mathf.Min(length, frequency / 50 * channels);
            for (int i = 0; i < fade; i++)
                result[length - 1 - i] *= i / (float)fade;
            return result;
        }
    }
}
