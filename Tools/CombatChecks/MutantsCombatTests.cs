using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 39, Combat/'s rules: the rule a surviving mutant broke, stated as a test (Tools/Mutants' run of 2026-12-15).
    public sealed class MutantsCombatTests
    {
        // MyrrRule.cs:184: a root snare's Crept is the distance it walked - its speed times the time while it is short of the
        // hero, and never more than the way to the hero.
        [Test]
        public void ASnaresCreptIsTheWayItWalked()
        {
            var snare = new RootSnare(1f, 2f);
            snare.Down(10f, 10f);
            snare.Creep(10f, 30f, 0.5f);
            Assert.That(snare.Crept, Is.EqualTo(1f).Within(1e-4f), "2 a second for half a second");
            snare.Creep(10f, 30f, 1f);
            Assert.That(snare.Crept, Is.EqualTo(3f).Within(1e-4f));
            snare.Creep(10f, 11f, 10f);
            Assert.That(snare.Crept, Is.EqualTo(3f + (13f - 11f)).Within(1e-4f), "it stops at the hero");
        }

        // BellThrallRule.cs:196 (docs/73 task 45): when a ring is gone the Thrall's clock forgets it - WasInside and RingSpent
        // speak of the running ring only, and between rings neither holds. No caller reads WasInside outside a ring today (the
        // simulation reads it on Rang, just set), so the mutant changed nothing a player sees; this states the property's
        // word ("he was inside as it started") so a caller that reads it in the warning is not misled.
        [Test]
        public void AGoneRingLeavesNothingBehind()
        {
            const float dt = 1f / 64f;
            var clock = new BellThrallClock(new BellThrallLevers { FirstSeconds = 0f });
            Assert.That(clock.Advance(dt, 1f), Is.EqualTo(BellThrallClock.Step.Warned), "the hero a unit away");
            BellThrallClock.Step step;
            while ((step = clock.Advance(dt, 1f)) == BellThrallClock.Step.None)
            {
            }
            Assert.That(step, Is.EqualTo(BellThrallClock.Step.Rang));
            Assert.That((clock.WasInside, clock.RingSpent), Is.EqualTo((true, true)), "inside the inner radius as it started");
            int frames = 0;
            while (clock.IsRinging && frames++ < 1000)
                clock.Advance(dt, 1f);
            Assert.That(clock.IsRinging, Is.False, "the ring ends");
            Assert.That((clock.WasInside, clock.RingSpent), Is.EqualTo((false, false)), "gone with the ring");
            // Through the wait and the next warning too: neither comes back until the next ring starts.
            while (!clock.IsWarning && frames++ < 2000)
            {
                clock.Advance(dt, 1f);
                Assert.That(clock.WasInside, Is.False, "waiting");
            }
            Assert.That(clock.IsWarning, Is.True);
            Assert.That(clock.WasInside, Is.False, "warning");
        }
    }
}
