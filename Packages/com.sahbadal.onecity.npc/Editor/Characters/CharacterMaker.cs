using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace OneCity.Npc.Editor
{
    /// <summary>Turns a folder of character and animation files into ready pedestrians.</summary>
    public static class CharacterMaker
    {
        private const string AnimationFolder = "Animations";
        private const string ReportName = "Report.txt";

        /// <summary>Makes the prefabs and puts them in the settings. Returns a short summary.</summary>
        /// <param name="ownController">Your own Animator Controller instead of a generated one. Then no animation files are needed.</param>
        public static string Make(string folder, PedestrianSettings settings, RuntimeAnimatorController ownController = null)
        {
            try
            {
                return MakeAll(folder, settings, ownController);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>Makes a prefab for the player with the same animations. It gets no brain: your game moves it.</summary>
        /// <param name="modelPath">A model in T-pose, for example 'Assets/Player/Player.fbx'. The prefab is put next to it.</param>
        /// <param name="controller">For example the one that Make has created. Set its float 'Speed' in metres per second.</param>
        public static GameObject MakePlayer(string modelPath, RuntimeAnimatorController controller)
        {
            string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            string characterName = Path.GetFileNameWithoutExtension(modelPath);
            try
            {
                EditorUtility.DisplayProgressBar("OneCity Characters", $"Player: {characterName}", 0.3f);
                Directory.CreateDirectory(GetTextureFolder(folder, characterName));
                string materialFolder = $"{folder}/Materials/{characterName}";
                Directory.CreateDirectory(materialFolder);
                AssetDatabase.Refresh();
                CharacterImporter.ImportCharacter(modelPath, GetTextureFolder(folder, characterName));
                var materials = new CharacterMaterials(modelPath, materialFolder, GetTextureFolder(folder, characterName));
                return CreatePrefab(modelPath, $"{folder}/{characterName}.prefab", controller, materials, false);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static string MakeAll(string folder, PedestrianSettings settings, RuntimeAnimatorController ownController)
        {
            var characters = new List<string>();
            var animations = new Dictionary<string, string>();
            FindFiles(folder, characters, animations);

            if (characters.Count == 0)
                throw new InvalidOperationException("No character was found in this folder. Add at least one model with a body (a skinned mesh).");
            foreach (string needed in new[] { AnimationNames.Idle, AnimationNames.Walk })
            {
                if (ownController == null && !animations.ContainsKey(needed))
                    throw new InvalidOperationException($"No '{needed}' animation was found. Add one with '{needed}' in its file name.");
            }

            foreach (string part in new[] { "Controllers", "Prefabs", "Materials", "Textures" })
                Directory.CreateDirectory($"{folder}/{part}");
            AssetDatabase.Refresh();

            foreach (string path in characters)
            {
                string characterName = Path.GetFileNameWithoutExtension(path);
                EditorUtility.DisplayProgressBar("OneCity Characters", $"Reading {characterName}", 0.2f);
                CharacterImporter.ImportCharacter(path, GetTextureFolder(folder, characterName));
            }

            RuntimeAnimatorController controller = ownController != null ? ownController : MakeController(folder, characters, animations);
            var prefabs = new List<GameObject>();
            int plainMaterials = 0;
            foreach (string path in characters)
            {
                string characterName = Path.GetFileNameWithoutExtension(path);
                EditorUtility.DisplayProgressBar("OneCity Characters", $"Character: {characterName}", 0.8f);
                string materialFolder = $"{folder}/Materials/{characterName}";
                Directory.CreateDirectory(materialFolder);
                AssetDatabase.Refresh();
                var materials = new CharacterMaterials(path, materialFolder, GetTextureFolder(folder, characterName));
                prefabs.Add(CreatePrefab(path, $"{folder}/Prefabs/{characterName}.prefab", controller, materials));
                plainMaterials += materials.PlainCount;
            }

            Assign(settings, prefabs, $"{folder}/Prefabs/");
            ReadAgain(ownController == null ? controller : null, prefabs);
            string summary = ownController != null
                ? $"Made {prefabs.Count} characters with your controller '{ownController.name}'."
                : $"Made {prefabs.Count} characters with these animations: {string.Join(", ", animations.Keys)}.";
            return plainMaterials == 0 ? summary : $"{summary} {plainMaterials} materials have no picture; add one by hand in {folder}/Materials.";
        }

        private static AnimatorController MakeController(string folder, List<string> characters, Dictionary<string, string> animations)
        {
            var report = new StringBuilder();
            Dictionary<string, AnimationClip> clips = MakeClips(characters, animations, report);
            WriteReport(folder, report);
            if (clips == null)
                throw new InvalidOperationException($"The characters do not move correctly with these animations. Details are in {folder}/{ReportName}.");

            var firstCharacter = AssetDatabase.LoadAssetAtPath<GameObject>(characters[0]);
            float walkSpeed = CharacterCheck.MeasureWalkSpeed(firstCharacter, clips[AnimationNames.Walk]);
            return PedestrianAnimator.Create($"{folder}/Controllers/Pedestrian.controller", clips, walkSpeed);
        }

        // Unity keeps a controller that a script has just built half finished in memory, and then nobody moves in Play mode.
        // Reading it back from the file puts that right.
        private static void ReadAgain(RuntimeAnimatorController controller, List<GameObject> prefabs)
        {
            var paths = new List<string>();
            if (controller != null)
            {
                Undo.ClearUndo(controller);
                paths.Add(AssetDatabase.GetAssetPath(controller));
            }
            foreach (GameObject prefab in prefabs)
                paths.Add(AssetDatabase.GetAssetPath(prefab));
            EditorUtility.UnloadUnusedAssetsImmediate();
            foreach (string path in paths)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        // Returns null if a character does not move correctly with them.
        private static Dictionary<string, AnimationClip> MakeClips(List<string> characters, Dictionary<string, string> animations, StringBuilder report)
        {
            Dictionary<string, AnimationClip> clips = ImportAnimations(characters, animations, true, report);
            if (AreHealthy(characters, clips, report))
                return clips;

            report.AppendLine("Trying again with the skeleton of each animation file.");
            clips = ImportAnimations(characters, animations, false, report);
            return AreHealthy(characters, clips, report) ? clips : null;
        }

        private static Dictionary<string, AnimationClip> ImportAnimations(List<string> characters, Dictionary<string, string> animations,
            bool useCharacters, StringBuilder report)
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (KeyValuePair<string, string> pair in animations)
            {
                EditorUtility.DisplayProgressBar("OneCity Characters", $"Animation: {pair.Key}", 0.3f + 0.4f * clips.Count / animations.Count);
                Avatar avatar = useCharacters ? CharacterImporter.FindAvatar(pair.Value, characters) : null;
                clips.Add(pair.Key, CharacterImporter.ImportAnimation(pair.Value, pair.Key, avatar));
                report.AppendLine($"{pair.Key}: skeleton of {(avatar != null ? avatar.name : "the animation file, so feet may tilt")}");
            }
            return clips;
        }

        private static bool AreHealthy(List<string> characters, Dictionary<string, AnimationClip> clips, StringBuilder report)
        {
            bool isHealthy = true;
            foreach (string path in characters)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!model.TryGetComponent(out Animator animator) || animator.avatar == null || !animator.avatar.isHuman)
                    throw new InvalidOperationException($"'{model.name}' has no usable human skeleton. In Mixamo, download it again in T-pose.");
                isHealthy &= CharacterCheck.IsHealthy(model, clips, report);
            }
            return isHealthy;
        }

        private static string GetTextureFolder(string folder, string characterName) => $"{folder}/Textures/{characterName}";

        private static void WriteReport(string folder, StringBuilder report)
        {
            File.WriteAllText($"{folder}/{ReportName}", report.ToString());
            AssetDatabase.Refresh();
        }

        private static void FindFiles(string folder, List<string> characters, Dictionary<string, string> animations)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null)
                    continue;
                // An animation downloaded together with a body is still an animation.
                bool isAnimation = path.StartsWith($"{folder}/{AnimationFolder}/", StringComparison.OrdinalIgnoreCase);
                if (!isAnimation && CharacterImporter.HasBody(model))
                {
                    characters.Add(path);
                    continue;
                }

                string meaning = AnimationNames.Guess(Path.GetFileNameWithoutExtension(path));
                if (meaning.Length > 0 && !animations.ContainsKey(meaning))
                    animations.Add(meaning, path);
            }
        }

        private static GameObject CreatePrefab(string modelPath, string prefabPath, RuntimeAnimatorController controller, CharacterMaterials materials,
            bool isPedestrian = true)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                var animator = instance.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullCompletely;
                if (isPedestrian)
                    instance.AddComponent<PedestrianBody>();

                foreach (SkinnedMeshRenderer renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    Material[] slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = materials.Copy(slots[i]);
                    renderer.sharedMaterials = slots;
                }

                return PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void Assign(PedestrianSettings settings, List<GameObject> prefabs, string prefabFolder)
        {
            prefabs = new List<GameObject>(prefabs);
            // Prefabs from elsewhere were added by hand and stay.
            foreach (GameObject old in settings.Characters)
            {
                if (old != null && !prefabs.Contains(old) && !AssetDatabase.GetAssetPath(old).StartsWith(prefabFolder, StringComparison.OrdinalIgnoreCase))
                    prefabs.Add(old);
            }
            var data = new SerializedObject(settings);
            SerializedProperty list = data.FindProperty("_characters");
            list.arraySize = prefabs.Count;
            for (int i = 0; i < prefabs.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            data.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }
}
