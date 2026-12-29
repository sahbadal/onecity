using UnityEngine;

namespace OneCity.Npc
{
    // One arm of a character: where its palm is, and how to bend it so that the palm gets somewhere else.
    internal sealed class ArmReach
    {
        private const float PalmFromWrist = 0.09f;
        private const float PalmDepth = 0.035f;

        private readonly Transform _upper;
        private readonly Transform _lower;
        private readonly Transform _hand;
        private readonly Transform _middle;
        private readonly Transform _index;
        private readonly Transform _little;
        private readonly float _palmSide;
        private readonly float _size;

        private ArmReach(Animator animator, bool isRight, float size)
        {
            _upper = animator.GetBoneTransform(isRight ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            _lower = animator.GetBoneTransform(isRight ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            _hand = animator.GetBoneTransform(isRight ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            _middle = animator.GetBoneTransform(isRight ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            _index = animator.GetBoneTransform(isRight ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
            _little = animator.GetBoneTransform(isRight ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
            _palmSide = isRight ? -1f : 1f;
            _size = size;
        }

        /// <summary>How much larger the whole body is shown.</summary>
        public float Scale { get; set; } = 1f;

        /// <param name="size">1 for a person of normal height.</param>
        public static ArmReach Find(Animator animator, bool isRight, float size)
        {
            if (animator == null || !animator.isHuman)
                return null;
            var arm = new ArmReach(animator, isRight, size);
            return arm._upper != null && arm._lower != null && arm._hand != null ? arm : null;
        }

        /// <summary>The middle of the palm. Z points along the fingers and Y to the side of the thumb.</summary>
        public void GetPalm(out Vector3 position, out Quaternion rotation)
        {
            rotation = GetHandRotation();
            position = _hand.position + GetPalmOffset(rotation);
        }

        /// <param name="elbow">The direction in which the elbow points.</param>
        /// <param name="weight">0 leaves the arm as it is, 1 gets there.</param>
        public void ReachWithPalm(Vector3 palm, Quaternion rotation, Vector3 elbow, float weight)
        {
            Reach(palm - GetPalmOffset(rotation), elbow, weight);
            Quaternion turned = rotation * Quaternion.Inverse(GetHandRotation()) * _hand.rotation;
            _hand.rotation = Quaternion.Slerp(_hand.rotation, turned, weight);
        }

        /// <summary>Brings the wrist to a point and leaves the hand as it is.</summary>
        public void Reach(Vector3 target, Vector3 elbow, float weight)
        {
            Vector3 shoulder = _upper.position;
            float upperLength = Vector3.Distance(shoulder, _lower.position);
            float lowerLength = Vector3.Distance(_lower.position, _hand.position);
            Vector3 toTarget = Vector3.Lerp(_hand.position, target, weight) - shoulder;
            float distance = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.01f, upperLength + lowerLength - 0.01f);
            Vector3 direction = toTarget.normalized;

            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float aside = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 sideways = (elbow - direction * Vector3.Dot(elbow, direction)).normalized;
            Vector3 currentElbow = _lower.position - shoulder;
            Vector3 currentSide = (currentElbow - direction * Vector3.Dot(currentElbow, direction)).normalized;
            sideways = Vector3.Lerp(currentSide, sideways, weight).normalized;

            Vector3 elbowPoint = shoulder + direction * along + sideways * aside;
            _upper.rotation = Quaternion.FromToRotation(_lower.position - shoulder, elbowPoint - shoulder) * _upper.rotation;
            _lower.rotation = Quaternion.FromToRotation(_hand.position - _lower.position, shoulder + direction * distance - _lower.position) * _lower.rotation;
        }

        // Measured from the fingers, because every skeleton has its own idea of which way a hand bone points.
        private Quaternion GetHandRotation()
        {
            Vector3 fingers = _middle != null ? _middle.position - _hand.position : _hand.position - _lower.position;
            Vector3 thumb = _index != null && _little != null ? _index.position - _little.position : Vector3.up;
            return Quaternion.LookRotation(fingers, thumb);
        }

        private Vector3 GetPalmOffset(Quaternion rotation) =>
            (rotation * new Vector3(_palmSide * PalmDepth, 0f, PalmFromWrist)) * (_size * Scale);
    }
}
