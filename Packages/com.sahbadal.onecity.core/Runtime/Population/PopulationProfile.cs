using UnityEngine;

namespace OneCity.Core
{
    [CreateAssetMenu(menuName = "OneCity/Population Profile", fileName = "PopulationProfile")]
    public sealed class PopulationProfile : ScriptableObject
    {
        [Tooltip("People outside in the city at its busiest time.")]
        [SerializeField, Min(0)] private int _maxPopulation = 200;

        [Tooltip("Left to right: hour 0 to 24. Bottom to top: 0 = empty, 1 = max population.")]
        [SerializeField] private AnimationCurve _activityByHour = CreateDefaultCurve();

        public int MaxPopulation
        {
            get => _maxPopulation;
            set => _maxPopulation = Mathf.Max(0, value);
        }

        public AnimationCurve ActivityByHour
        {
            get => _activityByHour;
            set => _activityByHour = value;
        }

        public int GetPopulation(float hour, float multiplier = 1f)
        {
            if (_activityByHour == null)
                return 0;

            float activity = Mathf.Clamp01(_activityByHour.Evaluate(hour));
            return Mathf.RoundToInt(_maxPopulation * activity * Mathf.Max(0f, multiplier));
        }

        // Quiet night, office rush, lunch, and the busiest time in the evening.
        private static AnimationCurve CreateDefaultCurve() => new AnimationCurve(
            new Keyframe(0f, 0.08f),
            new Keyframe(4f, 0.03f),
            new Keyframe(9f, 0.75f),
            new Keyframe(11f, 0.5f),
            new Keyframe(13f, 0.7f),
            new Keyframe(15.5f, 0.5f),
            new Keyframe(18.5f, 1f),
            new Keyframe(24f, 0.08f));
    }
}
