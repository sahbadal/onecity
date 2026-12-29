using System;
using System.Collections.Generic;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>
    /// Gives the same character clothes in other colours, so that a crowd of a few characters does not look like copies.
    /// All people with the same clothes in the same colour share one material, which keeps drawing cheap.
    /// </summary>
    internal sealed class ClothColours
    {
        private static readonly Dictionary<(Material, Color), Material> s_dyed = new Dictionary<(Material, Color), Material>();
        private static readonly int s_baseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int s_color = Shader.PropertyToID("_Color");

        private readonly List<Part> _parts = new List<Part>();
        private readonly List<Material> _clothes = new List<Material>();

        /// <param name="names">Words in the material names that mean clothes, separated by commas.</param>
        public ClothColours(Renderer[] renderers, string names)
        {
            string[] words = names.Split(',');
            foreach (Renderer renderer in renderers)
            {
                Material[] materials = renderer.sharedMaterials;
                bool hasClothes = false;
                foreach (Material material in materials)
                {
                    if (material == null || !IsCloth(material.name, words))
                        continue;
                    hasClothes = true;
                    if (!_clothes.Contains(material))
                        _clothes.Add(material);
                }
                if (hasClothes)
                    _parts.Add(new Part { Renderer = renderer, Original = materials, Shown = (Material[])materials.Clone() });
            }
        }

        public void Dress(int look, IReadOnlyList<Color> colours)
        {
            if (colours.Count == 0)
                return;
            foreach (Part part in _parts)
            {
                for (int i = 0; i < part.Original.Length; i++)
                {
                    int cloth = _clothes.IndexOf(part.Original[i]);
                    if (cloth >= 0)
                        part.Shown[i] = Dye(part.Original[i], colours[Mix(look, cloth) % colours.Count]);
                }
                part.Renderer.sharedMaterials = part.Shown;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget() => s_dyed.Clear();

        private static Material Dye(Material cloth, Color colour)
        {
            if (s_dyed.TryGetValue((cloth, colour), out Material dyed) && dyed != null)
                return dyed;
            dyed = new Material(cloth);
            int property = dyed.HasProperty(s_baseColor) ? s_baseColor : s_color;
            if (dyed.HasProperty(property))
                dyed.SetColor(property, dyed.GetColor(property) * colour);
            s_dyed[(cloth, colour)] = dyed;
            return dyed;
        }

        private static int Mix(int look, int cloth) => (int)((uint)((look * 31 + cloth) * 2654435761u) >> 8);

        private static bool IsCloth(string material, string[] words)
        {
            foreach (string word in words)
            {
                string wanted = word.Trim();
                if (wanted.Length > 0 && material.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private sealed class Part
        {
            public Renderer Renderer;
            public Material[] Original;
            public Material[] Shown;
        }
    }
}
