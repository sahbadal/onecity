using System;

namespace OneCity.Npc.Editor
{
    internal enum SoundUse
    {
        Unknown,
        Step,
        RunStep,
        Crowd,
        Day,
        Night,
        Voice,
        Talk
    }

    /// <summary>Works out what a sound is for from its file name: "footstep_03", "woman_scream", "night_crickets".</summary>
    internal static class SoundNames
    {
        private static readonly (string Word, string Topic, string When)[] s_voices =
        {
            ("scream", SpeechLines.Reaction, "Explosion"), ("shout", SpeechLines.Reaction, "Explosion"), ("panic", SpeechLines.Reaction, "Explosion"),
            ("angry", SpeechLines.Bump, "Player Did It, Angry"), ("sorry", SpeechLines.Bump, "Person Did It"), ("excuse", SpeechLines.Bump, "In The Way"),
            ("bump", SpeechLines.Bump, "Player Did It"), ("careful", SpeechLines.Bump, "Player Did It"), ("dekh", SpeechLines.Bump, "Player Did It"),
            ("goodbye", SpeechLines.Goodbye, ""), ("bye", SpeechLines.Goodbye, ""),
            ("hello", SpeechLines.Greeting, ""), ("namaste", SpeechLines.Greeting, ""), ("greet", SpeechLines.Greeting, "")
        };

        public static SoundUse Guess(string fileName, out string topic, out string when, out bool isWoman)
        {
            topic = "";
            when = "";
            isWoman = Has(fileName, "woman", "women", "female", "girl", "lady");
            bool isMan = !isWoman && Has(fileName, "man", "men", "male", "boy", "guy");
            if (Has(fileName, "step", "foot"))
                return Has(fileName, "run", "sprint", "jog") ? SoundUse.RunStep : SoundUse.Step;

            foreach ((string word, string voiceTopic, string voiceWhen) in s_voices)
            {
                if (!Has(fileName, word))
                    continue;
                topic = voiceTopic;
                when = isWoman ? Join(voiceWhen, "Woman") : isMan ? Join(voiceWhen, "Man") : voiceWhen;
                return SoundUse.Voice;
            }
            if (Has(fileName, "crowd", "murmur", "chatter", "people", "market"))
                return SoundUse.Crowd;
            if (Has(fileName, "night", "cricket"))
                return SoundUse.Night;
            if (Has(fileName, "city", "traffic", "street", "ambien", "day", "bird"))
                return SoundUse.Day;
            return isWoman || isMan || Has(fileName, "talk", "mumble", "voice") ? SoundUse.Talk : SoundUse.Unknown;
        }

        /// <summary>Whether the file belongs to this event. Common other names for the ready-made ones count too.</summary>
        public static bool IsFor(string fileName, string eventName)
        {
            if (Has(fileName, eventName))
                return true;
            switch (eventName)
            {
                case "Explosion": return Has(fileName, "explo", "bang", "blast", "bomb", "boom");
                case "Festival": return Has(fileName, "festi", "music", "mela", "party");
                case "Rain": return Has(fileName, "storm");
                default: return false;
            }
        }

        private static string Join(string a, string b) => a.Length > 0 ? $"{a}, {b}" : b;

        private static bool Has(string text, params string[] words)
        {
            foreach (string word in words)
            {
                if (text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}
