using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>A box in which more or fewer people go, such as a market in the evening.</summary>
    [AddComponentMenu("OneCity/Crowd Zone")]
    public sealed class CrowdZone : MonoBehaviour
    {
        [SerializeField] private Vector3 _size = new Vector3(20f, 10f, 20f);

        [Tooltip("1 = as the rest of the city. 5 = people choose it five times as often. 0 = nobody goes there, but they may still pass.")]
        [SerializeField, Range(0f, 10f)] private float _crowd = 3f;

        [Tooltip("Same start and end hour = all day.")]
        [SerializeField, Range(0f, 24f)] private float _startHour;
        [SerializeField, Range(0f, 24f)] private float _endHour;

        public float Crowd
        {
            get => _crowd;
            set => _crowd = Mathf.Max(0f, value);
        }

        public Vector3 Size
        {
            get => _size;
            set => _size = value;
        }

        public bool IsActive(float hour)
        {
            if (Mathf.Approximately(_startHour, _endHour))
                return true;
            return _startHour < _endHour
                ? hour >= _startHour && hour < _endHour
                : hour >= _startHour || hour < _endHour;
        }

        public bool Contains(Vector3 position)
        {
            Vector3 local = transform.InverseTransformPoint(position);
            return Mathf.Abs(local.x) <= _size.x * 0.5f && Mathf.Abs(local.y) <= _size.y * 0.5f && Mathf.Abs(local.z) <= _size.z * 0.5f;
        }

        private void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = _crowd >= 1f ? new Color(1f, 0.6f, 0.1f, 0.12f) : new Color(0.3f, 0.6f, 1f, 0.12f);
            Gizmos.DrawCube(Vector3.zero, _size);
            Gizmos.DrawWireCube(Vector3.zero, _size);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
