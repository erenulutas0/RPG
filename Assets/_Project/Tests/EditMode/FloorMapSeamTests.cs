using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B0, the seam (section 3.7): the foundry court answers through IFloorMap exactly as its statics do, to the
    // bit, and the rules that walk, chase and place actors ask whatever map their ArenaGeometry carries - so a second map
    // (the open map's cell grid) replaces the court without a caller changing.
    public sealed class FloorMapSeamTests
    {
        private static readonly IFloorMap Court = FoundryMap.Court;
        private static readonly float[] Margins = { 0f, HeroMotion.EdgeMargin, HeroMotion.EdgeMargin + .02f, 1.6f };

        private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

        [Test]
        public void TheCourtAnswersThroughTheSeamAsItsStaticsDo()
        {
            int floor = 0, blocked = 0, slid = 0;
            for (float x = -40f; x <= 30f; x += 1.37f)
            for (float y = -50f; y <= 30f; y += 1.13f)
            {
                foreach (float margin in Margins)
                    Assert.That(Court.Contains(x, y, margin), Is.EqualTo(FoundryMap.Contains(x, y, margin)), $"Contains {x},{y},{margin}");
                bool standing = FoundryMap.Contains(x, y, HeroMotion.EdgeMargin);
                if (standing)
                    floor++;
                float tx = x + 2.3f, ty = y - 1.9f;
                bool clear = FoundryMap.Segment(x, y, tx, ty, HeroMotion.EdgeMargin);
                Assert.That(Court.Segment(x, y, tx, ty, HeroMotion.EdgeMargin), Is.EqualTo(clear), $"Segment {x},{y}");
                Assert.That(Court.Segment(x, y, 0f, 0f, .65f), Is.EqualTo(FoundryMap.Segment(x, y, 0f, 0f, .65f)));
                if (standing && !clear)
                    blocked++;
                Assert.That(Bits(Court.Height(x, y)), Is.EqualTo(Bits(FoundryMap.Height(x, y))));
                if (!standing)
                    continue;
                float sx = x, sy = y, ix = x, iy = y;
                bool moved = FoundryMap.Move(ref sx, ref sy, 2.3f, -1.9f, HeroMotion.EdgeMargin);
                Assert.That(Court.Move(ref ix, ref iy, 2.3f, -1.9f, HeroMotion.EdgeMargin), Is.EqualTo(moved));
                Assert.That(Bits(ix), Is.EqualTo(Bits(sx)), $"Move x from {x},{y}");
                Assert.That(Bits(iy), Is.EqualTo(Bits(sy)), $"Move y from {x},{y}");
                if (!clear && moved)
                    slid++;
            }
            // The grid reaches the court's floor, its walls and its slides, not only open ground.
            Assert.That(floor, Is.GreaterThan(500));
            Assert.That(blocked, Is.GreaterThan(50));
            Assert.That(slid, Is.GreaterThan(20));

            Assert.That(Court.HordeSpotAttempts, Is.EqualTo(FoundryMap.HordeSpotAttempts));
            foreach (float[] hero in new[] { new[] { 0f, 0f }, new[] { -20f, 6f }, new[] { 26f, 5f }, new[] { -31f, -31f } })
            {
                FoundryMap.ToFloor(hero[0], hero[1], out float hx, out float hy);
                for (int ordinal = 0; ordinal < 16; ordinal++)
                for (int attempt = 0; attempt < FoundryMap.HordeSpotAttempts; attempt++)
                {
                    bool found = FoundryMap.HordeSpot(ordinal, attempt, hx, hy, out float x, out float y);
                    Assert.That(Court.HordeSpot(ordinal, attempt, hx, hy, out float cx, out float cy), Is.EqualTo(found));
                    Assert.That(Bits(cx), Is.EqualTo(Bits(x)));
                    Assert.That(Bits(cy), Is.EqualTo(Bits(y)));
                }
                for (int ordinal = 0; ordinal < 3; ordinal++)
                {
                    var expected = new EntryPlacement[10];
                    var actual = new EntryPlacement[10];
                    FoundryMap.PlacePack(ordinal, 10, hx, hy, .9f, expected);
                    Court.PlacePack(ordinal, 10, hx, hy, .9f, actual);
                    AssertSamePlacements(actual, expected);
                }
            }
        }

        [Test]
        public void TheCourtsOwnAnswersAreTheFloorItsRulesAlreadyRead()
        {
            for (float x = -40f; x <= 30f; x += 2.9f)
            for (float y = -50f; y <= 30f; y += 2.3f)
            {
                // An enemy stops anywhere on the court's floor, as PackMotion always let it; a jump lands wherever the hero may
                // stand; nothing is leashed.
                Assert.That(Court.IsStoppingPoint(x, y, 0f, 0f, HeroMotion.EdgeMargin), Is.EqualTo(FoundryMap.Contains(x, y, HeroMotion.EdgeMargin)));
                Assert.That(Court.IsStoppingPoint(x, y, x + 9f, y - 9f, 0f), Is.EqualTo(FoundryMap.Contains(x, y, 0f)));
                Assert.That(Court.CanLand(0f, 0f, x, y), Is.EqualTo(FoundryMap.Contains(x, y, HeroMotion.EdgeMargin)));
                Assert.That(Court.Leashed(x, y, 0f, 0f), Is.False);
            }
            Assert.That(Court.HordeSpotAttempts, Is.EqualTo(96));

            // Presentation only: the gate ramp, 1.25 over design u 25..27, the body FoundrySurface's lift reads.
            Assert.That(FoundryMap.RampHeight(24f), Is.EqualTo(0f));
            Assert.That(FoundryMap.RampHeight(FoundryMap.RampStart), Is.EqualTo(0f));
            Assert.That(FoundryMap.RampHeight(26f), Is.EqualTo(.625f));
            Assert.That(FoundryMap.RampHeight(FoundryMap.RampEnd), Is.EqualTo(1.25f));
            Assert.That(FoundryMap.RampHeight(40f), Is.EqualTo(1.25f));
            FoundryMap.ToFloor(26f, 5f, out float gx, out float gy);
            Assert.That(Court.Height(gx, gy), Is.EqualTo(.625f).Within(1e-5f));
            Assert.That(Court.Height(0f, 0f), Is.EqualTo(0f));

            // A fresh pursuit each time, never shared, and the court's own.
            IPursuit first = Court.NewPursuit(), second = Court.NewPursuit();
            Assert.That(first, Is.TypeOf<FoundryPursuit>());
            Assert.That(second, Is.Not.SameAs(first));
        }

        [Test]
        public void ThePursuitFromTheSeamRoutesAsTheCourtsGraphDoes()
        {
            FoundryMap.ToFloor(-20f, 6f, out float x0, out float y0);
            foreach (float[] goal in new[] { new[] { 0f, 6f }, new[] { -23f, -23f }, new[] { FoundryMap.GateLandingCentre, 6f } })
            {
                FoundryMap.ToFloor(goal[0], goal[1], out float hx, out float hy);
                IPursuit seam = Court.NewPursuit();
                var graph = new FoundryPursuit();
                float x = x0, y = y0;
                for (int tick = 0; tick < 6000 && ArenaFloor.FloorDistanceSquared(x, y, hx, hy) > .04f; tick++)
                {
                    float ax = hx, ay = hy, bx = hx, by = hy;
                    seam.Target(x, y, hx, hy, ref ax, ref ay);
                    graph.Target(x, y, hx, hy, ref bx, ref by);
                    Assert.That(Bits(ax), Is.EqualTo(Bits(bx)));
                    Assert.That(Bits(ay), Is.EqualTo(Bits(by)));
                    float dx = ax - x, dy = ay - y, length = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (length > 0f)
                        Court.Move(ref x, ref y, dx / length * Math.Min(.08f, length), dy / length * Math.Min(.08f, length), .6f);
                }
                Assert.That(ArenaFloor.FloorDistanceSquared(x, y, hx, hy), Is.LessThanOrEqualTo(.04f), "the routed walker reaches its goal");
            }
        }

        [Test]
        public void ArenaGeometryCarriesTheMapInPlaceOfTheFlag()
        {
            ArenaGeometry foundry = ArenaGeometry.Foundry;
            Assert.That(foundry.Map, Is.SameAs(FoundryMap.Court));
            Assert.That(foundry.IsFoundry, Is.True);
            var hall = new ArenaGeometry(-9f, 9f, 9f);
            Assert.That(hall.Map, Is.Null);
            Assert.That(hall.IsFoundry, Is.False);
            var other = new ArenaGeometry(-38f, 40f, 38f, new CountingMap());
            Assert.That(other.IsFoundry, Is.False, "a map that is not the court is not the court's backdrop");

            for (float x = -40f; x <= 30f; x += 3.1f)
            for (float y = -50f; y <= 30f; y += 2.7f)
            {
                Assert.That(foundry.IsOnPlatform(x, y), Is.EqualTo(FoundryMap.Contains(x, y, 0f)));
                Assert.That(foundry.IsOnPlatform(x, y, HeroMotion.EdgeMargin), Is.EqualTo(FoundryMap.Contains(x, y, HeroMotion.EdgeMargin)));
                Assert.That(foundry.IsStoppingPoint(x, y, 1f, 2f, HeroMotion.EdgeMargin), Is.EqualTo(FoundryMap.Contains(x, y, HeroMotion.EdgeMargin)));
                Assert.That(hall.IsStoppingPoint(x, y, 1f, 2f, HeroMotion.EdgeMargin), Is.EqualTo(hall.IsOnPlatform(x, y, HeroMotion.EdgeMargin)));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => foundry.IsStoppingPoint(0f, 0f, 0f, 0f, -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => hall.IsStoppingPoint(0f, 0f, 0f, 0f, float.NaN));
        }

        // The court behind a map that is not the court: every answer is the court's, so every rule that asks it must come out
        // exactly as on the court, and the counts say the rule asked the map its geometry carries.
        [Test]
        public void TheHeroThePackTheEntriesAndTheFootworkAskTheMapTheirGeometryCarries()
        {
            var counting = new CountingMap();
            ArenaGeometry court = ArenaGeometry.Foundry;
            var seam = new ArenaGeometry(court.NearCorner, court.FarCorner, court.HalfWidth, counting);
            FoundryMap.ToFloor(-20f, 6f, out float hx, out float hy);
            FoundryMap.ToFloor(2f, 6f, out float goalX, out float goalY);

            var expected = new EntryPlacement[6];
            var actual = new EntryPlacement[6];
            EntrySides.Place(2, 6, hx, hy, court, 3f, 1f, .9f, expected);
            EntrySides.Place(2, 6, hx, hy, seam, 3f, 1f, .9f, actual);
            AssertSamePlacements(actual, expected);
            Assert.That(counting.PacksPlaced, Is.EqualTo(1), "EntrySides.Place lays a map's wave out by the map");

            var courtPack = new PackMotion(.9f, 2f, court, hx, hy);
            var seamPack = new PackMotion(.9f, 2f, seam, hx, hy);
            Assert.That(counting.PursuitsMade, Is.EqualTo(1), "a pack takes its pursuit from its map");
            for (int i = 0; i < expected.Length; i++)
            {
                courtPack.Add(new HealthState(100f), expected[i], 1.6f + i * .2f, 1.5f);
                seamPack.Add(new HealthState(100f), actual[i], 1.6f + i * .2f, 1.5f);
            }
            var courtHero = new HeroMotion(3.5f);
            var seamHero = new HeroMotion(3.5f);
            courtHero.Place(hx, hy, court);
            seamHero.Place(hx, hy, seam);
            // The hero heads straight across the pit, so it meets the rim and slides; the pack follows it round.
            for (int frame = 0; frame < 900; frame++)
            {
                float sx = goalX - courtHero.X, sy = goalY - courtHero.Y;
                Assert.That(seamHero.Move(sx, sy, 1f / 60f, seam), Is.EqualTo(courtHero.Move(sx, sy, 1f / 60f, court)));
                Assert.That(Bits(seamHero.X), Is.EqualTo(Bits(courtHero.X)), $"hero x, frame {frame}");
                Assert.That(Bits(seamHero.Y), Is.EqualTo(Bits(courtHero.Y)), $"hero y, frame {frame}");
                courtPack.Step(1f / 60f, courtHero.X, courtHero.Y);
                seamPack.Step(1f / 60f, seamHero.X, seamHero.Y);
                for (int i = 0; i < expected.Length; i++)
                {
                    Assert.That(Bits(seamPack.XOf(i)), Is.EqualTo(Bits(courtPack.XOf(i))), $"enemy {i} x, frame {frame}");
                    Assert.That(Bits(seamPack.YOf(i)), Is.EqualTo(Bits(courtPack.YOf(i))), $"enemy {i} y, frame {frame}");
                }
            }
            Assert.That(counting.MovesAsked, Is.GreaterThan(0), "the hero walks by its map");
            Assert.That(counting.StopsAsked, Is.GreaterThan(0), "an enemy stops where its map lets it");
            Assert.That(counting.SegmentsAsked, Is.GreaterThan(0), "an enemy's step is its map's");

            int asked = counting.ContainsAsked + counting.SegmentsAsked;
            const float turn = 35f * (float)Math.PI / 180f;
            Assert.That(FootworkRule.Kite(counting, hx, hy, 1f, 0f, turn, 2f, false, out float kx, out float ky),
                Is.EqualTo(FootworkRule.Kite(FoundryMap.Court, hx, hy, 1f, 0f, turn, 2f, false, out float cx, out float cy)));
            Assert.That(Bits(kx), Is.EqualTo(Bits(cx)));
            Assert.That(Bits(ky), Is.EqualTo(Bits(cy)));
            Assert.That(counting.ContainsAsked + counting.SegmentsAsked, Is.GreaterThan(asked), "the kite asks the map it is given");
        }

        // A map that is not the court at all - a square of floor 10 units across - holds the hero and its pack inside its own
        // walls through the same callers, which never name it.
        [Test]
        public void ASecondMapsWallsHoldTheHeroItsEntriesAndItsPack()
        {
            var box = new BoxMap();
            var geometry = new ArenaGeometry(-6f, 6f, 6f, box);

            var hero = new HeroMotion(3.5f);
            hero.Place(0f, 0f, geometry);
            for (int frame = 0; frame < 300; frame++)
                hero.Move(1f, 0f, 1f / 60f, geometry);
            Assert.That(hero.X, Is.InRange(BoxMap.Half - HeroMotion.EdgeMargin - .16f, BoxMap.Half - HeroMotion.EdgeMargin),
                "the box's east wall stops the hero, where the court's floor runs on");
            var onTheCourt = new HeroMotion(3.5f);
            onTheCourt.Place(0f, 0f, ArenaGeometry.Foundry);
            for (int frame = 0; frame < 300; frame++)
                onTheCourt.Move(1f, 0f, 1f / 60f, ArenaGeometry.Foundry);
            Assert.That(onTheCourt.X, Is.GreaterThan(BoxMap.Half));

            hero.Place(3.9f, 3.9f, geometry);
            var placements = new EntryPlacement[3];
            EntrySides.Place(0, 3, hero.X, hero.Y, geometry, 3f, 1f, .9f, placements);
            var pack = new PackMotion(.9f, 2f, geometry, hero.X, hero.Y);
            for (int i = 0; i < placements.Length; i++)
            {
                Assert.That(box.Contains(placements[i].X, placements[i].Y, HeroMotion.EdgeMargin), Is.True, "the box's own entries");
                pack.Add(new HealthState(100f), placements[i], 2f, 1.5f);
            }
            for (int frame = 0; frame < 600; frame++)
            {
                pack.Step(1f / 60f, hero.X, hero.Y);
                for (int i = 0; i < placements.Length; i++)
                    Assert.That(box.Contains(pack.XOf(i), pack.YOf(i), HeroMotion.EdgeMargin), Is.True, $"enemy {i}, frame {frame}");
            }
            for (int i = 0; i < placements.Length; i++)
                Assert.That(ArenaFloor.FloorDistanceSquared(pack.XOf(i), pack.YOf(i), hero.X, hero.Y), Is.LessThan(3f * 3f),
                    $"enemy {i} closes on the hero in the corner");
            Assert.That(box.Stops, Is.GreaterThan(0), "the enemies' points are the box's stopping points");
        }

        private static void AssertSamePlacements(EntryPlacement[] actual, EntryPlacement[] expected)
        {
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.That(actual[i].Side, Is.EqualTo(expected[i].Side));
                Assert.That(Bits(actual[i].Lateral), Is.EqualTo(Bits(expected[i].Lateral)));
                Assert.That(Bits(actual[i].X), Is.EqualTo(Bits(expected[i].X)), $"placement {i} x");
                Assert.That(Bits(actual[i].Y), Is.EqualTo(Bits(expected[i].Y)), $"placement {i} y");
            }
        }

        // The court under another name, counting what it is asked.
        private sealed class CountingMap : IFloorMap
        {
            public int ContainsAsked, SegmentsAsked, MovesAsked, StopsAsked, PursuitsMade, PacksPlaced;

            bool IFloorMap.Contains(float x, float y, float margin)
            {
                ContainsAsked++;
                return Court.Contains(x, y, margin);
            }

            bool IFloorMap.Segment(float x, float y, float tx, float ty, float margin)
            {
                SegmentsAsked++;
                return Court.Segment(x, y, tx, ty, margin);
            }

            bool IFloorMap.Move(ref float x, ref float y, float dx, float dy, float margin)
            {
                MovesAsked++;
                return Court.Move(ref x, ref y, dx, dy, margin);
            }

            float IFloorMap.Height(float x, float y) => Court.Height(x, y);
            bool IFloorMap.CanLand(float fromX, float fromY, float toX, float toY) => Court.CanLand(fromX, fromY, toX, toY);

            bool IFloorMap.IsStoppingPoint(float x, float y, float heroX, float heroY, float margin)
            {
                StopsAsked++;
                return Court.IsStoppingPoint(x, y, heroX, heroY, margin);
            }

            IPursuit IFloorMap.NewPursuit()
            {
                PursuitsMade++;
                return Court.NewPursuit();
            }

            bool IFloorMap.Leashed(float x, float y, float heroX, float heroY) => Court.Leashed(x, y, heroX, heroY);
            int IFloorMap.HordeSpotAttempts => Court.HordeSpotAttempts;

            bool IFloorMap.HordeSpot(int ordinal, int attempt, float heroX, float heroY, out float x, out float y) =>
                Court.HordeSpot(ordinal, attempt, heroX, heroY, out x, out y);

            void IFloorMap.PlacePack(int ordinal, int count, float heroX, float heroY, float separation, EntryPlacement[] output)
            {
                PacksPlaced++;
                Court.PlacePack(ordinal, count, heroX, heroY, separation, output);
            }
        }

        // A square of floor 2 * Half across round the origin, and nothing else.
        private sealed class BoxMap : IFloorMap
        {
            public const float Half = 5f;
            public int Stops;

            public bool Contains(float x, float y, float margin) => Math.Abs(x) <= Half - margin && Math.Abs(y) <= Half - margin;

            // The square is convex: a straight walk between two points that stand on it stays on it.
            public bool Segment(float x, float y, float tx, float ty, float margin) => Contains(x, y, margin) && Contains(tx, ty, margin);

            public bool Move(ref float x, ref float y, float dx, float dy, float margin)
            {
                float startX = x, startY = y;
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / .15f));
                float sx = dx / steps, sy = dy / steps;
                for (int i = 0; i < steps; i++)
                {
                    if (Segment(x, y, x + sx, y + sy, margin))
                    {
                        x += sx;
                        y += sy;
                        continue;
                    }
                    if (Segment(x, y, x + sx, y, margin))
                        x += sx;
                    if (Segment(x, y, x, y + sy, margin))
                        y += sy;
                }
                return x != startX || y != startY;
            }

            public float Height(float x, float y) => 0f;
            public bool CanLand(float fromX, float fromY, float toX, float toY) => Contains(toX, toY, HeroMotion.EdgeMargin);

            public bool IsStoppingPoint(float x, float y, float heroX, float heroY, float margin)
            {
                Stops++;
                return Contains(x, y, margin) && Segment(heroX, heroY, x, y, margin);
            }

            public IPursuit NewPursuit() => new Straight();
            public bool Leashed(float x, float y, float heroX, float heroY) => false;
            public int HordeSpotAttempts => 8;

            public bool HordeSpot(int ordinal, int attempt, float heroX, float heroY, out float x, out float y)
            {
                double angle = (attempt + ordinal) * Math.PI / 4.0;
                x = heroX + 3f * (float)Math.Cos(angle);
                y = heroY + 3f * (float)Math.Sin(angle);
                return Contains(x, y, HeroMotion.EdgeMargin + .02f);
            }

            // Round the box's middle, two units out: every spot a straight walk from anywhere on the box.
            public void PlacePack(int ordinal, int count, float heroX, float heroY, float separation, EntryPlacement[] output)
            {
                for (int slot = 0; slot < count; slot++)
                {
                    double angle = (slot + ordinal) * 2.0 * Math.PI / count;
                    output[slot] = new EntryPlacement(EntrySides.SideOf(ordinal, slot), 0f, 2f * (float)Math.Cos(angle),
                        2f * (float)Math.Sin(angle));
                }
            }

            // Nothing stands in the way on a convex floor: the target stays.
            private sealed class Straight : IPursuit
            {
                public void Target(float x, float y, float goalX, float goalY, ref float targetX, ref float targetY)
                {
                }
            }
        }
    }
}
