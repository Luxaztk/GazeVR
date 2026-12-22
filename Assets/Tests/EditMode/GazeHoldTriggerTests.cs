using NUnit.Framework;

namespace ParticleCourse.GazeDemo.Tests
{
    public sealed class GazeHoldTriggerTests
    {
        [Test]
        public void TriggersOnlyAfterContinuousDwell()
        {
            GazeHoldTrigger trigger = new GazeHoldTrigger();

            Assert.That(trigger.Update(0.2f, 0.15f, 1.5f, 1f), Is.False);
            Assert.That(trigger.Progress01, Is.EqualTo(2f / 3f).Within(0.001f));
            Assert.That(trigger.Update(0.2f, 0.15f, 1.5f, 0.5f), Is.True);
            Assert.That(trigger.IsTriggered, Is.True);
        }

        [Test]
        public void LookingAwayResetsDwell()
        {
            GazeHoldTrigger trigger = new GazeHoldTrigger();

            trigger.Update(0.2f, 0.15f, 1.5f, 1f);
            trigger.Update(0.1f, 0.15f, 1.5f, 0.1f);

            Assert.That(trigger.Progress01, Is.Zero);
            Assert.That(trigger.IsTriggered, Is.False);
        }
    }
}
