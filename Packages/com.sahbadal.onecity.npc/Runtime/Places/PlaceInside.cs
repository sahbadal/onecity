using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    public enum InsideStopKind
    {
        [Tooltip("Something to look at, such as a shelf.")]
        Look,
        [Tooltip("The counter. People stand in line behind this point.")]
        Pay,
        [Tooltip("A chair.")]
        Sit,
        [Tooltip("Where someone works, for example behind the counter.")]
        Work
    }

    /// <summary>
    /// A shop or café with a real inside. Put it next to the Place. People walk in through the door, look around, pay, sit down and leave.
    /// Without it, people who go inside are out of sight until they come out.
    /// </summary>
    [AddComponentMenu("OneCity/Place Inside")]
    [RequireComponent(typeof(Place))]
    [DisallowMultipleComponent]
    public sealed class PlaceInside : MonoBehaviour
    {
        [Serializable]
        public struct Stop
        {
            public InsideStopKind Kind;
            public Vector3 Position;
            [Tooltip("Which way people look there, in degrees.")]
            public float Turn;
            [Tooltip("Animator bool that is on there. Empty = Look, Buy, Sit or Work.")]
            public string Animation;
        }

        [Tooltip("The way through the shop. The first point is the door. People walk along this line and leave it only for a stop, so keep it clear of furniture.")]
        [SerializeField] private List<Vector3> _way = new List<Vector3>();
        [SerializeField] private List<Stop> _stops = new List<Stop>();

        public List<Vector3> Way => _way;
        public List<Stop> Stops => _stops;
        public Vector3 GetWay(int index) => transform.TransformPoint(_way[index]);
        public Vector3 GetStop(int index) => transform.TransformPoint(_stops[index].Position);

        public Vector3 GetStopForward(int index)
        {
            Vector3 forward = transform.rotation * (Quaternion.Euler(0f, _stops[index].Turn, 0f) * Vector3.forward);
            forward.y = 0f;
            return forward.normalized;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 1f);
            for (int i = 0; i < _way.Count; i++)
            {
                Gizmos.DrawWireSphere(GetWay(i), i == 0 ? 0.3f : 0.12f);
                if (i > 0)
                    Gizmos.DrawLine(GetWay(i - 1), GetWay(i));
            }
            for (int i = 0; i < _stops.Count; i++)
            {
                Gizmos.color = _stops[i].Kind == InsideStopKind.Pay ? new Color(1f, 0.8f, 0.3f)
                    : _stops[i].Kind == InsideStopKind.Work ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.4f, 0.9f);
                Gizmos.DrawWireSphere(GetStop(i), 0.2f);
                Gizmos.DrawLine(GetStop(i), GetStop(i) + GetStopForward(i) * 0.5f);
            }
        }
    }
}
