using System;
using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Progression.Achievements;

namespace Cryptforge.Tests
{
    // docs/73 task 50: the achievements from the simulation's record of a run (DescentSimulation.FoundryResult, one a floor
    // down NextFloor): AchievementRunFeed's second front-end, beside the telemetry's (AchievementTelemetry). The same feed
    // writes the engine's events from both, so a seed's record and its telemetry are counted alike.
    //
    // What a floor's result holds, and so what this front-end feeds: the floor entered and cleared, its active seconds, its
    // altars and chests as counts, its Forge room reached, its level-up cards in order, its pit's spills (each eruption's
    // kills read from the kills' list: an eruption fells in one frame), its burn kills at their seconds, the gate boss's
    // blows and slams on the hero, the boss felled (with the harm read), the finale's walk-out, the evolutions and a death.
    // The counts carry no moment within their floor: they are written at the floor's end, before the boss's fall, where the
    // telemetry has them too (boss_end is written as the boss's room closes, at the gate). A run the simulation stops at its
    // floor's limit never ended, as the telemetry's run_interrupted: no evolutions, no end.
    internal static class AchievementRecord
    {
        // Each floor's gate boss: the first enemy of its boss room (Data/Floors: Floor_EmberHalls, Floor_QuicksilverVaults,
        // Floor_GloamGardens; the new floors' for the six-stage climb). The simulation keeps a name, not an id.
        internal static readonly Dictionary<string, string> GateBosses = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { AchievementCatalogue.Foundry, AchievementCatalogue.Warden },
            { AchievementCatalogue.Vaults, "enemy_glass_regent" },
            { "floor_gloam_gardens", "enemy_rootmother_myrr" },
        };

        // What the telemetry cannot read today and the record can: the burn's kills (Ash to Ash). The same seed earns the same
        // achievements from both front-ends outside it; the telemetry never grants it. The gate boss's blows (The Unbroken
        // Watch, Never There) both read since boss_end carries boss_harm and boss_slam_hits (docs/76 section 3.1).
        internal static readonly HashSet<string> RecordOnly = new HashSet<string>(StringComparer.Ordinal)
        {
            "ach_ilya_ash_to_ash"
        };

        // The achievements of the shipped heroes (the Vanguard and Ilya) and of any hero whose every moment the record feeds;
        // the rest read hits, kills by weapon or cast, statuses, inputs or the Anvil, which the record does not keep. The gate's
        // Extract is fed too, but the pilots always descend: Double or Nothing, The Unpaid Debt and Keep Your Receipt are
        // never earned by them, so the table leaves them out.
        internal static readonly string[] Reads =
        {
            "ach_vanguard_first_shift", "ach_vanguard_hard_as_iron", "ach_vanguard_no_easy_debt", "ach_vanguard_the_unbroken_watch",
            "ach_ilya_ash_to_ash", "ach_ilya_no_fuel_wasted",
            "ach_first_footstep", "ach_a_better_bargain", "ach_hot_potato", "ach_open_for_business", "ach_what_could_go_wrong",
            "ach_no_more_waiting", "ach_upward_bound", "ach_one_more_page", "ach_a_quiet_bell", "ach_another_tomorrow",
            "ach_found_not_bought"
        };

        // The climb's floor ids by floor number: the authored chain from its first floor (the shipped climb's by default).
        internal static string[] ClimbFloors(DescentSimulation.FoundryFloor first = null)
        {
            var ids = new List<string>();
            for (DescentSimulation.FoundryFloor floor = first ?? DescentSimulation.FoundryFloorOne(); floor != null; floor = floor.Next)
                ids.Add(floor.Id);
            return ids.ToArray();
        }

        private static readonly string[] Shipped = ClimbFloors();

        // FoundryResult.Killer for a hero the pit's spill felled (the simulation's own harm name).
        private const string PitKiller = "pit";

        // FoundryResult.Killer for a hero a gate boss's slam felled: the Warden's, the Regent's or Myrr's, Nine's downbeat, the
        // Astronomer's sun spot.
        private static readonly HashSet<string> SlamKillers = new HashSet<string>(StringComparer.Ordinal)
        {
            DescentSimulation.WardenSlamHarm, DescentSimulation.NineDownbeatHarm, DescentSimulation.AstronomerSpotHarm
        };

        private static long Ms(double seconds) => (long)Math.Round(seconds * 1000);

        // One run's events into sink: its floors' results from first down NextFloor.
        internal static void Feed(DescentSimulation.FoundryResult first, string heroId, string runId, Action<AchievementEvent> sink,
            string[] floors = null)
        {
            floors = floors ?? Shipped;
            var feed = new AchievementRunFeed(runId, heroId, false, sink);
            var stacks = new Dictionary<string, int>(StringComparer.Ordinal);
            feed.Started(0);
            double alive = 0;
            DescentSimulation.FoundryResult last = first;
            for (DescentSimulation.FoundryResult floor = first; floor != null; floor = floor.NextFloor)
            {
                string id = floors[Math.Min(floors.Length - 1, Math.Max(0, floor.Floor - 1))];
                GateBosses.TryGetValue(id, out string boss);
                bool finale = floor.Floor >= DescentSimulation.FinaleFloor;
                long start = Ms(alive);
                feed.EnteredFloor(floor.Floor, id, start);
                // The burn's kills at their seconds (FoundryKill.At, the floor's clock), and the pit's by eruption.
                var pitKills = new List<int>();
                float pitAt = float.NaN;
                foreach (DescentSimulation.FoundryKill kill in floor.Kills)
                {
                    if (kill.By == DescentSimulation.FoundryKill.KilledByBurn)
                        feed.BurnKill(null, start + Ms(kill.At));
                    else if (kill.By == DescentSimulation.FoundryKill.KilledByPit)
                    {
                        if (pitKills.Count == 0 || kill.At != pitAt)
                            pitKills.Add(0);
                        pitKills[pitKills.Count - 1]++;
                        pitAt = kill.At;
                    }
                }
                alive += Math.Max(0f, floor.FloorSeconds);
                long end = Ms(alive);
                for (int i = 0; i < floor.AltarsTaken; i++)
                    feed.TookAltar(end);
                for (int i = 0; i < floor.ChestsOpened; i++)
                    feed.OpenedChest(end);
                for (int room = 0; room < floor.Kinds.Length; room++)
                {
                    if (floor.Kinds[room] == RoomKind.Forge && floor.RoomSeconds[room] >= 0f)
                        feed.UsedForge(end);
                }
                foreach (string pick in floor.Picks)
                {
                    stacks.TryGetValue(pick, out int n);
                    stacks[pick] = ++n;
                    feed.Picked(pick, n, end);
                }
                int eruptions = Math.Max(floor.Eruptions, pitKills.Count), burns = floor.EruptionsOnHero;
                // The spill that fells the hero is never logged: the run ends inside it (CombatSetup.OnHeroDied ends the run
                // as the hero's health runs out), before PitEruptionService.Erupted reaches the recorder. Its kills fall in
                // the hero's last frame.
                if (floor.Outcome == DescentSimulation.FoundryOutcome.Died && floor.Killer == PitKiller && burns > 0)
                {
                    if (pitKills.Count > 0 && pitAt == floor.FloorSeconds)
                        pitKills.RemoveAt(pitKills.Count - 1);
                    eruptions--;
                    burns--;
                }
                for (int i = 0; i < eruptions; i++)
                    feed.Erupted(i < pitKills.Count ? pitKills[i] : 0, i < burns, end);
                // The gate boss's own blows, where its fight closed - cleared, or the hero fell in it - as boss_end is written
                // then (a run stopped mid-fight at its floor's limit closes no boss room, run_interrupted).
                bool fightClosed = floor.Cleared || floor.Outcome == DescentSimulation.FoundryOutcome.Died;
                if (fightClosed && floor.TakenFromWarden + floor.TakenFromSlams > 0f)
                    feed.HurtByBoss(end);
                // The slam that fells the hero is never counted: the run ends inside its blow (CombatSetup.OnHeroDied, then
                // the telemetry's run_end closes the boss room), before WardenSlamService.Slammed reaches the recorder. Its
                // harm is counted: the hero's Damaged comes before its Died.
                int slamHits = floor.SlamHits;
                if (floor.Outcome == DescentSimulation.FoundryOutcome.Died && SlamKillers.Contains(floor.Killer) && slamHits > 0)
                    slamHits--;
                for (int i = 0; fightClosed && i < slamHits; i++)
                    feed.Slammed(boss, end);
                if (floor.Cleared && !finale)
                    feed.FelledBoss(boss, true, end);
                if (floor.Cleared && finale)
                    feed.WalkedOut(floor.SwarmSeconds, end);
                feed.Survived(alive, end);
                if (floor.Cleared)
                    feed.ClearedFloor(end);
                last = floor;
            }
            long at = Ms(alive);
            bool died = last.Outcome == DescentSimulation.FoundryOutcome.Died;
            if (!died && !(last.Cleared && last.Floor >= DescentSimulation.FinaleFloor))
                return;
            for (int i = 0; i < Math.Max(0, last.Evolutions); i++)
                feed.Evolved(at);
            feed.Ended(died, at);
        }
    }
}
