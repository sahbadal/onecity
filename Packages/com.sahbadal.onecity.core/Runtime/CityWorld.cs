using UnityEngine;

namespace OneCity.Core
{
    [AddComponentMenu("OneCity/City World")]
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public sealed class CityWorld : MonoBehaviour
    {
        [SerializeField] private CityTimeSettings _timeSettings;
        [SerializeField] private PopulationProfile _populationProfile;

        [Tooltip("Makes the whole city busier or quieter. 1 = as set in the profile.")]
        [SerializeField, Min(0f)] private float _populationMultiplier = 1f;

        private CityClock _clock;

        /// <summary>The enabled city in the loaded scenes, or null.</summary>
        public static CityWorld Active { get; private set; }

        public CityClock Clock => _clock ??= CreateClock();

        public PopulationProfile PopulationProfile
        {
            get => _populationProfile;
            set => _populationProfile = value;
        }

        public float PopulationMultiplier
        {
            get => _populationMultiplier;
            set => _populationMultiplier = Mathf.Max(0f, value);
        }

        public int TargetPopulation => _populationProfile == null
            ? 0
            : _populationProfile.GetPopulation(Clock.Hour, _populationMultiplier);

        private void OnEnable()
        {
            if (Active != null && Active != this)
            {
                Debug.LogError($"[OneCity] '{Active.name}' is already running the city. Keep only one City World; '{name}' was disabled.", this);
                enabled = false;
                return;
            }

            Active = this;

            if (_populationProfile == null)
                Debug.LogWarning($"[OneCity] '{name}' has no Population Profile, so the city will be empty. Create one from Assets > Create > OneCity and assign it.", this);
        }

        private void OnDisable()
        {
            if (Active == this)
                Active = null;
        }

        private void Update() => Clock.Advance(Time.deltaTime);

        private CityClock CreateClock()
        {
            if (_timeSettings != null)
                return _timeSettings.CreateClock();

            Debug.LogWarning($"[OneCity] '{name}' has no Time Settings, so default time is used. Create one from Assets > Create > OneCity and assign it.", this);
            return new CityClock();
        }
    }
}
