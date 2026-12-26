using OneCity.Core;
using UnityEngine;

namespace OneCity.Dev
{
    [RequireComponent(typeof(Light))]
    public sealed class SunPreview : MonoBehaviour
    {
        private Light _light;

        private void Awake() => _light = GetComponent<Light>();

        private void Update()
        {
            CityWorld world = CityWorld.Active;
            if (world == null)
                return;

            float angle = (world.Clock.Hour - 6f) / 24f * 360f;
            transform.rotation = Quaternion.Euler(angle, -30f, 0f);
            _light.intensity = Mathf.Clamp01(Mathf.Sin(angle * Mathf.Deg2Rad) * 3f) * 1.2f;
        }
    }
}
