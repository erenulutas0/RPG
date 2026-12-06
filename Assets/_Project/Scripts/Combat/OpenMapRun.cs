using System;
using System.Collections.Generic;
using Cryptforge.Art;

namespace Cryptforge.Combat
{
    // One moment of the open phase the scene answers (EncounterController.OpenMapStepped): what its views draw and what the
    // run's telemetry logs as open_map_step (RunTelemetry.RecordOpenMap). The swap itself is OpenMapSwapped's, with its
    // account (BossSwap).
    public enum OpenMapMoment
    {
        // An anvil was captured (index: the anvil): a level-up's offer of cards.
        Anvil = 0,
        // A chest opened (index: the chest in OpenPhase.Chests): ChestSpawner pays it by its order.
        Chest = 1,
        // A crate broke (index: the crate) and the secret opened (index 0): their drops lie on the ground.
        Crate = 2,
        Secret = 3,
        // The hall-wave challenge (W): its wave walked on round the ring, fell (index: the reward chest, -1 for a card) or
        // was withdrawn by the Bell, unrewarded.
        ChallengeStarted = 4,
        ChallengeCleared = 5,
        ChallengeWithdrew = 6,
        // The Keeper walked on (index: the stop of its loop), fell (the key: the stair opens) or left at the Bell.
        KeeperArrived = 7,
        KeeperFell = 8,
        KeeperWithdrew = 9,
        // The Bell rang (the swarm rises, the stair opens for everyone); the stair opened (index 1 by the key, 0 the Bell).
        Bell = 10,
        StairOpened = 11
    }

    // What an edge mark points at (OpenMapRun.ChooseMarks).
    public enum OpenMapMarkKind
    {
        Stair = 0,
        Keeper = 1,
        Anvil = 2,
        Chest = 3
    }

    // One edge mark: its kind, the anvil's or the chest's index (-1 for the stair and the Keeper) and the floor point it
    // points at.
    public readonly struct OpenMapMark
    {
        public readonly OpenMapMarkKind Kind;
        public readonly int Index;
        public readonly float X;
        public readonly float Y;

        public OpenMapMark(OpenMapMarkKind kind, int index, float x, float y)
        {
            Kind = kind;
            Index = index;
            X = x;
            Y = y;
        }
    }

    // docs/65 step B4b: the scene's pure readings of the open phase, so CombatChecks holds them - which rooms the floor
    // plays after the stair, which hall wave the challenge fields, a horde enemy's leash with B4a's guard, and the edge
    // marks. The design is docs/research/2026-12-05_acik_harita_tasarim_temelleri_TR.md (C: "at most 3 edge marks (2-4),
    // the stair first, then the chosen objective, then a near chance"; "the stair's light and its arrow are seen from the
    // start"). Pure: no UnityEngine; every walk through the open map's integer fields.
    public static class OpenMapRun
    {
        // ---- The rooms after the stair (docs/65 6.1) ----------------------------------------------------------------

        // The floor's rooms the swap plays, in OpenPhaseRule.RoomAfter's order (the Forge, the elite room, the boss's): the
        // floor's first room of each kind but the boss's, which is its last (the gate's room). kinds is the floor as today's
        // foundry plays it (EncounterController.FoundryRooms: its extra elites before the gate), so each index is the room's
        // place on today's floor 1 - the place that gives it its district (SiteAfterSwap), its chest (ChestRule by that
        // index) and the horde's state (HallsBefore) as shipped: docs/65 7.6, the court's own first elite room as today's
        // floor 1 plays it. Their indices into kinds go to output; the count back. A kind the floor lacks is skipped (a floor
        // without a forge goes straight to its elite room or its boss). The scene and the simulation both call it.
        public static int RoomsAfterSwap(IReadOnlyList<RoomKind> kinds, int[] output)
        {
            if (kinds == null)
                throw new ArgumentNullException(nameof(kinds));
            if (output == null || output.Length < OpenPhaseRule.RoomsAfterCount)
                throw new ArgumentException("The output holds every room after the swap.", nameof(output));
            int count = 0;
            for (int r = 0; r < OpenPhaseRule.RoomsAfterCount; r++)
            {
                RoomKind wanted = OpenPhaseRule.RoomAfter(r);
                int found = -1;
                for (int i = 0; i < kinds.Count; i++)
                {
                    if (kinds[i] != wanted)
                        continue;
                    found = i;
                    if (wanted != RoomKind.Boss)
                        break;
                }
                if (found >= 0)
                    output[count++] = found;
            }
            return count;
        }

        // The halls (combat and elite rooms) standing before index on a floor of these kinds: as today's foundry plays it
        // (RoomsAfterSwap's indices), the halls a room after the swap stands behind on the shipped floor - its order among the
        // halls (its district, SiteAfterSwap) and the horde's halls cleared when it plays (HordeRule.StateFor: the Captain's
        // post behind three halls, so Pressure, as shipped). The scene and the simulation both call it after the swap.
        public static int HallsBefore(IReadOnlyList<RoomKind> kinds, int index)
        {
            if (kinds == null)
                throw new ArgumentNullException(nameof(kinds));
            if (index < 0 || index > kinds.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            int halls = 0;
            for (int i = 0; i < index; i++)
                if (IsHall(kinds[i]))
                    halls++;
            return halls;
        }

        // Where a room after the swap opens on the court (EncounterController.TryRoomSite's rule on today's floor): a combat
        // or elite room behind at least one hall opens at the district of its order among the halls, after hallsBefore (the
        // halls the run's earlier floors opened: 0 on floor 1) - floor 1's Captain's post at its shipped district, the third
        // after the first hall's (FoundryMap.RoomSite). False for any other room, which opens where the hero stands. index is
        // the room's place on today's floor (RoomsAfterSwap).
        public static bool SiteAfterSwap(IReadOnlyList<RoomKind> kinds, int index, int hallsBefore, out float x, out float y) =>
            SiteAfterSwap(kinds, index, hallsBefore, FoundryMap.Court, out x, out y);

        // The same on the floor's sites (docs/66 M0, IFloorSites.RoomSite): the scene and the simulation pass the sites of
        // the floor in play after the swap, the court's. False too on sites without a district.
        public static bool SiteAfterSwap(IReadOnlyList<RoomKind> kinds, int index, int hallsBefore, IFloorSites sites,
            out float x, out float y)
        {
            x = y = 0f;
            if (kinds == null)
                throw new ArgumentNullException(nameof(kinds));
            if (sites == null)
                throw new ArgumentNullException(nameof(sites));
            if (index < 0 || index >= kinds.Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (!IsHall(kinds[index]))
                return false;
            int ordinal = HallsBefore(kinds, index);
            if (ordinal == 0 || sites.RoomSiteCount == 0)
                return false;
            sites.RoomSite(hallsBefore, ordinal, out x, out y);
            return true;
        }

        private static bool IsHall(RoomKind kind) => kind == RoomKind.Combat || kind == RoomKind.Elite;

        // The room whose wave the challenge fields: the floor's hall-th combat room (0 the first), -1 when it has fewer.
        public static int ChallengeRoom(IReadOnlyList<RoomKind> kinds, int hall = OpenPhaseRule.ChallengeHall)
        {
            if (kinds == null)
                throw new ArgumentNullException(nameof(kinds));
            if (hall < 0)
                throw new ArgumentOutOfRangeException(nameof(hall));
            for (int i = 0, seen = 0; i < kinds.Count; i++)
            {
                if (kinds[i] != RoomKind.Combat)
                    continue;
                if (seen == hall)
                    return i;
                seen++;
            }
            return -1;
        }

        // The room of a kind the Keeper's pack comes from: the floor's first elite room, -1 for none.
        public static int FirstOf(IReadOnlyList<RoomKind> kinds, RoomKind kind)
        {
            if (kinds == null)
                throw new ArgumentNullException(nameof(kinds));
            for (int i = 0; i < kinds.Count; i++)
                if (kinds[i] == kind)
                    return i;
            return -1;
        }

        // ---- The horde's leash (docs/65 3.4, B4a's guard kept with B3's spawns) --------------------------------------

        // One frame of a horde enemy's leash, its walk to the hero in field cost (OpenMapNav.PathCost; Unreached: cut off).
        // Within OpenMapNav.LeashUnits, or nearer than it has ever been - an enemy walking in from a far mouth that B3's
        // ring offered when nothing nearer stood off the screen (OpenSpawns.Fill's last tier) - its seconds start again;
        // otherwise they run on. True once they reach OpenMapNav.LeashSeconds: the enemy leaves the floor unpaid and the
        // director fills its place. nearest starts at Unreached for a new body.
        // docs/66 M1: where the leash runs - on every floor played on an open map, by that map's own walk (its OpenMapNav):
        // docs/65's open phase on the owner's layouts, and a floor on a map's own sites (the Choir of Gears, the Ashen
        // Observatory, development/new-floor.txt) through all its rooms; never on the court (FoundryMap: IFloorMap.Leashed
        // is false there) nor on a hall's rhombus (no map). The nav to leash by, or null where no leash runs.
        public static OpenMapNav LeashNav(IFloorMap map) => map is OpenMap open ? open.Nav : null;

        public static bool StepLeash(int walk, ref int nearest, ref float seconds, float deltaTime)
        {
            if (float.IsNaN(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            const int leash = (int)(OpenMapNav.LeashUnits * OpenMapField.Unit);
            if (walk <= leash || walk < nearest)
            {
                nearest = walk;
                seconds = 0f;
                return false;
            }
            seconds += deltaTime;
            return seconds >= OpenMapNav.LeashSeconds;
        }

        // ---- The edge marks (the design's section C) ----------------------------------------------------------------

        // At most this many at once (the design: 3, 2-4).
        public const int MaxMarks = 3;
        // A near chance: an anvil or a chest this close on foot (units of walk). Farther, the third mark stays empty, so the
        // phone's edge is no standing row of icons (the design's reference: "do not turn the phone's edge into a row of
        // icons"). Not in the design: a lever for the owner's walk (the screen's height, 25-30 units, a little less).
        public const float NearChanceUnits = 24f;

        // The edge marks for a hero at (heroX, heroY), in their order (the view draws an arrow for those off the screen):
        // 1. the stair, always - its light and its arrow are seen from the start, sealed or open;
        // 2. the chosen objective: the Keeper while it stands (keeperX, keeperY: its Captain), else the nearest anvil not
        //    yet captured, by walk;
        // 3. a near chance: the nearest shut chest or uncaptured anvil not already marked, within NearChanceUnits on foot.
        // Ties go to the earlier anvil, anvils before chests. A target the hero's field does not reach is no mark. Returns
        // the count (at most MaxMarks); nothing allocates.
        public static int ChooseMarks(OpenPhase phase, float heroX, float heroY, bool keeperStands, float keeperX,
            float keeperY, OpenMapMark[] marks)
        {
            if (phase == null)
                throw new ArgumentNullException(nameof(phase));
            if (marks == null || marks.Length < MaxMarks)
                throw new ArgumentException("The marks hold MaxMarks.", nameof(marks));
            OpenMapNav nav = phase.Map.Nav;
            int count = 0;
            marks[count++] = new OpenMapMark(OpenMapMarkKind.Stair, -1, phase.StairX, phase.StairY);

            AnvilField anvils = phase.Anvils;
            int chosenAnvil = -1;
            if (keeperStands)
                marks[count++] = new OpenMapMark(OpenMapMarkKind.Keeper, -1, keeperX, keeperY);
            else
            {
                chosenAnvil = NearestAnvil(nav, anvils, heroX, heroY, -1, out _);
                if (chosenAnvil >= 0)
                    marks[count++] = new OpenMapMark(OpenMapMarkKind.Anvil, chosenAnvil, anvils.XOf(chosenAnvil),
                        anvils.YOf(chosenAnvil));
            }

            int nearAnvil = NearestAnvil(nav, anvils, heroX, heroY, chosenAnvil, out int anvilWalk);
            int nearChest = NearestChest(nav, phase.Chests, heroX, heroY, out int chestWalk);
            const int reach = (int)(NearChanceUnits * OpenMapField.Unit);
            bool chest = nearChest >= 0 && chestWalk <= reach && (nearAnvil < 0 || chestWalk < anvilWalk);
            if (chest)
                marks[count++] = new OpenMapMark(OpenMapMarkKind.Chest, nearChest, phase.Chests.XOf(nearChest),
                    phase.Chests.YOf(nearChest));
            else if (nearAnvil >= 0 && anvilWalk <= reach)
                marks[count++] = new OpenMapMark(OpenMapMarkKind.Anvil, nearAnvil, anvils.XOf(nearAnvil), anvils.YOf(nearAnvil));
            return count;
        }

        // The uncaptured anvil nearest the hero on foot (but skip), -1 for none reached; its walk in field cost.
        private static int NearestAnvil(OpenMapNav nav, AnvilField anvils, float heroX, float heroY, int skip, out int walk)
        {
            int best = -1;
            walk = OpenMapField.Unreached;
            for (int i = 0; i < anvils.Count; i++)
            {
                if (i == skip || anvils.IsCaptured(i))
                    continue;
                int cost = nav.PathCost(anvils.XOf(i), anvils.YOf(i), heroX, heroY);
                if (cost < walk)
                {
                    walk = cost;
                    best = i;
                }
            }
            return best;
        }

        // The shut chest nearest the hero on foot, -1 for none reached; its walk in field cost.
        private static int NearestChest(OpenMapNav nav, ChestField chests, float heroX, float heroY, out int walk)
        {
            int best = -1;
            walk = OpenMapField.Unreached;
            for (int i = 0; i < chests.Count; i++)
            {
                if (chests.IsOpen(i))
                    continue;
                int cost = nav.PathCost(chests.XOf(i), chests.YOf(i), heroX, heroY);
                if (cost < walk)
                {
                    walk = cost;
                    best = i;
                }
            }
            return best;
        }
    }
}
