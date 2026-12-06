using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step C1: the Choir of Gears' bell (BellRule) - its numbers, the clock and the warning, the front, a pillar's
    // shadow at its edges, the walls, each walker read once a toll, and the pay.
    public sealed class BellRuleTests
    {
        // A hall round the origin: apothem 21.5, one pillar 13 east of the bell, shadow 1.5 either side of its axis.
        private static BellHall EastPillar(float halfWidth = 1.5f) =>
            new BellHall(0f, 0f, 21.5f, new[] { 13f }, new[] { 0f }, halfWidth);

        // C1's first numbers (docs/66 6.3), which the clock's arithmetic below is read at: a toll every 12 s after a 1.5 s
        // swing, the front at 12 units a second. M2 fitted the defaults since (BellRule; docs/66 section 8).
        private static BellLevers C1() => new BellLevers { PeriodSeconds = 12f, WarningSeconds = 1.5f, WaveSpeed = 12f };

        [Test]
        public void TheNumbersAreDocs66sWithTheirSweeps()
        {
            // M2's fit (docs/66 section 8), each inside its sweep: the period, the warning and the hero's pay.
            Assert.That(BellRule.PeriodSeconds, Is.EqualTo(16f).And.InRange(9f, 16f));
            Assert.That(BellRule.WarningSeconds, Is.EqualTo(2f).And.InRange(1.2f, 2f));
            Assert.That(BellRule.WaveSpeed, Is.EqualTo(12f).And.InRange(9f, 16f));
            Assert.That(BellRule.HeroShare, Is.EqualTo(.07f).And.InRange(.06f, .14f));
            Assert.That(BellRule.EnemyShare, Is.EqualTo(.4f));
            Assert.That(BellRule.ShadowHalfWidth, Is.EqualTo(1.5f));
            Assert.That(BellRule.BossShare, Is.EqualTo(PitEruptionRule.BossShare));
            var levers = new BellLevers();
            Assert.That(levers.PeriodSeconds, Is.EqualTo(BellRule.PeriodSeconds));
            Assert.That(levers.WarningSeconds, Is.EqualTo(BellRule.WarningSeconds));
            Assert.That(levers.WaveSpeed, Is.EqualTo(BellRule.WaveSpeed));
            Assert.That(levers.ShadowHalfWidth, Is.EqualTo(BellRule.ShadowHalfWidth));
            Assert.That(levers.HeroShare, Is.EqualTo(BellRule.HeroShare));
            Assert.That(levers.EnemyShare, Is.EqualTo(BellRule.EnemyShare));
            Assert.That(levers.BossShare, Is.EqualTo(BellRule.BossShare));
            // Each sweep's ends ring; the copy is its own.
            foreach (float period in new[] { 9f, 16f })
                foreach (float warning in new[] { 1.2f, 2f })
                    foreach (float speed in new[] { 9f, 16f })
                        new BellLevers { PeriodSeconds = period, WarningSeconds = warning, WaveSpeed = speed, HeroShare = .14f, EnemyShare = .6f }.Check();
            BellLevers copy = levers.Copy();
            copy.WaveSpeed = 9f;
            Assert.That(levers.WaveSpeed, Is.EqualTo(12f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new BellLevers { WarningSeconds = BellRule.PeriodSeconds }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BellLevers { WaveSpeed = 0f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BellLevers { EnemyShare = 1.5f }.Check());
        }

        [Test]
        public void TheBellWarnsThenTollsEveryPeriod()
        {
            var clock = new BellClock(EastPillar(), C1());
            int frames = 0, tolls = 0;
            float warnedFrom = -1f;
            const float dt = 1f / 64f;
            for (; frames < 64 * 25; frames++)
            {
                float before = frames * dt;
                bool tolled = clock.Step(dt);
                float now = before + dt;
                if (clock.IsWarning && warnedFrom < 0f)
                    warnedFrom = now;
                if (!tolled)
                    continue;
                tolls++;
                // The first at 12 s, the second at 24 s; the warning lit from 10.5 s.
                Assert.That(now, Is.EqualTo(12f * tolls).Within(1e-3f));
                Assert.That(clock.Tolls, Is.EqualTo(tolls));
                Assert.That(clock.IsWarning, Is.False, "The toll ends the warning.");
            }
            Assert.That(tolls, Is.EqualTo(2));
            Assert.That(warnedFrom, Is.EqualTo(10.5f).Within(1e-3f));
            // The warning's progress runs 0 to 1 across its 1.5 s.
            var fresh = new BellClock(EastPillar(), C1());
            fresh.Step(10.5f);
            Assert.That(fresh.WarningProgress, Is.EqualTo(0f).Within(1e-5f));
            fresh.Step(.75f);
            Assert.That(fresh.WarningProgress, Is.EqualTo(.5f).Within(1e-5f));
            Assert.That(fresh.ToToll, Is.EqualTo(.75f).Within(1e-5f));
            Assert.That(fresh.WaveRunning, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => fresh.Step(-1f));
        }

        [Test]
        public void TheFrontRunsAtTheWaveSpeedToTheHallsCorner()
        {
            BellHall hall = EastPillar();
            Assert.That(hall.EndRadius, Is.EqualTo(21.5f / (float)Math.Cos(Math.PI / 8)).Within(1e-4f));
            var clock = new BellClock(hall, C1());
            Assert.That(clock.Front, Is.EqualTo(-1f));
            clock.Step(11.9f);
            Assert.That(clock.Front, Is.EqualTo(-1f), "No wave before the first toll.");
            Assert.That(clock.Step(.2f), Is.True);
            Assert.That(clock.Front, Is.EqualTo(.1f * 12f).Within(1e-4f), "0.1 s past the toll at 12 units a second.");
            clock.Step(1f);
            Assert.That(clock.Front, Is.EqualTo(1.1f * 12f).Within(1e-3f));
            // The frame it passes the corner reads the corner itself, so no walker inside it is skipped; then it is over.
            clock.Step(1f);
            Assert.That(clock.Front, Is.EqualTo(hall.EndRadius));
            clock.Step(.01f);
            Assert.That(clock.Front, Is.EqualTo(-1f));
            Assert.That(clock.WaveRunning, Is.False);
            // A slower wave, as the levers sweep it.
            BellLevers slowLevers = C1();
            slowLevers.WaveSpeed = 9f;
            var slow = new BellClock(hall, slowLevers);
            slow.Step(12.5f);
            Assert.That(slow.Front, Is.EqualTo(.5f * 9f).Within(1e-4f));
        }

        [Test]
        public void TheFrontStrikesAPointWhenItPassesIt()
        {
            BellHall hall = EastPillar();
            // Due north, 10 out: in the hall, in no shadow.
            Assert.That(BellRule.Reach(hall, -1f, 0f, 10f), Is.EqualTo(BellReach.Ahead), "No wave.");
            Assert.That(BellRule.Reach(hall, 9.99f, 0f, 10f), Is.EqualTo(BellReach.Ahead));
            Assert.That(BellRule.Reach(hall, 10f, 0f, 10f), Is.EqualTo(BellReach.Struck), "The front on the point strikes it.");
            Assert.That(BellRule.Reach(hall, 20f, 0f, 10f), Is.EqualTo(BellReach.Struck));
            // Past the walls: the octagon's flat at 21.5, its diagonal at |x| + |y| = 30.41.
            Assert.That(BellRule.Reach(hall, 23f, 0f, 21.4f), Is.EqualTo(BellReach.Struck));
            Assert.That(BellRule.Reach(hall, 23f, 0f, 21.6f), Is.EqualTo(BellReach.Outside));
            Assert.That(BellRule.Reach(hall, 23f, -15f, 15.3f), Is.EqualTo(BellReach.Struck));
            Assert.That(BellRule.Reach(hall, 23f, -15f, 15.5f), Is.EqualTo(BellReach.Outside));
            Assert.That(BellRule.Reach(hall, 23f, -21.6f, 0f), Is.EqualTo(BellReach.Outside));
        }

        // The shadow: from the pillar's centre outward to the wall, atan(1.5 / 13) = 6.58 degrees either side of its axis.
        [Test]
        public void APillarsShadowIsItsAngularWidthFromThePillarOut()
        {
            BellHall hall = EastPillar();
            double edge = Math.Atan2(1.5, 13.0);
            foreach (float r in new[] { 13.05f, 14.5f, 17f, 21f })
            {
                float inX = (float)(r * Math.Cos(edge - 1e-4)), inY = (float)(r * Math.Sin(edge - 1e-4));
                float outX = (float)(r * Math.Cos(edge + 1e-4)), outY = (float)(r * Math.Sin(edge + 1e-4));
                Assert.That(BellRule.Reach(hall, 22f, inX, inY), Is.EqualTo(BellReach.Sheltered), "just inside the edge at " + r);
                Assert.That(BellRule.Reach(hall, 22f, inX, -inY), Is.EqualTo(BellReach.Sheltered), "the other edge at " + r);
                Assert.That(BellRule.Reach(hall, 22f, outX, outY), Is.EqualTo(BellReach.Struck), "just outside the edge at " + r);
                Assert.That(BellRule.Reach(hall, 22f, outX, -outY), Is.EqualTo(BellReach.Struck), "the other edge at " + r);
            }
            // The strip widens with the distance: 1.5 either side at the pillar's centre, about 2.4 at the wall.
            Assert.That(hall.Shadow(13f, 1.49f), Is.EqualTo(0));
            Assert.That(hall.Shadow(13f, 1.51f), Is.EqualTo(-1));
            Assert.That(hall.Shadow(21f, 2.4f), Is.EqualTo(0));
            Assert.That(hall.Shadow(21f, 2.5f), Is.EqualTo(-1));
            // Before the pillar's centre there is no shadow: the front passes the pillar's near side.
            Assert.That(hall.Shadow(12.99f, 0f), Is.EqualTo(-1));
            Assert.That(hall.Shadow(13f, 0f), Is.EqualTo(0));
            Assert.That(BellRule.Reach(hall, 22f, 10f, 0f), Is.EqualTo(BellReach.Struck));
            // Behind the bell, the pillar casts nothing.
            Assert.That(hall.Shadow(-17f, 0f), Is.EqualTo(-1));
            // A wider lever, a wider strip.
            Assert.That(EastPillar(2f).Shadow(17f, 2.5f), Is.EqualTo(0));
            Assert.That(EastPillar(1f).Shadow(17f, 1.4f), Is.EqualTo(-1));
        }

        // On the Choir: the strip right behind each pillar and at the wall is sheltered, the lanes between them struck.
        [Test]
        public void TheChoirsPillarsShadowTheirStrips()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            BellHall hall = ChoirOfGearsLayout.Hall(map);
            for (int k = 0; k < hall.PillarCount; k++)
            {
                float ux = (hall.PillarX(k) - hall.CentreX) / 13f, uy = (hall.PillarY(k) - hall.CentreY) / 13f;
                foreach (float r in new[] { 15f, 18f, 21f })
                    Assert.That(BellRule.Reach(hall, 23f, hall.CentreX + ux * r, hall.CentreY + uy * r), Is.EqualTo(BellReach.Sheltered), "P" + (k + 1) + " at " + r);
                // The lane 22.5 degrees round from the pillar: open.
                double lane = Math.Atan2(uy, ux) + Math.PI / 8;
                Assert.That(BellRule.Reach(hall, 23f, hall.CentreX + (float)Math.Cos(lane) * 18f, hall.CentreY + (float)Math.Sin(lane) * 18f),
                    Is.EqualTo(BellReach.Struck), "the lane after P" + (k + 1));
            }
            // The chapels lie out of the wave.
            Assert.That(BellRule.Reach(hall, hall.EndRadius, ChoirOfGearsLayout.FloorX(map, -26), ChoirOfGearsLayout.FloorY(map, 0)), Is.EqualTo(BellReach.Ahead));
            Assert.That(BellRule.Reach(hall, hall.EndRadius, ChoirOfGearsLayout.FloorX(map, -22), ChoirOfGearsLayout.FloorY(map, 0)), Is.EqualTo(BellReach.Outside), "The west chapel's door.");
        }

        // Each walker is read once a toll, when the front first reaches it: a walker that steps out of its shadow after the
        // front has passed stays safe; one that steps into the open ahead of the front is struck; the next toll reads all again.
        [Test]
        public void EachWalkerIsReadOnceAToll()
        {
            BellHall hall = EastPillar();
            var clock = new BellClock(hall, C1());
            int sheltered = 0, open = 0, late = 0;
            clock.Step(12.05f);
            Assert.That(clock.Tolls, Is.EqualTo(1));
            int struck = 0;
            for (int frame = 0; frame < 160; frame++)
            {
                // The sheltered walker stands behind the pillar, then walks into the open once the front has passed it.
                float shelteredX = 16f, shelteredY = clock.Front > 17f ? 5f : 0f;
                if (clock.Strikes(ref sheltered, shelteredX, shelteredY))
                    Assert.Fail("The sheltered walker was struck at front " + clock.Front);
                if (clock.Strikes(ref open, 0f, 16f))
                    struck++;
                clock.Step(1f / 64f);
            }
            Assert.That(sheltered, Is.EqualTo(1), "Read once, sheltered.");
            Assert.That(open, Is.EqualTo(1));
            Assert.That(struck, Is.EqualTo(1), "Struck once a toll, not once a frame.");
            // One that appears mid-wave behind the front starts with the toll's number: nothing strikes it.
            var mid = new BellClock(hall, C1());
            mid.Step(12.5f);
            late = mid.Tolls;
            Assert.That(mid.Strikes(ref late, 0f, 2f), Is.False);
            // The next toll reads every walker again.
            int again = 1;
            var next = new BellClock(hall, C1());
            next.Step(12f);
            for (int frame = 0; frame < 64 * 13 && again < 2; frame++)
            {
                next.Step(1f / 64f);
                if (next.Tolls == 2 && next.Strikes(ref again, 0f, 3f))
                    Assert.That(next.Front, Is.GreaterThanOrEqualTo(3f));
            }
            Assert.That(again, Is.EqualTo(2));
        }

        [Test]
        public void ThePayIsAShareOfTheMaximum()
        {
            Assert.That(BellRule.Pay(85f, .1f), Is.EqualTo(8.5f).Within(1e-5f), "Nix Vane's 85 at C1's 10 %.");
            Assert.That(BellRule.Pay(100f, .1f), Is.EqualTo(10f).Within(1e-5f));
            Assert.That(BellRule.Pay(30f, BellRule.EnemyShare), Is.EqualTo(12f).Within(1e-5f));
            Assert.That(BellRule.Pay(0f, BellRule.EnemyShare), Is.EqualTo(0f));
            // The levers' ends.
            Assert.That(BellRule.Pay(100f, .06f), Is.EqualTo(6f).Within(1e-5f));
            Assert.That(BellRule.Pay(100f, .14f), Is.EqualTo(14f).Within(1e-5f));
            Assert.That(BellRule.Pay(50f, .25f), Is.EqualTo(12.5f).Within(1e-5f));
            Assert.That(BellRule.Pay(50f, .6f), Is.EqualTo(30f).Within(1e-5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => BellRule.Pay(-1f, .1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => BellRule.Pay(10f, 1.1f));
            // Through the health state, at the fitted share: the hero at full health keeps the rest.
            var hero = new HealthState(85f);
            hero.ApplyDamage(new DamageContext(BellRule.Pay(hero.Maximum, BellRule.HeroShare)));
            Assert.That(hero.Current, Is.EqualTo(85f - (float)(85f * BellRule.HeroShare)).Within(1e-4f));
        }
    }
}
