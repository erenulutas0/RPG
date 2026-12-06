using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step O1: the Ashen Observatory's ash tide (AshTideRule, AshTide, AshExposure) on the layout's basin - the
    // south wall at floor y 8, the first break at 19, so a tide stops at 16 and the last minute's at 23 (docs/66 "O1 as
    // built"). Pure: run by CombatChecks and EditMode alike.
    public sealed class AshTideRuleTests
    {
        private const float Endless = float.PositiveInfinity;

        private static AshTide Tide(AshTideLevers levers = null) =>
            new AshTide(levers ?? new AshTideLevers(), AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY);

        // docs/66's numbers with their sweeps, and the levers default to them.
        [Test]
        public void TheNumbersSitInTheirSweeps()
        {
            Assert.That(AshTideRule.CycleSeconds, Is.EqualTo(40f).And.InRange(30f, 55f));
            Assert.That(AshTideRule.FloodSeconds, Is.EqualTo(15f).And.InRange(10f, 20f));
            Assert.That(AshTideRule.DrainPerSecond, Is.EqualTo(.06f).And.InRange(.04f, .09f));
            Assert.That(AshTideRule.HeroPaceShare, Is.EqualTo(.6f).And.InRange(.5f, .75f));
            Assert.That(AshTideRule.BandDepth, Is.EqualTo(4f).And.InRange(3f, 6f));
            Assert.That(AshTideRule.LastMinuteSeconds, Is.EqualTo(60f).And.InRange(45f, 90f));
            Assert.That(AshTideRule.FirstTideSeconds, Is.EqualTo(40f).And.InRange(20f, 60f));
            Assert.That(AshTideRule.RiseUnitsPerSecond, Is.EqualTo(2f).And.InRange(1.5f, 3f));
            Assert.That(AshTideRule.EbbUnitsPerSecond, Is.EqualTo(4f).And.InRange(2f, 8f));
            Assert.That(AshTideRule.WarningSeconds, Is.EqualTo(2f).And.InRange(1f, 3f));
            Assert.That(AshTideRule.TideReach, Is.EqualTo(8f).And.InRange(6f, 11f));
            Assert.That(AshTideRule.DrainTickSeconds, Is.EqualTo(BurnRule.TickSeconds));
            // The proposal: the crowd walks the ash unhurt at its own pace.
            Assert.That(AshTideRule.EnemyPaceShare, Is.EqualTo(1f));
            Assert.That(AshTideRule.EnemyDrainPerSecond, Is.EqualTo(0f));
            Assert.That(AshTideRule.FloodsEntry, Is.False);

            var levers = new AshTideLevers();
            Assert.That(levers.CycleSeconds, Is.EqualTo(AshTideRule.CycleSeconds));
            Assert.That(levers.FloodSeconds, Is.EqualTo(AshTideRule.FloodSeconds));
            Assert.That(levers.FirstTideSeconds, Is.EqualTo(AshTideRule.FirstTideSeconds));
            Assert.That(levers.RiseUnitsPerSecond, Is.EqualTo(AshTideRule.RiseUnitsPerSecond));
            Assert.That(levers.EbbUnitsPerSecond, Is.EqualTo(AshTideRule.EbbUnitsPerSecond));
            Assert.That(levers.WarningSeconds, Is.EqualTo(AshTideRule.WarningSeconds));
            Assert.That(levers.TideReach, Is.EqualTo(AshTideRule.TideReach));
            Assert.That(levers.BandDepth, Is.EqualTo(AshTideRule.BandDepth));
            Assert.That(levers.LastMinuteSeconds, Is.EqualTo(AshTideRule.LastMinuteSeconds));
            Assert.That(levers.DrainPerSecond, Is.EqualTo(AshTideRule.DrainPerSecond));
            Assert.That(levers.DrainTickSeconds, Is.EqualTo(AshTideRule.DrainTickSeconds));
            Assert.That(levers.HeroPaceShare, Is.EqualTo(AshTideRule.HeroPaceShare));
            Assert.That(levers.EnemyPaceShare, Is.EqualTo(AshTideRule.EnemyPaceShare));
            Assert.That(levers.EnemyDrainPerSecond, Is.EqualTo(AshTideRule.EnemyDrainPerSecond));
            Assert.That(levers.FloodsEntry, Is.EqualTo(AshTideRule.FloodsEntry));

            AshTide tide = Tide();
            Assert.That(tide.NormalStopY, Is.EqualTo(16f), "8 of the basin's 11: the drawing's dashed line, a dry strip of 3 below the wall.");
            Assert.That(tide.BandStopY, Is.EqualTo(23f), "4 into the middle terrace.");
            Assert.That(tide.FarthestY, Is.EqualTo(23f));
        }

        // A tide: dry until it sets out, the warning 2 s before, the front walking north at 2 a second to its line, held
        // until 15 s after it set out, then back to the wall at 4 a second; the next one a cycle later.
        [Test]
        public void ATideRisesHoldsAndEbbs()
        {
            AshTide tide = Tide();
            void Expect(float clock, AshTidePhase phase, int index, float front)
            {
                AshTideReading reading = tide.Read(clock, Endless);
                Assert.That(reading.Phase, Is.EqualTo(phase), "at " + clock);
                Assert.That(reading.Tide, Is.EqualTo(index), "at " + clock);
                Assert.That(reading.FrontY, Is.EqualTo(front).Within(1e-4f), "at " + clock);
                Assert.That(tide.FrontY(clock, Endless), Is.EqualTo(reading.FrontY), "at " + clock);
                Assert.That(reading.StopY, Is.EqualTo(16f));
                Assert.That(reading.ReachesBand || reading.LastMinute, Is.False, "An endless floor has no last minute.");
            }
            Expect(0f, AshTidePhase.Dry, 0, 8f);
            Expect(37.9f, AshTidePhase.Dry, 0, 8f);
            Expect(38.5f, AshTidePhase.Warning, 0, 8f);
            Assert.That(tide.Read(38.5f, Endless).SecondsToRise, Is.EqualTo(1.5f).Within(1e-4f));
            Expect(40f, AshTidePhase.Rising, 0, 8f);
            Expect(42f, AshTidePhase.Rising, 0, 12f);
            Expect(44f, AshTidePhase.Holding, 0, 16f);
            Expect(54.9f, AshTidePhase.Holding, 0, 16f);
            Expect(55f, AshTidePhase.Ebbing, 0, 16f);
            Expect(56f, AshTidePhase.Ebbing, 0, 12f);
            Expect(57f, AshTidePhase.Dry, 1, 8f);
            Assert.That(tide.Read(57f, Endless).SecondsToRise, Is.EqualTo(23f).Within(1e-4f));
            Expect(78.5f, AshTidePhase.Warning, 1, 8f);
            Expect(80f, AshTidePhase.Rising, 1, 8f);
            Expect(84f, AshTidePhase.Holding, 1, 16f);
            Expect(400f + 3f, AshTidePhase.Rising, 9, 14f);
            Assert.That(tide.TideStart(0), Is.EqualTo(40f));
            Assert.That(tide.TideStart(9), Is.EqualTo(400f));
            Assert.That(tide.TideAt(39.999f), Is.EqualTo(-1));
            Assert.That(tide.TideAt(40f), Is.EqualTo(0));
            Assert.That(tide.TideAt(79.999f), Is.EqualTo(0));
            Assert.That(tide.TideAt(80f), Is.EqualTo(1));
            // The ash is on the floor 17 s of every 40: 4 rising, 11 held, 2 ebbing.
            int wet = 0;
            for (int k = 0; k < 4000; k++)
                if (tide.Read(80f + k * .01f, Endless).AshOnFloor)
                    wet++;
            Assert.That(wet, Is.InRange(1695, 1705));
        }

        // The line: a tide that sets out inside the floor's last minute stops 4 into the middle terrace; its line is on the
        // floor from the end of the tide before it, before the minute itself begins; a tide that set out before the minute
        // keeps its own line through it.
        [Test]
        public void TheLastMinutesLineIsKnownInAdvance()
        {
            AshTide tide = Tide();
            const float length = 200f; // the last minute from 140; tides set out at 40, 80, 120, 160, 200
            Assert.That(tide.ReachesBand(2, length), Is.False);
            Assert.That(tide.ReachesBand(3, length), Is.True);
            Assert.That(tide.StopY(2, length), Is.EqualTo(16f));
            Assert.That(tide.StopY(3, length), Is.EqualTo(23f));
            AshTideReading held = tide.Read(130f, length);
            Assert.That(held.Phase == AshTidePhase.Holding && held.StopY == 16f && !held.LastMinute, Is.True);
            // Tide 2 has ebbed by 137: the floor's dashed mark moves to the band 3 s before the minute begins and 23 s
            // before the tide sets out.
            AshTideReading after = tide.Read(137f, length);
            Assert.That(after.Phase, Is.EqualTo(AshTidePhase.Dry));
            Assert.That(after.Tide, Is.EqualTo(3));
            Assert.That(after.StopY, Is.EqualTo(23f));
            Assert.That(after.ReachesBand, Is.True);
            Assert.That(after.LastMinute, Is.False);
            Assert.That(after.SecondsToRise, Is.EqualTo(23f).Within(1e-4f));
            // The band's tide: 15 units at 2 a second, held from 167.5 to 175, gone by 178.75.
            Assert.That(tide.FrontY(165f, length), Is.EqualTo(18f).Within(1e-4f));
            Assert.That(tide.FrontY(167.5f, length), Is.EqualTo(23f).Within(1e-4f));
            Assert.That(tide.Read(170f, length).Phase, Is.EqualTo(AshTidePhase.Holding));
            Assert.That(tide.Read(170f, length).LastMinute, Is.True);
            Assert.That(tide.FrontY(177f, length), Is.EqualTo(15f).Within(1e-4f));
            Assert.That(tide.Read(178.75f, length).Phase, Is.EqualTo(AshTidePhase.Dry));
            // The minute beginning mid-tide changes nothing of that tide: at 190 the minute begins at 130, inside tide 2.
            AshTideReading kept = tide.Read(132f, 190f);
            Assert.That(kept.LastMinute && kept.Phase == AshTidePhase.Holding && kept.StopY == 16f && !kept.ReachesBand, Is.True);
            Assert.That(tide.StopY(3, 190f), Is.EqualTo(23f));
            // Every tide after the floor's length is one of the last minute's (the boss's door stays shut for a while).
            Assert.That(tide.ReachesBand(9, length), Is.True);
            Assert.That(tide.LastMinute(139.9f, length), Is.False);
            Assert.That(tide.LastMinute(140f, length), Is.True);
        }

        // Is this point in the ash: the basin south of the front, the whole width; the entry passage only when it floods.
        [Test]
        public void APointIsInTheAshSouthOfTheFront()
        {
            AshTide tide = Tide();
            Assert.That(tide.InAsh(50f, Endless, 0f, 8f), Is.True, "The south wall's foot.");
            Assert.That(tide.InAsh(50f, Endless, -20.9f, 15.99f), Is.True);
            Assert.That(tide.InAsh(50f, Endless, 20.9f, 15.99f), Is.True, "The tide is the hall's full width.");
            Assert.That(tide.InAsh(50f, Endless, 0f, 16f), Is.False, "The line itself is dry.");
            Assert.That(tide.InAsh(50f, Endless, 0f, 18f), Is.False, "The dry strip below the retaining wall.");
            Assert.That(tide.InAsh(50f, Endless, 0f, 4f), Is.False, "The entry passage stays dry.");
            Assert.That(tide.InAsh(30f, Endless, 0f, 9f), Is.False, "No tide yet.");
            Assert.That(tide.InAsh(42f, Endless, 0f, 11.9f) && !tide.InAsh(42f, Endless, 0f, 12f), Is.True, "The rising front at 12.");
            Assert.That(tide.InAsh(170f, 200f, 0f, 22.9f) && !tide.InAsh(170f, 200f, 0f, 23f), Is.True, "The band at 23.");
            Assert.Throws<ArgumentOutOfRangeException>(() => tide.InAsh(50f, Endless, 0f, float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => tide.InAsh(-1f, Endless, 0f, 10f));

            var flooding = new AshTideLevers { FloodsEntry = true };
            AshTide flooded = Tide(flooding);
            Assert.That(flooded.FloodsEntry, Is.True);
            Assert.That(flooded.InAsh(50f, Endless, 0f, 4f), Is.True, "The passage floods while ash is on the floor.");
            Assert.That(flooded.InAsh(40f, Endless, 0f, 4f), Is.False, "Not before the front leaves the wall.");
            Assert.That(flooded.InAsh(60f, Endless, 0f, 4f), Is.False, "Nor after it is back.");
        }

        // The one body's answer is the front's, on every clock of a floor and every row of the basin.
        [Test]
        public void InAshIsTheFrontsAnswerOnEveryClock()
        {
            AshTide tide = Tide();
            const float length = 260f;
            int wet = 0;
            for (int k = 0; k <= 2700; k++)
            {
                float clock = k * .1f, front = tide.FrontY(clock, length);
                Assert.That(front, Is.InRange(8f, 23f));
                AshTideReading reading = tide.Read(clock, length);
                Assert.That(reading.AshOnFloor, Is.EqualTo(front > 8f || reading.Phase == AshTidePhase.Rising), "at " + clock);
                for (float y = 7.75f; y < 25f; y += .5f)
                {
                    bool expected = y >= 8f && y < front;
                    Assert.That(tide.InAsh(clock, length, 3f, y), Is.EqualTo(expected));
                    if (expected)
                        wet++;
                }
            }
            Assert.That(wet, Is.GreaterThan(0));
        }

        // In the ash the hero loses 6 % of its maximum a second, in ticks of half a second of exposure that add up across
        // dips, and walks at 60 %; an enemy walks at its own pace.
        [Test]
        public void TheAshDrainsAndSlowsTheHero()
        {
            AshTide tide = Tide();
            Assert.That(AshTideRule.TickDamage(100f, .06f, .5f), Is.EqualTo(3f));
            Assert.That(tide.HeroTickDamage(250f), Is.EqualTo(7.5f));
            Assert.That(tide.HeroPace(3.5f, true), Is.EqualTo(2.1f).Within(1e-5f));
            Assert.That(tide.HeroPace(3.5f, false), Is.EqualTo(3.5f));
            Assert.That(tide.EnemyPace(2.5f, true), Is.EqualTo(2.5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AshTideRule.TickDamage(-1f, .06f, .5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AshTideRule.TickDamage(100f, .06f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AshTideRule.Pace(3.5f, 0f, true));

            var exposure = new AshExposure();
            Assert.That(exposure.TickSeconds, Is.EqualTo(.5f));
            Assert.That(exposure.Step(true, .25f), Is.EqualTo(0));
            Assert.That(exposure.TickShare, Is.EqualTo(.5f).Within(1e-5f));
            Assert.That(exposure.Step(false, 3f), Is.EqualTo(0), "Out of the ash nothing is paid and the part stood is kept.");
            Assert.That(exposure.Step(true, .25f), Is.EqualTo(1), "Two dips of a quarter make a tick.");
            int ticks = 0;
            for (int frame = 0; frame < 60; frame++)
                ticks += exposure.Step(true, 1f / 60f);
            Assert.That(ticks, Is.EqualTo(2), "A second at 60 frames: two ticks.");
            Assert.That(exposure.Ticks, Is.EqualTo(3));
            Assert.That(exposure.Seconds, Is.EqualTo(1.5f).Within(1e-4f));
            Assert.That(ticks * tide.HeroTickDamage(100f), Is.EqualTo(6f), "6 % of 100 a second.");
            Assert.Throws<ArgumentOutOfRangeException>(() => exposure.Step(true, -1f));
        }

        // A lever no tide can play is refused, and a tide keeps its own copy.
        [Test]
        public void LeversNoTideCanPlayAreRefused()
        {
            void Refused(Action<AshTideLevers> set, string why)
            {
                var levers = new AshTideLevers();
                set(levers);
                Assert.Throws<ArgumentOutOfRangeException>(() => Tide(levers), why);
            }
            Refused(l => l.CycleSeconds = 0f, "a cycle");
            Refused(l => l.FloodSeconds = 39f, "the flood and the warning inside the cycle");
            Refused(l => l.HeroPaceShare = 0f, "a pace share");
            Refused(l => l.EnemyPaceShare = 1.2f, "a pace share");
            Refused(l => l.DrainPerSecond = -.01f, "a drain");
            Refused(l => l.TideReach = 12f, "a tide stays inside the 11-deep basin");
            Refused(l => { l.RiseUnitsPerSecond = 1f; l.FloodSeconds = 10f; }, "the band's 15 units rise inside the flood");
            Refused(l => l.FirstTideSeconds = -1f, "the first tide");
            Assert.Throws<ArgumentNullException>(() => new AshTide(null, 8f, 19f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AshTide(new AshTideLevers(), 19f, 8f));
            // The sweeps' corners that play.
            Assert.DoesNotThrow(() => Tide(new AshTideLevers { CycleSeconds = 30f, FloodSeconds = 20f, WarningSeconds = 3f, RiseUnitsPerSecond = 1.5f, EbbUnitsPerSecond = 3f, BandDepth = 6f, TideReach = 11f }));
            Refused(l => { l.CycleSeconds = 30f; l.FloodSeconds = 20f; l.WarningSeconds = 3f; l.EbbUnitsPerSecond = 2f; l.BandDepth = 6f; },
                "the band's 17 units ebb inside the 7 s before the next warning");
            Assert.DoesNotThrow(() => Tide(new AshTideLevers { CycleSeconds = 55f, FloodSeconds = 10f, RiseUnitsPerSecond = 3f, BandDepth = 3f, TideReach = 6f }));

            var mine = new AshTideLevers();
            AshTide tide = Tide(mine);
            mine.TideReach = 6f;
            Assert.That(tide.NormalStopY, Is.EqualTo(16f));
            Assert.That(tide.Levers.TideReach, Is.EqualTo(8f));
            Assert.Throws<ArgumentOutOfRangeException>(() => tide.Read(float.NaN, Endless));
            Assert.Throws<ArgumentOutOfRangeException>(() => tide.Read(10f, -1f));
        }
    }
}
