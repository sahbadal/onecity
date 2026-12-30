using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    public enum CrowdBehaviour
    {
        [Tooltip("Goes on with the day, for example under an umbrella.")]
        CarryOn,
        [Tooltip("Runs away from the middle of the event.")]
        RunAway,
        [Tooltip("Steps aside and stops, for example to hide, watch or cheer.")]
        StopHere,
        [Tooltip("Goes to the nearest place that gives shelter, until the event is over.")]
        TakeShelter,
        [Tooltip("Comes to the middle of the event and stands around it.")]
        Gather,
        [Tooltip("Goes home.")]
        GoHome
    }

    /// <summary>Something that happens in the city, such as rain or a festival, and what people do about it.</summary>
    [CreateAssetMenu(menuName = "OneCity/Crowd Event", fileName = "CrowdEvent")]
    public sealed class CrowdEvent : ScriptableObject
    {
        [Serializable]
        public sealed class Response
        {
            public CrowdBehaviour Behaviour;

            [Tooltip("How many people do this, compared with the other responses. 40, 40 and 20 are percentages.")]
            [Min(0f)] public float Share = 50f;

            [Tooltip("How fast they walk. 1 = as always, 2 = twice as fast. Running away has its own speed in the Pedestrian Settings.")]
            [Range(0.2f, 4f)] public float Pace = 1f;

            [Tooltip("Animator bool that is on while they stand, for example Scared, Hide or Cheer.")]
            public string Animation = "";

            [Tooltip("How long they stop. 0 and 0 = until the event is over.")]
            [Min(0f)] public float MinSeconds;
            [Min(0f)] public float MaxSeconds;

            [Tooltip("Things to hold, for example umbrellas in several colours. Each person gets one of them.")]
            public GameObject[] Props = new GameObject[0];

            [Tooltip("Voices, for example screams. One is picked at random.")]
            public AudioClip[] Sounds = new AudioClip[0];
            [Range(0f, 1f)] public float SoundChance = 0.5f;
        }

        [Tooltip("In metres. 0 = the whole city.")]
        [SerializeField, Min(0f)] private float _radius;

        [Tooltip("0 = until it is stopped.")]
        [SerializeField, Min(0f)] private float _seconds;

        [Tooltip("Someone who already reacts to one event drops it for a more important one.")]
        [SerializeField, Range(0, 10)] private int _importance = 1;

        [Tooltip("Everybody reacts within this time, not all at once. In a local event the nearest people come first.")]
        [SerializeField, Min(0f)] private float _reactionSeconds = 3f;

        [Tooltip("Whole city: how many people are out, compared with a normal day. Local: how popular the area is. Below 1 people stay away.")]
        [SerializeField, Range(0f, 3f)] private float _crowd = 1f;

        [Tooltip("So many more people come out for this event and go home when it is over. Never more than Max Pedestrians in all.")]
        [SerializeField, Min(0)] private int _extraPeople;

        [Tooltip("Off: people who react do not stop for a chat.")]
        [SerializeField] private bool _allowsTalking;

        [Header("Sound")]
        [Tooltip("Of the event itself, for example rain, a bang or music. What people shout is set in the responses and in the Crowd Sounds.")]
        [SerializeField] private AudioClip _sound;
        [Tooltip("On: until the event is over, as for rain. Off: once, as for a bang.")]
        [SerializeField] private bool _soundLoops;
        [SerializeField, Range(0f, 1f)] private float _soundVolume = 0.8f;

        [Header("What people do")]
        [SerializeField] private List<Response> _responses = new List<Response>();

        public float Radius => _radius;
        public bool IsEverywhere => _radius <= 0f;
        public float Seconds => _seconds;
        public int Importance => _importance;
        public float ReactionSeconds => _reactionSeconds;
        public float Crowd => _crowd;
        public int ExtraPeople => _extraPeople;
        public bool AllowsTalking => _allowsTalking;
        public AudioClip Sound => _sound;
        public bool SoundLoops => _soundLoops;
        public float SoundVolume => _soundVolume;
        public List<Response> Responses => _responses;
    }
}
