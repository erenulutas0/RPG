using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/80 section (h) (docs/73 task 63 d): the faster simulation's shortcuts (task 48) and the rule clock (task 49), attacked.
    public sealed class CodeReviewSpeedTests
    {
        private const int Block = 50_000;

        // FoundryMapTests holds 40,000 queries equal with the broad phase on and off. This asks fifteen million more, from an
        // adversary's list: ends on every edge of every box, moved by the margin and by the very offsets the broad phase
        // decides at (0.01, the islands' 1e-4, the walk's 1e-6) and by a few ulps; points; steps under the slabs' 1e-8;
        // lines along an edge; corners; the channel's own faces; ends at the 1,024 bound and far past it; NaN, infinities,
        // denormals; margins of every sign and size. A part is five million queries, a few seconds on four threads.
        [Test]
        public void TheBroadPhaseIsExactUnderAttack([Values(1, 2, 3)] int part)
        {
            float[] margins =
            {
                0f, -0f, float.Epsilon, 1e-7f, 1e-4f, .01f, .05f, .6f, .62f, .65f, 1.5f, 4f, 5f, 16f, 100f, 1000f, 1023.99f, 1024f,
                1024.01f, 1e10f, -.01f, -.6f, -5f, float.NaN, float.PositiveInfinity
            };
            float[] offsets = { 0f, .01f, -.01f, .0099f, -.0099f, .0101f, -.0101f, 1e-4f, -1e-4f, 1e-6f, -1e-6f };
            float[] odd =
            {
                float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, -float.MaxValue, 1e20f, -1e20f, 1e5f,
                2000f, -2000f, float.Epsilon, -0f
            };
            var edges = new List<float> { 0f, 1024f, -1024f };
            for (int r = 0; r < FoundryMap.RectangleCount; r++)
                for (int k = 0; k < 4; k++)
                    edges.Add(FoundryMap.Bound(r, k));
            for (int i = 0; i < FoundryMap.WorkIslandCount; i++)
                for (int k = 0; k < 4; k++)
                    edges.Add(FoundryMap.WorkIslandBound(i, k));
            // Across (u - v), then along (u + v): the bridge's sides and ends, and the court's corner cuts.
            float[] slants =
            {
                -FoundryMap.BridgeHalfWidth, FoundryMap.BridgeHalfWidth,
                FoundryMap.West - FoundryMap.North + FoundryMap.NorthCornerCut, FoundryMap.East - FoundryMap.South - FoundryMap.CornerCut,
                FoundryMap.BridgeStart, FoundryMap.BridgeEnd,
                FoundryMap.West + FoundryMap.South + FoundryMap.CornerCut, FoundryMap.East + FoundryMap.North - FoundryMap.NorthCornerCut
            };
            float[] channelX = { FoundryMap.ChannelX - FoundryMap.ChannelWidth * .5f, FoundryMap.ChannelX + FoundryMap.ChannelWidth * .5f };
            float[] channelY = { FoundryMap.ChannelSouth, FoundryMap.ChannelNorth };

            int open = 0, shut = 0, differ = 0, blocked = 0;
            string first = null;
            Parallel.For(0, 5_000_000 / Block, new ParallelOptions { MaxDegreeOfParallelism = 4 }, block =>
            {
                var random = new Random(part * 1000 + block);
                float Between(float low, float high) => low + (float)random.NextDouble() * (high - low);
                T Of<T>(IReadOnlyList<T> list) => list[random.Next(list.Count)];
                float Ulps(float value)
                {
                    for (int n = random.Next(-3, 4); n != 0; n -= Math.Sign(n))
                        value = n > 0 ? MathF.BitIncrement(value) : MathF.BitDecrement(value);
                    return value;
                }
                int mineOpen = 0, mineShut = 0, mineBlocked = 0;
                for (int q = 0; q < Block; q++)
                {
                    float margin = random.Next(3) == 0 ? Between(0f, 2f) : Of(margins);
                    float Edge() => Of(edges) + margin * random.Next(-1, 2) + Of(offsets);
                    float Slant(int k) => slants[k] + margin * random.Next(-2, 3) + Of(offsets);
                    float u = Between(-72f, 34f), v = Between(-26f, 24f), tu = Between(-72f, 34f), tv = Between(-26f, 24f);
                    int kind = random.Next(12);
                    bool point = false;
                    float x = 0f, y = 0f, tx = 0f, ty = 0f;
                    switch (kind)
                    {
                        case 0:
                            break;
                        case 1:
                            point = true;
                            break;
                        case 2: // corner to corner
                            u = Edge(); v = Edge(); tu = Edge(); tv = Edge();
                            break;
                        case 3: // along an edge
                            u = tu = Edge();
                            break;
                        case 4:
                            v = tv = Edge();
                            break;
                        case 5: // a corner touched by a point
                            u = Edge(); v = Edge(); point = true;
                            break;
                        case 6: // along a slanted edge
                        {
                            float across = Slant(random.Next(4)), acrossTo = random.Next(2) == 0 ? across : Between(-50f, 40f);
                            float along = random.Next(2) == 0 ? Slant(4 + random.Next(4)) : Between(-90f, 40f);
                            float alongTo = random.Next(2) == 0 ? Slant(4 + random.Next(4)) : Between(-90f, 40f);
                            u = (along + across) * .5f; v = (along - across) * .5f; tu = (alongTo + acrossTo) * .5f; tv = (alongTo - acrossTo) * .5f;
                            break;
                        }
                        case 7: // a step near the slabs' smallest direction
                            tu = u + Between(-1e-5f, 1e-5f); tv = v + Between(-1e-5f, 1e-5f);
                            break;
                        case 8: // from past the broad phase's bound
                            u = Between(-1100f, 1100f); v = Between(-1100f, 1100f); tu = Edge(); tv = Edge();
                            break;
                        case 9: // the game's step, from an edge or inside a solid
                            u = Edge(); v = Edge(); tu = u + Between(-.2f, .2f); tv = v + Between(-.2f, .2f);
                            break;
                        case 10: // the channel's faces and corners, on the floor's axes
                            x = Of(channelX) + margin * random.Next(-1, 2) + Of(offsets);
                            y = Of(channelY) + margin * random.Next(-1, 2) + Of(offsets);
                            tx = random.Next(2) == 0 ? x : Between(-10f, 10f);
                            ty = random.Next(2) == 0 ? y : Between(-12f, 12f);
                            break;
                        default:
                            u = Of(odd);
                            if (random.Next(2) == 0) tv = Of(odd);
                            if (random.Next(2) == 0) (u, v) = (v, u);
                            break;
                    }
                    if (kind != 10)
                    {
                        FoundryMap.ToFloor(u, v, out x, out y);
                        FoundryMap.ToFloor(tu, tv, out tx, out ty);
                    }
                    if (random.Next(2) == 0)
                    {
                        x = Ulps(x); y = Ulps(y); tx = Ulps(tx); ty = Ulps(ty);
                    }
                    if (point)
                    {
                        tx = x; ty = y;
                    }
                    bool channel = random.Next(2) == 0;
                    bool segment = FoundryMap.Segment(x, y, tx, ty, margin, channel), full = FoundryMap.SegmentInFull(x, y, tx, ty, margin, channel);
                    bool contains = FoundryMap.Contains(x, y, margin, channel), fullContains = FoundryMap.ContainsInFull(x, y, margin, channel);
                    if (segment) mineOpen++; else mineShut++;
                    if (!contains) mineBlocked++;
                    if (segment == full && contains == fullContains)
                        continue;
                    Interlocked.Increment(ref differ);
                    Interlocked.CompareExchange(ref first, $"kind {kind}: ({x:R}, {y:R}) -> ({tx:R}, {ty:R}), margin {margin:R}, channel {channel}: " +
                        $"segment {segment} against {full}, contains {contains} against {fullContains}", null);
                }
                Interlocked.Add(ref open, mineOpen);
                Interlocked.Add(ref shut, mineShut);
                Interlocked.Add(ref blocked, mineBlocked);
            });
            Assert.That(differ, Is.Zero, first);
            Assert.That(open, Is.GreaterThan(50_000), "the queries ask both answers");
            Assert.That(shut, Is.GreaterThan(50_000), "the queries ask both answers");
            Assert.That(blocked, Is.GreaterThan(50_000), "many start inside a solid or off the floor");
        }

        // The scene's own overloads read the static channel: they are the ones above with the channel said.
        [Test]
        public void TheOpenChannelsOverloadsAreTheSame()
        {
            bool was = FoundryMap.OutworksChannelOpen;
            try
            {
                foreach (bool channel in new[] { true, false })
                {
                    FoundryMap.OutworksChannelOpen = channel;
                    var random = new Random(63);
                    float Between(float low, float high) => low + (float)random.NextDouble() * (high - low);
                    int differ = 0;
                    for (int q = 0; q < 200_000; q++)
                    {
                        float x = Between(-4f, 11f), y = Between(-12f, 11f), tx = Between(-4f, 11f), ty = Between(-12f, 11f), margin = Between(0f, 1f);
                        if (FoundryMap.Segment(x, y, tx, ty, margin) != FoundryMap.SegmentInFull(x, y, tx, ty, margin, channel) ||
                            FoundryMap.Contains(x, y, margin) != FoundryMap.ContainsInFull(x, y, margin, channel))
                            differ++;
                    }
                    Assert.That(differ, Is.Zero, $"the channel open {channel}");
                }
            }
            finally
            {
                FoundryMap.OutworksChannelOpen = was;
            }
        }

        // h1: the scene's bell reads the clock after the weapons (order 12), so the frame that opens a level-up's choice, whose
        // horde had ticked, steps it. The simulation's rule skipped that frame and never made it up: it stands a frame further
        // behind at every level-up. With RuleClockToTheFrame the two clocks are one.
        [Test]
        public void TheRuleClockStepsOnTheFrameAChoiceOpens()
        {
            (float behind, int read) off = Behind(false), on = Behind(true);
            Assert.That(off.read, Is.GreaterThan(0), "some careful Vanguard played the Choir");
            Assert.That(on.behind, Is.Zero, "every frame the horde's clock stepped, the rule's did");
            Assert.That(off.behind, Is.GreaterThan(3f / 60f).And.LessThan(.5f), "the default: a frame a level-up behind, and no more");
        }

        // Slow frames: BellService steps its bell by whatever the horde's clock moved, up to the engine's longest frame (0.3333 s,
        // TimeManager), and a hold or a pause moves it by nothing. However the seconds are cut, the bell tolls as often and
        // within a frame of its time, and every walker is read once a toll and no more, the one at the walls included, whose
        // front may pass and end within one frame.
        [Test]
        public void TheBellTollsAndReadsAlikeHoweverTheFramesFall()
        {
            var hall = new BellHall(0f, 0f, 21.5f, new[] { 13f }, new[] { 0f }, new BellLevers().ShadowHalfWidth);
            float period = new BellLevers().PeriodSeconds;
            (float x, float y)[] walkers = { (0f, .5f), (0f, 8f), (-14f, 0f), (0f, 21.49f), (15f, 15f), (16f, 0f) };
            for (int seed = 0; seed < 300; seed++)
            {
                var random = new Random(seed);
                var bell = new BellClock(hall);
                var memory = new int[walkers.Length];
                var reads = new int[walkers.Length];
                double seconds = 0;
                int tolls = 0;
                while (seconds < period * 4.9)
                {
                    float step = random.Next(6) == 0 ? 0f : seed % 3 == 0 ? .3333f : (float)random.NextDouble() * .3333f;
                    seconds += step;
                    if (bell.Step(step))
                    {
                        tolls++;
                        Assert.That(seconds - tolls * (double)period, Is.InRange(-1e-3, step + 1e-3), $"seed {seed}, toll {tolls}");
                    }
                    for (int w = 0; w < walkers.Length; w++)
                    {
                        int before = memory[w];
                        bell.Strikes(ref memory[w], walkers[w].x, walkers[w].y);
                        if (memory[w] != before)
                            reads[w]++;
                    }
                }
                Assert.That(tolls, Is.EqualTo(4), $"seed {seed}");
                Assert.That(reads, Is.All.EqualTo(4), $"seed {seed}: each walker read once a toll");
            }
        }

        private static (float behind, int read) Behind(bool toTheFrame)
        {
            AutopilotCohort careful = AutopilotCohort.Cohorts.First(c => c.Name == "careful");
            float behind = 0f;
            int read = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(careful, DescentSimulation.PlacedFinaleFloor, null).Copy("h1");
                levers.NewFloorsPlaced = true;
                levers.RuleClockToTheFrame = toTheFrame;
                DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers);
                foreach (int floor in new[] { 4, 5 })
                {
                    DescentSimulation.FoundryResult played = FoundryBatch.FloorOf(run, floor);
                    if (played == null)
                        continue;
                    read++;
                    behind = Math.Max(behind, played.RuleClockBehind);
                }
            }
            return (behind, read);
        }
    }
}
