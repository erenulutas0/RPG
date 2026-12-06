using System;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // Bleed, the Riftblade's status (docs/46 step 1, built 2026-12-06): each rule something the scene's BleedStatus and the
    // simulation's wounds rely on - one body for both (BleedRule, BleedState).
    public sealed class BleedRuleTests
    {
        private const float Frame = 1f / 60f;

        [Test]
        public void TheNumbersAreDocs46s()
        {
            Assert.That((BleedRule.WoundShare, BleedRule.DurationSeconds, BleedRule.TickSeconds, BleedRule.TicksPerWound),
                Is.EqualTo((.6f, 3f, .5f, 6)));
            Assert.That(BleedRule.TicksPerWound * BleedRule.TickSeconds, Is.EqualTo(BleedRule.DurationSeconds));
            Assert.That(BleedRule.WoundOf(20f, BleedRule.WoundShare), Is.EqualTo(12f).Within(1e-5f), "60 % of the crit as it landed");
            Assert.That(BleedRule.TickOf(12f, 6), Is.EqualTo(2f), "the pool spread over the ticks left");
            Assert.That(BleedRule.TickOf(5f, 1), Is.EqualTo(5f), "the last pays what is left");
        }

        [Test]
        public void APoolPaysEveryWoundInFullOverItsTicks()
        {
            var bleed = new BleedState();
            Assert.That(bleed.Tick(1f), Is.Zero, "nothing bleeds without a wound");
            bleed.Wound(12f);
            float paid = 0f;
            int frames = 0, ticks = 0;
            while (bleed.IsBleeding && frames < 1000)
            {
                float tick = bleed.Tick(Frame);
                if (tick > 0f)
                {
                    ticks++;
                    Assert.That(tick, Is.EqualTo(2f).Within(1e-4f), "the pool spread over the ticks left");
                }
                paid += tick;
                frames++;
            }
            Assert.That(paid, Is.EqualTo(12f).Within(1e-4f), "the wound paid in full");
            Assert.That(ticks, Is.EqualTo(BleedRule.TicksPerWound));
            Assert.That(frames, Is.EqualTo(180).Within(1), "out after its 3 s");
            Assert.That((bleed.Pool, bleed.TicksLeft), Is.EqualTo((0f, 0)));
        }

        [Test]
        public void ARefreshStretchesThePoolAndLosesNothing()
        {
            var bleed = new BleedState();
            bleed.Wound(12f);
            float paid = 0f;
            for (int i = 0; i < 72; i++)
                paid += bleed.Tick(Frame);
            Assert.That(paid, Is.EqualTo(4f).Within(1e-4f), "two ticks in 1.2 s");
            Assert.That(bleed.TicksLeft, Is.EqualTo(4));
            bleed.Wound(6f);
            Assert.That(bleed.TicksLeft, Is.EqualTo(BleedRule.TicksPerWound), "the bleed's 3 s back to full");
            Assert.That(bleed.Pool, Is.EqualTo(14f).Within(1e-4f), "the wound joins what is left");
            Assert.That(bleed.Wounds, Is.EqualTo(2));
            int frames = 0;
            while (bleed.IsBleeding && frames < 1000)
            {
                paid += bleed.Tick(Frame);
                frames++;
            }
            Assert.That(paid, Is.EqualTo(18f).Within(1e-3f), "every wound paid in full");
            Assert.That(frames * Frame, Is.InRange(2.5f, BleedRule.DurationSeconds + 1e-3f), "six ticks on the bleed's own clock");
        }

        [Test]
        public void FramesThatSumToATickStillPayIt()
        {
            var bleed = new BleedState();
            bleed.Wound(6f);
            float paid = 0f;
            for (int i = 0; i < 29; i++)
                paid += bleed.Tick(Frame);
            Assert.That(paid, Is.Zero, "no tick before half a second");
            paid += bleed.Tick(Frame);
            Assert.That(paid, Is.EqualTo(1f).Within(1e-5f), "thirty frames of 1/60 s are a tick");
            Assert.That(bleed.Tick(2f), Is.EqualTo(4f).Within(1e-4f), "a long frame pays the ticks it holds");
            Assert.That(bleed.Tick(.5f), Is.EqualTo(1f).Within(1e-4f), "the last tick pays what is left");
            Assert.That(bleed.IsBleeding, Is.False);
            Assert.That(() => bleed.Wound(-1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => bleed.Tick(-1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        // The boss's reveal holds the fight, and the bleed with it, as it holds a burn (BurnState.Tick's hold).
        [Test]
        public void AHeldBleedPaysNothingAndKeepsEverything()
        {
            var bleed = new BleedState();
            bleed.Wound(6f);
            for (int i = 0; i < 20; i++)
                bleed.Tick(Frame);
            for (int i = 0; i < 300; i++)
                Assert.That(bleed.Tick(Frame, true), Is.Zero, "held: nothing paid");
            Assert.That((bleed.Pool, bleed.TicksLeft), Is.EqualTo((6f, 6)), "the pool and its ticks kept");
            float paid = 0f;
            for (int i = 0; i < 10; i++)
                paid += bleed.Tick(Frame, false);
            Assert.That(paid, Is.EqualTo(1f).Within(1e-5f), "its progress to the next tick kept: twenty frames before, ten after");
        }

        // A bleed stanched (the enemy or the hero fell, the run ended) pays nothing more, and a fresh wound starts a fresh
        // clock.
        [Test]
        public void NothingAfterTheBleedIsStanched()
        {
            var bleed = new BleedState();
            bleed.Wound(12f);
            for (int i = 0; i < 20; i++)
                bleed.Tick(Frame);
            bleed.Clear();
            Assert.That(bleed.IsBleeding, Is.False);
            Assert.That(bleed.Tick(5f), Is.Zero, "a stanched pool goes unpaid");
            bleed.Wound(6f);
            float paid = 0f;
            for (int i = 0; i < 29; i++)
                paid += bleed.Tick(Frame);
            Assert.That(paid, Is.Zero, "a fresh bleed's clock starts at its wound");
            Assert.That(bleed.Tick(Frame), Is.EqualTo(1f).Within(1e-5f));
        }
    }
}
