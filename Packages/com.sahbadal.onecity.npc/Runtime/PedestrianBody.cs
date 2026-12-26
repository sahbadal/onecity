using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>The visible character. If its Animator has a float named "Speed", it receives metres per second.</summary>
    [DisallowMultipleComponent]
    public sealed class PedestrianBody : MonoBehaviour
    {
        private static readonly int s_speed = Animator.StringToHash("Speed");

        private Animator _animator;
        private bool _hasSpeed;

        internal int CharacterIndex { get; set; }

        private void Awake()
        {
            _animator = GetComponentInChildren<Animator>();
            if (_animator == null)
                return;

            _animator.applyRootMotion = false;
            foreach (AnimatorControllerParameter parameter in _animator.parameters)
                _hasSpeed |= parameter.nameHash == s_speed && parameter.type == AnimatorControllerParameterType.Float;
        }

        internal void Show(in Pedestrian person)
        {
            transform.SetPositionAndRotation(person.Position, Quaternion.LookRotation(person.Forward));
            if (_hasSpeed)
                _animator.SetFloat(s_speed, person.Speed);
        }
    }
}
