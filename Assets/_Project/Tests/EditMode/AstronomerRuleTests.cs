using System;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/71 step A1: the Starved Astronomer's rule (AstronomerRule, LensSweep, CalledTide) - the numbers, the beam's table
    // and its checksum (the same in CombatChecks and EditMode, or the build fails), the bearing, the sweep in whole tenths,
    // the focus, phase two's reversal, the pass memory, the called tide's rise, hold, drain-on-hold and ebb, and the
    // validator's rows (T2-called, T5); docs/71 A1b's beam - its dwell, the solid cells' shadow, his landings' spacing - and
    // T5's circle read from the beam. CombatChecks and EditMode alike.
    public sealed class AstronomerRuleTests
    {
        private const float Dt = 1f / 64f;

        [Test]
        public void TheNumbersAreDocs71sStart()
        {
            Assert.That(AstronomerRule.BeamReach, Is.EqualTo(6f));
            Assert.That(AstronomerRule.BeamWidth, Is.EqualTo(1.4f));
            Assert.That(AstronomerRule.TurnSeconds, Is.EqualTo(14f));
            Assert.That(AstronomerRule.TurnSecondsPhaseTwo, Is.EqualTo(11f));
            Assert.That(AstronomerRule.WedgeDegrees, Is.EqualTo(25f));
            Assert.That(AstronomerRule.WedgeDegreesPhaseTwo, Is.EqualTo(35f));
            Assert.That(AstronomerRule.BeamShare, Is.EqualTo(.12f));
            Assert.That(AstronomerRule.FlareSeconds, Is.EqualTo(1f));
            Assert.That(AstronomerRule.PassTenths, Is.EqualTo(1800));
            Assert.That(AstronomerRule.SpotEvery, Is.EqualTo(WardenRule.SlamEvery));
            Assert.That(AstronomerRule.SpotEveryPhaseTwo, Is.EqualTo(WardenRule.SlamEveryEnraged));
            Assert.That(AstronomerRule.SpotTelegraph, Is.EqualTo(MyrrRule.Telegraph));
            Assert.That(AstronomerRule.SpotRadius, Is.EqualTo(1.6f));
            Assert.That(AstronomerRule.SpotShare, Is.EqualTo(.1f));
            Assert.That(AstronomerRule.CallWarningSeconds, Is.EqualTo(3f));
            Assert.That(AstronomerRule.CallRiseUnitsPerSecond, Is.EqualTo(2.5f));
            Assert.That(AstronomerRule.CallLineY, Is.EqualTo(35f));
            Assert.That(AstronomerRule.CallEbbUnitsPerSecond, Is.EqualTo(AshTideRule.EbbUnitsPerSecond));
            Assert.That(AstronomerRule.FeetReach, Is.EqualTo(RegentRule.FeetReach));
            Assert.That(AstronomerRule.PhaseTwoAt, Is.EqualTo(.5f));
            // The called line a unit under the north break, past the floor's farthest reach; the rise under the hero's 2.96
            // northward on the worst diagonal.
            Assert.That(AstronomerRule.CallLineY, Is.EqualTo(Cryptforge.Art.AshenObservatoryLayout.SecondBreakY - 1f));
            Assert.That(AstronomerRule.CallRiseUnitsPerSecond, Is.LessThan(2.96f));

            var levers = new AstronomerLevers();
            levers.Check();
            Assert.That(levers.Reverses && levers.Calls && !levers.DrainsWhileRising, Is.True);
            Assert.That(levers.HalfWidth, Is.EqualTo(.7f));
            AstronomerLevers copy = levers.Copy();
            copy.BeamShare = .15f;
            Assert.That(levers.BeamShare, Is.EqualTo(.12f));
            // The sweeps' ends keep a fight; what cannot is refused.
            new AstronomerLevers
            {
                BeamReach = 7f, BeamWidth = 1f, TurnSeconds = 18f, TurnSecondsPhaseTwo = 9f, WedgeDegrees = 40f, BeamShare = .15f,
                SpotRadius = 2f, SpotTelegraph = 1.4f, CallLineY = 31f, CallRiseUnitsPerSecond = 2f, CallWarningSeconds = 4f
            }.Check();
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { BeamReach = 0f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { TurnSeconds = -1f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { WedgeDegrees = 180f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { BeamShare = 1.5f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { PassTenths = 0 }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { SpotEveryPhaseTwo = 1f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { CallRiseUnitsPerSecond = 0f }.Check());
        }

        [Test]
        public void TheBeamsTableIsPinnedAndExactAtTheQuarters()
        {
            // The same table on every runtime, or the build fails here (CombatChecks' .NET and the Editor's Mono).
            Assert.That(AstronomerRule.TableChecksum(), Is.EqualTo(AstronomerRule.UnitTableChecksum),
                $"the table's checksum is {AstronomerRule.TableChecksum():x8}");
            Assert.That(AstronomerRule.BeamUnitX(0), Is.EqualTo(1f));
            Assert.That(AstronomerRule.BeamUnitY(0), Is.EqualTo(0f));
            Assert.That(AstronomerRule.BeamUnitX(900), Is.EqualTo(0f));
            Assert.That(AstronomerRule.BeamUnitY(900), Is.EqualTo(1f));
            Assert.That(AstronomerRule.BeamUnitX(1800), Is.EqualTo(-1f));
            Assert.That(AstronomerRule.BeamUnitY(2700), Is.EqualTo(-1f));
            Assert.That(AstronomerRule.BeamUnitX(3600), Is.EqualTo(1f), "wrapped to a turn");
            Assert.That(AstronomerRule.BeamUnitY(-900), Is.EqualTo(-1f));
            double worst = 0.0, worstLength = 0.0;
            for (int t = 0; t < AstronomerRule.TurnTenths; t++)
            {
                double a = t * Math.PI / 1800.0;
                float x = AstronomerRule.BeamUnitX(t), y = AstronomerRule.BeamUnitY(t);
                worst = Math.Max(worst, Math.Max(Math.Abs(x - Math.Cos(a)), Math.Abs(y - Math.Sin(a))));
                worstLength = Math.Max(worstLength, Math.Abs(Math.Sqrt((double)x * x + (double)y * y) - 1.0));
            }
            Assert.That(worst, Is.LessThan(1e-7), "a float's rounding of the true cosine and sine");
            Assert.That(worstLength, Is.LessThan(2e-7));
            // 45 degrees: both halves of the octant's symmetry meet.
            Assert.That(AstronomerRule.BeamUnitX(450), Is.EqualTo(AstronomerRule.BeamUnitY(450)));
        }

        [Test]
        public void TheBearingIsTheTablesNearestAngle()
        {
            Assert.That(AstronomerRule.BearingTenths(1f, 0f), Is.EqualTo(0));
            Assert.That(AstronomerRule.BearingTenths(0f, 2f), Is.EqualTo(900));
            Assert.That(AstronomerRule.BearingTenths(-3f, 0f), Is.EqualTo(1800));
            Assert.That(AstronomerRule.BearingTenths(0f, -1f), Is.EqualTo(2700));
            Assert.That(AstronomerRule.BearingTenths(0f, 0f), Is.EqualTo(2700), "no direction reads the floor's front");
            var random = new Random(71);
            for (int i = 0; i < 200; i++)
            {
                float dx = (float)(random.NextDouble() * 20.0 - 10.0), dy = (float)(random.NextDouble() * 20.0 - 10.0);
                int tenths = AstronomerRule.BearingTenths(dx, dy);
                double truth = Math.Atan2(dy, dx) * 1800.0 / Math.PI;
                double off = Math.Abs((tenths - truth + 5400.0) % 3600.0 - 1800.0);
                // The nearest tenth, or its neighbour where the float dot products tie at the top.
                Assert.That(off, Is.LessThanOrEqualTo(1.0), $"({dx}, {dy})");
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => AstronomerRule.BearingTenths(float.NaN, 0f));
        }

        [Test]
        public void TheSweepTurnsInWholeTenthsAndKeepsItsRemainder()
        {
            Assert.That(AstronomerRule.TurnRate(14f), Is.EqualTo(3600f / 14f).Within(1e-3f));
            Assert.That(AstronomerRule.WedgeTenths(25f), Is.EqualTo(250));
            Assert.That(AstronomerRule.WedgeTenths(35f), Is.EqualTo(350));
            // The steps' sum keeps the true travel within a tenth however the frames fall.
            foreach (float dt in new[] { 1f / 30f, 1f / 60f, Dt, .05f })
            {
                float carry = 0f;
                int sum = 0;
                int frames = (int)(14f / dt);
                for (int f = 0; f < frames; f++)
                    sum += AstronomerRule.StepTenths(AstronomerRule.TurnRate(14f), dt, ref carry);
                Assert.That(sum, Is.EqualTo(3600.0 / 14.0 * frames * dt).Within(1.0), $"dt {dt}");
                Assert.That(carry, Is.InRange(-.5f, .5f));
            }
            var sweep = new LensSweep();
            sweep.Start(1000);
            Assert.That(sweep.Tenths, Is.EqualTo(1000));
            Assert.That(sweep.Direction, Is.EqualTo(1));
            Assert.That(sweep.Lit, Is.True);
            for (int f = 0; f < 14 * 64; f++)
                Assert.That(sweep.Advance(Dt, false, false), Is.EqualTo(LensSweep.Step.None), "phase one never flares");
            Assert.That(sweep.Travelled, Is.InRange(3599, 3601), "a turn in 14 s");
            Assert.That(sweep.Tenths, Is.EqualTo(AstronomerRule.Wrap(1000 + sweep.Travelled)));
            Assert.That(sweep.WedgeTenths, Is.EqualTo(250));
            sweep.Start(-10);
            Assert.That(sweep.Tenths, Is.EqualTo(3590));
            Assert.That(sweep.Travelled, Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => sweep.Advance(-1f, false, false));
        }

        [Test]
        public void TheFocusHoldsTheBeamDarkAndStill()
        {
            var sweep = new LensSweep();
            sweep.Start(0);
            for (int f = 0; f < 64; f++)
                sweep.Advance(Dt, false, false);
            int stood = sweep.Tenths, travelled = sweep.Travelled;
            Assert.That(stood, Is.InRange(256, 258), "a second's turning");
            int memory = LensSweep.NoStrike;
            float bx = 0f, by = 0f, wx = 3f * sweep.UnitX, wy = 3f * sweep.UnitY;
            for (int f = 0; f < (int)(1.2f * 64); f++)
            {
                sweep.Advance(Dt, false, true);
                Assert.That(sweep.Tenths, Is.EqualTo(stood), "still");
                Assert.That(sweep.Lit, Is.False, "dark");
                Assert.That(sweep.InBeam(wx, wy, bx, by), Is.True);
                Assert.That(sweep.Strikes(ref memory, wx, wy, bx, by), Is.False, "the dark beam strikes nothing");
            }
            Assert.That(sweep.Travelled, Is.EqualTo(travelled));
            Assert.That(memory, Is.EqualTo(LensSweep.NoStrike));
            sweep.Advance(Dt, false, false);
            Assert.That(sweep.Lit, Is.True);
            Assert.That(sweep.Tenths, Is.InRange(stood + 3, stood + 5), "it resumes where it stopped");
        }

        [Test]
        public void PhaseTwoTurnsFasterAndReversesAfterAFlare()
        {
            var sweep = new LensSweep();
            sweep.Start(0);
            // Five seconds of phase one, then phase two: the first flare a full turn (11 s of turning) later.
            for (int f = 0; f < 5 * 64; f++)
                sweep.Advance(Dt, false, false);
            int from = sweep.Tenths;
            float t = 0f, flareAt = float.NaN, reversedAt = float.NaN;
            int flareTenths = -1;
            for (int f = 0; f < 30 * 64 && float.IsNaN(reversedAt); f++)
            {
                t += Dt;
                LensSweep.Step step = sweep.Advance(Dt, true, false);
                if (step == LensSweep.Step.Flare)
                {
                    flareAt = t;
                    flareTenths = sweep.Tenths;
                    Assert.That(sweep.Flaring, Is.True);
                    Assert.That(sweep.NextDirection, Is.EqualTo(-1));
                }
                else if (sweep.Flaring)
                {
                    Assert.That(sweep.Tenths, Is.EqualTo(flareTenths), "the beam stands through the flare");
                    Assert.That(sweep.Lit, Is.True, "lit while it flares");
                }
                if (step == LensSweep.Step.Reversed)
                    reversedAt = t;
            }
            Assert.That(flareAt, Is.EqualTo(11f).Within(.05f), "a full turn at 11 s");
            Assert.That(flareTenths, Is.EqualTo(from), "it flares where phase two found it, a turn on");
            Assert.That(reversedAt - flareAt, Is.EqualTo(AstronomerRule.FlareSeconds).Within(.02f));
            Assert.That(sweep.Direction, Is.EqualTo(-1));
            Assert.That(sweep.Reversals, Is.EqualTo(1));
            for (int f = 0; f < 64; f++)
                sweep.Advance(Dt, true, false);
            Assert.That(AstronomerRule.Wrap(from - sweep.Tenths), Is.InRange(325, 330), "back the other way at 11 s a turn");
            Assert.That(sweep.WedgeTenths, Is.EqualTo(350));

            // Without the reversal: no flare, ever.
            var straight = new LensSweep(new AstronomerLevers { Reverses = false });
            straight.Start(0);
            for (int f = 0; f < 40 * 64; f++)
                Assert.That(straight.Advance(Dt, true, false), Is.EqualTo(LensSweep.Step.None));
            Assert.That(straight.Direction, Is.EqualTo(1));
        }

        [Test]
        public void TheBeamStrikesAWalkerOnceAPass()
        {
            var sweep = new LensSweep();
            sweep.Start(0);
            // The lane: from him along +x, 6 long and 0.7 either side; square ends.
            Assert.That(sweep.InBeam(3f, .69f, 0f, 0f), Is.True);
            Assert.That(sweep.InBeam(3f, .71f, 0f, 0f), Is.False);
            Assert.That(sweep.InBeam(5.99f, 0f, 0f, 0f), Is.True);
            Assert.That(sweep.InBeam(6.01f, 0f, 0f, 0f), Is.False, "past its reach");
            Assert.That(sweep.InBeam(-.1f, 0f, 0f, 0f), Is.False, "behind his lens");
            Assert.That(sweep.InBeam(13f, 10f, 10f, 10f), Is.True, "it follows him");
            int memory = LensSweep.NoStrike;
            Assert.That(sweep.Strikes(ref memory, 3f, 0f, 0f, 0f), Is.True);
            Assert.That(sweep.Strikes(ref memory, 3f, 0f, 0f, 0f), Is.False, "once a pass");
            // A walker standing at (4, 1) through three turns of phase one: struck once a turn.
            sweep.Start(1800);
            memory = LensSweep.NoStrike;
            int strikes = 0;
            for (int f = 0; f < 42 * 64; f++)
            {
                sweep.Advance(Dt, false, false);
                if (sweep.Strikes(ref memory, 4f, 1f, 0f, 0f))
                    strikes++;
            }
            Assert.That(strikes, Is.EqualTo(3));
            // The rule of the two: a walker the spot burnt counts as struck this pass.
            sweep.Start(0);
            memory = LensSweep.NoStrike;
            sweep.Burnt(ref memory);
            Assert.That(sweep.Strikes(ref memory, 3f, 0f, 0f, 0f), Is.False);
            // In phase two a walker struck just before a reversal is not struck again on the swing back.
            sweep.Start(0);
            memory = LensSweep.NoStrike;
            int back = 0;
            bool struckBefore = false;
            for (int f = 0; f < 13 * 64; f++)
            {
                LensSweep.Step step = sweep.Advance(Dt, true, false);
                if (sweep.Strikes(ref memory, 4f, -.3f, 0f, 0f))
                {
                    if (sweep.Reversals == 0)
                        struckBefore = true;
                    else
                        back++;
                }
            }
            Assert.That(struckBefore, Is.True);
            Assert.That(back, Is.Zero);
        }

        // The floor's tide at its defaults on the Observatory's basin, its length 180 s (B0's floor: every tide after 2:00 the
        // last minute's band, y 23).
        private static AshTide Floor() =>
            new AshTide(new AshTideLevers(), Cryptforge.Art.AshenObservatoryLayout.BasinSouthY, Cryptforge.Art.AshenObservatoryLayout.FirstBreakY);

        private const float Length = 180f;

        [Test]
        public void TheCalledTideRisesFromTheFloorsFrontHoldsAndEbbs()
        {
            AshTide floor = Floor();
            var called = new CalledTide(floor);
            // Tide 4 sets out at 200 (a band tide), holds to 215, ebbs to the wall by 218.75; the floor is dry at 221.
            Assert.That(floor.FrontY(221f, Length), Is.EqualTo(floor.BasinSouthY));
            Assert.That(called.Phase(221f, Length), Is.EqualTo(CalledTidePhase.Quiet));
            Assert.That(called.FrontY(210f, Length), Is.EqualTo(floor.FrontY(210f, Length)), "uncalled, the floor's own");
            called.Call(221f);
            Assert.Throws<InvalidOperationException>(() => called.Call(222f));
            Assert.That(called.Phase(222f, Length), Is.EqualTo(CalledTidePhase.Warning));
            Assert.That(called.FrontY(223.9f, Length), Is.EqualTo(floor.BasinSouthY), "nothing moves through the warning");
            // The rise from the wall at 2.5 a second from 224.
            Assert.That(called.Phase(229f, Length), Is.EqualTo(CalledTidePhase.Rising));
            Assert.That(called.FrontY(229f, Length), Is.EqualTo(20.5f).Within(1e-4f));
            Assert.That(called.InAsh(229f, Length, 5f, 20.4f), Is.True);
            Assert.That(called.InAsh(229f, Length, 5f, 20.6f), Is.False);
            Assert.That(called.Drains(229f, Length, 5f, 15f), Is.False, "it slows while it rises; no drain");
            Assert.That(called.Holds(229f, Length), Is.False);
            // Holding at 35 from 224 + 10.8 s.
            Assert.That(called.Phase(234.9f, Length), Is.EqualTo(CalledTidePhase.Holding));
            Assert.That(called.Holds(240f, Length), Is.True);
            Assert.That(called.FrontY(240f, Length), Is.EqualTo(35f));
            Assert.That(called.InAsh(240f, Length, -20f, 34.9f), Is.True, "the whole hall's width");
            Assert.That(called.InAsh(240f, Length, 0f, 35f), Is.False);
            Assert.That(called.Drains(240f, Length, 3f, 30f), Is.True, "it drains once it holds");
            Assert.That(called.InCalledAshOnly(240f, Length, 3f, 30f), Is.True);
            Assert.That(called.Drains(240f, Length, 3f, 36f), Is.False);
            // His fall at 250: it ebbs at 4 a second from 35; its drain ends; the floor's band (tide 5, from 240) drains on.
            called.Release(250f);
            Assert.That(called.Phase(251f, Length), Is.EqualTo(CalledTidePhase.Ebbing));
            Assert.That(called.CalledFrontY(251f, Length), Is.EqualTo(31f).Within(1e-4f));
            Assert.That(called.InAsh(251f, Length, 0f, 30f), Is.True, "it still slows as it ebbs");
            Assert.That(called.Drains(251f, Length, 0f, 30f), Is.False, "no drain after his fall");
            Assert.That(called.Drains(251f, Length, 0f, 20f), Is.True, "the floor's own band drains");
            Assert.That(called.Phase(262f, Length), Is.EqualTo(CalledTidePhase.Quiet));
            Assert.That(called.FrontY(262f, Length), Is.EqualTo(floor.FrontY(262f, Length)), "the floor's own again");
        }

        [Test]
        public void TheCalledTideSetsOutFromWhereTheFloorsFrontStands()
        {
            AshTide floor = Floor();
            // Called as tide 4 rises (set out at 200): its rise sets out at 204 from the floor's front then (y 16).
            var called = new CalledTide(floor);
            called.Call(201f);
            Assert.That(floor.FrontY(204f, Length), Is.EqualTo(16f).Within(1e-4f));
            Assert.That(called.CalledFrontY(204f, Length), Is.EqualTo(16f).Within(1e-4f));
            Assert.That(called.CalledFrontY(206f, Length), Is.EqualTo(21f).Within(1e-4f));
            Assert.That(called.FrontY(206f, Length), Is.EqualTo(21f).Within(1e-4f), "the farther north of the two");
            Assert.That(called.Holds(211.5f, Length), Is.False);
            Assert.That(called.Holds(211.7f, Length), Is.True, "(35 - 16) / 2.5 = 7.6 s after 204");
            // A draining rise (research): from the rise on.
            var draining = new CalledTide(floor, new AstronomerLevers { DrainsWhileRising = true });
            draining.Call(221f);
            Assert.That(draining.Drains(226f, Length, 0f, 10f), Is.True);
            Assert.That(draining.Drains(223f, Length, 0f, 10f), Is.False, "not in the warning");
            // Release before the call changes nothing; the line must lie north of the basin.
            var quiet = new CalledTide(floor);
            quiet.Release(10f);
            Assert.That(quiet.Released, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => new CalledTide(floor, new AstronomerLevers { CallLineY = 5f }));
            Assert.Throws<ArgumentNullException>(() => new CalledTide(null));
        }

        // ---- docs/71 A1b: the beam's rows -------------------------------------------------------------------------------

        [Test]
        public void TheLightMustRestOnAWalkerItsDwell()
        {
            Assert.That(AstronomerRule.DwellSeconds, Is.EqualTo(.4f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { DwellSeconds = -.1f }.Check());
            // A walker standing in the still beam (a flare's, here the beam aimed and not advanced) is struck once the light
            // has rested on it 0.4 s: the 26th frame of 1/64 s.
            var sweep = new LensSweep();
            sweep.Start(0);
            int memory = LensSweep.NoStrike;
            float dwell = 0f;
            int frame = 0;
            while (!sweep.Strikes(ref memory, ref dwell, Dt, 3f, 0f, 0f, 0f))
            {
                frame++;
                Assert.That(frame, Is.LessThan(64));
            }
            Assert.That(frame + 1, Is.EqualTo(26));
            Assert.That(dwell, Is.Zero, "spent with the strike");
            Assert.That(sweep.Strikes(ref memory, ref dwell, Dt, 3f, 0f, 0f, 0f), Is.False, "once a pass");
            // A walker 3 from him crossing back through the turning lane at the hero's 3.5 units a second (1.4 wide, the lane
            // coming at 1.3 a second: 0.29 s in it) is not struck, and its dwell goes back to 0 as it leaves.
            sweep.Start(0);
            memory = LensSweep.NoStrike;
            dwell = 0f;
            bool struck = false;
            for (float y = 1f; y >= -1f; y -= 3.5f * Dt)
            {
                sweep.Advance(Dt, false, false);
                struck |= sweep.Strikes(ref memory, ref dwell, Dt, 3f, y, 0f, 0f);
            }
            Assert.That(struck, Is.False);
            Assert.That(dwell, Is.Zero);
            // ...nor one walking out of it at his feet (from his lens, 0.7 to the lane's side).
            sweep.Start(900);
            dwell = 0f;
            for (float x = 0f; x <= 1f; x += 3.5f * Dt)
                struck |= sweep.Strikes(ref memory, ref dwell, Dt, x, .5f, 0f, 0f);
            Assert.That(struck, Is.False);
            // With no dwell (A1 as built) the lane strikes the frame it reaches the walker.
            var a1 = new LensSweep(new AstronomerLevers { DwellSeconds = 0f });
            a1.Start(0);
            memory = LensSweep.NoStrike;
            dwell = 0f;
            Assert.That(a1.Strikes(ref memory, ref dwell, Dt, 3f, .6f, 0f, 0f), Is.True);
            // The dark beam lets the dwell go too.
            sweep.Start(0);
            memory = LensSweep.NoStrike;
            dwell = .4f;
            sweep.Advance(Dt, false, true);
            Assert.That(sweep.Strikes(ref memory, ref dwell, Dt, 3f, 0f, 0f, 0f), Is.False);
            Assert.That(dwell, Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => sweep.Strikes(ref memory, ref dwell, -Dt, 3f, 0f, 0f, 0f));
        }

        [Test]
        public void SolidCellsShadeTheBeam()
        {
            Assert.That(AstronomerRule.Occluded, Is.True);
            Cryptforge.Art.OpenMap map = Cryptforge.Art.AshenObservatoryLayout.Layout.Build();
            // The north-west telescope (floor x -19..-17, y 44..46) between his lens at (-15, 45.5) and a walker against the
            // west wall at (-20.2, 45.5): the beam aimed west reaches the walker, and the telescope's shadow keeps it.
            Assert.That(map.SolidBetween(-15f, 45.5f, -20.2f, 45.5f), Is.True);
            Assert.That(AstronomerRule.Shaded(map, -20.2f, 45.5f, -15f, 45.5f), Is.True);
            Assert.That(AstronomerRule.Shaded(null, -20.2f, 45.5f, -15f, 45.5f), Is.False, "no map, no shadow");
            // A line along a cell's edge counts with the cell north of it: along the telescope's north edge it passes, along
            // its south edge (or between its two rows) it is stopped. A ledge does not stop the light (the middle terrace's
            // north break at y 36, between the stairs' posts); the open north terrace neither.
            Assert.That(map.SolidBetween(-15f, 46f, -20.2f, 46f), Is.False);
            Assert.That(map.SolidBetween(-15f, 45f, -20.2f, 45f), Is.True);
            Assert.That(map.SolidBetween(-15f, 44f, -20.2f, 44f), Is.True);
            Assert.That(map.SolidBetween(8f, 38f, 8f, 33f), Is.False);
            Assert.That(map.SolidBetween(8f, 40f, 14f, 42f), Is.False);
            // The dome (floor x -6..6, y 44..48) shades its far side, the stairs' posts theirs.
            Assert.That(map.SolidBetween(-8f, 46f, 8f, 46f), Is.True);
            Assert.That(map.SolidBetween(3.5f, 33f, 3.5f, 38f), Is.True, "a stair's post, floor x 3..4, y 36..39");
            var sweep = new LensSweep();
            sweep.Start(1800);
            int memory = LensSweep.NoStrike;
            float dwell = AstronomerRule.DwellSeconds;
            Assert.That(sweep.InBeam(-20.2f, 45.5f, -15f, 45.5f), Is.True);
            Assert.That(sweep.Strikes(ref memory, ref dwell, 0f, -20.2f, 45.5f, -15f, 45.5f, map), Is.False, "in the shadow");
            Assert.That(dwell, Is.Zero);
            dwell = AstronomerRule.DwellSeconds;
            Assert.That(sweep.Strikes(ref memory, ref dwell, 0f, -20.2f, 45.5f, -15f, 45.5f), Is.True, "without the map");
            var through = new LensSweep(new AstronomerLevers { Occluded = false });
            through.Start(1800);
            memory = LensSweep.NoStrike;
            dwell = AstronomerRule.DwellSeconds;
            Assert.That(through.Strikes(ref memory, ref dwell, 0f, -20.2f, 45.5f, -15f, 45.5f, map), Is.True, "A1's beam, through walls");
            Assert.Throws<ArgumentOutOfRangeException>(() => map.SolidBetween(float.NaN, 0f, 1f, 1f));
        }

        [Test]
        public void HisLandingsAreASecondApart()
        {
            Assert.That(AstronomerRule.SpacingSeconds, Is.EqualTo(1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new AstronomerLevers { SpacingSeconds = -1f }.Check());
            Assert.That(AstronomerRule.Spaced(.5f, 1f), Is.True);
            Assert.That(AstronomerRule.Spaced(1f, 1f), Is.True);
            Assert.That(AstronomerRule.Spaced(1.01f, 1f), Is.False);
            Assert.That(AstronomerRule.Spaced(.5f, 0f), Is.False, "no spacing");
            Assert.That(AstronomerRule.Spaced(float.PositiveInfinity, 1f), Is.False);
            // His sextant: the spot's hold, never at his feet (A1's) - and, at his feet too, a second after the beam struck
            // and a second either side of the spot's blow.
            float none = float.PositiveInfinity;
            Assert.That(AstronomerRule.SextantHeld(true, false, none, false, none, none, 1f), Is.True);
            Assert.That(AstronomerRule.SextantHeld(true, true, none, false, none, none, 1f), Is.False, "free at his feet");
            Assert.That(AstronomerRule.SextantHeld(false, false, .5f, false, none, none, 1f), Is.True, "the beam struck");
            Assert.That(AstronomerRule.SextantHeld(true, true, none, true, .9f, none, 1f), Is.True, "the spot's blow is due");
            Assert.That(AstronomerRule.SextantHeld(true, true, none, false, .9f, none, 1f), Is.False, "...on a hero out of it");
            Assert.That(AstronomerRule.SextantHeld(false, true, none, false, none, .5f, 1f), Is.True, "the spot burnt the hero");
            Assert.That(AstronomerRule.SextantHeld(true, true, .5f, true, .9f, .5f, 0f), Is.False, "no spacing: A1's");
            // The beam waits for his sextant: no strike within the spacing of its landing, struck once it is past if the
            // walker is still in the light.
            var sweep = new LensSweep();
            sweep.Start(0);
            int memory = LensSweep.NoStrike;
            float dwell = AstronomerRule.DwellSeconds;
            Assert.That(sweep.Strikes(ref memory, ref dwell, 0f, 3f, 0f, 0f, 0f, null, .5f), Is.False);
            Assert.That(memory, Is.EqualTo(LensSweep.NoStrike), "the pass is not spent");
            Assert.That(sweep.Strikes(ref memory, ref dwell, Dt, 3f, 0f, 0f, 0f, null, 1.02f), Is.True);
            // The slam clock tells the sextant when the spot's blow is due and since it fell.
            var clock = new WardenSlamClock();
            clock.Tune(AstronomerRule.SpotEvery, AstronomerRule.SpotEveryPhaseTwo, AstronomerRule.SpotTelegraph);
            clock.Reset();
            Assert.That(clock.BlowDueIn, Is.EqualTo(float.PositiveInfinity));
            Assert.That(clock.SinceBlow, Is.EqualTo(float.PositiveInfinity), "before the first blow");
            while (clock.Advance(Dt, false) != WardenSlamClock.Step.Marked)
            {
            }
            Assert.That(clock.BlowDueIn, Is.EqualTo(AstronomerRule.SpotTelegraph).Within(1e-4f));
            while (clock.Advance(Dt, false) != WardenSlamClock.Step.Slammed)
            {
            }
            Assert.That(clock.BlowDueIn, Is.EqualTo(float.PositiveInfinity));
            Assert.That(clock.SinceBlow, Is.Zero);
            clock.Advance(.5f, false);
            Assert.That(clock.SinceBlow, Is.EqualTo(.5f));
        }

        [Test]
        public void TheValidatorsRowsArePinned()
        {
            AstronomerValidation v = AshenObservatoryValidator.ValidateAstronomer();
            TestContext.WriteLine(v.Report());
            // T2-called passes: caught at the rising front, the called drain over the worst walk out is 21 % (from a tide's
            // line); a hero deep in the band's ash as it sets out pays 51 % of the call's on top of the floor's (reported).
            Assert.That(v["T2-called"].Passed, Is.True, v.Report());
            Assert.That(v.Trapped, Is.Zero);
            Assert.That(v.WorstEdgeDrain, Is.EqualTo(.21f).Within(.01f));
            Assert.That(v.WorstEdgeFront, Is.EqualTo(16f));
            Assert.That(v.DeepDrain[2], Is.EqualTo(.51f).Within(.01f));
            // T5 (docs/71 A1b): the widest circle a hero walks on the north terrace (at the walker's margin, no ledge crossed)
            // is 3.75 - the stairs' posts, the telescopes, the dome and the north wall bound it (docs/71 12.4) - against a ring
            // clear of his sextant (1.7) by the beam's width (1.4) and the walker's margin (0.6): 3.7, it holds. Its phase-two
            // tip 2.14 units a second, under the dry hero's 3.5. A1's 4.5 (the pilot's threshold) is held nowhere; a wider beam
            // asks for a wider ring.
            Assert.That(v["T5"].Passed, Is.True, v.Report());
            Assert.That(v.WidestCircle, Is.EqualTo(3.75f));
            Assert.That(v.CircleRadius, Is.EqualTo(3.7f).Within(1e-5f));
            Assert.That(v.WidestTip, Is.EqualTo(2.142f).Within(.001f));
            Assert.That(v.CircleCentres, Is.GreaterThan(0));
            Assert.That(v.PilotCircleCentres, Is.Zero);
            Assert.That(AshenObservatoryValidator.ValidateAstronomer(new AstronomerLevers { BeamWidth = 1.6f })["T5"].Passed,
                Is.False, "a 1.6 beam: a ring of 3.9");
            // A draining rise breaks the bar (docs/71 3.3's 85 %): the drain on the hold is what bounds it.
            Assert.That(AshenObservatoryValidator.ValidateAstronomer(new AstronomerLevers { DrainsWhileRising = true })["T2-called"].Passed, Is.False);
        }
    }
}
