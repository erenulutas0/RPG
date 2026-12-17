using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B4b: the scene's pure readings of the open phase (OpenMapRun) - the rooms the swap plays (the forge, the
    // Captain's post at its shipped district since 7.6, then the boss's room: section 6.1), the hall the challenge fields (the floor's third combat hall), the Keeper's elite room,
    // the horde's leash with B4a's guard against B3's far mouths, and the three edge marks on the owner's layouts (the stair
    // from the start, the Keeper or the nearest anvil, a near chance within its reach).
    public sealed class OpenMapRunTests
    {
        private const float Step = 1f / 60f;

        // The Foundry's floor 1 as authored (Floor_EmberHalls): three halls, the forge, the Captain's post, the Warden.
        private static readonly RoomKind[] FloorOne =
            { RoomKind.Combat, RoomKind.Combat, RoomKind.Combat, RoomKind.Forge, RoomKind.Elite, RoomKind.Boss };

        private static OpenMapSite Site(OpenMap map, OpenMapSiteKind kind, int ordinal)
        {
            int index = map.SiteIndex(kind, ordinal);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), kind + " " + ordinal);
            return map.Sites[index];
        }

        private static void Stand(OpenPhase phase, float x, float y, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Step)
                phase.Step(Step, x, y);
        }

        // ---- The rooms ------------------------------------------------------------------------------------------------

        // The Foundry's floor 1 as today's foundry plays it (EncounterController.FoundryRooms: its extra elite, a copy of the
        // Captain's post, before the gate): the rooms after the swap are picked from it, keeping their places.
        private static readonly RoomKind[] FloorOneAsPlayed =
            { RoomKind.Combat, RoomKind.Combat, RoomKind.Combat, RoomKind.Forge, RoomKind.Elite, RoomKind.Elite, RoomKind.Boss };

        // docs/65 7.6 (the owner's answer 1 of 2026-12-05): the swap plays the Forge, the court's own first elite room, then
        // the boss's - each at its place on today's floor 1.
        [Test]
        public void TheSwapPlaysTheForgeTheCaptainsPostThenTheBossRoom()
        {
            Assert.That(OpenPhaseRule.RoomsAfterCount, Is.EqualTo(3));
            Assert.That((OpenPhaseRule.RoomAfter(0), OpenPhaseRule.RoomAfter(1), OpenPhaseRule.RoomAfter(2)),
                Is.EqualTo((RoomKind.Forge, RoomKind.Elite, RoomKind.Boss)));
            var picked = new int[OpenPhaseRule.RoomsAfterCount];
            Assert.That(OpenMapRun.RoomsAfterSwap(FloorOneAsPlayed, picked), Is.EqualTo(3));
            Assert.That(picked, Is.EqualTo(new[] { 3, 4, 6 }),
                "The Forge, the first Captain's post (not its extra copy), then the Warden's Crucible, the floor's last room.");
            // On the authored floor the same rooms, the boss one place earlier (no extra elite before it).
            Assert.That(OpenMapRun.RoomsAfterSwap(FloorOne, picked), Is.EqualTo(3));
            Assert.That(picked, Is.EqualTo(new[] { 3, 4, 5 }));

            // The boss's room is the floor's last (the gate's), the forge and the elite room their first.
            Assert.That(OpenMapRun.RoomsAfterSwap(
                new[] { RoomKind.Forge, RoomKind.Elite, RoomKind.Boss, RoomKind.Forge, RoomKind.Elite, RoomKind.Boss }, picked),
                Is.EqualTo(3));
            Assert.That(picked, Is.EqualTo(new[] { 0, 1, 5 }));
            // A kind the floor lacks is skipped: no forge, no elite room, no boss.
            Assert.That(OpenMapRun.RoomsAfterSwap(new[] { RoomKind.Combat, RoomKind.Elite, RoomKind.Boss }, picked), Is.EqualTo(2));
            Assert.That((picked[0], picked[1]), Is.EqualTo((1, 2)));
            Assert.That(OpenMapRun.RoomsAfterSwap(new[] { RoomKind.Combat, RoomKind.Forge, RoomKind.Boss }, picked), Is.EqualTo(2));
            Assert.That((picked[0], picked[1]), Is.EqualTo((1, 2)));
            Assert.That(OpenMapRun.RoomsAfterSwap(new[] { RoomKind.Combat, RoomKind.Forge }, picked), Is.EqualTo(1));
            Assert.That(picked[0], Is.EqualTo(1));
            Assert.Throws<ArgumentException>(() => OpenMapRun.RoomsAfterSwap(FloorOneAsPlayed, new int[2]));
            Assert.Throws<ArgumentNullException>(() => OpenMapRun.RoomsAfterSwap(null, picked));
            Assert.That(OpenPhaseRule.GateNotBeforeSeconds, Is.Zero, "The gate holds for no clock after the swap.");
        }

        // The Captain's post after the swap opens where today's floor 1 opens it - the district of its order among the
        // halls (the fourth hall: FoundryMap.RoomSite's third after the first hall's) - and stands behind three halls, so the
        // horde presses as shipped (HordeRule.StateFor: Pressure). The Forge and the Warden open where the hero stands.
        [Test]
        public void TheCaptainsPostOpensAtItsShippedDistrictBehindThreeHalls()
        {
            var picked = new int[OpenPhaseRule.RoomsAfterCount];
            OpenMapRun.RoomsAfterSwap(FloorOneAsPlayed, picked);
            int forge = picked[0], elite = picked[1], boss = picked[2];

            Assert.That(OpenMapRun.HallsBefore(FloorOneAsPlayed, elite), Is.EqualTo(3), "Ember Hall, Cinder Walk, Slag Gate.");
            Assert.That(HordeRule.StateFor(OpenMapRun.HallsBefore(FloorOneAsPlayed, elite), false), Is.EqualTo(HordeState.Pressure));
            Assert.That(OpenMapRun.HallsBefore(FloorOneAsPlayed, 0), Is.Zero);
            Assert.That(OpenMapRun.HallsBefore(FloorOneAsPlayed, boss), Is.EqualTo(5), "the copy's district too");
            Assert.That(OpenMapRun.HallsBefore(FloorOneAsPlayed, FloorOneAsPlayed.Length), Is.EqualTo(5));

            Assert.That(OpenMapRun.SiteAfterSwap(FloorOneAsPlayed, elite, 0, out float x, out float y), Is.True);
            FoundryMap.RoomSite(0, 3, out float shippedX, out float shippedY);
            Assert.That((x, y), Is.EqualTo((shippedX, shippedY)), "The Captain's post's own district on today's floor 1.");
            FoundryMap.RoomSite(0, 1, out float firstX, out float firstY);
            Assert.That((x, y), Is.Not.EqualTo((firstX, firstY)), "Not the first hall district a fresh room list would give it.");
            Assert.That(OpenMapRun.SiteAfterSwap(FloorOneAsPlayed, elite, 3, out float laterX, out float laterY), Is.True);
            FoundryMap.RoomSite(3, 3, out float shippedLaterX, out float shippedLaterY);
            Assert.That((laterX, laterY), Is.EqualTo((shippedLaterX, shippedLaterY)), "after the earlier floors' halls");
            Assert.That(OpenMapRun.SiteAfterSwap(FloorOneAsPlayed, forge, 0, out _, out _), Is.False, "the forge opens round the hero");
            Assert.That(OpenMapRun.SiteAfterSwap(FloorOneAsPlayed, boss, 0, out _, out _), Is.False, "the Warden walks out of the gate");
            Assert.That(OpenMapRun.SiteAfterSwap(FloorOneAsPlayed, 0, 0, out _, out _), Is.False, "the first hall opens round the hero");

            Assert.Throws<ArgumentNullException>(() => OpenMapRun.HallsBefore(null, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenMapRun.HallsBefore(FloorOneAsPlayed, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenMapRun.HallsBefore(FloorOneAsPlayed, 8));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenMapRun.SiteAfterSwap(FloorOneAsPlayed, 7, 0, out _, out _));
            Assert.Throws<ArgumentNullException>(() => OpenMapRun.SiteAfterSwap(null, 0, 0, out _, out _));
        }

        [Test]
        public void TheChallengeFieldsTheThirdHallAndTheKeeperTheCaptainsPost()
        {
            Assert.That(OpenMapRun.ChallengeRoom(FloorOne), Is.EqualTo(2), "The Slag Gate, floor 1's third combat hall.");
            Assert.That(OpenPhaseRule.ChallengeHall, Is.EqualTo(2));
            Assert.That(OpenMapRun.ChallengeRoom(FloorOne, 0), Is.EqualTo(0));
            Assert.That(OpenMapRun.ChallengeRoom(new[] { RoomKind.Forge, RoomKind.Combat, RoomKind.Elite, RoomKind.Combat }, 1),
                Is.EqualTo(3), "Combat rooms are counted, nothing else.");
            Assert.That(OpenMapRun.ChallengeRoom(new[] { RoomKind.Combat, RoomKind.Boss }), Is.EqualTo(-1), "Too few halls.");
            Assert.That(OpenMapRun.FirstOf(FloorOne, RoomKind.Elite), Is.EqualTo(4), "The Keeper's pack: the Captain's post.");
            Assert.That(OpenMapRun.FirstOf(FloorOne, RoomKind.Swarm), Is.EqualTo(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenMapRun.ChallengeRoom(FloorOne, -1));
        }

        // The scene lays the Keeper's pack (the Captain's post's first wave: four) round the stop it walks on at, and the
        // challenge's wave (the Slag Gate's first: four) round its ring, by IFloorMap.PlacePack, which draws a slot in toward
        // the point where its ring of 3.5-12 units cannot hold it: on every layout, at every stop of the loop and at the ring,
        // for any wave ordinal, the ring holds them at the scene's body spacing.
        [Test]
        public void TheKeepersPackAndTheChallengesWaveFitRoundTheirSites()
        {
            const float spacing = .9f;
            var placements = new EntryPlacement[PackLayout.MaxPackSize];
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                var phase = new OpenPhase(layout.Build());
                Assert.That(phase.KeeperStopCount, Is.GreaterThanOrEqualTo(4), layout.Key);
                Assert.That(phase.Challenge, Is.Not.Null, layout.Key);
                for (int ordinal = 0; ordinal < 12; ordinal++)
                {
                    for (int k = 0; k < phase.KeeperStopCount; k++)
                    {
                        phase.KeeperStopSpot(k, out float x, out float y);
                        Assert.DoesNotThrow(() => phase.Map.PlacePack(ordinal, 4, x, y, spacing, placements),
                            layout.Key + " K" + (k + 1) + ", ordinal " + ordinal);
                        for (int i = 0; i < 4; i++)
                        {
                            Assert.That(phase.Map.Contains(placements[i].X, placements[i].Y, HeroMotion.EdgeMargin), Is.True);
                            Assert.That(ArenaFloor.FloorDistanceSquared(placements[i].X, placements[i].Y, x, y), Is.GreaterThanOrEqualTo(3.49f * 3.49f),
                                "On the ring, not drawn in.");
                        }
                    }
                    Assert.DoesNotThrow(() => phase.Map.PlacePack(ordinal, 4, phase.Challenge.X, phase.Challenge.Y, spacing,
                        placements), layout.Key + " W, ordinal " + ordinal);
                    for (int i = 0; i < 4; i++)
                        Assert.That(ArenaFloor.FloorDistanceSquared(placements[i].X, placements[i].Y, phase.Challenge.X, phase.Challenge.Y),
                            Is.GreaterThanOrEqualTo(3.49f * 3.49f), "On the ring, not drawn in.");
                }
            }
        }

        // ---- The leash ------------------------------------------------------------------------------------------------

        [Test]
        public void TheLeashTakesAFollowerLeftBehindButNeverOneStillWalkingIn()
        {
            int leash = (int)(OpenMapNav.LeashUnits * OpenMapField.Unit);
            int nearest = OpenMapField.Unreached;
            float seconds = 0f;
            // Within the leash: never counted.
            for (int frame = 0; frame < 600; frame++)
                Assert.That(OpenMapRun.StepLeash(leash, ref nearest, ref seconds, Step), Is.False);
            Assert.That(seconds, Is.Zero);

            // Left behind, coming no nearer: taken once OpenMapNav.LeashSeconds have passed, not before.
            nearest = OpenMapField.Unreached;
            seconds = 0f;
            int frames = 0;
            Assert.That(OpenMapRun.StepLeash(leash + 50, ref nearest, ref seconds, Step), Is.False, "Its first walk is its nearest.");
            while (!OpenMapRun.StepLeash(leash + 50, ref nearest, ref seconds, Step))
            {
                frames++;
                Assert.That(frames, Is.LessThan(1000));
            }
            Assert.That((frames + 1) * Step, Is.EqualTo(OpenMapNav.LeashSeconds).Within(2 * Step));

            // Walking in from a far mouth beyond the leash, a little nearer every frame: never taken (B4a's guard, kept for
            // OpenSpawns.Fill's last tier).
            nearest = OpenMapField.Unreached;
            seconds = 0f;
            for (int walk = leash + 150; walk > leash; walk--)
                Assert.That(OpenMapRun.StepLeash(walk, ref nearest, ref seconds, Step), Is.False, "Still closing at " + walk);

            // Cut off from the hero: counted from the first frame.
            nearest = OpenMapField.Unreached;
            seconds = 0f;
            bool taken = false;
            for (int frame = 0; frame < 200 && !taken; frame++)
                taken = OpenMapRun.StepLeash(OpenMapField.Unreached, ref nearest, ref seconds, Step);
            Assert.That(taken, Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenMapRun.StepLeash(0, ref nearest, ref seconds, -1f));
        }

        // ---- The edge marks -------------------------------------------------------------------------------------------

        // From E on every layout: the stair first, from the start, sealed as it is; then the anvil nearest on foot; then a
        // near chance or nothing - never more than three, and the same marks for the same hero.
        [Test]
        public void FromTheEntryTheStairAndTheNearestAnvilAreMarked()
        {
            var marks = new OpenMapMark[OpenMapRun.MaxMarks];
            var again = new OpenMapMark[OpenMapRun.MaxMarks];
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                var phase = new OpenPhase(layout.Build());
                OpenMapStart.Entry(phase.Map, out float ex, out float ey);
                int count = OpenMapRun.ChooseMarks(phase, ex, ey, false, 0f, 0f, marks);
                Assert.That(count, Is.InRange(2, OpenMapRun.MaxMarks), layout.Key);
                Assert.That(phase.StairOpen, Is.False);
                Assert.That((marks[0].Kind, marks[0].X, marks[0].Y), Is.EqualTo((OpenMapMarkKind.Stair, phase.StairX, phase.StairY)),
                    layout.Key + ": the stair's arrow is seen from the start.");
                Assert.That(marks[1].Kind, Is.EqualTo(OpenMapMarkKind.Anvil), layout.Key);
                int best = -1, bestWalk = int.MaxValue;
                for (int i = 0; i < phase.Anvils.Count; i++)
                {
                    int walk = phase.Map.Nav.PathCost(phase.Anvils.XOf(i), phase.Anvils.YOf(i), ex, ey);
                    if (walk < bestWalk)
                    {
                        bestWalk = walk;
                        best = i;
                    }
                }
                Assert.That(marks[1].Index, Is.EqualTo(best), layout.Key + ": the nearest anvil on foot.");
                if (count == 3)
                {
                    int walk = phase.Map.Nav.PathCost(marks[2].X, marks[2].Y, ex, ey);
                    Assert.That(walk, Is.LessThanOrEqualTo((int)(OpenMapRun.NearChanceUnits * OpenMapField.Unit)),
                        layout.Key + ": a near chance lies within its reach.");
                    Assert.That(marks[2].Index != marks[1].Index || marks[2].Kind != OpenMapMarkKind.Anvil, Is.True, "No anvil twice.");
                }
                Assert.That(OpenMapRun.ChooseMarks(phase, ex, ey, false, 0f, 0f, again), Is.EqualTo(count));
                Assert.That(again, Is.EqualTo(marks), "A function of the hero and the phase.");
            }
        }

        // The Keeper standing takes the second mark; at a chest, that chest is the near chance; opened, it is no mark; a
        // captured anvil is never marked; the stair stays first throughout.
        [Test]
        public void TheKeeperTheChestsAndTheCapturedAnvilsMoveTheMarks()
        {
            var marks = new OpenMapMark[OpenMapRun.MaxMarks];
            var phase = new OpenPhase(OpenMapLayouts.CraneWay.Build());
            OpenMapSite chest = Site(phase.Map, OpenMapSiteKind.Chest, 1);

            int count = OpenMapRun.ChooseMarks(phase, chest.X, chest.Y, true, 3f, 40f, marks);
            Assert.That(count, Is.EqualTo(3));
            Assert.That(marks[0].Kind, Is.EqualTo(OpenMapMarkKind.Stair));
            Assert.That((marks[1].Kind, marks[1].X, marks[1].Y), Is.EqualTo((OpenMapMarkKind.Keeper, 3f, 40f)), "The Keeper while it stands.");
            Assert.That((marks[2].Kind, marks[2].Index), Is.EqualTo((OpenMapMarkKind.Chest, 0)), "The chest at the hero's feet.");

            // Opened, C1 is no mark any more.
            Stand(phase, chest.X, chest.Y, OpenPhaseRule.ChestOpenSeconds + .1f);
            Assert.That(phase.Chests.IsOpen(0), Is.True);
            count = OpenMapRun.ChooseMarks(phase, chest.X, chest.Y, false, 0f, 0f, marks);
            for (int m = 0; m < count; m++)
                Assert.That(marks[m].Kind == OpenMapMarkKind.Chest && marks[m].Index == 0, Is.False, "An opened chest is no mark.");

            // The anvil marked second, captured, gives its place to the next nearest.
            OpenMapStart.Entry(phase.Map, out float ex, out float ey);
            OpenMapRun.ChooseMarks(phase, ex, ey, false, 0f, 0f, marks);
            int first = marks[1].Index;
            Stand(phase, phase.Anvils.XOf(first), phase.Anvils.YOf(first), OpenPhaseRule.AnvilChargeSeconds + .2f);
            Assert.That(phase.Anvils.IsCaptured(first), Is.True);
            count = OpenMapRun.ChooseMarks(phase, ex, ey, false, 0f, 0f, marks);
            Assert.That(marks[0].Kind, Is.EqualTo(OpenMapMarkKind.Stair));
            for (int m = 0; m < count; m++)
                Assert.That(marks[m].Kind == OpenMapMarkKind.Anvil && marks[m].Index == first, Is.False, "A captured anvil is no mark.");
            Assert.That(marks[1].Kind, Is.EqualTo(OpenMapMarkKind.Anvil));

            // Every anvil captured and every chest opened: the stair alone (with the Keeper while it stands).
            for (int i = 0; i < phase.Anvils.Count; i++)
                Stand(phase, phase.Anvils.XOf(i), phase.Anvils.YOf(i), OpenPhaseRule.AnvilChargeSeconds + .2f);
            for (int i = 0; i < phase.Chests.Count; i++)
                Stand(phase, phase.Chests.XOf(i), phase.Chests.YOf(i), OpenPhaseRule.ChestOpenSeconds + .1f);
            Assert.That(phase.Anvils.Captured, Is.EqualTo(phase.Anvils.Count));
            Assert.That(OpenMapRun.ChooseMarks(phase, ex, ey, false, 0f, 0f, marks), Is.EqualTo(1));
            Assert.That(OpenMapRun.ChooseMarks(phase, ex, ey, true, 1f, 2f, marks), Is.EqualTo(2));
            Assert.Throws<ArgumentException>(() => OpenMapRun.ChooseMarks(phase, ex, ey, false, 0f, 0f, new OpenMapMark[2]));
            Assert.Throws<ArgumentNullException>(() => OpenMapRun.ChooseMarks(null, ex, ey, false, 0f, 0f, marks));
            Assert.That(OpenMapRun.MaxMarks, Is.InRange(2, 4), "The design: at most 3 (2-4).");
        }
    }
}
