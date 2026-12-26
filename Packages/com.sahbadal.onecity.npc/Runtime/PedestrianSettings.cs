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

        [Tooltip("Hard limit for this scene, whatever the city population asks for.")]
        [SerializeField, Min(0)] private int _maxPedestrians = 300;

        [Header("Walking")]
        [SerializeField] private WalkingSide _walkingSide = WalkingSide.Left;
        [SerializeField, Min(0.1f)] private float _minSpeed = 1f;
        [SerializeField, Min(0.1f)] private float _maxSpeed = 1.6f;
        [SerializeField, Range(0.1f, 1f)] private float _bodyRadius = 0.25f;

        [Header("Goals")]
        [Tooltip("Each person gets one of these at random. Add one twice to make it twice as common. Empty = people only stroll and visit places.")]
        [SerializeField] private List<NpcMind> _minds = new List<NpcMind>();

        [Header("Places")]
        [Tooltip("How often a trip is to a bench, shop or other place. 0 = never, 1 = always. Not used by people with a mind.")]
        [SerializeField, Range(0f, 1f)] private float _visitChance = 0.5f;

        [Tooltip("Kinds of place that Find Places looks for.")]
        [SerializeField] private List<PlaceType> _placeTypes = new List<PlaceType>();

        [Header("Arriving and leaving")]
        [SerializeField, Min(0.1f)] private float _changesPerSecond = 5f;

        [Tooltip("Beyond this distance people may appear or disappear even in view.")]
        [SerializeField, Min(1f)] private float _hiddenDistance = 60f;

        public IReadOnlyList<GameObject> Characters => _characters;
        public int MaxPedestrians => _maxPedestrians;
        public WalkingSide WalkingSide => _walkingSide;
        public float MinSpeed => Mathf.Min(_minSpeed, _maxSpeed);
        public float MaxSpeed => Mathf.Max(_minSpeed, _maxSpeed);
        public float BodyRadius => _bodyRadius;
        public List<NpcMind> Minds => _minds;
        public float VisitChance => _visitChance;
        public List<PlaceType> PlaceTypes => _placeTypes;
        public float ChangesPerSecond => _changesPerSecond;
        public float HiddenDistance => _hiddenDistance;
    }
}
