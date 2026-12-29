using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Builds the Animator Controller: standing, walking and running by speed, and one state per special animation.</summary>
    internal static class PedestrianAnimator
    {
        private const float RunSpeed = 3.8f;
        private const float FastWalk = 1.35f;
        private const float BlendSeconds = 0.25f;

        /// <param name="clips">Animations by meaning. Idle and Walk must be there.</param>
        /// <param name="walkSpeed">Metres per second that fit the walk animation.</param>
        public static AnimatorController Create(string path, IReadOnlyDictionary<string, AnimationClip> clips, float walkSpeed)
        {
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Offset", AnimatorControllerParameterType.Float);

            AnimatorState moving = AddMovement(controller, clips, walkSpeed);
            int row = 0;
            foreach (KeyValuePair<string, AnimationClip> pair in clips)
            {
                bool isMovement = pair.Key == AnimationNames.Idle || AnimationNames.IsMoving(pair.Key);
                if (isMovement || pair.Key == AnimationNames.Greet)
                    continue;
                controller.AddParameter(pair.Key, AnimatorControllerParameterType.Bool);
                AddSpecial(controller.layers[0].stateMachine, moving, pair.Key, pair.Value, row++);
            }

            if (clips.TryGetValue(AnimationNames.Greet, out AnimationClip greet))
                AddGreeting(controller, greet);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorState AddMovement(AnimatorController controller, IReadOnlyDictionary<string, AnimationClip> clips, float walkSpeed)
        {
            AnimatorState state = controller.CreateBlendTreeInController("Moving", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(clips[AnimationNames.Idle], 0f);
            tree.AddChild(clips[AnimationNames.Walk], walkSpeed * 0.5f);
            tree.AddChild(clips[AnimationNames.Walk], walkSpeed);
            tree.AddChild(clips[AnimationNames.Walk], walkSpeed * FastWalk);
            if (clips.TryGetValue(AnimationNames.Run, out AnimationClip run))
                tree.AddChild(run, RunSpeed);

            // Slow and fast walking use the same steps at another speed, so feet do not slide and running does not mix in.
            ChildMotion[] children = tree.children;
            children[1].timeScale = 0.5f;
            children[3].timeScale = FastWalk;
            tree.children = children;

            UseOffset(state);
            controller.layers[0].stateMachine.defaultState = state;
            return state;
        }

        private static void AddSpecial(AnimatorStateMachine machine, AnimatorState moving, string stateName, AnimationClip clip, int row)
        {
            AnimatorState state = machine.AddState(stateName, new Vector3(600f, row * 70f, 0f));
            state.motion = clip;
            UseOffset(state);
            Connect(moving, state, stateName);
        }

        // On its own layer with only the arms, so that people can wave while walking.
        private static void AddGreeting(AnimatorController controller, AnimationClip clip)
        {
            controller.AddParameter(AnimationNames.Greet, AnimatorControllerParameterType.Bool);
            controller.AddLayer("Arms");

            var mask = new AvatarMask { name = "Arms" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                bool isArm = part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(part, isArm);
            }
            AssetDatabase.AddObjectToAsset(mask, controller);

            AnimatorControllerLayer[] layers = controller.layers;
            layers[1].defaultWeight = 1f;
            layers[1].avatarMask = mask;
            controller.layers = layers;

            AnimatorStateMachine machine = controller.layers[1].stateMachine;
            AnimatorState nothing = machine.AddState("Nothing");
            machine.defaultState = nothing;
            AnimatorState greet = machine.AddState(AnimationNames.Greet);
            greet.motion = clip;
            Connect(nothing, greet, AnimationNames.Greet);
        }

        private static void Connect(AnimatorState from, AnimatorState to, string parameter)
        {
            AddTransition(from, to, AnimatorConditionMode.If, parameter);
            AddTransition(to, from, AnimatorConditionMode.IfNot, parameter);
        }

        private static void AddTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, string parameter)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.AddCondition(mode, 0f, parameter);
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = BlendSeconds;
        }

        // Each person starts at another moment of the clip, so a crowd never walks in step.
        private static void UseOffset(AnimatorState state)
        {
            // Puts the feet where the animation had them. Legs of another shape would stand too wide or tilt.
            state.iKOnFeet = true;
            state.cycleOffsetParameterActive = true;
            state.cycleOffsetParameter = "Offset";
        }
    }
}
