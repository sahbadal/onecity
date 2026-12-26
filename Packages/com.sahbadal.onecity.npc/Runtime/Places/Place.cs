using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>One bench, stall, shop or stop. Its blue arrow (Z) points away from the front, towards the footpath.</summary>
    [AddComponentMenu("OneCity/Place")]
    [DisallowMultipleComponent]
    public sealed class Place : MonoBehaviour
    {
        private const float QueueSpacing = 0.7f;

        [SerializeField] private PlaceType _type;
        [SerializeField, Min(1)] private int _spots = 1;
        [SerializeField] private bool _queueOnLeft;
        [SerializeField, HideInInspector] private Transform _source;

        public PlaceType Type => _type;
        public int Spots => _spots;

        /// <summary>The city object this place was made for, if Find Places made it.</summary>
        public Transform Source => _source;

        public void Set(PlaceType type, int spots, Transform source = null)
        {
            _type = type;
            _spots = Mathf.Max(1, spots);
            _source = source;
        }

        public Vector3 GetSpot(int index) => ToWorld((index - (_spots - 1) * 0.5f) * _type.SpotSpacing);

        // The queue runs along the front, so it does not block the footpath.
        public Vector3 GetQueueSpot(int index)
        {
            float side = _queueOnLeft ? 1f : -1f;
            return ToWorld(side * ((_spots - 1) * 0.5f * _type.SpotSpacing + (index + 1) * QueueSpacing));
        }

        // Beside the front, on the side without the queue.
        public Vector3 GetWorkerSpot(int index)
        {
            if (_type.WorkInside)
                return transform.position;
            float side = _queueOnLeft ? -1f : 1f;
            float sideways = side * ((_spots - 1) * 0.5f * _type.SpotSpacing + 0.9f + index * QueueSpacing);
            return transform.position + Flat(transform.right) * sideways + Flat(transform.forward) * 0.25f;
        }

        public Vector3 GetWorkerForward() => Flat(transform.forward);
        public Vector3 GetSpotForward() => _type.IsSeat ? Flat(transform.forward) : -Flat(transform.forward);
        public Vector3 GetQueueForward() => Flat(transform.right) * (_queueOnLeft ? -1f : 1f);

        // Ignores the scale of the object, so spacing is always in metres.
        private Vector3 ToWorld(float sideways) =>
            transform.position + Flat(transform.right) * sideways + Flat(transform.forward) * _type.Distance;

        private static Vector3 Flat(Vector3 direction)
        {
            direction.y = 0f;
            return direction.normalized;
        }

        private void OnDrawGizmos()
        {
            if (_type == null)
                return;

            Gizmos.color = new Color(1f, 0.4f, 0.9f);
            for (int i = 0; i < _spots; i++)
            {
                Gizmos.DrawWireSphere(GetSpot(i), 0.2f);
                Gizmos.DrawLine(GetSpot(i), GetSpot(i) + GetSpotForward() * 0.4f);
            }

            Gizmos.color = new Color(0.4f, 1f, 0.5f);
            for (int i = 0; i < _type.Workers && !_type.WorkInside; i++)
                Gizmos.DrawWireSphere(GetWorkerSpot(i), 0.2f);

            Gizmos.color = new Color(1f, 0.8f, 0.3f);
            for (int i = 0; i < _type.QueueLength; i++)
                Gizmos.DrawWireSphere(GetQueueSpot(i), 0.12f);
        }
    }
}
