using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Sets the import settings that walking people need. The files themselves are not changed.</summary>
    internal static class CharacterImporter
    {
        private const int MaxTextureSize = 1024;
        private const float NormalHeight = 1.75f;
        private const float MinHeight = 1.3f;
        private const float MaxHeight = 2.3f;

        public static bool HasBody(GameObject model) =>
            model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;

        public static void ImportCharacter(string path, string textureFolder)
        {
            Directory.CreateDirectory(textureFolder);
            AssetDatabase.Refresh();

            // The size must be final before Unity builds the human skeleton. A skeleton made at another size tears the body apart.
            ModelImporter importer = Get(path);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            // Simpler shapes for people further away. Unity picks one by size on screen.
            importer.generateMeshLods = true;
            importer.globalScale = 1f;
            importer.ExtractTextures(textureFolder);
            importer.SaveAndReimport();
            AssetDatabase.Refresh();
            SetUpTextures(textureFolder);

            float height = MeasureHeight(path);
            importer = Get(path);
            if (height > 0.001f && (height < MinHeight || height > MaxHeight))
                importer.globalScale = NormalHeight / height;
            MakeHuman(importer);
            importer.SaveAndReimport();
        }

        /// <summary>The avatar of a character with the same skeleton as this animation file, or null.</summary>
        public static Avatar FindAvatar(string animationPath, IEnumerable<string> characterPaths)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (Transform bone in AssetDatabase.LoadAssetAtPath<GameObject>(animationPath).GetComponentsInChildren<Transform>(true))
                bones[bone.name] = bone;

            foreach (string path in characterPaths)
            {
                var character = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (character.TryGetComponent(out Animator animator) && animator.avatar != null && HasSameBones(character, animator.avatar, bones))
                    return animator.avatar;
            }
            return null;
        }

        private static bool HasSameBones(GameObject character, Avatar avatar, Dictionary<string, Transform> bones)
        {
            const float tolerance = 0.05f;
            var own = new Dictionary<string, Transform>();
            foreach (Transform bone in character.GetComponentsInChildren<Transform>(true))
                own[bone.name] = bone;

            foreach (HumanBone human in avatar.humanDescription.human)
            {
                if (!bones.TryGetValue(human.boneName, out Transform other) || !own.TryGetValue(human.boneName, out Transform bone))
                    return false;
                // The hips move in the animation. All other bones keep their length.
                float length = bone.localPosition.magnitude;
                if (human.humanName != "Hips" && Mathf.Abs(length - other.localPosition.magnitude) > length * tolerance + 0.001f)
                    return false;
            }
            return true;
        }

        /// <summary>Lets Unity turn the animation into a human one.</summary>
        /// <param name="avatar">
        /// Of a character with the same skeleton. Without it Unity takes the first frame for the normal pose,
        /// and a foot that is bent in that frame stays bent on every character.
        /// </param>
        public static AnimationClip ImportAnimation(string path, string meaning, Avatar avatar)
        {
            // Starts clean. Leftovers of an earlier import can give a clip in which nothing moves.
            ModelImporter importer = Get(path);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.sourceAvatar = null;
            importer.importAnimation = true;
            importer.clipAnimations = new ModelImporterClipAnimation[0];
            importer.SaveAndReimport();

            importer = Get(path);
            MakeHuman(importer);
            if (avatar != null)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
            }
            importer.SaveAndReimport();

            // Now the skeleton is known, and the clips can be set up for it.
            importer = Get(path);
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.name = meaning;
                clip.loopTime = true;
                clip.loopPose = AnimationNames.IsMoving(meaning);
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;
                // The simulation moves people, so forward movement in the clip itself is left out.
                clip.lockRootPositionXZ = !AnimationNames.IsMoving(meaning);
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            return LoadClip(path);
        }

        private static AnimationClip LoadClip(string path)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                    return clip;
            }
            throw new System.InvalidOperationException($"'{Path.GetFileName(path)}' contains no animation. Download it again.");
        }

        private static ModelImporter Get(string path) => (ModelImporter)AssetImporter.GetAtPath(path);

        private static void MakeHuman(ModelImporter importer)
        {
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.autoGenerateAvatarMappingIfUnspecified = true;

            // Forget a skeleton from an earlier import, which may have had another size.
            HumanDescription description = importer.humanDescription;
            description.human = new HumanBone[0];
            description.skeleton = new SkeletonBone[0];
            importer.humanDescription = description;
        }

        private static void SetUpTextures(string folder)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                    continue;

                importer.maxTextureSize = MaxTextureSize;
                if (Path.GetFileName(path).IndexOf("normal", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static float MeasureHeight(string path)
        {
            GameObject instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var bounds = new Bounds(instance.transform.position, Vector3.zero);
            foreach (SkinnedMeshRenderer renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                bounds.Encapsulate(renderer.bounds);
            Object.DestroyImmediate(instance);
            return bounds.max.y;
        }
    }
}
