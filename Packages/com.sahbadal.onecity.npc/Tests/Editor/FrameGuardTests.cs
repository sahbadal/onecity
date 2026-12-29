using NUnit.Framework;

namespace OneCity.Npc.Tests
{
    public class FrameGuardTests
    {
        private FrameGuard _guard;

        [SetUp]
        public void SetUp() => _guard = new FrameGuard();

        [Test]
        public void FastGame_DrawsEverything()
        {
            Run(60, 60f);
            Assert.That(_guard.Share, Is.EqualTo(1f));
        }

        [Test]
        public void SlowGame_DrawsLessUntilItIsFastEnough()
        {
            int changes = 0;
            float before = _guard.Share;
            for (int second = 0; second < 600; second++)
            {
                // This device manages 60 frames with a bit more than half of the crowd.
                Run(1, _guard.Share > 0.6f ? 45f : 60f);
                if (_guard.Share != before)
                    changes++;
                before = _guard.Share;
            }
            Assert.That(_guard.Share, Is.LessThan(0.75f));
            Assert.That(_guard.Share, Is.GreaterThan(0.39f));
            Assert.That(changes, Is.LessThan(40));
        }

        [Test]
        public void WhenTheGameIsFastAgain_EverybodyComesBack()
        {
            Run(20, 30f);
            Assert.That(_guard.Share, Is.LessThan(0.5f));
            Run(1200, 60f);
            Assert.That(_guard.Share, Is.EqualTo(1f));
        }

        private void Run(int seconds, float frameRate)
        {
            for (int frame = 0; frame < seconds * (frameRate + 1f); frame++)
                _guard.Update(1f / frameRate, 60f);
        }
    }
}
