using System;
using System.Collections.Generic;

namespace OneCity.Npc
{
    /// <summary>
    /// Answers for the people of the city, for example with an AI. Set it as PedestrianSystem.Voice.
    /// Without one, people answer with their Speech Lines.
    /// </summary>
    public interface INpcVoice
    {
        /// <param name="reply">
        /// Call it once, when the answer is ready, from any thread. Null means: use the usual answer.
        /// If it takes too long, the person gives the usual answer too.
        /// </param>
        void Answer(NpcQuestion question, Action<string> reply);
    }

    /// <summary>Everything that an answer needs to fit the person and the moment.</summary>
    public sealed class NpcQuestion
    {
        public Resident Person { get; internal set; }

        /// <summary>The topic of the question, or "Unknown" if no question of the Speech Lines matches.</summary>
        public string Topic { get; internal set; }

        /// <summary>What the player said.</summary>
        public string Text { get; internal set; }

        /// <summary>Who the person is, how they feel, and what they and the city are doing now, in plain English.</summary>
        public string Situation { get; internal set; }

        /// <summary>What was said so far, oldest first, as "Player: ..." and "Riya: ...".</summary>
        public IReadOnlyList<string> History { get; internal set; }

        /// <summary>What the person would say without a voice.</summary>
        public string UsualAnswer { get; internal set; }
    }
}
