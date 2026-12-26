using System;
using System.Collections.Generic;

namespace OneCity.Npc.Editor
{
    /// <summary>Finds whole words in object names: "shop" fits "Shop_01", "CoffeeShop" and "Shops", but not "Workshop".</summary>
    internal static class NameMatcher
    {
        public static bool Matches(string name, string words)
        {
            foreach (string part in words.Split(','))
            {
                string word = part.Trim();
                if (word.Length > 0 && ContainsWord(name, word))
                    return true;
            }
            return false;
        }

        private static bool ContainsWord(string name, string word)
        {
            for (int start = name.IndexOf(word, StringComparison.OrdinalIgnoreCase); start >= 0;
                 start = name.IndexOf(word, start + 1, StringComparison.OrdinalIgnoreCase))
            {
                int end = start + word.Length;
                if (end < name.Length && (name[end] == 's' || name[end] == 'S'))
                    end++;
                if (IsBreak(name, start) && (IsBreak(name, end) || IsBreak(name, start + word.Length)))
                    return true;
            }
            return false;
        }

        private static bool IsBreak(string name, int index)
        {
            if (index <= 0 || index >= name.Length)
                return true;
            char before = name[index - 1];
            char after = name[index];
            return !char.IsLetter(before) || !char.IsLetter(after) || (char.IsLower(before) && char.IsUpper(after));
        }
    }
}
