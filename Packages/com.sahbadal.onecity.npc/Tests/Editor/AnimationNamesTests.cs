using NUnit.Framework;
using OneCity.Npc.Editor;

namespace OneCity.Npc.Tests
{
    public class AnimationNamesTests
    {
        [TestCase("Idle", "Idle")]
        [TestCase("Sitting Idle", "Sit")]
        [TestCase("Walking", "Walk")]
        [TestCase("Female Walk (1)", "Walk")]
        [TestCase("Running", "Run")]
        [TestCase("Slow Jog", "Run")]
        [TestCase("Talking", "Talk")]
        [TestCase("Waving", "Greet")]
        [TestCase("Looking Around", "Look")]
        [TestCase("Crouching Idle", "Hide")]
        [TestCase("Terrified", "Scared")]
        [TestCase("Cheer", "Cheer")]
        [TestCase("Talking On Phone", "Call")]
        [TestCase("Breathing Idle", "Idle")]
        [TestCase("Eating", "Eat")]
        [TestCase("Backflip", "")]
        public void FileName_TellsWhatTheAnimationIsFor(string fileName, string meaning) =>
            Assert.That(AnimationNames.Guess(fileName), Is.EqualTo(meaning));
    }
}
