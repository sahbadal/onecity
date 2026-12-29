using System;

namespace OneCity.Npc.Editor
{
    /// <summary>Works out what an animation is for from its file name.</summary>
    internal static class AnimationNames
    {
        public const string Idle = "Idle";
        public const string Walk = "Walk";
        public const string Run = "Run";
        public const string Greet = "Greet";

        // Special ones come first: "Sitting Idle" is sitting and "Standing Idle" is not talking.
        private static readonly (string Word, string Meaning)[] s_words =
        {
            ("scare", "Scared"), ("terrif", "Scared"), ("panic", "Scared"), ("hide", "Hide"), ("crouch", "Hide"), ("cower", "Hide"),
            ("cheer", "Cheer"), ("clap", "Cheer"), ("danc", "Dance"),
            ("on phone", "Call"), ("call", "Call"), ("phone", "Phone"), ("text", "Phone"), ("drink", "Drink"), ("photo", "Photo"),
            ("breath", Idle), ("eat", "Eat"),
            ("sit", "Sit"), ("listen", "Listen"), ("talk", "Talk"), ("argu", "Talk"), ("convers", "Talk"),
            ("wav", Greet), ("greet", Greet), ("hello", Greet), ("buy", "Buy"), ("pay", "Buy"), ("watch", "Watch"), ("point", "Watch"),
            ("wait", "Wait"), ("work", "Work"), ("look", "Look"),
            ("run", Run), ("jog", Run), ("walk", Walk), ("idle", Idle)
        };

        /// <summary>Returns an empty string if the name says nothing useful.</summary>
        public static string Guess(string fileName)
        {
            foreach ((string word, string meaning) in s_words)
            {
                if (fileName.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    return meaning;
            }
            return "";
        }

        public static bool IsMoving(string meaning) => meaning == Walk || meaning == Run;
    }
}
