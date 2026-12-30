using UnityEngine;

namespace OneCity.Npc
{
    public enum ShelterKind
    {
        None,
        StandUnder,
        GoInside
    }

    /// <summary>What people can do at a kind of place, such as a bench or a food stall.</summary>
    [CreateAssetMenu(menuName = "OneCity/Place Type", fileName = "PlaceType")]
    public sealed class PlaceType : ScriptableObject
    {
        [Tooltip("Words in object names that mark this kind of place, separated by commas. Used by Find Places.")]
        [SerializeField] private string _objectNames = "";

        [Header("Using it")]
        [SerializeField, Min(0f)] private float _minSeconds = 5f;
        [SerializeField, Min(0f)] private float _maxSeconds = 15f;

        [Tooltip("On: people sit and look outwards. Off: people stand and look at the place.")]
        [SerializeField] private bool _isSeat;

        [Tooltip("Animator bool that is on while someone uses the place, for example Sit or Buy.")]
        [SerializeField] private string _animation = "";

        [Header("Room")]
        [Tooltip("Most people that can use one place at the same time.")]
        [SerializeField, Min(1)] private int _maxSpots = 1;
        [SerializeField, Min(0.3f)] private float _spotSpacing = 0.65f;

        [Tooltip("How far people stand from the front of the place. Less than 0 is inside it, as on a bench.")]
        [SerializeField] private float _distance = 0.5f;
        [SerializeField, Range(0, 12)] private int _queueLength;

        [Header("Going inside")]
        [Tooltip("How many visitors can be inside at the same time. 0 = nobody goes in. With a Place Inside next to the Place they can be seen in there.")]
        [SerializeField, Range(0, 60)] private int _insideRoom;
        [Tooltip("How many of those who only want to look around go in. The others look from outside. Who buys something always goes in.")]
        [SerializeField, Range(0f, 1f)] private float _insideShare = 0.6f;
        [Tooltip("Without a Place Inside: how long they stay out of sight.")]
        [SerializeField, Min(1f)] private float _minInsideSeconds = 20f;
        [SerializeField, Min(1f)] private float _maxInsideSeconds = 60f;

        [Header("When and how often")]
        [Tooltip("Same open and close hour = always open.")]
        [SerializeField, Range(0f, 24f)] private float _openHour;
        [SerializeField, Range(0f, 24f)] private float _closeHour;
        [SerializeField, Min(0f)] private float _popularity = 1f;

        [Header("Work")]
        [Tooltip("People who work here during the opening hours. The place stays closed until the first one arrives.")]
        [SerializeField, Range(0, 30)] private int _workers;
        [Tooltip("On: workers go inside and cannot be seen. Off: they stand beside the front.")]
        [SerializeField] private bool _workInside;

        [Header("Shelter")]
        [Tooltip("Where people can go in an event such as rain. Go Inside works only during the opening hours.")]
        [SerializeField] private ShelterKind _shelter = ShelterKind.None;
        [SerializeField, Range(1, 60)] private int _shelterRoom = 6;

        public string ObjectNames => _objectNames;
        public float MinSeconds => Mathf.Min(_minSeconds, _maxSeconds);
        public float MaxSeconds => Mathf.Max(_minSeconds, _maxSeconds);
        public bool IsSeat => _isSeat;
        public string Animation => _animation;
        public int MaxSpots => _maxSpots;
        public float SpotSpacing => _spotSpacing;
        public float Distance => _distance;
        public int QueueLength => _queueLength;
        public float Popularity => _popularity;
        public int InsideRoom => _insideRoom;
        public float InsideShare => _insideShare;
        public float MinInsideSeconds => Mathf.Min(_minInsideSeconds, _maxInsideSeconds);
        public float MaxInsideSeconds => Mathf.Max(_minInsideSeconds, _maxInsideSeconds);

        public float OpenHour => _openHour;
        public float CloseHour => _closeHour;
        public int Workers => _workers;
        public bool WorkInside => _workInside;
        public ShelterKind Shelter => _shelter;
        public int ShelterRoom => _shelterRoom;

        public bool IsOpen(float hour) => DayTime.IsBetween(hour, _openHour, _closeHour);
    }
}
