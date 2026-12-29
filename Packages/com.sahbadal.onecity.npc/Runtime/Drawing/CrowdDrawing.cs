using System;
using UnityEngine;

namespace OneCity.Npc
{
    public enum CrowdPlatform
    {
        Automatic,
        Desktop,
        Mobile
    }

    /// <summary>How much of the crowd is drawn on one kind of device. People who are not drawn still live their day.</summary>
    [Serializable]
    public sealed class CrowdDrawing
    {
        [Tooltip("Up to this distance people are fully animated and have shadows.")]
        [SerializeField, Min(1f)] private float _fullDetailDistance;
        [SerializeField, Min(0)] private int _maxFullDetail;

        [Tooltip("Beyond this distance nobody is drawn.")]
        [SerializeField, Min(1f)] private float _visibleDistance;
        [SerializeField, Min(0)] private int _maxVisible;

        [Tooltip("How often per second people further away move their arms and legs.")]
        [SerializeField, Range(5f, 60f)] private float _farAnimationRate;

        [Tooltip("If the game runs slower than this, less of the crowd is drawn until it is fast enough again. 0 = off.")]
        [SerializeField, Range(0f, 144f)] private float _keepFrameRate;

        public CrowdDrawing(float fullDetailDistance, int maxFullDetail, float visibleDistance, int maxVisible, float farAnimationRate,
            float keepFrameRate = 0f)
        {
            _fullDetailDistance = fullDetailDistance;
            _maxFullDetail = maxFullDetail;
            _visibleDistance = visibleDistance;
            _maxVisible = maxVisible;
            _farAnimationRate = farAnimationRate;
            _keepFrameRate = keepFrameRate;
        }

        public float FullDetailDistance => Mathf.Min(_fullDetailDistance, _visibleDistance);
        public int MaxFullDetail => _maxFullDetail;
        public float VisibleDistance => _visibleDistance;
        public int MaxVisible => _maxVisible;
        public float FarAnimationRate => _farAnimationRate;
        public float KeepFrameRate => _keepFrameRate;
    }
}
