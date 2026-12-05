using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The Glass Regent's lanes (RegentRule, RegentLanes; docs/50 section 6 and the lead's decisions 2026-11-12), its beat on
    // the Warden's clock (WardenSlamClock.Tune) and the pilot's sidestep across them (FootworkRule.Sidestep): one body each
    // for the scene's WardenSlamService and DevelopmentAutopilot and the foundry simulation. Places are given in the
    // foundry's design plane (FoundryMap.ToFloor turns them onto the floor without changing a distance), in the open court.
    public sealed class RegentRuleTests
    {
        private static void Floor(float u, float v, out float x, out float y) => FoundryMap.ToFloor(u, v, out x, out y);

        // The shipped tuning, pinned here alone: a new measured tuning moves only this test.
        [Test]
        public void TheShippedTuningIsTheMeasuredOne()
        {
            Assert.That(RegentRule.LaneWidth, Is.EqualTo(1.2f));
            Assert.That(RegentRule.LaneLength, Is.EqualTo(10f));
            Assert.That(RegentRule.LaneShare, Is.EqualTo(.1f));
            Assert.That(RegentRule.Every, Is.EqualTo(WardenRule.SlamEvery), "the Warden's beat");
            Assert.That(RegentRule.EveryPhaseTwo, Is.EqualTo(WardenRule.SlamEveryEnraged));
            Assert.That(RegentRule.Telegraph, Is.EqualTo(1.7f), "a telegraph of its own, longer than the Warden's");
            Assert.That(WardenRule.RecoverySeconds, Is.LessThan(RegentRule.EveryPhaseTwo - RegentRule.Telegraph),
                "phase two still leaves the Regent a moment to swing between a blow and the next lane");
            Assert.That(RegentRule.MaxLanes, Is.EqualTo(3), "the Regent and, in section 6's phase two, two copies");
            Assert.That(RegentRule.LanePast, Is.EqualTo(4f));
            Assert.That(RegentRule.LanePast, Is.GreaterThan(FootworkRule.SidestepRing(FootworkRule.SidestepRingCount - 1)),
                "a step along a far lane, as far as the sidestep or the circle's escape walks, stays in it");
            Assert.That(RegentRule.FeetReach, Is.EqualTo(1.5f), "the rod at its feet (docs/50, 2026-11-17)");
            Assert.That(RegentRule.FeetReach, Is.LessThan(DescentSimulation.GlassRegent.Reach), "inside the Glass Rod's reach");
            Assert.That(RegentRule.FeetReach, Is.LessThan(FootworkRule.ThreatReach(0f, DescentSimulation.GlassRegent.Reach, true)),
                "inside where a kite keeps a gate boss");
        }

        // The rod at its feet (docs/50 "The Regent's bite for the standing hero"): a hero within FeetReach of the Regent - the
        // boundary included - stands at its feet; the beat's lanes read it from their mark and their first caster.
        [Test]
        public void AHeroWithinFeetReachStandsAtItsFeet()
        {
            const float reach = RegentRule.FeetReach;
            Assert.That(RegentRule.AtItsFeet(0f, 0f, 0f, 0f, reach), Is.True, "on it");
            Assert.That(RegentRule.AtItsFeet(reach, 0f, 0f, 0f, reach), Is.True, "on the boundary");
            Assert.That(RegentRule.AtItsFeet(0f, -reach, 0f, 0f, reach), Is.True);
            Assert.That(RegentRule.AtItsFeet(reach + .01f, 0f, 0f, 0f, reach), Is.False, "just beyond it");
            float d = reach / (float)Math.Sqrt(2.0);
            Assert.That(RegentRule.AtItsFeet(3f + d - .01f, 2f + d - .01f, 3f, 2f, reach), Is.True, "turned, round any spot");
            Assert.That(RegentRule.AtItsFeet(3f + d + .02f, 2f + d + .02f, 3f, 2f, reach), Is.False);

            var lanes = new RegentLanes();
            Assert.That(lanes.AtItsFeet(reach), Is.False, "no lane down");
            lanes.Mark(0f, 0f);
            lanes.Add(-1.2f, 0f);
            Assert.That(lanes.AtItsFeet(reach), Is.True, "the mark 1.2 from the Regent");
            lanes.Add(0f, .5f);
            Assert.That(lanes.AtItsFeet(reach), Is.True, "the first caster's: the Regent's");
            lanes.Mark(0f, 0f);
            lanes.Add(-2f, 0f);
            lanes.Add(0f, .5f);
            Assert.That(lanes.AtItsFeet(reach), Is.False, "the Regent 2 away; a copy at its feet does not count");
            lanes.Clear();
            Assert.That(lanes.AtItsFeet(reach), Is.False);
        }

        // The Regent holds its rod where the clock holds the Warden's weapon - from the mark until the recovery after the
        // blow - but never through a beat whose mark found the hero at its feet.
        [Test]
        public void TheRegentHoldsItsRodOnlyForAHeroBeyondItsFeet()
        {
            Assert.That(RegentRule.HoldsRod(true, false), Is.True, "the cast, the hero beyond its feet: held");
            Assert.That(RegentRule.HoldsRod(true, true), Is.False, "at its feet: struck through the cast");
            Assert.That(RegentRule.HoldsRod(false, false), Is.False, "between beats: free, as the Warden's");
            Assert.That(RegentRule.HoldsRod(false, true), Is.False);

            // Over a beat on the Regent's clock: held from the mark through the recovery for a far hero, never for one at its
            // feet.
            var clock = new WardenSlamClock();
            clock.Tune(RegentRule.Every, RegentRule.EveryPhaseTwo, RegentRule.Telegraph);
            clock.Reset();
            Assert.That(clock.Advance(RegentRule.Every - RegentRule.Telegraph + .01f, false), Is.EqualTo(WardenSlamClock.Step.Marked));
            Assert.That(RegentRule.HoldsRod(clock.HoldsWeapon, false), Is.True);
            Assert.That(RegentRule.HoldsRod(clock.HoldsWeapon, true), Is.False);
            Assert.That(clock.Advance(RegentRule.Telegraph, false), Is.EqualTo(WardenSlamClock.Step.Slammed));
            Assert.That(RegentRule.HoldsRod(clock.HoldsWeapon, false), Is.True, "the shards' run");
            Assert.That(RegentRule.HoldsRod(clock.HoldsWeapon, true), Is.False);
            clock.Advance(WardenRule.RecoverySeconds + .01f, false);
            Assert.That(RegentRule.HoldsRod(clock.HoldsWeapon, false), Is.False, "the recovery over");
        }

        // A lane runs from its body through the mark, LaneLength from the body, half its width either side of its line;
        // behind the body only the body's own spot, and past its far end nothing. It is the stripe WardenSlamView draws,
        // square at both ends: until 2026-12-04 it was round at both, a half disc of half its width behind the body and
        // past the far end struck too (the review of 2026-12-04).
        [Test]
        public void ALaneRunsFromItsBodyThroughTheMarkToItsLength()
        {
            const float half = RegentRule.LaneWidth * .5f, length = RegentRule.LaneLength;
            // The Regent at the origin, the mark 2 units east: the lane runs east 10 units.
            Assert.That(RegentRule.InLane(1f, 0f, 0f, 0f, 2f, 0f, length, half), Is.True, "between the body and the mark");
            Assert.That(RegentRule.InLane(2f, 0f, 0f, 0f, 2f, 0f, length, half), Is.True, "on the mark");
            Assert.That(RegentRule.InLane(9.9f, 0f, 0f, 0f, 2f, 0f, length, half), Is.True, "past the mark, within its length");
            Assert.That(RegentRule.InLane(10.7f, 0f, 0f, 0f, 2f, 0f, length, half), Is.False, "past its far end");
            Assert.That(RegentRule.InLane(5f, half - .01f, 0f, 0f, 2f, 0f, length, half), Is.True, "just inside its edge");
            Assert.That(RegentRule.InLane(5f, half + .01f, 0f, 0f, 2f, 0f, length, half), Is.False, "just outside it");
            Assert.That(RegentRule.InLane(5f, -half - .01f, 0f, 0f, 2f, 0f, length, half), Is.False, "either side");
            Assert.That(RegentRule.InLane(-1f, 0f, 0f, 0f, 2f, 0f, length, half), Is.False, "behind the body");
            // Square at both ends, as drawn: the body's own spot and the far end's line are in it, nothing behind or past.
            Assert.That(RegentRule.InLane(0f, 0f, 0f, 0f, 2f, 0f, length, half), Is.True, "the body's own spot");
            Assert.That(RegentRule.InLane(0f, half - .01f, 0f, 0f, 2f, 0f, length, half), Is.True, "beside it, on the lane's start");
            Assert.That(RegentRule.InLane(-.5f, 0f, 0f, 0f, 2f, 0f, length, half), Is.False, "half a unit behind the body");
            Assert.That(RegentRule.InLane(-.05f, 0f, 0f, 0f, 2f, 0f, length, half), Is.False, "just behind it");
            Assert.That(RegentRule.InLane(10f, 0f, 0f, 0f, 2f, 0f, length, half), Is.True, "on its far end");
            Assert.That(RegentRule.InLane(10.05f, 0f, 0f, 0f, 2f, 0f, length, half), Is.False, "just past its far end");
            Assert.That(RegentRule.InLane(10.3f, half - .01f, 0f, 0f, 2f, 0f, length, half), Is.False, "past it at a side");
            // A margin lengthens it at both ends as it widens it (the pilots' margins, RegentLanes.Holds).
            Assert.That(RegentRule.InLane(-.15f, 0f, 0f, 0f, 2f, 0f, length, half + .2f, .2f), Is.True, "behind the body, within the margin");
            Assert.That(RegentRule.InLane(-.25f, 0f, 0f, 0f, 2f, 0f, length, half + .2f, .2f), Is.False, "beyond it");
            Assert.That(RegentRule.InLane(10.15f, 0f, 0f, 0f, 2f, 0f, length, half + .2f, .2f), Is.True, "past the far end, within the margin");
            Assert.That(RegentRule.InLane(10.25f, 0f, 0f, 0f, 2f, 0f, length, half + .2f, .2f), Is.False);
            // The lane before 2026-12-04 (research only, for a comparison on the same seeds): round at both ends.
            Assert.That(RegentRule.InRoundEndedLane(-.5f, 0f, 0f, 0f, 2f, 0f, length, half), Is.True, "the round end behind the body");
            Assert.That(RegentRule.InRoundEndedLane(10.5f, 0f, 0f, 0f, 2f, 0f, length, half), Is.True, "and past the far end");
            Assert.That(RegentRule.InRoundEndedLane(-.7f, 0f, 0f, 0f, 2f, 0f, length, half), Is.False, "no further than its half width");
            Assert.That(RegentRule.InRoundEndedLane(5f, half + .01f, 0f, 0f, 2f, 0f, length, half), Is.False, "the same sides");
            // Turned: the mark north-east of the body.
            float d = (float)Math.Sqrt(.5);
            Assert.That(RegentRule.InLane(4f * d, 4f * d, 0f, 0f, 2f * d, 2f * d, length, half), Is.True);
            Assert.That(RegentRule.InLane(4f * d - .5f, 4f * d + .5f, 0f, 0f, 2f * d, 2f * d, length, half), Is.False,
                "0.71 across a diagonal lane");
            // A body on the mark: the lane runs toward the floor's front.
            Assert.That(RegentRule.InLane(1f, -4f, 1f, 1f, 1f, 1f, length, half), Is.True);
            Assert.That(RegentRule.InLane(0f, -5f, 1f, 1f, 1f, 1f, length, half), Is.False);
            RegentRule.LaneDirection(1f, 1f, 1f, 1f, out float dx, out float dy);
            Assert.That((dx, dy), Is.EqualTo((0f, -1f)));
        }

        // A beat's lanes: marked through the hero's spot, one a body, at most MaxLanes; the hero is caught once in any of
        // them; the beat over, none is down.
        [Test]
        public void TheLanesOfABeatCatchTheHeroInAnyOfThem()
        {
            var lanes = new RegentLanes();
            Assert.That(lanes.Count, Is.Zero);
            Assert.That(lanes.Holds(0f, 0f, 0f), Is.False, "no lane before a mark");
            lanes.Mark(0f, 0f);
            Assert.That(lanes.Add(-3f, 0f), Is.True, "the Regent, west of the hero");
            Assert.That(lanes.Holds(2f, 0f, 0f), Is.True, "a step along the lane stays in it");
            Assert.That(lanes.Holds(0f, 1f, 0f), Is.False, "a step across leaves it");
            Assert.That(lanes.Holds(0f, .7f, 0f), Is.False);
            Assert.That(lanes.Holds(0f, .7f, .2f), Is.True, "widened by a margin");
            lanes.Direction(0, out float dx, out float dy);
            Assert.That(dx, Is.EqualTo(1f).Within(1e-6f));
            Assert.That(dy, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(lanes.Add(0f, 3f), Is.True, "a second body, north of the hero");
            Assert.That(lanes.Holds(0f, -2f, 0f), Is.True, "in the second lane");
            Assert.That(lanes.Add(3f, 3f), Is.True);
            Assert.That(lanes.Add(-3f, -3f), Is.False, "at most MaxLanes");
            Assert.That(lanes.Count, Is.EqualTo(RegentRule.MaxLanes));
            Assert.That(lanes.OriginX(1), Is.EqualTo(0f));
            Assert.That(lanes.OriginY(1), Is.EqualTo(3f));
            Assert.Throws<ArgumentOutOfRangeException>(() => lanes.OriginX(3));
            lanes.Clear();
            Assert.That(lanes.Count, Is.Zero);
            Assert.That(lanes.Holds(2f, 0f, 0f), Is.False, "the beat over, nothing is down");
            Assert.Throws<ArgumentOutOfRangeException>(() => new RegentLanes(0f, 10f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RegentLanes(1.2f, float.NaN));
        }

        // A lane always runs through the hero's spot: LaneLength from its caster where the hero stands within it, and
        // through the mark and LanePast beyond it where the hero stands farther - the fight's first lane, cast while the
        // Regent still walks out of the gate, fell short of a hero 12 units away before 2026-11-15. A past below zero is
        // that lane, for a comparison.
        [Test]
        public void ALaneRunsThroughTheHerosSpotHoweverFarTheHeroStands()
        {
            var lanes = new RegentLanes();
            lanes.Mark(0f, 0f);
            lanes.Add(-3f, 0f);
            Assert.That(lanes.LengthOf(0), Is.EqualTo(RegentRule.LaneLength), "a near hero: the lane's own length");
            Assert.That(lanes.Holds(6.9f, 0f, 0f), Is.True, "7 past the hero, within 10 of the Regent");
            Assert.That(lanes.Holds(7.7f, 0f, 0f), Is.False, "past its end");
            Assert.That(lanes.Holds(7.1f, 0f, 0f), Is.False, "just past it: the end is square, as drawn (round until 2026-12-04)");
            Assert.That(lanes.Holds(-3.1f, 0f, 0f), Is.False, "and just behind the Regent");
            Assert.That(lanes.Holds(7.1f, 0f, .2f), Is.True, "a margin lengthens it as it widens it");
            Assert.That(lanes.Holds(-3.1f, 0f, .2f), Is.True);
            var before = new RegentLanes(RegentRule.LaneWidth, RegentRule.LaneLength, RegentRule.LanePast, true);
            before.Mark(0f, 0f);
            before.Add(-3f, 0f);
            Assert.That(before.RoundEnds, Is.True);
            Assert.That(before.Holds(7.1f, 0f, 0f), Is.True, "the lane before 2026-12-04, for a comparison: round past its end");
            Assert.That(before.Holds(-3.1f, 0f, 0f), Is.True, "and behind the Regent");
            Assert.That(before.Holds(6.9f, 0f, 0f), Is.EqualTo(lanes.Holds(6.9f, 0f, 0f)), "the same inside");
            Assert.That(new RegentLanes().RoundEnds, Is.False, "the scene's lanes are square");

            lanes.Mark(0f, 0f);
            lanes.Add(-12f, 0f);
            Assert.That(lanes.LengthOf(0), Is.EqualTo(12f + RegentRule.LanePast).Within(1e-4f), "a far hero: through it and on");
            Assert.That(lanes.Holds(0f, 0f, 0f), Is.True, "the hero's spot, 12 units from the Regent");
            Assert.That(lanes.Holds(3.2f, 0f, 0f), Is.True, "a step along it stays in it");
            Assert.That(lanes.Holds(RegentRule.LanePast + .7f, 0f, 0f), Is.False, "and it ends LanePast beyond the spot");
            Assert.That(RegentRule.LaneLengthThrough(-12f, 0f, 0f, 0f, RegentRule.LaneLength, RegentRule.LanePast),
                Is.EqualTo(lanes.LengthOf(0)), "one body for the lanes and their look");

            var clipped = new RegentLanes(RegentRule.LaneWidth, RegentRule.LaneLength, -1f);
            clipped.Mark(0f, 0f);
            clipped.Add(-12f, 0f);
            Assert.That(clipped.LengthOf(0), Is.EqualTo(RegentRule.LaneLength));
            Assert.That(clipped.Holds(0f, 0f, 0f), Is.False, "the lane before: it fell short of a far hero");
            Assert.Throws<ArgumentOutOfRangeException>(() => new RegentLanes(1.2f, 10f, float.NaN));
        }

        // The Warden's clock keeps the Regent's beat when tuned to it; tuned back, it is the Warden's.
        [Test]
        public void TheClockKeepsTheBeatItIsTunedTo()
        {
            var clock = new WardenSlamClock();
            Assert.That(clock.Telegraph, Is.EqualTo(WardenRule.Telegraph), "the Warden's by default");
            clock.Tune(5f, 3.5f, 1.5f);
            clock.Reset();
            Assert.That(clock.Advance(5f - 1.5f - .01f, false), Is.EqualTo(WardenSlamClock.Step.None));
            Assert.That(clock.Advance(.02f, false), Is.EqualTo(WardenSlamClock.Step.Marked), "a telegraph of 1.5 s before the 5 s blow");
            Assert.That(clock.Advance(.75f, false), Is.EqualTo(WardenSlamClock.Step.None));
            Assert.That(clock.TelegraphProgress, Is.EqualTo(.5f).Within(.02f));
            Assert.That(clock.Advance(.76f, false), Is.EqualTo(WardenSlamClock.Step.Slammed));
            Assert.That(clock.Advance(3.5f - 1.5f - .01f, true), Is.EqualTo(WardenSlamClock.Step.None), "phase two's beat");
            Assert.That(clock.Advance(.02f, true), Is.EqualTo(WardenSlamClock.Step.Marked));
            clock.Tune(RegentRule.Every, RegentRule.EveryPhaseTwo, RegentRule.Telegraph);
            clock.Reset();
            Assert.That(clock.Advance(RegentRule.Every - RegentRule.Telegraph + .01f, false), Is.EqualTo(WardenSlamClock.Step.Marked));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Tune(6f, 4f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Tune(1f, 4f, 1.1f), "a beat shorter than its telegraph");
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Tune(6f, float.NaN, 1.1f));
        }

        // The sidestep: a pilot on a lane steps across it to the nearest spot clear of it by SidestepMargin - a short step,
        // across rather than along - where the escape out of the Warden's circle runs along the lane and stays in it.
        [Test]
        public void ThePilotSidestepsAcrossALaneWhereTheCircleEscapeRunsAlongIt()
        {
            Floor(4f, -8f, out float x, out float y);
            Floor(1f, -8f, out float rx, out float ry);
            var lanes = new RegentLanes();
            lanes.Mark(x, y);
            lanes.Add(rx, ry);
            Assert.That(lanes.Holds(x, y, 0f), Is.True, "the hero stands on its mark");
            Assert.That(FootworkRule.Sidestep(FoundryMap.Court, x, y, lanes, out float gx, out float gy), Is.True);
            Assert.That(lanes.Holds(gx, gy, FootworkRule.SidestepMargin - 1e-4f), Is.False, "clear of the lane by the margin");
            Assert.That(FoundryMap.Contains(gx, gy, HeroMotion.EdgeMargin), Is.True);
            float step = (float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(gx, gy, x, y));
            Assert.That(step, Is.LessThanOrEqualTo(RegentRule.LaneWidth * .5f + FootworkRule.SidestepMargin + .5f),
                "the nearest ring with a clear spot: a step across");
            lanes.Direction(0, out float dx, out float dy);
            float along = Math.Abs((gx - x) * dx + (gy - y) * dy);
            float across = Math.Abs(-(gx - x) * dy + (gy - y) * dx);
            Assert.That(across, Is.GreaterThan(along), "across the lane, not along it");

            // Clear of the lanes, no step: the pilot fights on.
            Assert.That(FootworkRule.Sidestep(FoundryMap.Court, gx, gy, lanes, out float hx, out float hy), Is.False);
            Assert.That((hx, hy), Is.EqualTo((gx, gy)));
            Assert.That(FootworkRule.Sidestep(FoundryMap.Court, x, y, null, out _, out _), Is.False, "nothing down");

            // The Warden's escape, away from the body that marked: along the lane, and still in it.
            float reach = WardenRule.SlamRadius + .6f;
            Assert.That(FootworkRule.EscapeMark(FoundryMap.Court, x, y, x, y, reach + .4f, rx, ry, false, out float ex, out float ey), Is.True);
            Assert.That(lanes.Holds(ex, ey, 0f), Is.True, "the circle's escape runs down the lane");
        }

        // Rings and bearings: the sidestep reads the nearest ring that has a clear spot.
        [Test]
        public void TheSidestepsRingsGrowOutward()
        {
            Assert.That(FootworkRule.SidestepRingCount, Is.GreaterThan(1));
            for (int r = 1; r < FootworkRule.SidestepRingCount; r++)
                Assert.That(FootworkRule.SidestepRing(r), Is.GreaterThan(FootworkRule.SidestepRing(r - 1)));
            Assert.That(FootworkRule.SidestepRing(0), Is.LessThan(RegentRule.LaneWidth * .5f + FootworkRule.SidestepMargin),
                "the first ring cannot clear a lane the hero stands centred on");
            Assert.That(FootworkRule.SidestepRing(FootworkRule.SidestepRingCount - 1), Is.GreaterThan(RegentRule.LaneWidth + FootworkRule.SidestepMargin));
            Assert.That(FootworkRule.SidestepBearings, Is.GreaterThanOrEqualTo(8));
        }
    }
}
