using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Plays the animations on a character and measures whether it really stands, walks and sits.</summary>
    internal static class CharacterCheck
    {
        private const float MaxSize = 3f;

        /// <param name="report">Gets the measurements.</param>
        public static bool IsHealthy(GameObject character, IReadOnlyDictionary<string, AnimationClip> clips, StringBuilder report)
        {
            GameObject instance = Object.Instantiate(character, Vector3.zero, Quaternion.identity);
            try
            {
                var animator = instance.GetComponent<Animator>();
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                Transform foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                float restHead = head.position.y;
                float restHips = hips.position.y;
                float restHand = hand.position.y;

                clips[AnimationNames.Idle].SampleAnimation(instance, 0.5f);
                float idleHead = head.position.y;
                float handDrop = restHand - hand.position.y;
                Vector3 size = MeasureBody(instance);
                bool canStand = idleHead > restHead * 0.8f && idleHead < restHead * 1.15f && handDrop > 0.2f
                    && size.x < MaxSize && size.y < MaxSize && size.z < MaxSize;

                float stride = MeasureStride(clips[AnimationNames.Walk], instance, foot, out float lowestFoot, out float highestHead);
                bool canWalk = stride > 0.25f && stride < 2f && lowestFoot > -0.15f && lowestFoot < 0.3f && highestHead < restHead * 1.15f;

                Quaternion restLeft = MeasureRest(character, HumanBodyBones.LeftFoot);
                Quaternion restRight = MeasureRest(character, HumanBodyBones.RightFoot);
                string tilt = "";
                foreach (string moving in new[] { AnimationNames.Walk, AnimationNames.Run })
                {
                    if (!clips.TryGetValue(moving, out AnimationClip clip))
                        continue;
                    tilt += $" {moving} left {MeasureTilt(clip, instance, foot, restLeft):F0}, right "
                        + $"{MeasureTilt(clip, instance, animator.GetBoneTransform(HumanBodyBones.RightFoot), restRight):F0}.";
                }

                float sitHips = 0f;
                bool canSit = true;
                if (clips.TryGetValue("Sit", out AnimationClip sit))
                {
                    sit.SampleAnimation(instance, 0.5f);
                    sitHips = hips.position.y;
                    canSit = sitHips > restHips * 0.3f && sitHips < restHips * 0.85f;
                }

                report.AppendLine($"  {character.name}: scale {animator.humanScale:F3}, head {restHead:F2} -> {idleHead:F2}, hand drop {handDrop:F2}, size {size}, "
                    + $"stride {stride:F2}, lowest foot {lowestFoot:F2}, sitting hips {restHips:F2} -> {sitHips:F2}. "
                    + $"Stands: {canStand}, walks: {canWalk}, sits: {canSit}. Foot tilt in degrees:{tilt}");
                return canStand && canWalk && canSit;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static Quaternion MeasureRest(GameObject character, HumanBodyBones bone)
        {
            GameObject instance = Object.Instantiate(character, Vector3.zero, Quaternion.identity);
            Quaternion rest = instance.GetComponent<Animator>().GetBoneTransform(bone).rotation;
            Object.DestroyImmediate(instance);
            return rest;
        }

        // How far the sole is from flat at the moment when the foot stands on the ground.
        private static float MeasureTilt(AnimationClip clip, GameObject instance, Transform foot, Quaternion rest)
        {
            const int samples = 24;
            float tilt = float.MaxValue;
            float lowest = float.MaxValue;
            for (int i = 0; i < samples; i++)
            {
                clip.SampleAnimation(instance, clip.length * i / samples);
                if (foot.position.y >= lowest)
                    continue;
                lowest = foot.position.y;
                tilt = Vector3.Angle(foot.rotation * Quaternion.Inverse(rest) * Vector3.up, Vector3.up);
            }
            return tilt;
        }

        /// <summary>Metres per second at which the feet of this animation do not slide. Each foot covers one stride per loop.</summary>
        public static float MeasureWalkSpeed(GameObject character, AnimationClip walk)
        {
            GameObject instance = Object.Instantiate(character, Vector3.zero, Quaternion.identity);
            Transform foot = instance.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.LeftFoot);
            float stride = MeasureStride(walk, instance, foot, out _, out _);
            Object.DestroyImmediate(instance);
            return Mathf.Clamp(stride * 2f / walk.length, 0.8f, 2f);
        }

        private static float MeasureStride(AnimationClip walk, GameObject instance, Transform foot, out float lowestFoot, out float highestHead)
        {
            const int samples = 12;
            Transform head = instance.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            float front = float.MinValue;
            float back = float.MaxValue;
            lowestFoot = float.MaxValue;
            highestHead = float.MinValue;
            for (int i = 0; i < samples; i++)
            {
                walk.SampleAnimation(instance, walk.length * i / samples);
                front = Mathf.Max(front, foot.position.z);
                back = Mathf.Min(back, foot.position.z);
                lowestFoot = Mathf.Min(lowestFoot, foot.position.y);
                highestHead = Mathf.Max(highestHead, head.position.y);
            }
            return front - back;
        }

        private static Vector3 MeasureBody(GameObject instance)
        {
            var mesh = new Mesh();
            Vector3 largest = Vector3.zero;
            foreach (SkinnedMeshRenderer renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.BakeMesh(mesh, true);
                mesh.RecalculateBounds();
                largest = Vector3.Max(largest, mesh.bounds.size);
            }
            Object.DestroyImmediate(mesh);
            return largest;
        }
    }
}
