using UnityEngine;

namespace OneCity.Core
{
    /// <summary>Settings for building a Path Network from the city's own geometry. Used only in the editor.</summary>
    [AddComponentMenu("OneCity/Auto Footpath")]
    [RequireComponent(typeof(PathNetwork))]
    [DisallowMultipleComponent]
    public sealed class AutoFootpath : MonoBehaviour
    {
        public const string FootpathNames = "sidewalk, footpath, walkway, crosswalk, crossing";
        public const string RoadNames = "road, street, asphalt";

        [Tooltip("Where people may walk.")]
        [SerializeField] private SurfaceFilter _footpath = new SurfaceFilter(FootpathNames);

        [Tooltip("Optional. Helps to place crossings where one long footpath runs along both sides of a road.")]
        [SerializeField] private SurfaceFilter _road = new SurfaceFilter(RoadNames);

        [Tooltip("Pieces that are a road with its footpaths in one. What lies a kerb higher than the road is footpath.")]
        [SerializeField] private SurfaceFilter _roadWithFootpath = new SurfaceFilter();

        [Tooltip("Words in the names of objects where people may enter and leave, separated by commas.")]
        [SerializeField] private string _doorNames = "door, entrance";

        [Tooltip("Roads wider than this get no crossing.")]
        [SerializeField, Range(3f, 30f)] private float _maxRoadWidth = 12f;

        [Tooltip("Also adds an entrance beside buildings about this often, in metres. 0 = only at doors and street ends.")]
        [SerializeField, Min(0f)] private float _entranceSpacing = 30f;

        [Tooltip("Smaller finds narrower footpaths but takes longer. Very large cities use a larger size automatically.")]
        [SerializeField, Range(0.1f, 0.5f)] private float _detail = 0.25f;

        public SurfaceFilter Footpath => _footpath;
        public SurfaceFilter Road => _road;
        public SurfaceFilter RoadWithFootpath => _roadWithFootpath;
        public string DoorNames => _doorNames;
        public float MaxRoadWidth => _maxRoadWidth;
        public float EntranceSpacing => _entranceSpacing;
        public float Detail => _detail;
    }
}
