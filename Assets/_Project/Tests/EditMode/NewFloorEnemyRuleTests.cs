using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/72: the four enemies of floors 4 and 5, their pure rules - the Bell Thrall's ring, the Husher's pillar and the
    // toll it counts for, the Void Moth's flight (PackMotion.SetFlying), the Lens Stalker's spot and leap (PackMotion.Place).
    // CombatChecks and EditMode alike.
    public sealed class NewFloorEnemyRuleTests
    {
        private const float Dt = 1f / 64f;

        // A hall round the origin: apothem 21.5, pillars 13 east and 13 north of the bell.
        private static BellHall Hall() => new BellHall(0f, 0f, 21.5f, new[] { 13f, 0f }, new[] { 0f, 13f });

        // A map 24 cells wide and 24 deep (x -12..12, y 0..24), floor at level 1; change(column, row) names another cell.
        private static OpenMap Map(Func<int, int, byte?> change = null)
        {
            const int side = 24;
            var cells = new byte[side * side];
            for (int row = 0; row < side; row++)
                for (int column = 0; column < side; column++)
                    cells[row * side + column] = change?.Invoke(column, row) ?? OpenMap.Pack(OpenMapCell.Floor, 1);
            return new OpenMap("test", side, side, cells);
        }

        private static readonly byte Solid = OpenMap.Pack(OpenMapCell.Solid, 0);

        private static ArenaGeometry Ground(OpenMap map) => new ArenaGeometry(0f, 24f, 12f, map);

        private static float Squared(float distance) => distance * distance;

        // ---- The Bell Thrall ----------------------------------------------------------------------------------------

        private static BellThrallClock RingNow(float heroAtStart)
        {
            var clock = new BellThrallClock(new BellThrallLevers { FirstSeconds = 0f });
            Assert.That(clock.Advance(Dt, Squared(heroAtStart)), Is.EqualTo(BellThrallClock.Step.Warned));
            for (int i = 1; i < 64; i++)
                Assert.That(clock.Advance(Dt, Squared(heroAtStart)), Is.EqualTo(BellThrallClock.Step.None));
            Assert.That(clock.Advance(Dt, Squared(heroAtStart)), Is.EqualTo(BellThrallClock.Step.Rang));
            return clock;
        }

        // Every step of a running ring to its end for a hero at distance(seconds into it): the strikes.
        private static int Strikes(BellThrallClock clock, Func<float, float> distance, List<float> at = null)
        {
            int struck = 0;
            float t = 0f;
            while (clock.IsRinging)
            {
                t += Dt;
                if (clock.Advance(Dt, Squared(distance(t))) == BellThrallClock.Step.Struck)
                {
                    struck++;
                    at?.Add(t);
                }
            }
            return struck;
        }

        [Test]
        public void TheThrallRingsOnHisClock()
        {
            var clock = new BellThrallClock();
            var warned = new List<float>();
            var rang = new List<float>();
            for (int i = 1; i <= 64 * 14; i++)
            {
                BellThrallClock.Step step = clock.Advance(Dt, Squared(6.5f));
                if (step == BellThrallClock.Step.Warned)
                    warned.Add(i * Dt);
                if (step == BellThrallClock.Step.Rang)
                    rang.Add(i * Dt);
                Assert.That(step, Is.Not.EqualTo(BellThrallClock.Step.Struck), "6.5 units away lies past the ring");
                Assert.That(clock.IsRooted, Is.EqualTo(clock.IsWarning || clock.IsRinging));
                Assert.That(clock.HoldsWeapon, Is.EqualTo(clock.IsRooted));
                Assert.That(clock.Speed(1.2f), Is.EqualTo(clock.IsRooted ? 0f : 1.2f));
                Assert.That(clock.Front, clock.IsRinging ? Is.InRange(1.5f, 5f) : Is.EqualTo(-1f));
                Assert.That(clock.WarningProgress, Is.InRange(0f, 1f));
            }
            Assert.That(warned, Is.EqualTo(new[] { 2.5f, 7.5f, 12.5f }));
            Assert.That(rang, Is.EqualTo(new[] { 3.5f, 8.5f, 13.5f }));
            Assert.That(clock.Rings, Is.EqualTo(3));
            clock.Reset();
            Assert.That(clock.Rings, Is.Zero);
            Assert.That(clock.IsRooted, Is.False);
        }

        [Test]
        public void HeWaitsForAHeroInRangeAndWhileHeIsHeldBack()
        {
            var clock = new BellThrallClock();
            for (int i = 0; i < 64 * 10; i++)
                Assert.That(clock.Advance(Dt, Squared(7.1f)), Is.EqualTo(BellThrallClock.Step.None));
            Assert.That(clock.Advance(Dt, Squared(7f), heldBack: true), Is.EqualTo(BellThrallClock.Step.None));
            Assert.That(clock.Advance(Dt, Squared(7f)), Is.EqualTo(BellThrallClock.Step.Warned), "due, and the hero at the range's edge");
            for (int i = 0; i < 64; i++)
                clock.Advance(Dt, Squared(30f), heldBack: true);
            Assert.That(clock.IsRinging, Is.True, "a warning begun runs on whatever the hero does");
        }

        [Test]
        public void AHeroInsideAsTheRingStartsIsNeverStruck()
        {
            foreach (float start in new[] { 0f, 1f, 1.5f })
            {
                BellThrallClock clock = RingNow(start);
                Assert.That(clock.WasInside, Is.True);
                Assert.That(clock.RingSpent, Is.True);
                // He walks out through the front and behind it, or stands: nothing.
                Assert.That(Strikes(clock, t => start + 3.5f * t), Is.Zero);
            }
            BellThrallClock outside = RingNow(1.51f);
            Assert.That(outside.WasInside, Is.False);
            Assert.That(Strikes(outside, t => 1.51f), Is.EqualTo(1), "a hand outside the inner circle is struck");
        }

        [Test]
        public void TheFrontStrikesOnceWhereItMeetsTheHero()
        {
            var at = new List<float>();
            Assert.That(Strikes(RingNow(3.25f), t => 3.25f, at), Is.EqualTo(1));
            Assert.That(at[0], Is.EqualTo(.4f).Within(Dt), "the middle of the ring at half its seconds");
            Assert.That(Strikes(RingNow(5f), t => 5f), Is.EqualTo(1), "the outer radius is reached");
            Assert.That(Strikes(RingNow(5.01f), t => 5.01f), Is.Zero, "past it the ring ends short of him");
            Assert.That(Strikes(RingNow(4.5f), t => 4.5f + 3.5f * t), Is.Zero, "outrun to past the outer radius");
            // A hero who walks in through the front is struck as it meets him, then free behind it.
            Assert.That(Strikes(RingNow(4f), t => Math.Max(0f, 4f - 3.5f * t)), Is.EqualTo(1));
        }

        [Test]
        public void TheRingLastsItsSecondsAndTheHeroPaysHisShare()
        {
            BellThrallClock clock = RingNow(6.5f);
            Assert.That(clock.Front, Is.EqualTo(1.5f));
            int frames = 0;
            BellThrallClock.Step step;
            do
            {
                step = clock.Advance(Dt, Squared(6.5f));
                frames++;
            } while (step != BellThrallClock.Step.Ended);
            Assert.That(frames * Dt, Is.EqualTo(.8f).Within(Dt));
            Assert.That(clock.Front, Is.EqualTo(5f), "the last frame reads the outer radius itself");
            clock.Advance(Dt, Squared(9f));
            Assert.That(clock.IsRinging, Is.False);
            Assert.That(BellThrallRule.HeroDamage(200f, .12f), Is.EqualTo(24f).Within(1e-4f));
        }

        [Test]
        public void TheThrallsNumbersAndRefusals()
        {
            Assert.That(BellThrallRule.WarningSeconds, Is.GreaterThanOrEqualTo(1f), "every blow is told a second beforehand");
            Assert.That((BellThrallRule.OuterRadius - BellThrallRule.InnerRadius) / 2f / BellThrallRule.WarningSeconds,
                Is.LessThanOrEqualTo(1.75f), "the worst spot's walk out, under half the hero's pace");
            new BellThrallLevers().Check();
            Assert.Throws<ArgumentOutOfRangeException>(() => new BellThrallLevers { OuterRadius = 1.5f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BellThrallLevers { PeriodSeconds = 1.7f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BellThrallLevers { HeroShare = float.NaN }.Check());
            var clock = new BellThrallClock();
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(float.NaN, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(-Dt, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(Dt, float.NaN));
        }

        // ---- The Husher ---------------------------------------------------------------------------------------------

        [Test]
        public void TheHusherIsDueOnTheFloorsClock()
        {
            Assert.That(HusherRule.IsDue(29.9f, false, false, float.NaN), Is.False);
            Assert.That(HusherRule.IsDue(30f, false, false, float.NaN), Is.True);
            Assert.That(HusherRule.IsDue(90f, true, false, float.NaN), Is.False, "one at a time");
            Assert.That(HusherRule.IsDue(90f, false, true, float.NaN), Is.False, "never at the gate");
            Assert.That(HusherRule.IsDue(59.9f, false, false, 40f), Is.False);
            Assert.That(HusherRule.IsDue(60f, false, false, 40f), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => HusherRule.IsDue(float.NaN, false, false, 0f));
        }

        [Test]
        public void ThePillarIsTheNearestFaceWithTiesToTheLower()
        {
            BellHall hall = Hall();
            Assert.That(HusherRule.PillarNear(hall, 8f, 0f), Is.EqualTo(0), "3.5 units from the east pillar's face");
            Assert.That(HusherRule.PillarNear(hall, 7.99f, 0f), Is.EqualTo(-1));
            Assert.That(HusherRule.PillarNear(hall, 0f, 9f), Is.EqualTo(1));
            Assert.That(HusherRule.PillarNear(hall, 9f, 9f, 30f), Is.EqualTo(0), "as near one face as the other");
            Assert.That(HusherRule.FaceDistanceSquared(hall, 0, 13f, .5f), Is.Zero);
            Assert.That(ChoirOfGearsLayout.PillarSide, Is.EqualTo(2f * HusherRule.PillarHalfSide));
            Assert.Throws<ArgumentNullException>(() => HusherRule.PillarNear(null, 0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => HusherRule.PillarNear(hall, float.NaN, 0f));
        }

        [Test]
        public void HeStopsByAPillarHushesItAndLetsItGoPastTwelve()
        {
            BellHall hall = Hall();
            var clock = new HusherClock();
            Assert.That(clock.Advance(Dt, hall, 10f, 0f, 0f, 0f), Is.EqualTo(HusherClock.Step.None), "the hero 10 away");
            Assert.That(clock.Advance(Dt, hall, 4f, 0f, 0f, 0f), Is.EqualTo(HusherClock.Step.None), "no pillar by him");
            Assert.That(clock.Advance(Dt, hall, 9f, 0f, 0f, 0f), Is.EqualTo(HusherClock.Step.Stopped));
            Assert.That(clock.Pillar, Is.EqualTo(0));
            Assert.That(clock.HushedPillar, Is.EqualTo(-1));
            Assert.That(clock.Speed(2f), Is.Zero);
            Assert.That(clock.HoldsWeapon, Is.True);
            int frames = 0;
            while (clock.Advance(Dt, hall, 9f, 0f, 0f, 0f) != HusherClock.Step.Hushed)
            {
                Assert.That(clock.IsRising, Is.True);
                frames++;
            }
            Assert.That((frames + 1) * Dt, Is.EqualTo(.8f).Within(Dt));
            Assert.That(clock.HushedPillar, Is.EqualTo(0));
            Assert.That(clock.HushProgress, Is.EqualTo(1f));
            Assert.That(clock.Advance(Dt, hall, 9f, 0f, -3f, 0f), Is.EqualTo(HusherClock.Step.None), "the hero at 12 still holds him");
            Assert.That(clock.Advance(Dt, hall, 9f, 0f, -3.1f, 0f), Is.EqualTo(HusherClock.Step.Left));
            Assert.That(clock.HushedPillar, Is.EqualTo(-1));
            Assert.That(clock.Speed(2f), Is.EqualTo(2f));
            Assert.That(clock.Advance(Dt, hall, 9f, 0f, 0f, 0f), Is.EqualTo(HusherClock.Step.Stopped));
            Assert.That(clock.Advance(Dt, hall, 9f, 0f, 0f, 0f, quiet: true), Is.EqualTo(HusherClock.Step.Left), "the bell is Nine's");
            Assert.That(clock.Advance(Dt, hall, 9f, 0f, 0f, 0f, quiet: true), Is.EqualTo(HusherClock.Step.None));
            Assert.Throws<ArgumentNullException>(() => clock.Advance(Dt, null, 0f, 0f, 0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(float.NaN, hall, 0f, 0f, 0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(Dt, hall, 0f, float.NaN, 0f, 0f));
        }

        // The bell stepped through tolls tolls, pillar(bell) the pillar out each frame; what a walker in the east pillar's
        // shadow met: struck or not, a toll.
        private static List<bool> InTheEastShadow(int tolls, Func<BellClock, int> pillar)
        {
            var bell = new BellClock(Hall());
            var hush = new TollHush();
            var struck = new List<bool>();
            int memory = 0;
            while (bell.Tolls < tolls || bell.WaveRunning)
            {
                bell.Step(Dt);
                hush.Read(bell, pillar(bell));
                int before = memory;
                bool hit = bell.Strikes(ref memory, 17f, 0f, hush.Pillar);
                if (memory != before)
                    struck.Add(hit);
            }
            return struck;
        }

        [Test]
        public void AHushedPillarSheltersNobodyFromTheBell()
        {
            Assert.That(InTheEastShadow(2, _ => -1), Is.EqualTo(new[] { false, false }));
            Assert.That(InTheEastShadow(2, _ => 0), Is.EqualTo(new[] { true, true }));
            Assert.That(InTheEastShadow(2, _ => 1), Is.EqualTo(new[] { false, false }), "another's pillar");
        }

        [Test]
        public void AHushDuringTheSwingCountsOnlyFromTheNextToll()
        {
            float period = BellRule.PeriodSeconds, warning = BellRule.WarningSeconds;
            // Out a frame into the first swing: that toll's shadow holds, the next's does not.
            Assert.That(InTheEastShadow(2, bell => bell.Tolls > 0 || bell.Seconds > period - warning + Dt ? 0 : -1),
                Is.EqualTo(new[] { false, true }));
            // Out the very frame the swing begins: it was out as the bell began to swing.
            Assert.That(InTheEastShadow(1, bell => bell.Tolls > 0 || bell.IsWarning ? 0 : -1), Is.EqualTo(new[] { true }));
            // Out before the swing, back during it: back at once.
            Assert.That(InTheEastShadow(1, bell => bell.Tolls == 0 && bell.Seconds < period - .5f ? 0 : -1), Is.EqualTo(new[] { false }));
            // ...and put out again in the same swing: still only from the next.
            Assert.That(InTheEastShadow(1, bell => bell.Tolls == 0 && bell.Seconds > period - .5f && bell.Seconds < period - .3f ? -1 : 0),
                Is.EqualTo(new[] { false }));
        }

        [Test]
        public void TheChoirsRowsForTheHusher()
        {
            // Nine's R4-hush at the floor's own 2.0 s swing, the floor's shelters out of the hall counted (docs/71 11.3's rows
            // prove it at his 2.5 s breath only: at 2.0 s by the strips alone thirty cells a pillar are out of the race).
            NineValidation v = ChoirOfGearsValidator.ValidateHusher();
            Assert.That(v.BreathTwo, Is.EqualTo(BellRule.WarningSeconds));
            Assert.That(v.BreathTwoPast.Count, Is.EqualTo(4), "C1's four on the dais's rim, whatever is hushed");
            Assert.That(v["R4-hush"].Passed, Is.True, v.Report());
            Assert.That(v.HushPast, Is.EqualTo(new[] { 7, 7, 7, 7, 9, 8, 8, 9 }));
        }

        // ---- The Void Moth ------------------------------------------------------------------------------------------

        // A wall of solid cells across the map at rows 10 and 11.
        private static OpenMap Walled() => Map((column, row) => row == 10 || row == 11 ? Solid : (byte?)null);

        [Test]
        public void AMothFliesOverASolidCellAndAWalkerDoesNot()
        {
            OpenMap map = Walled();
            var pack = new PackMotion(.9f, 2f, Ground(map), 0f, 5f);
            pack.Add(new HealthState(15f), new EntryPlacement(EntrySide.Far, 0f, 0f, 17f), 2.4f, 1.2f);
            pack.Add(new HealthState(15f), new EntryPlacement(EntrySide.Far, 0f, 4f, 17f), 2.4f, 1.2f);
            pack.SetFlying(0, true);
            Assert.That(pack.IsFlying(0), Is.True);
            bool over = false;
            for (int i = 0; i < 64 * 8; i++)
            {
                pack.Step(Dt, 0f, 5f);
                over |= pack.YOf(0) > 10f && pack.YOf(0) < 12f;
            }
            Assert.That(over, Is.True);
            Assert.That(pack.HasArrived(0), Is.True);
            Assert.That(pack.HasArrived(1), Is.False);
            Assert.That(pack.YOf(1), Is.GreaterThan(12f), "the walker is cut off");
        }

        [Test]
        public void AMothComesToRestOverStandableGroundAndKeepsTheSpacing()
        {
            OpenMap map = Walled();
            // The hero right under the wall: every point north of it lies in the wall or past it.
            const float heroY = 9.3f;
            var lone = new PackMotion(.9f, 2f, Ground(map), 0f, heroY);
            lone.Add(new HealthState(15f), new EntryPlacement(EntrySide.Far, 0f, 0f, 17f), 2.4f, 1.2f);
            lone.SetFlying(0, true);
            for (int i = 0; i < 64 * 10; i++)
                lone.Step(Dt, 0f, heroY);
            Assert.That(ArenaFloor.FloorDistanceSquared(lone.XOf(0), lone.YOf(0), 0f, heroY), Is.LessThan(1.2f * 1.2f), "within its reach");
            Assert.That(map.Contains(lone.XOf(0), lone.YOf(0), HeroMotion.EdgeMargin), Is.True, "not over the wall");

            // Three of them: a moth may wait over the wall behind a neighbour, but never inside its spacing.
            var pack = new PackMotion(.9f, 2f, Ground(map), 0f, heroY);
            for (int i = 0; i < 3; i++)
            {
                pack.Add(new HealthState(15f), new EntryPlacement(EntrySide.Far, 0f, i - 1f, 16f + i), 2.4f, 1.2f);
                pack.SetFlying(i, true);
            }
            for (int i = 0; i < 64 * 10; i++)
            {
                pack.Step(Dt, 0f, heroY);
                for (int a = 0; a < 3; a++)
                    for (int b = a + 1; b < 3; b++)
                        Assert.That(ArenaFloor.FloorDistanceSquared(pack.XOf(a), pack.YOf(a), pack.XOf(b), pack.YOf(b)),
                            Is.GreaterThanOrEqualTo(.9f * .9f - 1e-3f));
            }
        }

        [Test]
        public void AFreshEnemyInAMothsPlaceWalks()
        {
            var pack = new PackMotion(.9f, 2f, Ground(Walled()), 0f, 5f);
            var moth = new HealthState(1f);
            pack.Add(moth, new EntryPlacement(EntrySide.Far, 0f, 0f, 17f), 2.4f, 1.2f);
            pack.SetFlying(0, true);
            moth.ApplyDamage(new DamageContext(1f));
            pack.Replace(0, new HealthState(1f), new EntryPlacement(EntrySide.Far, 0f, 0f, 17f), 2.4f, 1.2f);
            Assert.That(pack.IsFlying(0), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => pack.SetFlying(1, true));
            Assert.That(VoidMothRule.Reach, Is.LessThan(1.5f));
        }

        // ---- The Lens Stalker ---------------------------------------------------------------------------------------

        [Test]
        public void PlaceIsRefusedWhereTheMapDoesNotLetHimStand()
        {
            var pack = new PackMotion(.9f, 2f, Ground(Walled()), 0f, 5f);
            pack.Add(new HealthState(15f), new EntryPlacement(EntrySide.Far, 0f, 0f, 17f), 1f, 1.2f);
            Assert.That(pack.Place(0, 3f, 8f), Is.True, "over the wall, onto floor");
            Assert.That(pack.XOf(0), Is.EqualTo(3f));
            Assert.That(pack.YOf(0), Is.EqualTo(8f));
            Assert.That(pack.Place(0, 3f, 11f), Is.False, "a solid cell");
            Assert.That(pack.Place(0, 3f, 9.9f), Is.False, "the margin touches it");
            Assert.That(pack.Place(0, 30f, 8f), Is.False, "off the map");
            Assert.That(pack.YOf(0), Is.EqualTo(8f), "refused, he stands where he stood");
            pack.SetFlying(0, true);
            Assert.That(pack.Place(0, 3f, 11f), Is.True, "in the air he passes over it");
            Assert.Throws<ArgumentOutOfRangeException>(() => pack.Place(0, float.NaN, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => pack.Place(1, 0f, 0f));
        }

        private static LensStalkerClock.Step Until(LensStalkerClock clock, LensStalkerClock.Step wanted, OpenMap map, float x, float y,
            float heroX, float heroY, out float seconds)
        {
            for (int i = 1; i <= 64 * 20; i++)
            {
                LensStalkerClock.Step step = clock.Advance(Dt, x, y, heroX, heroY, map);
                if (step == LensStalkerClock.Step.None)
                    continue;
                seconds = i * Dt;
                Assert.That(step, Is.EqualTo(wanted));
                return step;
            }
            throw new AssertionException("nothing happened in 20 s");
        }

        [Test]
        public void TheSpotBurnsWhereTheHeroStood()
        {
            var clock = new LensStalkerClock();
            Until(clock, LensStalkerClock.Step.Focused, null, 0f, 0f, 0f, 10f, out float first);
            Assert.That(first, Is.EqualTo(2f));
            Assert.That((clock.SpotX, clock.SpotY), Is.EqualTo((0f, 10f)));
            Assert.That(clock.IsRooted && clock.HoldsWeapon, Is.True);
            Assert.That(clock.Speed(1f), Is.Zero);
            Assert.That(clock.SpotProgress, Is.Zero);
            Until(clock, LensStalkerClock.Step.Struck, null, 0f, 0f, 1.2f, 10f, out float burnt);
            Assert.That(burnt, Is.EqualTo(1f), "the edge of the circle burns");
            Until(clock, LensStalkerClock.Step.Focused, null, 0f, 0f, 0f, 10f, out float second);
            Assert.That(burnt + second, Is.EqualTo(4.5f), "from one spot to the next");
            Until(clock, LensStalkerClock.Step.Burnt, null, 0f, 0f, 1.21f, 10f, out _);
            for (int i = 0; i < 64 * 8; i++)
                Assert.That(clock.Advance(Dt, 0f, 0f, 0f, 11.1f, null), Is.EqualTo(LensStalkerClock.Step.None), "past 11 units no spot");
            Assert.That(clock.Advance(Dt, 0f, 0f, 0f, 11f, null), Is.EqualTo(LensStalkerClock.Step.Focused));
            Assert.That(LensStalkerRule.SpotDamage(200f, .1f), Is.EqualTo(20f).Within(1e-4f));
            Assert.That(LensStalkerRule.SpotWarning, Is.GreaterThanOrEqualTo(1f));
        }

        [Test]
        public void HeStandsOffAtSevenAndWalksOnPastNine()
        {
            var clock = new LensStalkerClock();
            clock.Advance(Dt, 0f, 0f, 0f, 7.1f, null);
            Assert.That(clock.Speed(1.5f), Is.EqualTo(1.5f));
            clock.Advance(Dt, 0f, 0f, 0f, 7f, null);
            Assert.That(clock.Speed(1.5f), Is.Zero);
            clock.Advance(Dt, 0f, 0f, 0f, 9f, null);
            Assert.That(clock.IsStanding, Is.True);
            clock.Advance(Dt, 0f, 0f, 0f, 9.1f, null);
            Assert.That(clock.Speed(1.5f), Is.EqualTo(1.5f));
        }

        [Test]
        public void HeLeapsOnceWhenTheHeroReachesHim()
        {
            OpenMap map = Map();
            var clock = new LensStalkerClock();
            Assert.That(clock.Advance(Dt, 0f, 12f, 0f, 8.9f, map), Is.EqualTo(LensStalkerClock.Step.None));
            Assert.That(clock.Advance(Dt, 0f, 12f, 0f, 9f, map), Is.EqualTo(LensStalkerClock.Step.Crouched));
            Assert.That(clock.Leap, Is.EqualTo(LensStalkerLeap.Crouch));
            Assert.That((clock.AirX, clock.AirY), Is.EqualTo((0f, 12f)), "crouched he has not moved");
            Until(clock, LensStalkerClock.Step.TookOff, map, 0f, 12f, 0f, 9f, out float crouched);
            Assert.That(crouched, Is.EqualTo(.35f).Within(Dt));
            float last = 0f;
            while (clock.Advance(Dt, clock.AirX, clock.AirY, 0f, 9f, map) != LensStalkerClock.Step.Landed)
            {
                Assert.That(clock.LeapProgress, Is.GreaterThan(last).And.LessThanOrEqualTo(1f));
                Assert.That(clock.AirX, Is.EqualTo(clock.ToX * clock.LeapProgress).Within(1e-4f), "the straight line by the flight's share");
                last = clock.LeapProgress;
            }
            Assert.That(ArenaFloor.FloorDistanceSquared(clock.ToX, clock.ToY, 0f, 9f), Is.EqualTo(36f).Within(1e-3f));
            Assert.That(clock.HasLeapt, Is.True);
            Until(clock, LensStalkerClock.Step.Focused, map, clock.ToX, clock.ToY, 0f, 9f, out float waited);
            Assert.That(waited, Is.EqualTo(1.5f), "his next spot waits after the landing");
            Until(clock, LensStalkerClock.Step.Burnt, map, clock.ToX, clock.ToY, clock.ToX, clock.ToY, out _);
            Assert.That(clock.Advance(Dt, clock.ToX, clock.ToY, clock.ToX, clock.ToY, map), Is.EqualTo(LensStalkerClock.Step.None), "once only");
        }

        [Test]
        public void ReachedWhileHeFocusesHeLeapsAfterTheBurn()
        {
            OpenMap map = Map();
            var clock = new LensStalkerClock(new LensStalkerLevers { FirstSpotSeconds = 0f });
            Assert.That(clock.Advance(Dt, 0f, 12f, 0f, 6f, map), Is.EqualTo(LensStalkerClock.Step.Focused));
            Until(clock, LensStalkerClock.Step.Burnt, map, 0f, 12f, 0f, 11f, out _);
            Assert.That(clock.Advance(Dt, 0f, 12f, 0f, 11f, map), Is.EqualTo(LensStalkerClock.Step.Crouched));
        }

        [Test]
        public void TheLeapTakesTheHighestThenTheFarthestWalkThenTheFirstBearing()
        {
            // Flat ground, the hero on a node: the walk's ties go to the first of the farthest.
            OpenMap flat = Map();
            int chosen = LensStalkerRule.LeapTarget(flat, 0f, 12f, 6f, out float x, out float y);
            int farthest = 0, first = -1;
            for (int k = 0; k < LensStalkerRule.LeapBearings; k++)
            {
                LensStalkerRule.LeapPoint(0f, 12f, 6f, k, out float px, out float py);
                Assert.That(Math.Sqrt(ArenaFloor.FloorDistanceSquared(px, py, 0f, 12f)), Is.EqualTo(6.0).Within(1e-5));
                int walk = flat.Nav.PathCost(px, py, 0f, 12f);
                if (walk > farthest)
                {
                    farthest = walk;
                    first = k;
                }
            }
            Assert.That(chosen, Is.EqualTo(first));
            LensStalkerRule.LeapPoint(0f, 12f, 6f, first, out float fx, out float fy);
            Assert.That((x, y), Is.EqualTo((fx, fy)));

            // Level 2 ground north of row 14, a ramp up to it at the west: it is taken over any farther flat point.
            OpenMap raised = Map((column, row) => row > 14 ? OpenMap.Pack(OpenMapCell.Floor, 2)
                : row == 14 && column < 4 ? OpenMap.Pack(OpenMapCell.Ramp, 2) : (byte?)null);
            Assert.That(LensStalkerRule.LeapTarget(raised, 0f, 12f, 6f, out x, out y), Is.GreaterThanOrEqualTo(0));
            Assert.That(raised.Level(x, y), Is.EqualTo(2f));
            // The same ground with no way up: cut off from the hero, it is never his landing.
            OpenMap cutOff = Map((column, row) => row > 14 ? OpenMap.Pack(OpenMapCell.Floor, 2) : (byte?)null);
            Assert.That(LensStalkerRule.LeapTarget(cutOff, 0f, 12f, 6f, out x, out y), Is.GreaterThanOrEqualTo(0));
            Assert.That(cutOff.Level(x, y), Is.EqualTo(1f));
        }

        [Test]
        public void WithNowhereToLandHeStaysAndTheLeapIsSpent()
        {
            // A room of 6 x 6 cells round (0, 12): no point 6 away holds him.
            OpenMap cell = Map((column, row) => column >= 9 && column < 15 && row >= 9 && row < 15 ? (byte?)null : Solid);
            var clock = new LensStalkerClock();
            Assert.That(clock.Advance(Dt, 0f, 13f, 0f, 12f, cell), Is.EqualTo(LensStalkerClock.Step.LeapSpent));
            Assert.That(clock.IsRooted, Is.False);
            Assert.That(clock.Advance(Dt, 0f, 13f, 0f, 12f, cell), Is.EqualTo(LensStalkerClock.Step.None));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(float.NaN, 0f, 0f, 0f, 0f, cell));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(Dt, 0f, 0f, float.NaN, 0f, cell));
            Assert.Throws<ArgumentOutOfRangeException>(() => LensStalkerRule.LeapTarget(cell, float.NaN, 0f, 6f, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => new LensStalkerLevers { WalkRange = 5f }.Check());
            new LensStalkerLevers().Check();
        }
    }
}
