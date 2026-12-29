using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>Put this on something that people hold, such as an umbrella. Its pivot is where the hand goes.</summary>
    [AddComponentMenu("OneCity/Carried Prop")]
    [DisallowMultipleComponent]
    public sealed class CarriedProp : MonoBehaviour
    {
        private const float SittingDrop = 0.42f;

        [Tooltip("Where the right hand holds it, seen from the feet: right, up, forward.")]
        [SerializeField] private Vector3 _hold = new Vector3(0.2f, 1.22f, 0.3f);

        [Tooltip("Folds sideways to this part of its width when it is put away.")]
        [SerializeField, Range(0.01f, 1f)] private float _foldedWidth = 0.1f;
        [SerializeField, Min(0.05f)] private float _openSeconds = 0.6f;

        private float _open;
        private float _drop;
        private bool _isHeld;

        /// <summary>From 0 to 1: how far the arm is raised.</summary>
        internal float Raised => Mathf.SmoothStep(0f, 1f, _open * 2f);
        internal bool IsPutAway => !_isHeld && _open <= 0f;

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
            gameObject.SetActive(false);
        }

        internal void Move(bool isSitting, float dt)
        {
            _open = Mathf.MoveTowards(_open, _isHeld ? 1f : 0f, dt / _openSeconds);
            _drop = Mathf.MoveTowards(_drop, isSitting ? SittingDrop : 0f, dt);
            if (IsPutAway)
            {
                gameObject.SetActive(false);
                return;
            }

            // The arm comes up first, then it opens.
            float width = Mathf.Lerp(_foldedWidth, 1f, Mathf.SmoothStep(0f, 1f, _open * 2f - 1f));
            transform.localPosition = _hold + Vector3.down * _drop;
            transform.localScale = new Vector3(width, 1f, width);
        }
    }
}
