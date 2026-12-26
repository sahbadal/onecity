using UnityEngine;

namespace OneCity.Core
{
    [CreateAssetMenu(menuName = "OneCity/Time Settings", fileName = "CityTimeSettings")]
    public sealed class CityTimeSettings : ScriptableObject
    {
        [Tooltip("How many real minutes one full city day takes.")]
        [SerializeField, Min(0.1f)] private float _realMinutesPerDay = 24f;

        [SerializeField, Range(0f, 23.99f)] private float _startHour = 8f;

        [SerializeField, Min(0)] private int _startDay = 1;

        public CityClock CreateClock() => new CityClock(_realMinutesPerDay, _startHour, _startDay);
    }
}
