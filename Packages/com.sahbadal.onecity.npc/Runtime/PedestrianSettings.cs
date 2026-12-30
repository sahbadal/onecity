using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    public enum WalkingSide
    {
        Left,
        Right
    }

    [CreateAssetMenu(menuName = "OneCity/Pedestrian Settings", fileName = "PedestrianSettings")]
    public sealed class PedestrianSettings : ScriptableObject
    {
        [Tooltip("Characters to pick from. Pivot at the feet, facing forward (Z). Empty = simple capsules.")]
        [SerializeField] private GameObject[] _characters = new GameObject[0];

        [Tooltip("1 = as big as they are. Raise it for a city that is built larger than life.")]
        [SerializeField, Range(0.3f, 4f)] private float _peopleSize = 1f;

        [Tooltip("The clothes of each person get some of these colours. Light ones look best. Empty = the clothes stay as they are.")]
        [SerializeField] private Color[] _clothColours =
        {
            Color.white, new Color(0.72f, 0.8f, 0.92f), new Color(0.93f, 0.78f, 0.7f), new Color(0.75f, 0.86f, 0.74f),
            new Color(0.92f, 0.86f, 0.68f), new Color(0.82f, 0.74f, 0.88f), new Color(0.6f, 0.62f, 0.66f), new Color(0.88f, 0.62f, 0.6f)
        };
        [Tooltip("Words in the material names that mean clothes, separated by commas.")]
        [SerializeField] private string _clothNames = "top, bottom, shirt, pant, trouser, jeans, jacket, coat, dress, skirt, cloth, hoodie, sweater, suit, shoe";

        [Tooltip("Hard limit for this scene, whatever the city population asks for.")]
        [SerializeField, Min(0)] private int _maxPedestrians = 300;

        [Header("Walking")]
        [SerializeField] private WalkingSide _walkingSide = WalkingSide.Left;
        [SerializeField, Min(0.1f)] private float _minSpeed = 1.1f;
        [SerializeField, Min(0.1f)] private float _maxSpeed = 1.5f;
        [SerializeField, Range(0.1f, 1f)] private float _bodyRadius = 0.25f;

        [Tooltip("On: the player cannot walk through people. They get a collider while the player is near.")]
        [SerializeField] private bool _solidPeople = true;

        [Header("Goals")]
        [Tooltip("Each person gets one of these at random. Add one twice to make it twice as common. Empty = people only stroll and visit places.")]
        [SerializeField] private List<NpcMind> _minds = new List<NpcMind>();

        [Header("Daily life")]
        [Tooltip("City hours when most people get up and go to bed. The Population Profile still decides how many are outside.")]
        [SerializeField, Range(0f, 24f)] private float _wakeHour = 7f;
        [SerializeField, Range(0f, 24f)] private float _bedHour = 23f;
        [Tooltip("How many hours earlier or later this can be for one person.")]
        [SerializeField, Range(0f, 6f)] private float _hourVariation = 1.5f;
        [SerializeField] private List<string> _names = new List<string>
        {
            "Aarav", "Amit", "Anil", "Arjun", "Farhan", "Gaurav", "Harsh", "Imran", "Ishaan", "Karan", "Kiran", "Manoj",
            "Mohan", "Nikhil", "Rahul", "Ramesh", "Rohan", "Sanjay", "Suresh", "Varun", "Vikram", "Vivek", "Yash", "Yusuf"
        };

        [Tooltip("Women get one of these. Men get one of the other names.")]
        [SerializeField] private List<string> _womenNames = new List<string>
        {
            "Aditi", "Anjali", "Deepa", "Farah", "Geeta", "Isha", "Kavita", "Kavya", "Lakshmi", "Manisha", "Meera", "Neha",
            "Nisha", "Pooja", "Priya", "Rekha", "Riya", "Salma", "Shreya", "Simran", "Sneha", "Sunita", "Tanvi", "Zoya"
        };
        [Tooltip("Words in the name of a character that mean it is a woman, separated by commas. All others are men.")]
        [SerializeField] private string _womenCharacters = "female, woman, women, girl, lady";

        [Header("Speech")]
        [Tooltip("What people say to the player and in passing. Empty = they are silent.")]
        [SerializeField] private SpeechLines _speech;
        [Tooltip("Shows the words above their heads. Off: use the event PedestrianSystem.Said to show or play them yourself.")]
        [SerializeField] private bool _showsSpeech = true;

        [Header("Sound")]
        [Tooltip("Footsteps, voices, the crowd and the city. Empty = silent.")]
        [SerializeField] private CrowdSounds _sounds;

        [Header("Talking")]
        [Tooltip("How readily people stop for a chat when they meet. 0 = never.")]
        [SerializeField, Range(0f, 1f)] private float _talkativeness = 0.5f;
        [SerializeField, Min(1f)] private float _minTalkSeconds = 10f;
        [SerializeField, Min(1f)] private float _maxTalkSeconds = 40f;
        [SerializeField, Range(2, 6)] private int _maxTalkGroup = 4;

        [Header("Danger")]
        [SerializeField, Min(1f)] private float _runSpeed = 3.5f;
        [Tooltip("How many people stop and watch from a distance instead of running away.")]
        [SerializeField, Range(0f, 1f)] private float _braveShare = 0.25f;

        [Header("Places")]
        [Tooltip("How often a trip is to a bench, shop or other place. 0 = never, 1 = always. Not used by people with a mind.")]
        [SerializeField, Range(0f, 1f)] private float _visitChance = 0.5f;

        [Tooltip("Kinds of place that Find Places looks for.")]
        [SerializeField] private List<PlaceType> _placeTypes = new List<PlaceType>();

        [Header("Arriving and leaving")]
        [SerializeField, Min(0.1f)] private float _changesPerSecond = 5f;

        [Tooltip("Beyond this distance people may appear or disappear even in view.")]
        [SerializeField, Min(1f)] private float _hiddenDistance = 60f;

        [Header("Around the player")]
        [Tooltip("How many of the people are kept around the player, wherever that is. 0 = they are spread over the whole city.")]
        [SerializeField, Range(0f, 1f)] private float _nearPlayer = 0.7f;
        [Tooltip("What counts as around the player, in metres. A little more than the Hidden Distance works best.")]
        [SerializeField, Min(20f)] private float _nearDistance = 85f;
        [Tooltip("Metres of footpath per person around the player, so that a small street does not get too full.")]
        [SerializeField, Min(2f)] private float _nearSpacing = 11f;

        [Header("Drawing")]
        [Tooltip("Used on PC.")]
        [SerializeField] private CrowdDrawing _desktop = new CrowdDrawing(25f, 40, 120f, 200, 20f, 60f);
        [Tooltip("Used on Meta Quest and phones.")]
        [SerializeField] private CrowdDrawing _mobile = new CrowdDrawing(10f, 12, 45f, 40, 12f, 72f);

        public IReadOnlyList<GameObject> Characters => _characters;
        public float PeopleSize => _peopleSize;
        public IReadOnlyList<Color> ClothColours => _clothColours;
        public string ClothNames => _clothNames;
        public int MaxPedestrians => _maxPedestrians;
        public WalkingSide WalkingSide => _walkingSide;
        public float MinSpeed => Mathf.Min(_minSpeed, _maxSpeed);
        public float MaxSpeed => Mathf.Max(_minSpeed, _maxSpeed);
        public float BodyRadius => _bodyRadius;
        public bool SolidPeople => _solidPeople;
        public float Talkativeness => _talkativeness;
        public float MinTalkSeconds => Mathf.Min(_minTalkSeconds, _maxTalkSeconds);
        public float MaxTalkSeconds => Mathf.Max(_minTalkSeconds, _maxTalkSeconds);
        public int MaxTalkGroup => _maxTalkGroup;
        public float RunSpeed => _runSpeed;
        public float BraveShare => _braveShare;
        public float WakeHour => _wakeHour;
        public float BedHour => _bedHour;
        public float HourVariation => _hourVariation;
        public IReadOnlyList<string> Names => _names;
        public IReadOnlyList<string> WomenNames => _womenNames;
        public string WomenCharacters => _womenCharacters;
        public SpeechLines Speech => _speech;
        public bool ShowsSpeech => _showsSpeech;
        public CrowdSounds Sounds => _sounds;
        public List<NpcMind> Minds => _minds;
        public float VisitChance => _visitChance;
        public List<PlaceType> PlaceTypes => _placeTypes;
        public float ChangesPerSecond => _changesPerSecond;
        public float HiddenDistance => _hiddenDistance;
        public float NearPlayer => _nearPlayer;
        public float NearDistance => _nearDistance;
        public float NearSpacing => _nearSpacing;

        public CrowdDrawing GetDrawing(CrowdPlatform platform)
        {
            if (platform == CrowdPlatform.Automatic)
                platform = IsMobileBuild ? CrowdPlatform.Mobile : CrowdPlatform.Desktop;
            return platform == CrowdPlatform.Mobile ? _mobile : _desktop;
        }

        // Follows the build target, so the Editor shows what the device will show.
        private static bool IsMobileBuild
        {
            get
            {
#if UNITY_ANDROID || UNITY_IOS
                return true;
#else
                return false;
#endif
            }
        }
    }
}
