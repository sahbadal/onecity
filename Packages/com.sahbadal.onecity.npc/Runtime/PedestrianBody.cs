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
        private Animator _animator;
        private bool _hasSpeed;
        private string _shownAnimation = "";

        internal int CharacterIndex { get; set; }

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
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

        internal void ResetAnimation() => SetAnimation("", false);

        private void SetAnimation(string animation, bool isSitting)
        {
            // Capsules have no animation, so they shrink to show that someone is sitting.
            if (_animator == null)
            {
                transform.localScale = new Vector3(1f, isSitting ? 0.7f : 1f, 1f);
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
