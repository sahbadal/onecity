using UnityEngine;

namespace OneCity.Npc
{
    public enum HoldStyle
    {
        [Tooltip("Stays upright and the hand reaches for it, like an umbrella.")]
        Upright,
        [Tooltip("Lies in the palm, like a phone or a cup. Z of the object points along the fingers and Y to the thumb.")]
        InHand,
        [Tooltip("Hangs down from the hand, like a bag.")]
        Hanging
    }

    /// <summary>Put this on something that people hold, such as an umbrella or a phone. Its pivot is where the palm goes.</summary>
    [AddComponentMenu("OneCity/Carried Prop")]
    [DisallowMultipleComponent]
    public sealed class CarriedProp : MonoBehaviour
    {
        private const float SittingDrop = 0.42f;
        private const float BlendSeconds = 0.3f;
        // This part of each bite or sip the hand is on its way or at the mouth.
        private const float BiteShare = 0.45f;

        [SerializeField] private HoldStyle _style = HoldStyle.Upright;
        [SerializeField] private bool _leftHand;

        [Tooltip("Where it is held when no animation moves the arm. Seen from the feet of a person of 1.75 m: right, up, forward.")]
        [SerializeField] private Vector3 _hold = new Vector3(0.2f, 1.22f, 0.3f);
        [Tooltip("In Hand only: which way the fingers point there.")]
        [SerializeField] private Vector3 _fingers = Vector3.forward;
        [Tooltip("In Hand only: which way the thumb points there.")]
        [SerializeField] private Vector3 _thumb = Vector3.up;

        [Header("While using it")]
        [Tooltip("Seconds between bites or sips. 0 = it stays where it is held.")]
        [SerializeField, Min(0f)] private float _biteSeconds;
        [SerializeField] private Vector3 _mouth = new Vector3(0.02f, 1.5f, 0.17f);
        [Tooltip("The person looks down at it, as at a phone.")]
        [SerializeField] private bool _isLookedAt;

        [Header("Taking it out and putting it away")]
        [Tooltip("It opens from this part of its width.")]
        [SerializeField, Range(0.01f, 1f)] private float _foldedWidth = 0.1f;
        [SerializeField, Min(0.05f)] private float _openSeconds = 0.6f;

        private float _open;
        private float _drop;
        private float _animated;
        private float _useTime;
        private bool _isHeld;

        internal bool IsPutAway => !_isHeld && _open <= 0f;
        internal bool IsLeftHand => _leftHand;

        /// <summary>From 0 to 1: how far the head bows to it.</summary>
        internal float Bow => _isLookedAt ? Mathf.SmoothStep(0f, 1f, _open * 2f) * (1f - _animated) : 0f;

        internal void Hold(bool isHeld)
        {
            _isHeld = isHeld;
            if (isHeld)
                gameObject.SetActive(true);
        }

        internal void PutAwayAtOnce()
        {
            _isHeld = false;
            _open = 0f;
            _drop = 0f;
            _animated = 0f;
            gameObject.SetActive(false);
        }

        /// <param name="arm">Null for a body without arms.</param>
        /// <param name="size">1 for a person of normal height.</param>
        /// <param name="isAnimated">An animation moves the hand, so the prop only follows it.</param>
        internal void Move(Transform body, ArmReach arm, float size, bool isSitting, bool isUsed, bool isAnimated, float dt)
        {
            _open = Mathf.MoveTowards(_open, _isHeld ? 1f : 0f, dt / _openSeconds);
            _drop = Mathf.MoveTowards(_drop, isSitting ? SittingDrop : 0f, dt);
            _animated = Mathf.MoveTowards(_animated, isAnimated ? 1f : 0f, dt / BlendSeconds);
            _useTime = isUsed ? _useTime + dt : 0f;
            if (IsPutAway)
            {
                gameObject.SetActive(false);
                return;
            }

            // The arm comes up first, then the thing itself appears or opens.
            float raised = Mathf.SmoothStep(0f, 1f, _open * 2f);
            float shown = Mathf.Lerp(_foldedWidth, 1f, Mathf.SmoothStep(0f, 1f, _open * 2f - 1f));
            transform.localScale = _style == HoldStyle.Upright ? new Vector3(shown, 1f, shown) : Vector3.one * shown;

            if (_style == HoldStyle.Hanging && arm != null)
            {
                arm.GetPalm(out Vector3 palm, out _);
                transform.SetPositionAndRotation(palm, body.rotation);
                return;
            }

            Vector3 local = Vector3.Lerp(_hold + Vector3.down * _drop, _mouth + Vector3.down * _drop, GetBite()) * size;
            Vector3 position = body.TransformPoint(local);
            float side = _leftHand ? -1f : 1f;
            Vector3 elbow = body.rotation * new Vector3(side, -1.5f, -0.3f);
            if (_style == HoldStyle.Upright)
            {
                transform.SetPositionAndRotation(position, body.rotation);
                arm?.Reach(position, elbow, raised);
                return;
            }

            Quaternion rotation = body.rotation * Quaternion.LookRotation(_fingers, _thumb);
            if (arm != null)
            {
                float weight = raised * (1f - _animated);
                if (weight > 0f)
                    arm.ReachWithPalm(position, rotation, elbow, weight);
                arm.GetPalm(out position, out rotation);
            }
            transform.SetPositionAndRotation(position, rotation);
        }

        private float GetBite()
        {
            if (_biteSeconds <= 0f || _useTime <= 0f)
                return 0f;
            float part = Mathf.Repeat(_useTime / _biteSeconds, 1f) / BiteShare;
            return part >= 1f ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.Min(part, 1f - part) * 3f);
        }
    }
}
