using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/62 section 13, the double-tap jump probe's pure rules (JumpRule, DoubleTapRecognizer, HeroJump, FoundryMap's
    // channel): a double tap read by its timings and slops and dropped by a drag, a second finger, the HUD or a cancel; the
    // arc's ground track, lift and landing; an aim off the ground stopping at the near edge with its charge kept; one charge
    // coming back after the landing, a press in the cooldown dropped; the stick's turn mid-air; and the greybox channel -
    // shut unless the phase opens it, a wall to the walk, the pursuit, the horde's spots and a landing, crossed by a jump from
    // its lip. Every test that opens the channel shuts it again.
    public sealed class JumpProbeTests
    {
        private const float Frame = 1f / 60f;
        private const float Margin = HeroMotion.EdgeMargin;
        private static readonly float LipWest = FoundryMap.ChannelX - FoundryMap.ChannelWidth * .5f;
        private static readonly float LipEast = FoundryMap.ChannelX + FoundryMap.ChannelWidth * .5f;

        private static void WithChannel(Action body)
        {
            bool was = FoundryMap.OutworksChannelOpen;
            FoundryMap.OutworksChannelOpen = true;
            try
            {
                body();
            }
            finally
            {
                FoundryMap.OutworksChannelOpen = was;
            }
        }

        // ---- The double tap ---------------------------------------------------------------------------------------------

        // Two taps on one spot: the first released within its time, the second pressed within the gap and held - the jump
        // launches once, at the end of the second press's window, and neither the hold nor its release launches again.
        [Test]
        public void AQuickDoubleTapLaunchesOnceAtTheEndOfTheSecondPresssWindow()
        {
            var taps = new DoubleTapRecognizer();
            taps.Press(0, 1f, 100f, 200f, false);
            Assert.That(taps.Tick(1.05f), Is.False);
            Assert.That(taps.Release(0, 1.1f, 102f, 201f), Is.False, "The first tap launches nothing.");
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.FirstUp));
            Assert.That(taps.Tick(1.2f), Is.False);
            taps.Press(0, 1.25f, 105f, 198f, false);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.SecondDown));
            Assert.That(taps.Tick(1.27f), Is.False, "Inside the window: not yet.");
            taps.Move(0, 1.27f, 106f, 199f);
            Assert.That(taps.Tick(1.25f + JumpRule.StabilitySeconds), Is.True, "The window's end launches.");
            Assert.That(taps.Recognised, Is.EqualTo(1));
            taps.Move(0, 1.4f, 160f, 199f);
            Assert.That(taps.Tick(1.5f), Is.False, "Held on, the finger is the stick's: no second launch.");
            Assert.That(taps.Release(0, 1.8f, 170f, 199f), Is.False, "Nor at its release.");
            Assert.That(taps.Recognised, Is.EqualTo(1));
            Assert.That(taps.FingersDown, Is.Zero);
        }

        [Test]
        public void ASecondTapReleasedInsideItsWindowLaunchesAtTheRelease()
        {
            var taps = new DoubleTapRecognizer();
            Tap(taps, 0, 1f, 1.08f, 50f, 50f);
            taps.Press(3, 1.2f, 52f, 49f, false);
            Assert.That(taps.Tick(1.21f), Is.False);
            Assert.That(taps.Release(3, 1.22f, 53f, 49f), Is.True, "A valid short release launches at once.");
            Assert.That(taps.Tick(1.3f), Is.False, "Once.");
            Assert.That(taps.Recognised, Is.EqualTo(1));
        }

        // The limits hold to the edge: a tap of JumpRule.TapSeconds that strays JumpRule.TapSlopDp, a gap of
        // JumpRule.GapSeconds and a second press JumpRule.PressReachDp off still make a double tap.
        [Test]
        public void EveryLimitHoldsAtItsOwnValue()
        {
            var taps = new DoubleTapRecognizer();
            taps.Press(0, 2f, 0f, 0f, false);
            taps.Move(0, 2.05f, JumpRule.TapSlopDp, 0f);
            Assert.That(taps.Release(0, 2f + JumpRule.TapSeconds, JumpRule.TapSlopDp, 0f), Is.False);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.FirstUp), "A tap at its time and slop limits.");
            float gap = 2f + JumpRule.TapSeconds + JumpRule.GapSeconds;
            Assert.That(taps.Tick(gap), Is.False);
            taps.Press(0, gap, 0f, JumpRule.PressReachDp, false);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.SecondDown), "A second press at the gap and reach limits.");
            Assert.That(taps.Tick(gap + JumpRule.StabilitySeconds), Is.True);
        }

        [Test]
        public void AFirstPressHeldPastATapsTimeIsTheSticksNotATap()
        {
            var taps = new DoubleTapRecognizer();
            Tap(taps, 0, 1f, 1f + JumpRule.TapSeconds + .02f, 0f, 0f);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.Idle));
            taps.Press(0, 1.2f, 0f, 0f, false);
            Assert.That(taps.Tick(1.2f + JumpRule.StabilitySeconds + .01f), Is.False, "The second press is only a first.");
            Assert.That(taps.Recognised, Is.Zero);
            taps.Release(0, 1.3f, 0f, 0f);
            // Held without lifting past a tap's time, it lets go of the sequence before it lifts.
            taps.Press(1, 3f, 0f, 0f, false);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.FirstDown));
            Assert.That(taps.Tick(3f + JumpRule.TapSeconds + .01f), Is.False);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.Idle));
        }

        // A drag past the slop is no tap even when it comes back to where it pressed; so the release of a walking drag never
        // starts a double tap.
        [Test]
        public void ADragPastTheSlopIsNoTapEvenWhenItComesBack()
        {
            var taps = new DoubleTapRecognizer();
            taps.Press(0, 1f, 0f, 0f, false);
            taps.Move(0, 1.03f, JumpRule.TapSlopDp + 4f, 0f);
            taps.Move(0, 1.06f, 0f, 0f);
            Assert.That(taps.Release(0, 1.08f, 0f, 0f), Is.False);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.Idle), "It strayed and came back: a drag.");
            Assert.That(taps.Dropped, Is.EqualTo(1));
            // A walk: pressed, dragged a thumb's width for a second, released - then one quick tap is only a first tap.
            taps.Press(0, 2f, 0f, 0f, false);
            for (int i = 1; i <= 60; i++)
                taps.Move(0, 2f + i * Frame, i * 2f, 0f);
            Assert.That(taps.Release(0, 3f, 120f, 0f), Is.False);
            Tap(taps, 0, 3.05f, 3.1f, 120f, 0f);
            Assert.That(taps.Tick(3.2f), Is.False);
            Assert.That(taps.Recognised, Is.Zero, "The walk's release was no first tap.");
        }

        [Test]
        public void ALateOrFarSecondPressStartsANewDoubleTapInstead()
        {
            var taps = new DoubleTapRecognizer();
            Tap(taps, 0, 1f, 1.05f, 0f, 0f);
            taps.Press(0, 1.05f + JumpRule.GapSeconds + .02f, 0f, 0f, false);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.FirstDown), "Too late: a first tap again.");
            taps.Release(0, 1.32f, 0f, 0f);
            taps.Press(0, 1.4f, JumpRule.PressReachDp + 1f, 0f, false);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.FirstDown), "Too far: two sticks set apart do not jump.");
            Assert.That(taps.Tick(1.4f + JumpRule.StabilitySeconds), Is.False);
            // ...but that far press, released quickly, is the first tap of a double tap of its own.
            taps.Release(0, 1.45f, JumpRule.PressReachDp + 1f, 0f);
            taps.Press(0, 1.5f, JumpRule.PressReachDp + 2f, 1f, false);
            Assert.That(taps.Tick(1.5f + JumpRule.StabilitySeconds), Is.True);
        }

        [Test]
        public void ASecondPressThatDragsInsideItsWindowLaunchesNothing()
        {
            var taps = new DoubleTapRecognizer();
            Tap(taps, 0, 1f, 1.05f, 0f, 0f);
            taps.Press(0, 1.1f, 0f, 0f, false);
            taps.Move(0, 1.12f, 0f, JumpRule.TapSlopDp + 1f);
            Assert.That(taps.Tick(1.1f + JumpRule.StabilitySeconds), Is.False, "A drag: the stick walks.");
            Assert.That(taps.Release(0, 1.3f, 0f, 30f), Is.False);
            Assert.That(taps.Recognised, Is.Zero);
        }

        // Two fingers at once (a second thumb, a second stick), a press on the HUD (a skill's button), and the caller's
        // cancel (a card choice, the pause, the scene going) each drop what is pending.
        [Test]
        public void ASecondFingerTheHudAndACancelEachDropWhatIsPending()
        {
            var taps = new DoubleTapRecognizer();
            Tap(taps, 0, 1f, 1.05f, 0f, 0f);
            taps.Press(0, 1.1f, 0f, 0f, false);
            taps.Press(1, 1.11f, 300f, 0f, false);
            Assert.That(taps.Tick(1.1f + JumpRule.StabilitySeconds), Is.False, "A second finger down drops it.");
            Assert.That(taps.FingersDown, Is.EqualTo(2));
            taps.Release(1, 1.2f, 300f, 0f);
            Assert.That(taps.Release(0, 1.21f, 0f, 0f), Is.False);

            Tap(taps, 0, 2f, 2.05f, 0f, 0f);
            taps.Press(4, 2.07f, 900f, 100f, true);
            Assert.That(taps.State, Is.EqualTo(DoubleTapRecognizer.Stage.Idle), "A press on the HUD drops it.");
            taps.Release(4, 2.1f, 900f, 100f);
            taps.Press(0, 2.12f, 0f, 0f, false);
            Assert.That(taps.Tick(2.12f + JumpRule.StabilitySeconds), Is.False, "The press after the HUD's is only a first.");
            taps.Release(0, 2.2f, 0f, 0f);

            Tap(taps, 0, 3f, 3.05f, 0f, 0f);
            taps.Press(0, 3.1f, 0f, 0f, false);
            taps.Cancel();
            Assert.That(taps.Tick(3.1f + JumpRule.StabilitySeconds), Is.False, "A choice or the pause drops it.");
            Assert.That(taps.FingersDown, Is.EqualTo(1), "The finger still down stays counted.");
            taps.Forget();
            Assert.That(taps.FingersDown, Is.Zero, "Switched off, the fingers are forgotten too.");
            Assert.That(taps.Recognised, Is.Zero);
            Assert.That(taps.Dropped, Is.EqualTo(3));
        }

        [Test]
        public void ATouchTheSystemCancelsIsNoTap()
        {
            var taps = new DoubleTapRecognizer();
            Tap(taps, 0, 1f, 1.05f, 0f, 0f);
            taps.Press(0, 1.1f, 0f, 0f, false);
            taps.Lift(0);
            Assert.That(taps.Tick(1.2f), Is.False);
            Assert.That(taps.FingersDown, Is.Zero);
        }

        // dp, not pixels: the slops are the same thumb's width on every screen. On the S23 (about 425 dpi) a tap's slop is
        // under the stick's 24-pixel dead zone, so a tap never walks the hero; a screen that reports no density reads as 320.
        [Test]
        public void TheSlopsAreDensityIndependentPixels()
        {
            Assert.That(JumpRule.PixelsPerDp(160f), Is.EqualTo(1f));
            Assert.That(JumpRule.PixelsPerDp(425f), Is.EqualTo(425f / 160f).Within(1e-6f));
            Assert.That(JumpRule.PixelsPerDp(0f), Is.EqualTo(JumpRule.FallbackDpi / JumpRule.BaselineDpi));
            Assert.That(JumpRule.PixelsPerDp(float.NaN), Is.EqualTo(JumpRule.FallbackDpi / JumpRule.BaselineDpi));
            Assert.That(JumpRule.TapSlopDp * JumpRule.PixelsPerDp(425f), Is.LessThan(24f), "A tap stays inside the stick's dead zone.");
        }

        private static void Tap(DoubleTapRecognizer taps, int finger, float down, float up, float x, float y)
        {
            Assert.That(taps.Tick(down), Is.False);
            taps.Press(finger, down, x, y, false);
            Assert.That(taps.Release(finger, up, x, y), Is.False);
        }

        // ---- The arc --------------------------------------------------------------------------------------------------

        [Test]
        public void TheArcPeaksHalfwayAndRestsOnItsShadowAtBothEnds()
        {
            Assert.That(JumpRule.ArcLift(0f), Is.Zero);
            Assert.That(JumpRule.ArcLift(1f), Is.Zero);
            Assert.That(JumpRule.ArcLift(.5f), Is.EqualTo(JumpRule.PeakHeight).Within(1e-6f));
            Assert.That(JumpRule.ArcLift(.25f), Is.EqualTo(JumpRule.ArcLift(.75f)).Within(1e-6f));
            Assert.That(JumpRule.ArcLift(-1f), Is.Zero);
            Assert.That(JumpRule.ArcLift(2f), Is.Zero);
        }

        // A jump with the walk's heading remembered flies JumpRule.Range along it on a straight ground track at
        // Range / FlightSeconds a second, lifting the body by the arc, and lands after FlightSeconds - the shadow (the hero's
        // place) on the ground under it throughout.
        [Test]
        public void AMovingJumpFliesItsRangeAlongTheWalksHeadingAndLands()
        {
            var motion = new HeroMotion(3.5f);
            motion.Place(0f, 0f, ArenaGeometry.Foundry);
            var jump = new HeroJump();
            int launched = 0, landed = 0;
            jump.Launched += () => launched++;
            jump.Landed += () => landed++;
            Assert.That(jump.TryLaunch(JumpSource.DoubleTap, true, false, false, 0f, 0f, true, 0f, -3f, false), Is.EqualTo(JumpRefusal.None));
            Assert.That((jump.IsAirborne, jump.Moving, jump.IsEdgeStop, jump.Source), Is.EqualTo((true, true, false, JumpSource.DoubleTap)));
            Assert.That((jump.LandingX, jump.LandingY), Is.EqualTo((0f, -JumpRule.Range)));
            Assert.That((jump.ChargesLeft, launched), Is.EqualTo((0, 1)), "It spends its charge.");
            float speed = JumpRule.Range / JumpRule.FlightSeconds;
            float peak = 0f;
            int frames = 0;
            while (jump.IsAirborne && frames < 100)
            {
                frames++;
                Assert.That(jump.Move(motion, 0f, 0f, Frame, false), Is.True);
                peak = Math.Max(peak, jump.Lift);
                if (jump.IsAirborne)
                {
                    Assert.That(motion.X, Is.EqualTo(0f));
                    Assert.That(motion.Y, Is.EqualTo(-speed * frames * Frame).Within(1e-4f), "A straight ground track at its speed.");
                }
            }
            Assert.That(frames, Is.EqualTo((int)Math.Round(JumpRule.FlightSeconds / Frame)), "It flies FlightSeconds.");
            Assert.That((motion.X, motion.Y), Is.EqualTo((0f, -JumpRule.Range)), "It lands on its landing.");
            Assert.That(peak, Is.EqualTo(JumpRule.PeakHeight).Within(.01f), "The body peaks at PeakHeight over its shadow.");
            Assert.That((jump.Lift, landed, jump.RechargeLeft), Is.EqualTo((0f, 1, JumpRule.RechargeSeconds)));
            Assert.That(jump.Move(motion, 0f, 0f, Frame, false), Is.False, "Landed, the walk is the stick's again.");
        }

        [Test]
        public void WithNoHeadingRememberedItHopsWhereTheHeroStands()
        {
            var motion = new HeroMotion(3.5f);
            motion.Place(0f, 0f, ArenaGeometry.Foundry);
            var jump = new HeroJump();
            Assert.That(jump.TryLaunch(JumpSource.Button, true, false, false, 0f, 0f, false, 1f, 0f, false), Is.EqualTo(JumpRefusal.None));
            Assert.That((jump.Moving, jump.IsEdgeStop, jump.Source, jump.ChargesLeft), Is.EqualTo((false, false, JumpSource.Button, 0)));
            float peak = 0f;
            for (int i = 0; i < 100 && jump.IsAirborne; i++)
            {
                Assert.That(jump.Move(motion, 1f, 0f, Frame, false), Is.False, "A hop moves the shadow nowhere, the stick or not.");
                peak = Math.Max(peak, jump.Lift);
            }
            Assert.That(jump.IsAirborne, Is.False);
            Assert.That((motion.X, motion.Y), Is.EqualTo((0f, 0f)));
            Assert.That(peak, Is.EqualTo(JumpRule.PeakHeight).Within(.01f), "Still a jump: the body rises.");
        }

        // The stick turns the heading by at most JumpRule.SteerDegrees off the launch's, toward its side; a steer within the
        // stick's dead band, or one straight back, turns nothing.
        [Test]
        public void TheStickTurnsTheHeadingByAtMostTheSteerLimit()
        {
            float limit = JumpRule.SteerDegrees * (float)Math.PI / 180f;
            JumpRule.Steered(1f, 0f, 0f, 1f, out float x, out float y);
            Assert.That(Math.Atan2(y, x), Is.EqualTo(limit).Within(1e-5f), "A steer square to the left turns the limit left.");
            JumpRule.Steered(1f, 0f, 1f, -.1f, out x, out y);
            Assert.That(Math.Atan2(y, x), Is.EqualTo(Math.Atan2(-.1, 1)).Within(1e-5f), "Inside the limit, all the way.");
            JumpRule.Steered(1f, 0f, -1f, 0f, out x, out y);
            Assert.That((x, y), Is.EqualTo((1f, 0f)), "Straight back turns nothing.");
            JumpRule.Steered(1f, 0f, 0f, .04f, out x, out y);
            Assert.That((x, y), Is.EqualTo((1f, 0f)), "Inside the dead band turns nothing.");
            Assert.That(x * x + y * y, Is.EqualTo(1f).Within(1e-6f));
        }

        // Mid-air the jump follows the stick within the limit - its landing moving with it - and never off the ground.
        [Test]
        public void MidAirTheLandingFollowsTheStickWithinTheLimitAndStaysOnTheGround()
        {
            var motion = new HeroMotion(3.5f);
            motion.Place(0f, 0f, ArenaGeometry.Foundry);
            var jump = new HeroJump();
            jump.TryLaunch(JumpSource.DoubleTap, true, false, false, 0f, 0f, true, 0f, -1f, false);
            jump.Move(motion, 1f, 0f, Frame, false);
            float turned = (float)Math.Atan2(jump.HeadingY, jump.HeadingX) - (float)Math.Atan2(-1, 0);
            Assert.That(turned, Is.EqualTo(JumpRule.SteerDegrees * (float)Math.PI / 180f).Within(1e-4f), "Turned the limit toward the stick.");
            while (jump.IsAirborne)
                jump.Move(motion, 1f, 0f, Frame, false);
            Assert.That(motion.X, Is.GreaterThan(.5f), "It landed to the stick's side of its launch's line.");
            Assert.That(FoundryMap.Contains(motion.X, motion.Y, Margin, false), Is.True);
            Assert.That(Math.Sqrt(motion.X * motion.X + motion.Y * motion.Y), Is.EqualTo(JumpRule.Range).Within(.05f));

            // Aimed square across the channel from a little short of its lip, a stick whose turn would land it in the lava
            // turns nothing - until, late in the flight, the turn lands across as well.
            WithChannel(() =>
            {
                var lip = new HeroMotion(3.5f);
                lip.Place(LipWest - Margin - .35f, 0f, ArenaGeometry.Foundry);
                var across = new HeroJump();
                Assert.That(across.TryLaunch(JumpSource.DoubleTap, true, false, false, lip.X, lip.Y, true, 1f, 0f, true), Is.EqualTo(JumpRefusal.None));
                Assert.That(across.IsEdgeStop, Is.False);
                for (int i = 0; i < 8; i++)
                    across.Move(lip, 0f, 1f, Frame, true);
                Assert.That(across.HeadingY, Is.Zero, "A turn of 25 degrees would land it in the lava: refused.");
                while (across.IsAirborne)
                    across.Move(lip, 0f, 1f, Frame, true);
                Assert.That(lip.X, Is.GreaterThan(LipEast + Margin), "Across.");
                Assert.That(FoundryMap.Contains(lip.X, lip.Y, Margin, true), Is.True);
            });
        }

        // ---- Edge stops --------------------------------------------------------------------------------------------------

        // An aim that would land off the ground - in the pit, past the court's rim - stops at the last point on the same side
        // the straight walk reaches, shows that edge, and spends no charge: no jump carries the hero across a wide pit.
        [TestCase(-3.3f, 8f, -1f, 0f)] // west from the pit's east rim: into the pit
        [TestCase(6f, -17f, 0f, -1f)] // south from the court's south rim: off the court
        public void AnAimOffTheGroundStopsAtTheNearEdgeAndKeepsItsCharge(float u, float v, float headingU, float headingV)
        {
            FoundryMap.ToFloor(u, v, out float x, out float y);
            FoundryMap.ToFloor(headingU, headingV, out float hx, out float hy);
            var motion = new HeroMotion(3.5f);
            motion.Place(x, y, ArenaGeometry.Foundry);
            var jump = new HeroJump();
            Assert.That(jump.TryLaunch(JumpSource.DoubleTap, true, false, false, x, y, true, hx, hy, false), Is.EqualTo(JumpRefusal.None));
            Assert.That((jump.IsEdgeStop, jump.Moving, jump.ChargesLeft, jump.EdgeStops), Is.EqualTo((true, true, 1, 1)),
                "An edge stop keeps its charge.");
            Assert.That(FoundryMap.Segment(x, y, jump.LandingX, jump.LandingY, Margin, false), Is.True,
                "It stops where the straight walk reaches: the same side.");
            Assert.That(ArenaFloor.FloorDistanceSquared(x, y, jump.LandingX, jump.LandingY), Is.LessThan(JumpRule.Range * JumpRule.Range));
            float length = (float)Math.Sqrt(hx * hx + hy * hy);
            Assert.That(FoundryMap.Contains(jump.EdgeX + hx / length * .1f, jump.EdgeY + hy / length * .1f, 0f, false), Is.False,
                "The dust marks the edge: the ground ends just beyond it...");
            Assert.That(FoundryMap.Contains(jump.EdgeX - hx / length * .1f, jump.EdgeY - hy / length * .1f, 0f, false), Is.True,
                "...and runs up to it.");
            while (jump.IsAirborne)
                jump.Move(motion, 0f, 0f, Frame, false);
            Assert.That((motion.X, motion.Y), Is.EqualTo((jump.LandingX, jump.LandingY)));
            Assert.That(FoundryMap.Contains(motion.X, motion.Y, Margin, false), Is.True);
            Assert.That((jump.ChargesLeft, jump.RechargeLeft), Is.EqualTo((1, 0f)), "Nothing to recharge.");
        }

        // ---- The charge --------------------------------------------------------------------------------------------------

        // Why a press is refused, first reason first: outside the phase, in the air (a jump or a pad's leap), a Rush
        // travelling, no charge.
        [Test]
        public void ARefusalSaysTheFirstReasonThatHolds()
        {
            var jump = new HeroJump();
            Assert.That(jump.RefusalFor(true, false, false), Is.EqualTo(JumpRefusal.None));
            Assert.That(jump.RefusalFor(false, true, true), Is.EqualTo(JumpRefusal.NotOutworks), "The dungeon never jumps.");
            Assert.That(jump.RefusalFor(true, true, true), Is.EqualTo(JumpRefusal.Airborne), "A pad's leap in the air.");
            Assert.That(jump.RefusalFor(true, false, true), Is.EqualTo(JumpRefusal.Rush), "A Shield Rush travelling.");
            JumpSource heard = JumpSource.DoubleTap;
            JumpRefusal why = JumpRefusal.None;
            jump.Refused += (source, reason) => (heard, why) = (source, reason);
            Assert.That(jump.TryLaunch(JumpSource.Button, false, false, false, 0f, 0f, false, 0f, 0f, false), Is.EqualTo(JumpRefusal.NotOutworks));
            Assert.That((heard, why, jump.Refusals, jump.Jumps, jump.IsAirborne), Is.EqualTo((JumpSource.Button, JumpRefusal.NotOutworks, 1, 0, false)));
        }

        // One charge: spent at the launch, refused in the air and through the cooldown, back RechargeSeconds after the
        // landing - not the launch - and a press refused meanwhile is dropped, never launched later.
        [Test]
        public void OneChargeComesBackAfterTheLandingAndAPressInTheCooldownIsDropped()
        {
            var motion = new HeroMotion(3.5f);
            motion.Place(0f, 0f, ArenaGeometry.Foundry);
            var jump = new HeroJump();
            Assert.That(jump.Charges, Is.EqualTo(JumpRule.Charges));
            Assert.That(jump.ReadyShare, Is.EqualTo(1f));
            jump.TryLaunch(JumpSource.DoubleTap, true, false, false, 0f, 0f, false, 0f, 0f, false);
            Assert.That(jump.TryLaunch(JumpSource.DoubleTap, true, false, false, 0f, 0f, false, 0f, 0f, false), Is.EqualTo(JumpRefusal.Airborne));
            while (jump.IsAirborne)
            {
                jump.Tick(Frame);
                Assert.That(jump.RechargeLeft, Is.Zero, "The recharge waits for the landing.");
                jump.Move(motion, 0f, 0f, Frame, false);
            }
            Assert.That((jump.ChargesLeft, jump.RechargeLeft, jump.ReadyShare), Is.EqualTo((0, JumpRule.RechargeSeconds, 0f)));
            int frames = 0;
            while (jump.ChargesLeft == 0 && frames < 1000)
            {
                Assert.That(jump.TryLaunch(JumpSource.Button, true, false, false, 0f, 0f, false, 0f, 0f, false), Is.EqualTo(JumpRefusal.Cooldown));
                jump.Tick(Frame);
                frames++;
            }
            Assert.That(frames * Frame, Is.EqualTo(JumpRule.RechargeSeconds).Within(Frame), "Back RechargeSeconds after the landing.");
            Assert.That((jump.ChargesLeft, jump.RechargeLeft, jump.ReadyShare), Is.EqualTo((1, 0f, 1f)));
            Assert.That(jump.IsAirborne, Is.False, "The presses refused in the cooldown were dropped, not queued.");
            Assert.That(jump.Jumps, Is.EqualTo(1));
            Assert.That(jump.LastRefusal, Is.EqualTo(JumpRefusal.Cooldown));
            Assert.That(jump.TryLaunch(JumpSource.Button, true, false, false, 0f, 0f, false, 0f, 0f, false), Is.EqualTo(JumpRefusal.None));
        }

        [Test]
        public void TheFramesOutsideTheRulesAreRefused()
        {
            Assert.That(() => new HeroJump(0, 3f), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => new HeroJump(1, 0f), Throws.TypeOf<ArgumentOutOfRangeException>());
            var jump = new HeroJump();
            Assert.That(() => jump.Tick(-1f), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => jump.Move(null, 0f, 0f, Frame, false), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => jump.TryLaunch(JumpSource.DoubleTap, true, false, false, float.NaN, 0f, false, 0f, 0f, false),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => new DoubleTapRecognizer().Press(0, float.NaN, 0f, 0f, false), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        // ---- The channel ---------------------------------------------------------------------------------------------------

        // Shut - the default, every run without the Outworks, the halls, the simulation - the court is as shipped.
        [Test]
        public void TheChannelIsShutUnlessThePhaseOpensIt()
        {
            Assert.That(FoundryMap.OutworksChannelOpen, Is.False);
            Assert.That(FoundryMap.Contains(FoundryMap.ChannelX, 0f, Margin), Is.True, "The paving under it is the court's.");
            Assert.That(FoundryMap.Segment(LipWest - 1f, 0f, LipEast + 1f, 0f, Margin), Is.True);
            WithChannel(() =>
            {
                Assert.That(FoundryMap.Contains(FoundryMap.ChannelX, 0f, 0f), Is.False, "Open: the lava.");
                Assert.That(FoundryMap.Contains(LipWest - Margin + .05f, 0f, Margin), Is.False, "Its lip keeps the hero's margin.");
                Assert.That(FoundryMap.Contains(LipWest - Margin - .05f, 0f, Margin), Is.True);
                Assert.That(FoundryMap.Segment(LipWest - 1f, 0f, LipEast + 1f, 0f, Margin), Is.False, "No walk crosses it.");
                Assert.That(FoundryMap.Contains(FoundryMap.ChannelX, 0f, 0f, false), Is.True, "Asked shut, it is shut.");
            });
            Assert.That(FoundryMap.Contains(FoundryMap.ChannelX, 0f, 0f, true), Is.False, "Asked open, it is open.");
        }

        // It is cut through the east court's paving, clear of every site the phase and the floor use, and of where a run
        // begins.
        [Test]
        public void TheChannelStandsOnTheCourtClearOfEverySite()
        {
            foreach (float x in new[] { LipWest - Margin, LipEast + Margin })
                foreach (float y in new[] { FoundryMap.ChannelSouth - Margin, FoundryMap.ChannelNorth + Margin })
                    Assert.That(FoundryMap.Contains(x, y, Margin, false), Is.True, $"Paving round the channel at ({x}, {y}).");
            void Clear(float x, float y, float radius, string what)
            {
                float dx = Math.Max(0f, Math.Abs(x - FoundryMap.ChannelX) - FoundryMap.ChannelWidth * .5f);
                float dy = Math.Max(0f, Math.Max(y - FoundryMap.ChannelNorth, FoundryMap.ChannelSouth - y));
                Assert.That(Math.Sqrt(dx * dx + dy * dy), Is.GreaterThan(Margin + radius), what + " stands clear of the channel.");
            }
            Clear(0f, 0f, 1f, "Where a run begins");
            for (int i = 0; i < OutworksRule.AnvilCount; i++)
            {
                OutworksRule.AnvilSite(i, out float x, out float y);
                Clear(x, y, OutworksRule.AnvilRadius, "Anvil " + i);
            }
            for (int i = 0; i < OutworksRule.PadCount; i++)
            {
                OutworksRule.PadLaunch(i, out float x, out float y);
                Clear(x, y, OutworksRule.PadRadius, "Pad " + i);
                OutworksRule.PadLanding(i, out x, out y);
                Clear(x, y, 0f, "Pad " + i + "'s landing");
            }
            for (int i = 0; i < OutworksRule.KeeperWaypointCount; i++)
            {
                OutworksRule.KeeperWaypoint(i, out float x, out float y);
                Clear(x, y, 0f, "Keeper waypoint " + i);
            }
            OutworksRule.StairSpot(out float sx, out float sy);
            Clear(sx, sy, OutworksRule.StairRadius, "The stair");
            for (int i = 0; i < FoundryMap.AltarCount; i++)
            {
                FoundryMap.AltarSite(i, out float x, out float y);
                Clear(x, y, AltarRule.Radius, "Altar " + i);
            }
        }

        // Walked into, the channel stops the hero at its lip; pressed against it at a slant the hero slides along it; and
        // from where the walk stopped a jump straight across lands on the far side.
        [Test]
        public void TheLipStopsTheWalkAndAJumpFromItCrossesTheChannel()
        {
            WithChannel(() =>
            {
                var motion = new HeroMotion(3.5f);
                motion.Place(0f, 0f, ArenaGeometry.Foundry);
                for (int i = 0; i < 120; i++)
                    motion.Move(1f, 0f, Frame, ArenaGeometry.Foundry);
                Assert.That(motion.X, Is.InRange(LipWest - Margin - .16f, LipWest - Margin), "Stopped at the lip.");
                float stoppedX = motion.X;
                for (int i = 0; i < 30; i++)
                    motion.Move(.8f, .6f, Frame, ArenaGeometry.Foundry);
                Assert.That(motion.Y, Is.GreaterThan(.8f), "Pressed at a slant, it slides along the lip.");
                Assert.That(motion.X, Is.LessThanOrEqualTo(LipWest - Margin), "Never onto the lava.");
                motion.Carry(stoppedX, 0f);

                var jump = new HeroJump();
                jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 1f, 0f, true);
                Assert.That(jump.IsEdgeStop, Is.False, "From the lip the far side is in reach.");
                bool overLava = false;
                while (jump.IsAirborne)
                {
                    jump.Move(motion, 0f, 0f, Frame, true);
                    overLava |= !FoundryMap.Contains(motion.X, motion.Y, 0f);
                }
                Assert.That(overLava, Is.True, "The ground track passes over the lava.");
                Assert.That(motion.X, Is.GreaterThan(LipEast + Margin), "It lands across.");
                Assert.That(FoundryMap.Contains(motion.X, motion.Y, Margin), Is.True);
            });
        }

        // The crossing from the lip is ChannelWidth + 2 margins, inside the jump's Range with room to spare: a take-off up to
        // that spare short of the lip still lands straight across, and from the lip a jump some way off square does. A
        // take-off short of that stops at the lip with its charge kept, and the second jump from there crosses.
        [Test]
        public void ATakeOffShortOfTheLipStopsThereKeepingItsChargeAndTheNextCrosses()
        {
            float crossing = FoundryMap.ChannelWidth + 2f * Margin;
            Assert.That(JumpRule.Range - crossing, Is.GreaterThanOrEqualTo(.35f), "Room to spare on the take-off.");
            Assert.That(Math.Acos(crossing / JumpRule.Range) * 180 / Math.PI, Is.GreaterThan(JumpRule.SteerDegrees),
                "From the lip, a jump off square by the stick's own limit still lands.");
            WithChannel(() =>
            {
                float lip = LipWest - Margin - .01f;
                var motion = new HeroMotion(3.5f);
                motion.Place(lip - .3f, -1f, ArenaGeometry.Foundry);
                var jump = new HeroJump();
                jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 1f, 0f, true);
                Assert.That(jump.IsEdgeStop, Is.False, "0.3 short of the lip still lands straight across.");

                motion.Place(lip - .8f, -1f, ArenaGeometry.Foundry);
                jump = new HeroJump();
                jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 1f, 0f, true);
                Assert.That((jump.IsEdgeStop, jump.ChargesLeft), Is.EqualTo((true, 1)), "0.8 short: an edge stop, its charge kept.");
                Assert.That(jump.EdgeX, Is.EqualTo(LipWest).Within(.01f), "The dust stands on the lava's lip.");
                while (jump.IsAirborne)
                    jump.Move(motion, 0f, 0f, Frame, true);
                Assert.That(motion.X, Is.EqualTo(LipWest - Margin).Within(.01f), "It stopped at the lip.");
                Assert.That(jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 1f, 0f, true), Is.EqualTo(JumpRefusal.None));
                Assert.That(jump.IsEdgeStop, Is.False, "From the lip, the second jump crosses.");

                var oblique = new HeroJump();
                float off = 40f * (float)Math.PI / 180f;
                oblique.TryLaunch(JumpSource.DoubleTap, true, false, false, lip, -1f, true, (float)Math.Cos(off), (float)Math.Sin(off), true);
                Assert.That(oblique.IsEdgeStop, Is.True, "40 degrees off square is too long a way across.");
            });
        }

        // Enemies walk round the channel as they walk round the pit: the pursuit finds its ends, a pack's every step keeps off
        // it, and no horde spot or pack entry stands in it. Walking round from its middle costs far more than the jump.
        [Test]
        public void EnemiesWalkRoundTheOpenChannelAndNoSpawnStandsInIt()
        {
            WithChannel(() =>
            {
                float west = LipWest - 1.1f, east = LipEast + 1.1f;
                float walked = Route(west, -.5f, east, -.5f);
                Assert.That(walked, Is.GreaterThan(4f * JumpRule.Range), "Round the channel, not across it.");
                Assert.That(walked / 3.5f, Is.GreaterThan(6f * JumpRule.FlightSeconds), "The walk round costs seconds the jump does not.");
                Route(east, 2f, west, -3f);

                // Its own point beside the hero lies in the lava, so it turns round the hero to the paving (PackMotion's turn
                // onto the platform), and walks round the channel's end to it - within its reach of the hero.
                const float reach = 1.2f;
                var pack = new PackMotion(.9f, 2f, ArenaGeometry.Foundry, west, 0f);
                pack.Add(new HealthState(50), new EntryPlacement(EntrySide.Right, 0f, east + 1f, 0f), 2.5f, reach);
                float x = pack.XOf(0), y = pack.YOf(0);
                int steps = 0;
                for (; steps < 3600 && ArenaFloor.FloorDistanceSquared(x, y, west, 0f) > reach * reach; steps++)
                {
                    pack.Step(Frame, west, 0f);
                    Assert.That(FoundryMap.Segment(x, y, pack.XOf(0), pack.YOf(0), Margin), Is.True, $"Step {steps}: a step over the lava.");
                    x = pack.XOf(0);
                    y = pack.YOf(0);
                }
                Assert.That(ArenaFloor.FloorDistanceSquared(x, y, west, 0f), Is.LessThanOrEqualTo(reach * reach),
                    $"It reaches the hero on the channel's other side; it stood at ({x}, {y}).");
                Assert.That(steps * Frame, Is.GreaterThan(10f / 2.5f), "By the channel's end, not across it.");

                var entries = new EntryPlacement[10];
                for (int wave = 0; wave < 4; wave++)
                {
                    FoundryMap.PlacePack(wave, 10, west, 0f, .9f, entries);
                    foreach (EntryPlacement entry in entries)
                        Assert.That(InChannel(entry.X, entry.Y), Is.False, "No pack entry in the lava.");
                }
                for (int ordinal = 0; ordinal < 40; ordinal++)
                    for (int attempt = 0; attempt < FoundryMap.HordeSpotAttempts; attempt++)
                        if (FoundryMap.HordeSpot(ordinal, attempt, west, 0f, out float hx, out float hy))
                            Assert.That(InChannel(hx, hy), Is.False, "No horde spot in the lava.");
            });
        }

        // The court's pursuit is the court's whatever the channel's graph did before: a route the channel does not touch
        // goes as it went with the channel shut.
        [Test]
        public void ThePursuitOverTheShutCourtIsTheCourtsAsBefore()
        {
            var shut = new FoundryPursuit();
            var reopened = new FoundryPursuit();
            FoundryMap.ToFloor(-20f, 6f, out float x, out float y);
            FoundryMap.ToFloor(0f, 6f, out float hx, out float hy);
            float tx = hx, ty = hy;
            shut.Target(x, y, hx, hy, ref tx, ref ty);
            WithChannel(() =>
            {
                float ox = hx, oy = hy;
                reopened.Target(x, y, hx, hy, ref ox, ref oy);
            });
            float rx = hx, ry = hy;
            reopened.Target(x, y, hx, hy, ref rx, ref ry);
            Assert.That((rx, ry), Is.EqualTo((tx, ty)), "Shut again, the court's graph and costs are read again.");
        }

        private static bool InChannel(float x, float y) =>
            x >= LipWest && x <= LipEast && y >= FoundryMap.ChannelSouth && y <= FoundryMap.ChannelNorth;

        // A pursuer's walk from (x, y) to (gx, gy) by FoundryPursuit and the walk's steps, every step on the ground and off
        // the lava; the length it walked.
        private static float Route(float x, float y, float gx, float gy)
        {
            Assert.That(FoundryMap.Contains(x, y, Margin) && FoundryMap.Contains(gx, gy, Margin), Is.True);
            var route = new FoundryPursuit();
            float walked = 0f;
            for (int tick = 0; tick < 6000 && ArenaFloor.FloorDistanceSquared(x, y, gx, gy) > .04f; tick++)
            {
                float tx = gx, ty = gy;
                route.Target(x, y, gx, gy, ref tx, ref ty);
                float dx = tx - x, dy = ty - y, length = (float)Math.Sqrt(dx * dx + dy * dy);
                float ox = x, oy = y;
                if (length > 0f)
                    FoundryMap.Move(ref x, ref y, dx / length * Math.Min(.08f, length), dy / length * Math.Min(.08f, length), Margin);
                Assert.That(FoundryMap.Segment(ox, oy, x, y, Margin), Is.True);
                Assert.That(InChannel(x, y), Is.False);
                walked += (float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(ox, oy, x, y));
            }
            Assert.That(ArenaFloor.FloorDistanceSquared(x, y, gx, gy), Is.LessThanOrEqualTo(.04f), $"Route ({gx}, {gy}) reached.");
            return walked;
        }
    }
}
