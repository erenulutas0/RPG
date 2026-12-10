using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/71 step N1: Choirmaster Nine's rule (ChoirmasterRule, NineCount) and the bell's conductor mode (BellClock.Conduct,
    // Ring, ReadConducted; BellRule.ShelteringPillar) - the numbers, the count in both phases, his baton's hold, the toll's
    // reading (no shelter out of the hall, none in the hushed shadow), the hush's choice. CombatChecks and EditMode alike.
    public sealed class ChoirmasterRuleTests
    {
        private const float Dt = 1f / 64f;

        // A hall round the origin: apothem 21.5, one pillar 13 east of the bell (BellRuleTests' hall).
        private static BellHall EastPillar() => new BellHall(0f, 0f, 21.5f, new[] { 13f }, new[] { 0f });

        [Test]
        public void TheNumbersAreDocs71sStart()
        {
            Assert.That(ChoirmasterRule.BeatSeconds, Is.EqualTo(1.25f));
            Assert.That(ChoirmasterRule.BeatSecondsPhaseTwo, Is.EqualTo(1f));
            Assert.That(ChoirmasterRule.CountBeats, Is.EqualTo(9));
            Assert.That(ChoirmasterRule.DownbeatBeats, Is.EqualTo(new[] { 2, 4 }));
            Assert.That(ChoirmasterRule.DownbeatTelegraph, Is.EqualTo(WardenRule.Telegraph));
            Assert.That(ChoirmasterRule.DownbeatRadius, Is.EqualTo(2f));
            Assert.That(ChoirmasterRule.DownbeatShare, Is.EqualTo(.1f));
            Assert.That(ChoirmasterRule.BreathSeconds, Is.EqualTo(2.5f));
            Assert.That(ChoirmasterRule.BreathSecondsPhaseTwo, Is.EqualTo(2.5f), "docs/71's fallback (R4-hush)");
            Assert.That(ChoirmasterRule.TollShare, Is.EqualTo(.14f));
            Assert.That(ChoirmasterRule.TollOnNine, Is.EqualTo(.03f).And.LessThan(BellRule.BossShare));
            Assert.That(ChoirmasterRule.TollOnEnemies, Is.EqualTo(BellRule.EnemyShare));
            Assert.That(ChoirmasterRule.Hush, Is.EqualTo(1));
            Assert.That(ChoirmasterRule.FeetReach, Is.EqualTo(1.8f).And.GreaterThan(DescentSimulation.ChoirmasterNine.Reach), "docs/71 N1b: past his baton's reach");
            Assert.That(ChoirmasterRule.PhaseTwoAt, Is.EqualTo(.5f));

            var levers = new ChoirmasterLevers();
            levers.Check();
            Assert.That(levers.OutsideShelters, Is.False, "the chapels give no shelter in his fight (docs/71 2.2)");
            ChoirmasterLevers copy = levers.Copy();
            copy.TollShare = .2f;
            Assert.That(levers.TollShare, Is.EqualTo(.14f));
            // The sweeps' ends keep a count; what cannot is refused.
            new ChoirmasterLevers { BeatSeconds = 1.5f, BeatSecondsPhaseTwo = .85f, DownbeatRadius = 2.2f, DownbeatShare = .14f, TollShare = .2f }.Check();
            new ChoirmasterLevers { BreathSecondsPhaseTwo = 2f }.Check();
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoirmasterLevers { BreathSecondsPhaseTwo = 1.5f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoirmasterLevers { BeatSecondsPhaseTwo = .5f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoirmasterLevers { TollShare = 1.5f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoirmasterLevers { Hush = 2 }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoirmasterLevers { Downbeats = 3 }.Check());
        }

        // What a count does, frame by frame: each step's second (from the count's start).
        private static List<(NineCount.Step Step, float At)> Steps(NineCount count, float seconds, bool phaseTwo, float from = 0f)
        {
            var steps = new List<(NineCount.Step, float)>();
            float t = from;
            for (int frame = 0; frame < (int)(seconds / Dt); frame++)
            {
                t += Dt;
                NineCount.Step step = count.Advance(Dt, phaseTwo);
                if (step != NineCount.Step.None)
                    steps.Add((step, t));
            }
            return steps;
        }

        [Test]
        public void TheCountMarksTwoDownbeatsThenBreathesThenTolls()
        {
            var count = new NineCount();
            var steps = Steps(count, 11.25f * 2f + .1f, false);
            // Phase one (docs/71 2.3): downbeats marked at 2.5 and 5.0, landing 1.1 later; the breath at 8.75; the toll at
            // 11.25; then again from the toll.
            var expected = new[]
            {
                (NineCount.Step.Marked, 2.5f), (NineCount.Step.Landed, 3.6f), (NineCount.Step.Marked, 5f), (NineCount.Step.Landed, 6.1f),
                (NineCount.Step.Breath, 8.75f), (NineCount.Step.Toll, 11.25f)
            };
            Assert.That(steps.Count, Is.EqualTo(12));
            for (int i = 0; i < steps.Count; i++)
            {
                Assert.That(steps[i].Step, Is.EqualTo(expected[i % 6].Item1), "step " + i);
                Assert.That(steps[i].At, Is.EqualTo(expected[i % 6].Item2 + (i >= 6 ? 11.25f : 0f)).Within(2.5f * Dt), "step " + i);
            }
            Assert.That(count.Tolls, Is.EqualTo(2));

            // Phase two: 2.0 / 3.1, 4.0 / 5.1, the breath at 6.5 (2.5 s, docs/71's fallback), the toll at 9.0; at docs/71
            // 2.3's 2.0 s breath it begins at 7.0.
            var two = new NineCount();
            var fast = Steps(two, 9.05f, true);
            float[] at = { 2f, 3.1f, 4f, 5.1f, 6.5f, 9f };
            Assert.That(fast.Count, Is.EqualTo(6));
            for (int i = 0; i < 6; i++)
                Assert.That(fast[i].At, Is.EqualTo(at[i]).Within(2.5f * Dt), "phase two step " + i);
            Assert.That(two.PhaseTwo, Is.True);
            var short2 = Steps(new NineCount(new ChoirmasterLevers { BreathSecondsPhaseTwo = 2f }), 9.05f, true);
            Assert.That(short2[4].Step, Is.EqualTo(NineCount.Step.Breath));
            Assert.That(short2[4].At, Is.EqualTo(7f).Within(2.5f * Dt));
            Assert.That(short2[5].At, Is.EqualTo(9f).Within(2.5f * Dt));
        }

        [Test]
        public void NoTwoOfHisAttacksOverlapAndTheBreathIsWhole()
        {
            // Through many counts, in both phases and across the switch: a mark never stands while he breathes, the breath
            // is never shorter than its phase's, and every downbeat lands before the breath begins.
            foreach (float switchAt in new[] { 0f, 3f, 5.5f, 7.5f, 9.5f, 30f })
            {
                var count = new NineCount();
                float t = 0f, breathFrom = float.NaN;
                bool phaseTwo;
                for (int frame = 0; frame < 64 * 60; frame++)
                {
                    t += Dt;
                    phaseTwo = t >= switchAt;
                    NineCount.Step step = count.Advance(Dt, phaseTwo);
                    Assert.That(count.IsMarked && count.IsBreathing, Is.False, "never both");
                    if (step == NineCount.Step.Breath)
                        breathFrom = t;
                    if (step == NineCount.Step.Toll)
                    {
                        float breath = t - breathFrom;
                        Assert.That(breath, Is.GreaterThanOrEqualTo(BellRule.WarningSeconds - Dt), "switch " + switchAt);
                    }
                    if (step == NineCount.Step.Marked)
                        Assert.That(count.ToToll - count.Levers.BreathSecondsPhaseTwo, Is.GreaterThanOrEqualTo(count.Telegraph - 1e-4f));
                }
                Assert.That(count.Tolls, Is.GreaterThanOrEqualTo(5), "switch " + switchAt);
            }
        }

        [Test]
        public void HisBatonIsHeldFromEachMarkAndEachBreath()
        {
            var count = new NineCount();
            Assert.That(count.HoldsBatonFor(ChoirmasterRule.RecoverySeconds), Is.False, "free before the first mark");
            float t = 0f;
            var held = new List<float>();
            var free = new List<float>();
            for (int frame = 0; frame < (int)(12f / Dt); frame++)
            {
                t += Dt;
                count.Advance(Dt, false);
                (count.HoldsBatonFor(ChoirmasterRule.RecoverySeconds) ? held : free).Add(t);
            }
            // Held 2.5-5.1 (mark 1 to its landing at 3.6 + 1.5), 5.0-7.6, 8.75-11.25 and after the toll to 12.
            foreach (float at in new[] { 2.6f, 3.5f, 4.9f, 5.05f, 7.5f, 9f, 11f, 11.9f })
                Assert.That(held.Exists(h => Math.Abs(h - at) < Dt), Is.True, "held at " + at);
            foreach (float at in new[] { 1f, 2.4f, 7.7f, 8.6f })
                Assert.That(free.Exists(h => Math.Abs(h - at) < Dt), Is.True, "free at " + at);
            // At his feet: free whatever the count (MyrrRule.HoldsHook).
            Assert.That(MyrrRule.HoldsHook(true, true), Is.False);
        }

        [Test]
        public void HisBatonRecoveryIsALever()
        {
            // docs/71 N1b: the hold after each landing and each toll is ChoirmasterLevers.BatonRecovery; with none the baton
            // is held only from each mark to its landing and through the breath.
            Assert.That(new ChoirmasterLevers().BatonRecovery, Is.EqualTo(ChoirmasterRule.RecoverySeconds));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoirmasterLevers { BatonRecovery = -.1f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoirmasterLevers { BatonRecovery = float.PositiveInfinity }.Check());
            var count = new NineCount(new ChoirmasterLevers { BatonRecovery = 0f });
            float t = 0f;
            var held = new List<float>();
            var free = new List<float>();
            for (int frame = 0; frame < (int)(12f / Dt); frame++)
            {
                t += Dt;
                count.Advance(Dt, false);
                (count.HoldsBatonFor(count.Levers.BatonRecovery) ? held : free).Add(t);
            }
            foreach (float at in new[] { 2.6f, 3.5f, 5.1f, 6f, 9f, 11f })
                Assert.That(held.Exists(h => Math.Abs(h - at) < Dt), Is.True, "held at " + at);
            foreach (float at in new[] { 1f, 2.4f, 3.8f, 4.9f, 6.3f, 8.6f, 11.5f })
                Assert.That(free.Exists(h => Math.Abs(h - at) < Dt), Is.True, "free at " + at);

            // What holds it (BatonHold): 2 the downbeats and the breath (the rule's), 1 the breath only, 0 nothing.
            Assert.That(new ChoirmasterLevers().BatonHold, Is.EqualTo(2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoirmasterLevers { BatonHold = 3 }.Check());
            foreach (int hold in new[] { 0, 1 })
            {
                var c = new NineCount(new ChoirmasterLevers { BatonHold = hold });
                bool heldInMark = false, heldInBreath = false;
                for (int frame = 0; frame < (int)(11f / Dt); frame++)
                {
                    c.Advance(Dt, false);
                    if (c.HoldsBatonFor(c.Levers.BatonRecovery))
                    {
                        heldInMark |= c.IsMarked;
                        heldInBreath |= c.IsBreathing;
                    }
                }
                Assert.That(heldInMark, Is.False, "hold " + hold);
                Assert.That(heldInBreath, Is.EqualTo(hold == 1), "hold " + hold);
            }
        }

        [Test]
        public void HisTollStrikesOutOfTheHallAndInTheHushedShadow()
        {
            BellHall hall = EastPillar();
            // The open hall: struck as the front passes; a shadow shelters; behind the hushed pillar it is struck.
            Assert.That(ChoirmasterRule.TollReach(hall, 5f, -6f, 0f, -1, false), Is.EqualTo(BellReach.Ahead));
            Assert.That(ChoirmasterRule.TollReach(hall, 7f, -6f, 0f, -1, false), Is.EqualTo(BellReach.Struck));
            Assert.That(ChoirmasterRule.TollReach(hall, 16f, 15f, 0f, -1, false), Is.EqualTo(BellReach.Sheltered));
            Assert.That(ChoirmasterRule.TollReach(hall, 16f, 15f, 0f, 0, false), Is.EqualTo(BellReach.Struck), "hushed");
            // Out of the hall (past the flat at 21.5): the floor reads it Outside; his toll strikes it as the front passes the
            // octagon's corner, and not before.
            Assert.That(BellRule.Reach(hall, 22.5f, 22f, 0f), Is.EqualTo(BellReach.Outside));
            Assert.That(ChoirmasterRule.TollReach(hall, 22.5f, 22f, 0f, -1, false), Is.EqualTo(BellReach.Ahead));
            Assert.That(ChoirmasterRule.TollReach(hall, hall.EndRadius, 22f, 0f, -1, false), Is.EqualTo(BellReach.Struck));
            Assert.That(ChoirmasterRule.TollReach(hall, hall.EndRadius, 0f, 30f, -1, false), Is.EqualTo(BellReach.Struck), "past the corner");
            // The alternative (docs/71 8's question 2): the chapels shelter as on the floor.
            Assert.That(ChoirmasterRule.TollReach(hall, hall.EndRadius, 22f, 0f, -1, true), Is.EqualTo(BellReach.Outside));
            Assert.That(ChoirmasterRule.TollReach(hall, hall.EndRadius, 0f, 30f, -1, true), Is.EqualTo(BellReach.Outside));
            // The pay: at the floor's blow scale.
            Assert.That(ChoirmasterRule.TollDamage(200f, .14f, 1f), Is.EqualTo(BellRule.Pay(200f, .14f)));
            Assert.That(ChoirmasterRule.TollDamage(200f, .14f, .5f), Is.EqualTo(BellRule.Pay(200f, WardenRule.BlowShare(.14f, .5f))));
            Assert.That(ChoirmasterRule.DownbeatDamage(200f, .1f, 1f), Is.EqualTo(MyrrRule.SnareDamage(200f, .1f)));
        }

        [Test]
        public void ASheltersOtherThanTheHushedPillarStillShelters()
        {
            // Two pillars on one bearing (13 and 17 east): a point 19 east lies in both strips.
            var hall = new BellHall(0f, 0f, 21.5f, new[] { 13f, 17f }, new[] { 0f, 0f });
            Assert.That(BellRule.ShelteringPillar(hall, 19f, 0f), Is.EqualTo(0));
            Assert.That(BellRule.ShelteringPillar(hall, 19f, 0f, 0), Is.EqualTo(1));
            Assert.That(BellRule.ShelteringPillar(hall, 15f, 0f, 0), Is.EqualTo(-1), "only the hushed one's");
            Assert.That(BellRule.ShelteringPillar(hall, 0f, 19f), Is.EqualTo(-1), "the open hall");
            Assert.That(BellRule.ShelteringPillar(hall, 25f, 0f), Is.EqualTo(-1), "out of the hall");
            Assert.That(ChoirmasterRule.TollReach(hall, 20f, 19f, 0f, 0, false), Is.EqualTo(BellReach.Sheltered));
            Assert.That(BellRule.ShelteringPillar(hall, 19f, 0f), Is.EqualTo(hall.Shadow(19f, 0f)), "the floor's reading without a skip");
        }

        [Test]
        public void HeHushesThePillarWhoseShadowIsNearest()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            BellHall hall = ChoirOfGearsLayout.Hall(map);
            for (int k = 0; k < hall.PillarCount; k++)
            {
                // In a strip, on the axis behind its pillar, and just short of the pillar: that pillar.
                float ux = (hall.PillarX(k) - hall.CentreX) / hall.PillarRadius(k), uy = (hall.PillarY(k) - hall.CentreY) / hall.PillarRadius(k);
                foreach (float r in new[] { 8f, 12f, 16f, 20f })
                    Assert.That(ChoirmasterRule.HushedPillar(hall, hall.CentreX + ux * r, hall.CentreY + uy * r), Is.EqualTo(k), $"pillar {k} at {r}");
                // A step off its strip's edge, still nearest it.
                float nx = -uy, ny = ux;
                Assert.That(ChoirmasterRule.HushedPillar(hall, hall.CentreX + ux * 17f + nx * 3f, hall.CentreY + uy * 17f + ny * 3f), Is.EqualTo(k));
            }
            // The bell's centre is as near every strip (each pillar's radius, 13): the tie goes to the lowest.
            Assert.That(ChoirmasterRule.HushedPillar(hall, hall.CentreX, hall.CentreY), Is.Zero);
            // Every walker node of the hall gets a pillar; a node in a strip gets that strip's.
            int nodes = 0;
            for (int node = 0; node < map.NodeCount; node++)
            {
                float x = map.NodeX(node), y = map.NodeY(node);
                if (!map.Clear(node) || !hall.Contains(x, y))
                    continue;
                nodes++;
                int hushed = ChoirmasterRule.HushedPillar(hall, x, y);
                Assert.That(hushed, Is.InRange(0, hall.PillarCount - 1));
                int shadow = hall.Shadow(x, y);
                if (shadow >= 0)
                    Assert.That(hushed, Is.EqualTo(shadow), "a strip is nearest itself");
            }
            Assert.That(nodes, Is.GreaterThan(1000));
            Assert.That(ChoirmasterRule.HushedPillar(new BellHall(0f, 0f, 10f, new float[0], new float[0]), 1f, 1f), Is.EqualTo(-1));
        }

        [Test]
        public void TheChoirsRowsForHisFightArePinned()
        {
            // R4-breath and R4-hush (docs/71 2.6; ChoirOfGearsValidator.ValidateNine): only a pillar's shadow shelters in his
            // fight. At his 2.5 s breath no hall cell is out of the race; at a 2.0 s breath C1's four on the dais's rim.
            NineValidation v = ChoirOfGearsValidator.ValidateNine();
            Assert.That(v.HallCells, Is.EqualTo(1358));
            Assert.That(v["R4-breath"].Passed, Is.True, v.Report());
            Assert.That(v.BreathPast.Count, Is.Zero);
            Assert.That(v.BreathTwoPast.Count, Is.Zero, "his phase-two breath is 2.5 s too");
            // With each pillar hushed, seven cells have no other shadow in the 2.5 s race (deep in the hushed strip by the
            // wall): R4-hush passes (at most 20).
            Assert.That(v["R4-hush"].Passed, Is.True, v.Report());
            Assert.That(v.HushPast, Is.All.EqualTo(7));
            // docs/71 2.3's 2.0 s phase-two breath: thirty a pillar, over the row's 20 - the reason for the fallback.
            NineValidation short2 = ChoirOfGearsValidator.ValidateNine(null, new ChoirmasterLevers { BreathSecondsPhaseTwo = 2f });
            Assert.That(short2.BreathTwoPast.Count, Is.EqualTo(4), "C1's four");
            Assert.That(short2.HushPast, Is.All.EqualTo(30));
            Assert.That(short2["R4-hush"].Passed, Is.False);
        }

        [Test]
        public void TheConductorHoldsTheBellsClockAndRingsItOnHisCount()
        {
            var clock = new BellClock(EastPillar());
            // The floor's clock: 15 s in, no toll yet (16 s).
            for (int i = 0; i < 15 * 64; i++)
                clock.Step(Dt);
            Assert.That(clock.Tolls, Is.Zero);
            Assert.That(clock.Seconds, Is.EqualTo(15f).Within(1e-3f));
            Assert.Throws<InvalidOperationException>(() => clock.Ring(), "rung only while conducted");
            clock.Conduct(true);
            Assert.That(clock.Conducted, Is.True);
            Assert.That(clock.IsWarning, Is.False, "no floor's swing while he conducts");
            Assert.That(clock.WarningProgress, Is.Zero);
            // A minute conducted: no toll of the floor's.
            for (int i = 0; i < 60 * 64; i++)
                Assert.That(clock.Step(Dt), Is.False);
            Assert.That(clock.Tolls, Is.Zero);
            Assert.That(clock.WaveRunning, Is.False);
            // His toll: the front runs from the bell at the floor's speed and reads each walker once.
            clock.Ring();
            Assert.That(clock.Tolls, Is.EqualTo(1));
            int open = 0, shade = 0, chapel = 0;
            var struck = new List<BellReach>();
            for (int i = 0; i < 3 * 64; i++)
            {
                clock.Step(Dt);
                if (i == 63)
                    Assert.That(clock.Front, Is.EqualTo(12f).Within(1e-3f), "a second after his toll");
                BellReach a = clock.ReadConducted(ref open, -6f, 0f, -1, false);
                BellReach b = clock.ReadConducted(ref shade, 15f, 0f, -1, false);
                BellReach c = clock.ReadConducted(ref chapel, 22f, 0f, -1, false);
                foreach (BellReach r in new[] { a, b, c })
                    if (r != BellReach.Ahead)
                        struck.Add(r);
            }
            Assert.That(struck, Is.EqualTo(new[] { BellReach.Struck, BellReach.Sheltered, BellReach.Struck }), "the open, the shadow, the chapel");
            Assert.That(clock.WaveRunning, Is.False, "the wave ends at the corner");
            Assert.That(open + shade + chapel, Is.EqualTo(3));
            // He falls: the floor's clock runs on from where it stood (15 s), the toll at 16.
            clock.Conduct(false);
            int tolled = 0;
            for (int i = 0; i < 2 * 64; i++)
                if (clock.Step(Dt))
                    tolled++;
            Assert.That(tolled, Is.EqualTo(1));
            Assert.That(clock.Tolls, Is.EqualTo(2));
        }

        [Test]
        public void AFloorsWaveRunningAsHeTakesTheBellRunsOn()
        {
            var levers = new BellLevers();
            var plain = new BellClock(EastPillar(), levers);
            var taken = new BellClock(EastPillar(), levers);
            for (int i = 0; i < 16 * 64 + 32; i++)
            {
                plain.Step(Dt);
                taken.Step(Dt);
            }
            Assert.That(taken.WaveRunning, Is.True);
            taken.Conduct(true);
            for (int i = 0; i < 2 * 64; i++)
            {
                plain.Step(Dt);
                taken.Step(Dt);
                Assert.That(taken.Front, Is.EqualTo(plain.Front).Within(1e-3f), "the same front");
            }
            Assert.That(taken.WaveRunning, Is.False);
            Assert.That(taken.Tolls, Is.EqualTo(1));
        }
    }
}
