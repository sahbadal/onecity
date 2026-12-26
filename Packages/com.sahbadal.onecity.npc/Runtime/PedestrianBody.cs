using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>
    /// The visible character. If its Animator has a float named "Speed", it receives metres per second.
    /// While a place is used, the bool named in the Place Type is on.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PedestrianBody : MonoBehaviour
    {
        private static readonly int s_speed = Animator.StringToHash("Speed");

        private readonly HashSet<int> _bools = new HashSet<int>();
        private Animator _animator;
        private bool _hasSpeed;
        private PlaceType _shownPlace;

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

        internal void Show(in Pedestrian person, PlaceType usedPlace)
        {
            transform.SetPositionAndRotation(person.Position, Quaternion.LookRotation(person.Forward));
            if (_hasSpeed)
                _animator.SetFloat(s_speed, person.Speed);

            ShowPlace(usedPlace);
        }

        internal void StopUsingPlace() => ShowPlace(null);

        private void ShowPlace(PlaceType place)
        {
            if (place == _shownPlace)
                return;
            SetAnimation(_shownPlace, false);
            SetAnimation(place, true);
            _shownPlace = place;
        }

        private void SetAnimation(PlaceType place, bool isOn)
        {
            if (place == null)
                return;

            // Capsules have no animation, so they shrink to show that someone is sitting.
            if (_animator == null)
            {
                transform.localScale = new Vector3(1f, isOn && place.IsSeat ? 0.7f : 1f, 1f);
                return;
            }

            int parameter = Animator.StringToHash(place.Animation);
            if (_bools.Contains(parameter))
                _animator.SetBool(parameter, isOn);
        }
    }
}
