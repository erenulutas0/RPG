using System;
using Cryptforge.UI;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/80 section (e) (task 34e): the UI.
    public sealed class CodeReviewUiTests
    {
        // e1: the replay's speed label is asked for every frame (DuelPlaybackView.Render); its text is the same for the same
        // speed, and building it must not make a new string each time.
        [Test]
        public void TheSpeedLabelIsBuiltOnce()
        {
            Assert.That(ArenaText.Speed(DuelPlaybackClock.Normal), Is.EqualTo("x" + DuelPlaybackClock.Normal));
            Assert.That(ArenaText.Speed(DuelPlaybackClock.Fast), Is.EqualTo("x" + DuelPlaybackClock.Fast));
            Assert.That(ReferenceEquals(ArenaText.Speed(DuelPlaybackClock.Fast), ArenaText.Speed(DuelPlaybackClock.Fast)), Is.True,
                "the same speed, the same string");
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
                ArenaText.Speed(DuelPlaybackClock.Fast);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(1000), "a thousand frames allocate nothing");
            Assert.That(ArenaText.Speed(12), Is.EqualTo("x12"), "a speed past the cached ones still reads");
        }
    }
}
