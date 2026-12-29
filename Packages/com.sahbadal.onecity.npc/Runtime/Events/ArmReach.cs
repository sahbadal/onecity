using UnityEngine;

namespace OneCity.Npc
{
    // Bends the right arm so that the hand reaches a point, whatever the animation does with it.
    internal sealed class ArmReach
    {
        private readonly Transform _upper;
        private readonly Transform _lower;
        private readonly Transform _hand;

        private ArmReach(Transform upper, Transform lower, Transform hand)
        {
            _upper = upper;
            _lower = lower;
            _hand = hand;
        }

        public static ArmReach Find(Animator animator)
        {
            if (animator == null || !animator.isHuman)
                return null;
            Transform upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            return upper != null && lower != null && hand != null ? new ArmReach(upper, lower, hand) : null;
        }

        /// <param name="elbow">The direction in which the elbow points.</param>
        /// <param name="weight">0 leaves the arm as it is, 1 reaches the point.</param>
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
    }
}
