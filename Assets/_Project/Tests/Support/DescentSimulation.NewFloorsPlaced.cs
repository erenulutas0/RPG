using System;
using Cryptforge.Combat;

namespace Cryptforge.Tests
{
    // docs/71 section 5's B0, the placement lever (2026-12-09): the six-stage climb in the simulation only, behind
    // FoundryLevers.NewFloorsPlaced (off by default). Floors 1-3 are the court's as the run's chain gives them (the shipped
    // climb's, or a research chain's); floor 4 is the Choir of Gears and floor 5 the Ashen Observatory, each on its map
    // (FoundryFloor.Layout: docs/66 M0's sites) with its rule at its fitted numbers (BellRule's 2.0 s / 16 s / 12 u/s / 7 %,
    // AshTideRule's O1 numbers: DescentSimulation.NewFloors.cs, which now plays a floor's own FoundryFloor.Rule on any
    // floor) and the pilots' habits on it (NewFloorHabits); then the Final Swarm as the climb's floor 6.
    //
    // Floors 4 and 5 are the Gardens' pattern (floor 3 as the chain has it): its six rooms - three halls, the Forge, Thorn
    // Post's Cinder Bloom elite room, the gate - its horde's roles, no modifier, none of V0.1's surges or extra elites, the
    // gate held for the floor's clock to read 3:00 (FloorThreeGateSeconds, the Gardens'), at their own tiers (ClimbScaling
    // by the floor's number: health x2.744 / x3.8416, damage x2.524 / x3.534, the gate boss's growth x1.3225 / x1.5209). At
    // both gates the Forge Warden stands in for the floors' own bosses (docs/71 sections 2 and 3, not built): Myrr's wave
    // with the Warden in her place, its two Cinder Mites kept, at a share of its authored 300 fitted so the careful
    // pilot's fight with human hands sits in docs/40 9.6's 45-65 s (PlacedChoirWardenShare, PlacedObservatoryWardenShare;
    // docs/71 section 9), the rule's own blow and hammer (the Gardens' Warden stand-in's way, GloamWarden).
    //
    // The finale (docs/44 1.6: it moves to the new top) is Floor_FinalSwarm as authored - not climb-scaled, its own 1 /
    // 0.92 - by default; FoundryLevers.NewFloorsFinaleRaised re-reads it two floors higher (ClimbScaling.Raised: x1.96 on
    // its health and damage), the other of docs/71 section 5's two ways. Nothing here runs without the lever: the chain is
    // the run's own object and every shipped number stays what it was.
    internal static partial class DescentSimulation
    {
        // The climb's floors on the placement (docs/71 section 5).
        public const int PlacedChoirFloor = 4;
        public const int PlacedObservatoryFloor = 5;
        public const int PlacedFinaleFloor = 6;

        // The Warden stand-in's share of its authored 300 at floor 4's gate (times ClimbScaling's x2.744 and x1.3225) and
        // at floor 5's (x3.8416 and x1.520875): fitted on seeds 1-200 so the careful pilot's fight with human hands sits in
        // 45-65 s, at its middle (docs/71 section 9: careful P50 51.9 / 55.9 s at floor 4 and 53.8 / 58.9 s at floor 5,
        // the Vanguard / Ilya; swept 3.0-4.2 and 2.0-2.9, about +13 s and +19 s a unit of share). For scale: the Gardens'
        // stand-in, 5.102 at x2.254 (FloorThreeWardenShare), is 3.17 at floor 4's tiers and 1.97 at floor 5's for the
        // same health.
        public const float PlacedChoirWardenShare = 3.6f;
        public const float PlacedObservatoryWardenShare = 2.4f;

        internal sealed partial class FoundryLevers
        {
            // docs/71 B0: the six-stage climb (off by default). FoundryLevers.Floors still says how far a run goes: 6
            // reaches the finale.
            public bool NewFloorsPlaced;
            // The finale re-read at floor 6 (ClimbScaling.Raised, x1.96 on its authored health and damage); off, it keeps
            // its authored 1 / 0.92. Read only with the placement.
            public bool NewFloorsFinaleRaised;
            // Research only (the fit): the stand-in's share at floor 4's and floor 5's gate; 0 for the fitted constants.
            public float NewFloorsChoirShare;
            public float NewFloorsObservatoryShare;
            // Research only (the controls, docs/71 section 9): floors 4 and 5 on the court with no rule - the Gardens'
            // pattern at the same tiers, so the tiers' part is read apart from the maps' - or the two new floors swapped
            // (the Observatory at floor 4, the Choir at floor 5, each with its own floor's share).
            public bool NewFloorsOnCourt;
            public bool NewFloorsSwapped;
        }

        internal sealed partial class FoundryFloor
        {
            // The new floor's rule this floor plays (docs/66 M2's bell or ash; DescentSimulation.NewFloors.cs), None on the
            // court. Set on M2's floor 1 (NewFloorOf) and B0's floors 4 and 5 (NewFloorsPlacedOf).
            public NewFloor Rule;
        }

        // The run's chain with the new floors placed where the levers ask for it: the floor itself without the lever (the
        // same object); else copies of floor 1 down to floor 3, then floor 4 (the Choir), floor 5 (the Observatory) and the
        // finale as floor 6. The chain given must be the three-floor climb with the finale below floor 3.
        internal static FoundryFloor NewFloorsPlacedOf(FoundryFloor floor, FoundryLevers levers)
        {
            if (levers == null || !levers.NewFloorsPlaced || floor == null)
                return floor;
            if (levers.NewFloor != NewFloor.None)
                throw new NotSupportedException("M2's floor-1 lever (FoundryLevers.NewFloor) and B0's placement do not mix.");
            if (floor.FloorNumber != 1)
                throw new NotSupportedException("The placement reads the climb from floor 1.");
            FoundryFloor one = floor.Reshaped(floor.Rooms, floor.Kinds);
            FoundryFloor three = one;
            while (three.Next != null && !(three.FloorNumber == 3 && IsFinale(three.Next)))
            {
                three.Next = three.Next.Reshaped(three.Next.Rooms, three.Next.Kinds);
                three = three.Next;
            }
            if (three.FloorNumber != 3 || three.Next == null)
                throw new NotSupportedException("The placement needs the three-floor climb with the finale below floor 3.");
            float fourShare = levers.NewFloorsChoirShare > 0f ? levers.NewFloorsChoirShare : PlacedChoirWardenShare;
            float fiveShare = levers.NewFloorsObservatoryShare > 0f ? levers.NewFloorsObservatoryShare : PlacedObservatoryWardenShare;
            NewFloor fourRule = levers.NewFloorsOnCourt ? NewFloor.None : levers.NewFloorsSwapped ? NewFloor.Observatory : NewFloor.Choir;
            NewFloor fiveRule = levers.NewFloorsOnCourt ? NewFloor.None : levers.NewFloorsSwapped ? NewFloor.Choir : NewFloor.Observatory;
            FoundryFloor choir = Placed(three, fourRule, PlacedChoirFloor, fourShare);
            FoundryFloor observatory = Placed(three, fiveRule, PlacedObservatoryFloor, fiveShare);
            FoundryFloor finale = three.Next.Reshaped(three.Next.Rooms, three.Next.Kinds);
            finale.FloorNumber = PlacedFinaleFloor;
            if (levers.NewFloorsFinaleRaised)
            {
                int floors = PlacedFinaleFloor - FinaleFloor;
                finale.EnemyHealthMultiplier = ClimbScaling.Raised(finale.EnemyHealthMultiplier, floors);
                finale.EnemyDamageMultiplier = ClimbScaling.Raised(finale.EnemyDamageMultiplier, floors);
            }
            finale.Next = null;
            three.Next = choir;
            choir.Next = observatory;
            observatory.Next = finale;
            return one;
        }

        private static bool IsFinale(FoundryFloor floor) =>
            floor.Kinds != null && floor.Kinds.Length == 1 && floor.Kinds[0] == RoomKind.Swarm;

        // A new floor on the Gardens' pattern: floor 3's rooms with the Forge Warden at the gate in its boss's place (its
        // escort kept), on the floor's map and rule, at the floor's number (its tier), the Gardens' 3:00 hold, the
        // stand-in's share and the rule's own blow and hammer.
        private static FoundryFloor Placed(FoundryFloor three, NewFloor rule, int number, float share)
        {
            var rooms = new Enemy[three.Rooms.Length][][];
            for (int r = 0; r < rooms.Length; r++)
            {
                if (three.Rooms[r] == null)
                    continue;
                rooms[r] = new Enemy[three.Rooms[r].Length][];
                for (int w = 0; w < rooms[r].Length; w++)
                {
                    Enemy[] wave = (Enemy[])three.Rooms[r][w].Clone();
                    if (three.Kinds[r] == RoomKind.Boss && wave.Length > 0)
                        wave[0] = Warden;
                    rooms[r][w] = wave;
                }
            }
            FoundryFloor placed = three.Reshaped(rooms, three.Kinds);
            placed.Id = rule == NewFloor.Choir ? "floor_choir_of_gears"
                : rule == NewFloor.Observatory ? "floor_ashen_observatory"
                : three.Id + "_" + number;
            placed.FloorNumber = number;
            placed.Layout = LayoutOf(rule);
            placed.Rule = rule;
            placed.GateNotBeforeSeconds = FloorThreeGateSeconds;
            placed.GateHealthShare = share;
            placed.GateBlowScale = 0f;
            placed.GateWeaponScale = 0f;
            placed.Next = null;
            return placed;
        }
    }
}
