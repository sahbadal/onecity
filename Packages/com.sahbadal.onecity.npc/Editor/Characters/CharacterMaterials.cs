using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace OneCity.Npc.Editor
{
    /// <summary>Makes editable materials with the right textures. The ones inside a model file cannot be changed.</summary>
    internal sealed class CharacterMaterials
    {
        private readonly FbxTextures _files;
        private readonly string _materialFolder;
        private readonly string _textureFolder;
        private readonly Dictionary<Material, Material> _copies = new Dictionary<Material, Material>();

        public CharacterMaterials(string modelPath, string materialFolder, string textureFolder)
        {
            _files = FbxTextures.Read(modelPath);
            _materialFolder = materialFolder;
            _textureFolder = textureFolder;
        }

        /// <summary>Materials that ended up without a picture.</summary>
        public int PlainCount { get; private set; }

        public Material Copy(Material source)
        {
            if (source == null)
                return null;
            if (_copies.TryGetValue(source, out Material copy))
                return copy;

            string path = $"{_materialFolder}/{source.name}.mat";
            copy = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (copy == null)
            {
                copy = new Material(source);
                AssetDatabase.CreateAsset(copy, path);
            }

            copy.enableInstancing = true;
            copy.SetFloat("_Smoothness", 0.25f);
            copy.SetFloat("_Metallic", 0f);
            AddTextures(copy, source);
            EditorUtility.SetDirty(copy);
            _copies.Add(source, copy);
            return copy;
        }

        private void AddTextures(Material copy, Material source)
        {
            string colourFile = _files?.Find(source.name, FbxTextures.Colour);
            string opacityFile = _files?.Find(source.name, FbxTextures.Opacity);
            Texture colour = Load(colourFile);
            if (colour == null)
                colour = source.GetTexture("_BaseMap");

            if (opacityFile != null)
            {
                // Hair as real transparency is slow on a headset and sorts wrongly. Cutout has neither problem.
                if (colourFile != null && opacityFile != colourFile)
                    colour = Combine(colourFile, opacityFile, colour);
                UseCutout(copy);
            }

            if (colour == null)
            {
                PlainCount++;
                return;
            }
            copy.SetTexture("_BaseMap", colour);
            copy.SetColor("_BaseColor", Color.white);

            Texture normal = Load(_files?.Find(source.name, FbxTextures.Normal));
            if (normal == null)
                return;
            copy.SetTexture("_BumpMap", normal);
            copy.EnableKeyword("_NORMALMAP");
        }

        private Texture Load(string file) =>
            file == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>($"{_textureFolder}/{file}");

        // The shader reads opacity from the colour texture, so a separate opacity file is put in there.
        private Texture Combine(string colourFile, string opacityFile, Texture fallback)
        {
            string colourPath = $"{_textureFolder}/{colourFile}";
            string opacityPath = $"{_textureFolder}/{opacityFile}";
            if (!File.Exists(colourPath) || !File.Exists(opacityPath))
                return fallback;

            var colour = new Texture2D(2, 2);
            var opacity = new Texture2D(2, 2);
            colour.LoadImage(File.ReadAllBytes(colourPath));
            opacity.LoadImage(File.ReadAllBytes(opacityPath));
            if (colour.width != opacity.width || colour.height != opacity.height)
                return fallback;

            Color32[] pixels = colour.GetPixels32();
            Color32[] masks = opacity.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
                pixels[i].a = (byte)Mathf.Min(masks[i].r, masks[i].a);

            var result = new Texture2D(colour.width, colour.height, TextureFormat.RGBA32, false);
            result.SetPixels32(pixels);
            string path = $"{_textureFolder}/{Path.GetFileNameWithoutExtension(colourFile)} Cutout.png";
            File.WriteAllBytes(path, result.EncodeToPNG());
            Object.DestroyImmediate(colour);
            Object.DestroyImmediate(opacity);
            Object.DestroyImmediate(result);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.maxTextureSize = 1024;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void UseCutout(Material material)
        {
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_Cutoff", 0.4f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_ZWrite", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.EnableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
        }
    }
}
