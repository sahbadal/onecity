using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Fills Crowd Sounds: with simple calculated sounds at first, and with your own recordings by their file names.</summary>
    public static class CrowdSoundMaker
    {
        private const string SimpleFolder = "Sounds/Simple";
        private const string LevelledFolder = "Sounds/Levelled";
        private const float ShortEvent = 15f;
        private const float LoopFrom = 4f;

        /// <summary>True once the simple sounds were made here, even if they are not used any more.</summary>
        internal static bool HasSimpleSounds(string folder) => AssetDatabase.IsValidFolder($"{folder}/{SimpleFolder}");

        /// <summary>Makes simple sounds for everything that is still silent.</summary>
        public static CrowdSounds MakeSimpleSounds(string folder, CrowdSounds existing, IReadOnlyList<CrowdEvent> events)
        {
            string soundFolder = $"{folder}/{SimpleFolder}";
            WriteSimpleSounds(soundFolder);
            CrowdSounds sounds = existing != null ? existing : LoadOrCreate(folder);
            Use(soundFolder, sounds, events, false, null);
            return sounds;
        }

        /// <summary>Uses every sound in this folder for what its name says. Returns a summary.</summary>
        /// <param name="makesEqual">Uses copies that are equally loud, so that quiet recordings can be heard too.</param>
        public static string UseFolder(string folder, CrowdSounds sounds, IReadOnlyList<CrowdEvent> events, bool makesEqual = true)
        {
            RemoveSimpleVoices(sounds);
            string levelled = makesEqual ? $"{Path.GetDirectoryName(AssetDatabase.GetAssetPath(sounds)).Replace('\\', '/')}/{LevelledFolder}" : null;
            return Use(folder, sounds, events, true, levelled);
        }

        /// <summary>Calculated voices sounded strange, so people are silent until there are recordings. Returns true if some were in use.</summary>
        internal static bool RemoveSimpleVoices(CrowdSounds sounds)
        {
            int before = sounds.Voices.Count;
            sounds.Voices.RemoveAll(voice => voice.Clips.Length > 0 && Array.TrueForAll(voice.Clips, IsSimple));
            bool removed = sounds.Voices.Count < before;
            EditorUtility.SetDirty(sounds);
            var data = new SerializedObject(sounds);
            foreach (string list in new[] { "_menTalk", "_womenTalk" })
                removed |= RemoveSimple(data.FindProperty(list));
            data.ApplyModifiedProperties();
            return removed;
        }

        private static bool RemoveSimple(SerializedProperty list)
        {
            for (int i = 0; i < list.arraySize; i++)
            {
                if (!IsSimple(list.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip))
                    return false;
            }
            bool hadSome = list.arraySize > 0;
            list.arraySize = 0;
            return hadSome;
        }

        private static bool IsSimple(AudioClip clip) => clip == null || AssetDatabase.GetAssetPath(clip).Contains($"/{SimpleFolder}/");

        private static CrowdSounds LoadOrCreate(string folder)
        {
            string path = $"{folder}/CrowdSounds.asset";
            var sounds = AssetDatabase.LoadAssetAtPath<CrowdSounds>(path);
            if (sounds != null)
                return sounds;
            sounds = ScriptableObject.CreateInstance<CrowdSounds>();
            AssetDatabase.CreateAsset(sounds, path);
            return sounds;
        }

        private static void WriteSimpleSounds(string folder)
        {
            Directory.CreateDirectory(folder);
            var synth = new SoundSynth(7);
            try
            {
                for (int i = 1; i <= 5; i++)
                    Write(folder, $"Footstep {i}", () => synth.Step(0.8f));
                for (int i = 1; i <= 3; i++)
                    Write(folder, $"Footstep Run {i}", () => synth.Step(1.6f));
                Write(folder, "Crowd", () => synth.CrowdMurmur(12f, 14));
                Write(folder, "City Day", () => synth.CityHum(16f));
                Write(folder, "Night Crickets", () => synth.Night(12f));
                Write(folder, "Rain", () => synth.Rain(8f));
                Write(folder, "Explosion", () => synth.Bang());
                Write(folder, "Festival Music", () => synth.Festival());
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            AssetDatabase.Refresh();
        }

        private static void Write(string folder, string soundName, Func<float[]> make)
        {
            string path = $"{folder}/{soundName}.wav";
            if (File.Exists(path))
                return;
            EditorUtility.DisplayProgressBar("OneCity Sounds", soundName, 0.5f);
            SoundSynth.WriteWav(path, make());
        }

        private static string Use(string folder, CrowdSounds sounds, IReadOnlyList<CrowdEvent> events, bool replaces, string levelledFolder)
        {
            var lists = new Dictionary<string, List<AudioClip>>();
            var voices = new Dictionary<(string Topic, string When), List<AudioClip>>();
            var unknown = new List<string>();
            int used = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                string fileName = Path.GetFileNameWithoutExtension(path);
                // Copies that were made earlier are not sources.
                if (clip == null || path.Contains($"/{LevelledFolder}/"))
                    continue;
                used++;
                EditorUtility.DisplayProgressBar("OneCity Sounds", fileName, 0.5f);
                CrowdEvent crowdEvent = FindEvent(fileName, events);
                SoundUse use = SoundNames.Guess(fileName, out string topic, out string when, out bool isWoman);
                // "Explosion Scream" is a voice, not the bang.
                bool isStep = use == SoundUse.Step || use == SoundUse.RunStep;
                if (levelledFolder != null && (use != SoundUse.Unknown || crowdEvent != null))
                    clip = SoundLeveller.Level(clip, levelledFolder, clip.length > LoopFrom, isStep);
                if (crowdEvent != null && use != SoundUse.Voice && !isStep)
                {
                    SetEventSound(crowdEvent, clip, replaces);
                    continue;
                }
                switch (use)
                {
                    case SoundUse.Step: Add(lists, "_steps", clip); break;
                    case SoundUse.RunStep: Add(lists, "_runSteps", clip); break;
                    case SoundUse.Crowd: Add(lists, "_crowd", clip); break;
                    case SoundUse.Day: Add(lists, "_day", clip); break;
                    case SoundUse.Night: Add(lists, "_night", clip); break;
                    case SoundUse.Talk: Add(lists, isWoman ? "_womenTalk" : "_menTalk", clip); break;
                    case SoundUse.Voice: Add(voices, (topic, when), clip); break;
                    default:
                        used--;
                        unknown.Add(fileName);
                        break;
                }
            }

            EditorUtility.ClearProgressBar();
            Undo.RecordObject(sounds, "Use Sounds");
            var data = new SerializedObject(sounds);
            // Own steps for walking also fit running better than the simple ones.
            if (replaces && lists.ContainsKey("_steps"))
                RemoveSimple(data.FindProperty("_runSteps"));
            foreach (KeyValuePair<string, List<AudioClip>> pair in lists)
                SetClips(data.FindProperty(pair.Key), pair.Value, replaces);
            data.ApplyModifiedProperties();
            foreach (KeyValuePair<(string Topic, string When), List<AudioClip>> pair in voices)
                SetVoice(sounds, pair.Key.Topic, pair.Key.When, pair.Value.ToArray(), replaces);
            EditorUtility.SetDirty(sounds);
            AssetDatabase.SaveAssets();

            string text = $"Used {used} sounds.";
            return unknown.Count == 0 ? text : $"{text} Not clear what these are for: {string.Join(", ", unknown)}. Put a word such as step, crowd, night, rain, scream or hello in the name, "
                + "or drag them into the lists below.";
        }

        private static CrowdEvent FindEvent(string fileName, IReadOnlyList<CrowdEvent> events)
        {
            foreach (CrowdEvent crowdEvent in events)
            {
                if (crowdEvent != null && SoundNames.IsFor(fileName, crowdEvent.name))
                    return crowdEvent;
            }
            return null;
        }

        private static void SetEventSound(CrowdEvent crowdEvent, AudioClip clip, bool replaces)
        {
            if (crowdEvent.Sound != null && !replaces)
                return;
            var data = new SerializedObject(crowdEvent);
            data.FindProperty("_sound").objectReferenceValue = clip;
            data.FindProperty("_soundLoops").boolValue = clip.length > LoopFrom && !IsShort(crowdEvent);
            data.ApplyModifiedProperties();
        }

        // A bang happens once, however long its echo is.
        private static bool IsShort(CrowdEvent crowdEvent) => crowdEvent.Seconds > 0f && crowdEvent.Seconds < ShortEvent;

        // A single clip or a list of them.
        private static void SetClips(SerializedProperty property, List<AudioClip> clips, bool replaces)
        {
            if (!property.isArray)
            {
                if (replaces || property.objectReferenceValue == null)
                    property.objectReferenceValue = clips[0];
                return;
            }
            if (property.arraySize > 0 && !replaces)
                return;
            property.arraySize = clips.Count;
            for (int i = 0; i < clips.Count; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }

        private static void SetVoice(CrowdSounds sounds, string topic, string when, AudioClip[] clips, bool replaces)
        {
            CrowdSounds.Voice voice = sounds.Voices.Find(other => other.Topic == topic && other.When == when);
            if (voice == null)
                sounds.Voices.Add(voice = new CrowdSounds.Voice { Topic = topic, When = when });
            else if (!replaces && voice.Clips.Length > 0)
                return;
            voice.Clips = clips;
        }

        private static void Add<T>(Dictionary<T, List<AudioClip>> lists, T key, AudioClip clip)
        {
            if (!lists.TryGetValue(key, out List<AudioClip> list))
                lists.Add(key, list = new List<AudioClip>());
            list.Add(clip);
        }
    }
}
