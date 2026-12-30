using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Every sound of the crowd and the city. Leave out what you do not need.</summary>
    [CreateAssetMenu(menuName = "OneCity/Crowd Sounds", fileName = "CrowdSounds")]
    public sealed class CrowdSounds : ScriptableObject
    {
        [Serializable]
        public sealed class Voice
        {
            [Tooltip("The same topics as in the Speech Lines, for example Greeting, Bump, Reaction or Goodbye.")]
            public string Topic = "";
            [Tooltip("The same words as in the Speech Lines, for example Woman, Senior, Rain or Angry. Empty = always.")]
            public string When = "";
            [Tooltip("One of them is picked at random.")]
            public AudioClip[] Clips = new AudioClip[0];
        }

        [SerializeField, Range(0f, 1f)] private float _volume = 1f;

        [Header("Footsteps")]
        [Tooltip("One step each. Several clips sound more natural.")]
        [SerializeField] private AudioClip[] _steps = new AudioClip[0];
        [Tooltip("Empty = the same as for walking.")]
        [SerializeField] private AudioClip[] _runSteps = new AudioClip[0];
        [Tooltip("Of the player.")]
        [SerializeField, Range(0f, 1f)] private float _stepVolume = 0.35f;
        [Tooltip("Of the people nearby. Lower than the player's, or it becomes one big clatter.")]
        [SerializeField, Range(0f, 1f)] private float _crowdStepVolume = 0.16f;
        [Tooltip("Only so many of the nearest people can be heard walking.")]
        [SerializeField, Range(0, 8)] private int _crowdSteps = 3;
        [Tooltip("Off: your game plays the footsteps of the player itself.")]
        [SerializeField] private bool _playerSteps = true;

        [Header("Voices")]
        [Tooltip("What people can be heard saying. The most exact fit goes first.")]
        [SerializeField] private List<Voice> _voices = new List<Voice>();
        [Tooltip("Played while they say something for which there is no clip above.")]
        [SerializeField] private AudioClip[] _menTalk = new AudioClip[0];
        [SerializeField] private AudioClip[] _womenTalk = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float _voiceVolume = 0.8f;

        [Header("The crowd as a whole (loops)")]
        [SerializeField] private AudioClip _crowd;
        [Tooltip("So many people nearby make it as loud as it gets.")]
        [SerializeField, Min(1)] private int _loudCrowd = 25;
        [SerializeField, Range(0f, 1f)] private float _crowdVolume = 0.4f;

        [Header("The city (loops)")]
        [SerializeField] private AudioClip _day;
        [SerializeField] private AudioClip _night;
        [SerializeField, Range(0f, 1f)] private float _cityVolume = 0.25f;

        public float Volume => _volume;
        public IReadOnlyList<AudioClip> Steps => _steps;
        public IReadOnlyList<AudioClip> RunSteps => _runSteps.Length > 0 ? _runSteps : _steps;
        public float StepVolume => _stepVolume;
        public float CrowdStepVolume => _crowdStepVolume;
        public int CrowdSteps => _crowdSteps;
        public bool PlayerSteps => _playerSteps;
        public List<Voice> Voices => _voices;
        public float VoiceVolume => _voiceVolume;
        public AudioClip Crowd => _crowd;
        public int LoudCrowd => _loudCrowd;
        public float CrowdVolume => _crowdVolume;
        public AudioClip Day => _day;
        public AudioClip Night => _night;
        public float CityVolume => _cityVolume;

        /// <summary>A clip for what someone says, or null.</summary>
        /// <param name="facts">What is true for the person, as Speech Lines use it.</param>
        public AudioClip PickVoice(string topic, HashSet<string> facts, bool isWoman, System.Random random)
        {
            Voice best = null;
            int highest = -1;
            int equal = 0;
            foreach (Voice voice in _voices)
            {
                if (voice.Clips == null || voice.Clips.Length == 0 || !string.Equals(voice.Topic, topic, StringComparison.OrdinalIgnoreCase)
                    || !SpeechLines.Fits(voice.When, facts, out int exactness) || exactness < highest)
                    continue;
                equal = exactness > highest ? 1 : equal + 1;
                highest = exactness;
                if (random.Next(equal) == 0)
                    best = voice;
            }
            return best != null ? Pick(best.Clips, random) : Pick(isWoman ? _womenTalk : _menTalk, random);
        }

        internal static AudioClip Pick(IReadOnlyList<AudioClip> clips, System.Random random) => clips.Count > 0 ? clips[random.Next(clips.Count)] : null;
    }
}
