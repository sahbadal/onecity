using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>
    /// The visible character. If its Animator has a float named "Speed", it receives metres per second.
    /// While a person does something, the bool named in the NPC Action or Place Type is on.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PedestrianBody : MonoBehaviour
    {
        private static readonly int s_speed = Animator.StringToHash("Speed");

        private readonly HashSet<int> _bools = new HashSet<int>();
        private const float MaxHeadTurn = 70f;
        private const float HeadTurnSpeed = 6f;

        private Animator _animator;
        private Transform _head;
        private Vector3 _lookTarget;
        private float _lookWeight;
        private bool _isLooking;
        private Quaternion _headRest;

        internal PlayerAttention Attention;
        private bool _hasSpeed;
        private string _shownAnimation = "";

        internal int CharacterIndex { get; set; }

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            _head = FindHead();
            if (_head != null)
                _headRest = _head.localRotation;
            if (_animator == null)
                return;

            _animator.applyRootMotion = false;
            foreach (AnimatorControllerParameter parameter in _animator.parameters)
            {
                _hasSpeed |= parameter.nameHash == s_speed && parameter.type == AnimatorControllerParameterType.Float;
                if (parameter.type == AnimatorControllerParameterType.Bool)
                    _bools.Add(parameter.nameHash);
            }
        }

        internal void Show(in Pedestrian person, string animation, bool isSitting)
        {
            if (person.IsInside == gameObject.activeSelf)
                gameObject.SetActive(!person.IsInside);
            if (person.IsInside)
                return;

            transform.SetPositionAndRotation(person.Position, Quaternion.LookRotation(person.Forward));
            if (_hasSpeed)
                _animator.SetFloat(s_speed, person.Speed);

            SetAnimation(animation, isSitting);
        }

        /// <summary>Turns the head towards a point, or back to normal when there is nothing to look at.</summary>
        internal void LookAt(bool isLooking, Vector3 target)
        {
            _isLooking = isLooking;
            if (isLooking)
                _lookTarget = target;
        }

        // After the Animator has posed the head for this frame.
        private void LateUpdate()
        {
            if (_head == null)
                return;

            _lookWeight = Mathf.MoveTowards(_lookWeight, _isLooking ? 1f : 0f, Time.deltaTime * HeadTurnSpeed * 0.5f);
            if (_animator == null)
                _head.localRotation = _headRest;
            if (_lookWeight <= 0f)
                return;

            Vector3 toTarget = _lookTarget - _head.position;
            toTarget.y = Mathf.Clamp(toTarget.y, -0.5f, 0.5f);
            float angle = Mathf.Clamp(Vector3.SignedAngle(transform.forward, new Vector3(toTarget.x, 0f, toTarget.z), Vector3.up), -MaxHeadTurn, MaxHeadTurn);
            float smooth = _lookWeight * _lookWeight * (3f - 2f * _lookWeight);
            _head.rotation = Quaternion.AngleAxis(angle * smooth, Vector3.up) * _head.rotation;
        }

        private Transform FindHead()
        {
            if (_animator != null && _animator.isHuman)
                return _animator.GetBoneTransform(HumanBodyBones.Head);
            foreach (Transform child in GetComponentsInChildren<Transform>())
            {
                if (child.name.EndsWith("Head", System.StringComparison.OrdinalIgnoreCase))
                    return child;
            }
            return null;
        }

        internal void ResetAnimation()
        {
            SetAnimation("", false);
            _isLooking = false;
            _lookWeight = 0f;
            Attention = default;
        }

        private void SetAnimation(string animation, bool isSitting)
        {
            // Capsules have no animation, so they shrink to sit and nod to talk.
            if (_animator == null)
            {
                float nod = animation == "Talk" ? Mathf.Sin(Time.time * 9f) * 0.03f : animation == "Greet" ? Mathf.Sin(Time.time * 14f) * 0.08f : 0f;
                transform.localScale = new Vector3(1f, (isSitting ? 0.7f : 1f) + nod, 1f);
                return;
            }

            if (animation == _shownAnimation)
                return;
            SetBool(_shownAnimation, false);
            SetBool(animation, true);
            _shownAnimation = animation;
        }

        private void SetBool(string parameter, bool isOn)
        {
            int id = Animator.StringToHash(parameter);
            if (_bools.Contains(id))
                _animator.SetBool(id, isOn);
        }
    }
}
