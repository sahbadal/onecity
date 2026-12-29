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
            importer.generateMeshLods = false;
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

        /// <summary>Lets Unity turn the animation into a human one. Works for every skeleton that Unity recognises.</summary>
        public static AnimationClip ImportAnimation(string path, string meaning)
        {
            // Starts clean. Leftovers of an earlier import can give a clip in which nothing moves.
            ModelImporter importer = Get(path);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.importAnimation = true;
            importer.clipAnimations = new ModelImporterClipAnimation[0];
            importer.SaveAndReimport();

            importer = Get(path);
            MakeHuman(importer);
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
