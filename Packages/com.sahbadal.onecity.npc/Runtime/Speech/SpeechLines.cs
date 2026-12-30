using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OneCity.Npc
{
    /// <summary>
    /// What people say, in any language. A line is used only while everything in its "When" is true for the person.
    /// Lines that fit more exactly go first.
    /// </summary>
    [CreateAssetMenu(menuName = "OneCity/Speech Lines", fileName = "SpeechLines")]
    public sealed class SpeechLines : ScriptableObject
    {
        /// <summary>Topics that people talk about by themselves. All others are questions of the player.</summary>
        public const string Greeting = "Greeting";
        public const string Goodbye = "Goodbye";
        public const string Remark = "Remark";
        public const string Reaction = "Reaction";
        public const string Unknown = "Unknown";
        /// <summary>Someone was run into. "When" can use: Player Did It, Again, Angry, Person Did It, Nearly, In The Way, Each Other.</summary>
        public const string Bump = "Bump";

        [Serializable]
        public struct Question
        {
            [Tooltip("The lines with this topic are the answers.")]
            public string Topic;
            [Tooltip("What the player says.")]
            public string Text;
            [Tooltip("Words that mean this question when the player types or speaks, separated by commas.")]
            public string Words;
        }

        [Serializable]
        public struct Line
        {
            [Tooltip("Greeting, Goodbye, Remark, Reaction, Bump, Unknown, or the topic of a question.")]
            public string Topic;
            [Tooltip("Empty = always. Otherwise what must be true, separated by commas: Rain, Senior, Hunger, Morning, Woman, With Friend, "
                + "Going To Work, Bench, Eat Standing. With ! in front it must not be true.")]
            public string When;
            [Tooltip("{name}, {friend}, {job}, {time} and {event} are filled in. {raha|rahi} = the first for men, the second for women.")]
            [TextArea(1, 3)] public string Text;
        }

        [Tooltip("What the player can ask, in this order.")]
        [SerializeField] private List<Question> _questions = new List<Question>();
        [SerializeField] private List<Line> _lines = new List<Line>();

        [Tooltip("How often someone near the player says something without being asked. 0 = never.")]
        [SerializeField, Range(0f, 60f)] private float _remarksPerMinute = 6f;
        [Tooltip("How many people cry out when something happens to them, such as an explosion.")]
        [SerializeField, Range(0f, 1f)] private float _reactionChance = 0.3f;

        private readonly List<Line> _fitting = new List<Line>();

        public List<Question> Questions => _questions;
        public List<Line> Lines => _lines;
        public float RemarksPerMinute => _remarksPerMinute;
        public float ReactionChance => _reactionChance;

        /// <summary>The question that the player most likely means, or Unknown.</summary>
        public string FindTopic(string said)
        {
            string text = $" {Simplify(said, true)} ";
            string best = Unknown;
            int longest = 0;
            foreach (Question question in _questions)
            {
                foreach (string words in $"{question.Words},{question.Text}".Split(','))
                {
                    string wanted = Simplify(words, true);
                    if (wanted.Length <= longest || !text.Contains($" {wanted} "))
                        continue;
                    longest = wanted.Length;
                    best = question.Topic;
                }
            }
            return best;
        }

        /// <summary>One of the lines that fit best, or null.</summary>
        /// <param name="facts">What is true for the person, as Simplify gives it.</param>
        /// <param name="last">Not said again if there is something else to say.</param>
        public string Pick(string topic, HashSet<string> facts, System.Random random, string last = null)
        {
            string result = null;
            for (int limit = int.MaxValue; limit > 0;)
            {
                int best = -1;
                _fitting.Clear();
                foreach (Line line in _lines)
                {
                    if (!string.Equals(line.Topic, topic, StringComparison.OrdinalIgnoreCase) || !Fits(line.When, facts, out int exactness)
                        || exactness >= limit || exactness < best)
                        continue;
                    if (exactness > best)
                        _fitting.Clear();
                    best = exactness;
                    _fitting.Add(line);
                }
                if (_fitting.Count == 0)
                    return result;
                result ??= _fitting[random.Next(_fitting.Count)].Text;
                _fitting.RemoveAll(line => line.Text == last);
                if (_fitting.Count > 0)
                    return _fitting[random.Next(_fitting.Count)].Text;
                limit = best;
            }
            return result;
        }

        internal static bool Fits(string when, HashSet<string> facts, out int exactness)
        {
            exactness = 0;
            if (string.IsNullOrWhiteSpace(when))
                return true;
            foreach (string part in when.Split(','))
            {
                bool isWanted = !part.TrimStart().StartsWith("!");
                string fact = Simplify(part);
                if (fact.Length == 0)
                    continue;
                if (facts.Contains(fact) != isWanted)
                    return false;
                exactness++;
            }
            return true;
        }

        /// <summary>"Eat On Bench" becomes "eatonbench", so that spelling matters less.</summary>
        public static string Simplify(string text, bool keepSpaces = false)
        {
            var result = new StringBuilder();
            foreach (char letter in text ?? "")
            {
                // Marks belong to the letter before them in Hindi and many other languages.
                if (char.IsLetterOrDigit(letter) || char.GetUnicodeCategory(letter) == System.Globalization.UnicodeCategory.NonSpacingMark
                    || char.GetUnicodeCategory(letter) == System.Globalization.UnicodeCategory.SpacingCombiningMark)
                    result.Append(char.ToLowerInvariant(letter));
                else if (keepSpaces && result.Length > 0 && result[result.Length - 1] != ' ')
                    result.Append(' ');
            }
            return result.ToString().TrimEnd();
        }

        /// <summary>Fills in {name} and the like, and the words that differ for men and women.</summary>
        public static string Fill(string text, bool isWoman, IReadOnlyDictionary<string, string> values)
        {
            var result = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                int end = text[i] == '{' ? text.IndexOf('}', i) : -1;
                if (end < 0)
                {
                    result.Append(text[i]);
                    continue;
                }
                string inside = text.Substring(i + 1, end - i - 1);
                int bar = inside.IndexOf('|');
                if (bar >= 0)
                    result.Append(isWoman ? inside.Substring(bar + 1) : inside.Substring(0, bar));
                else if (values.TryGetValue(inside.Trim().ToLowerInvariant(), out string value))
                    result.Append(value);
                i = end;
            }
            return result.ToString();
        }
    }
}
