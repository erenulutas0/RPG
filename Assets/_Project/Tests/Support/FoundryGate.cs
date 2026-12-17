using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Cryptforge.Combat;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/41 step 5's acceptance - "the whole V0.1 gate read from one report" - as the first section of the batch report:
    // docs/40 section 17.5's 4-6 min floor, uptime >= 75 %, three weapons with distinct roles, one synergy, a 45-60 s
    // Warden, Extract available and an acceptable frame time on the device, with docs/41 steps 1-4's own acceptance lines
    // beside them, one row a criterion: its target, what the foundry simulation measured over the batch, what the Editor's
    // own measurement measured where a file of it exists, a status and the basis of the status.
    //
    // V0.1 is one character, the Vanguard (docs/27 decision 12), so a row's status reads the Vanguard's batch; Ilya's
    // numbers stand beside it and the basis says where Ilya's, or an Editor file of the simulated floor, read otherwise.
    // Nothing here is estimated: a criterion nothing measures is "not measured" with what would measure it, and a number
    // the plan asks for without a target (docs/41 step 4's "reported, not targeted") is "reported". Pure: the batch report
    // (Tools/CombatChecks/FoundryBatchReport.cs) reads the Editor's files and the floor's asset and hands them in.
    internal static class FoundryGate
    {
        public const string Met = "met";
        public const string NotMet = "not met";
        public const string NotMeasured = "not measured";
        public const string Reported = "reported";
        public static readonly string[] Statuses = { Met, NotMet, NotMeasured, Reported };

        public const string V01HeroId = "hero_vanguard";

        // docs/41 steps 2 and 4, docs/40 sections 9.6 and 17.5.
        public const float FloorLow = 240f;
        public const float FloorHigh = 360f;
        public const float UptimeTarget = .75f;
        public const float FirstCombatSeconds = 10f;
        public const float WardenLow = 45f;
        public const float WardenHigh = 65f;
        public const float WardenFastSeconds = 5f;
        // "Near zero": at most this share of the felled fights.
        public const double WardenFastShare = .01;
        // docs/40 section 9.3: a meaningful synergy in 80 % of runs - by minute 10 there, by the floor's end here.
        public const double SynergyShare = .8;
        // A weapon's lead on another under this share of the other's figure is read as a tie (proposed).
        public const double RoleMargin = .1;
        // docs/41 step 1's frame time on the S23: the chosen crowd read as the owner's 30-40 alive (HordeRule, 2026-10-26);
        // p95 at most 20 ms, so at most a twentieth of the crowd's frames past 20 ms (FrameTimeProbe counts them); no frame
        // past 35 ms in a fight; and garbage a frame flat, read as the later half of the crowd's windows within a quarter,
        // or 0.1 KB, of the earlier (proposed).
        public const int DeviceCrowd = 30;
        public const float DeviceLongMs = 35f;
        public const double DeviceSlowShare = .05;
        public const double GarbageFlatShare = .25;
        public const double GarbageFlatKb = .1;

        // The criteria, in the table's order; a row's name is its key.
        public const string FloorTime = "Floor time (the autopilot)";
        public const string GateWait = "Time waiting for the gate";
        public const string OwnersFloor = "Floor time (the owner's play)";
        public const string CombatUptime = "Combat uptime";
        public const string EngagedUptime = "Engaged uptime";
        public const string FirstCombat = "First combat";
        public const string WeaponRoles = "Three weapons with distinct roles";
        public const string Synergy = "One synergy";
        public const string WardenFight = "Warden fight";
        public const string WardenFast = "Warden felled within 5 s";
        public const string WardenCost = "The hero's health at the Warden";
        public const string Clears = "Clears and deaths";
        public const string Overrun = "Clock at clear and the overrun";
        public const string Extract = "Extract available";
        public const string DeviceFrames = "Frame time on the device";

        public static readonly string[] Criteria =
        {
            FloorTime, GateWait, OwnersFloor, CombatUptime, EngagedUptime, FirstCombat, WeaponRoles, Synergy, WardenFight,
            WardenFast, WardenCost, Clears, Overrun, Extract, DeviceFrames
        };

        internal sealed class Row
        {
            public string Criterion;
            public string Target;
            public string Simulation;
            public string Editor;
            public string Status;
            public string Basis;
        }

        // One Editor measurement as the gate reads it: HordePacingMeasurement's file - its name, the hero and the weapon it
        // started with (null for the hero's own), why its floor is not the simulated one (null when it is) - and its seeds.
        internal sealed class EditorFile
        {
            public string Source;
            public string HeroId;
            public string WeaponId;
            public string OtherFloor;
            public List<EditorSeed> Seeds = new List<EditorSeed>();
        }

        internal sealed class EditorSeed
        {
            public int Seed;
            public bool Cleared;
            // floor_s, uptime, engaged, boss_s (the Warden's fight) and clock (the floor's clock at the end).
            public float Floor;
            public float Uptime = float.NaN;
            public float Engaged = float.NaN;
            public float Boss = float.NaN;
            public float Clock = float.NaN;
            // The room the run ended in, from the rooms column; 0 where it names none.
            public int LastRoom;
            // From the seed's own telemetry, where it was kept for this file's run: evolutions taken, and the gate's
            // hold (room_complete's gate_hold_sec, which telemetry before 2026-11-03 never wrote); -1 and NaN where not.
            public int Evolutions = -1;
            public float GateWait = float.NaN;
        }

        // The Editor perf probe's summary (Tests/PlayMode/PerfProbe.cs): its file, its header (when, which Editor, which
        // machine) and each window it measured.
        internal sealed class EditorFrames
        {
            public string Source;
            public string Machine;
            public List<FrameWindow> Windows = new List<FrameWindow>();
        }

        internal sealed class FrameWindow
        {
            public string Name;
            public int Frames;
            public float AliveMax = float.NaN;
            public float P95 = float.NaN;
            public float Max = float.NaN;
            public int Over16 = -1;
            public int Over33 = -1;
        }

        // The phone's evidence, pulled by Tools/Device/Pull-DeviceEvidence.ps1 into TestResults/device-*/ and read by the
        // batch report: the pulls read, the phone, the APK the runs and frames are read on (the installed one at the newest
        // pull: its SHA-256 and install time, null where the pull could not read them), the development flags on the phone
        // at the pull, the owner's floors on that APK and the runs left out of them, and the logcat's frame windows.
        internal sealed class DeviceEvidence
        {
            public string Source;
            public string Model;
            public string ApkSha256;
            public DateTime? InstalledUtc;
            public List<string> Flags = new List<string>();
            public List<DeviceFloor> Floors = new List<DeviceFloor>();
            public int Runs;
            // Begun before the install (another APK); the density probe's (horde-probe.txt: its hero's maximum health past a
            // million); a floor the run never finished (the app closed, the run still on at the pull, or its lines rotated
            // away on the phone).
            public int EarlierRuns;
            public int ProbeRuns;
            // Begun on a deeper map (the map choice, run_start's start_floor 2 or 3): left out of the floors.
            public int DeeperStartRuns;
            // Worn gear (run_start's gear_power, docs/54 section 12): left out of the floors, which the ungeared simulation
            // is read against.
            public int GearedRuns;
            // Played on a difficulty tier above Forged (run_start's tier, docs/54 section 21): left out of the floors, which
            // the simulation's Forged runs are read against.
            public int TieredRuns;
            public int UnfinishedFloors;
            // docs/75 section 13 (development/resume.txt): the owner's runs killed below a gate and resumed in a later launch,
            // each read as one run (DevicePull.Runs), and their resumes.
            public int ResumedRuns;
            public int Resumes;
            // FrameTimeProbe's [Perf] windows and RenderStatsProbe's [RenderStats] ones, in time order, on that APK; the
            // frames past 35 ms the [Perf] lines name one by one; the windows the log held from before the install.
            public string FrameSource;
            public List<DeviceWindow> Windows = new List<DeviceWindow>();
            public List<DeviceWindow> RenderWindows = new List<DeviceWindow>();
            public List<DeviceFrame> LongFrames = new List<DeviceFrame>();
            public int EarlierWindows;
            // The owner's whole Descents (run_end victory): the run's own active_sec.
            public List<DeviceDescent> Descents = new List<DeviceDescent>();
            // FrameTimeProbe's [Perf] ground projection lines: the load's pre-warm (expected, left out), and the one-time work
            // a floor sprite's first ramp overlap did without one (the stall the pre-warm removes), with its frame.
            public int GroundLoad;
            public List<DeviceFrame> RampWork = new List<DeviceFrame>();
            // Whether the log's times could be set against the telemetry's (both the phone's clock).
            public bool Placed;
            // docs/57 section 5.3's skills telemetry (schema 2) of the owner's runs on that APK, by hero and slot; empty
            // when no run of schema 2 was read, and then the report writes nothing of it.
            public List<DeviceSkill> Skills = new List<DeviceSkill>();
        }

        // One hero's skill slot over the owner's schema 2 runs on the APK (DevicePull): the ability id run_start named (null
        // for a slot only ever shown locked), the runs that carried it and their active seconds, its uses, the taps the HUD
        // refused (cooling, held, locked, planted), the uses that found nothing in reach, and the drags begun on its button
        // (those with no other finger on the stick: the player's one thumb meant to steer).
        internal sealed class DeviceSkill
        {
            public string HeroId;
            public int Slot;
            public string AbilityId;
            public int Runs;
            public float Seconds;
            public int Uses;
            // The uses of the runs whose active seconds are known (a run_end or run_interrupted): the rate's numerator, so a
            // run killed mid-play (no closing line) does not count its uses against no time.
            public int TimedUses;
            public int Cooling;
            public int Held;
            public int Locked;
            public int Planted;
            public int Wasted;
            public int Drags;
            public int DragsOneThumb;
        }

        // A floor of one of the owner's runs: cleared, or the one it died on; its active seconds, floor_complete's
        // active_sec or run_end's less the floors before it.
        internal sealed class DeviceFloor
        {
            public string HeroId;
            public int Floor;
            public bool Cleared;
            public float Seconds;
            // A swarm room's floor (the finale, floor 3); the floor a run died on: run_end's cause (killed_by:pit_eruption...).
            public bool Finale;
            public string Cause;
        }

        // One of the owner's whole Descents: its floors cleared and run_end's active_sec.
        internal sealed class DeviceDescent
        {
            public string HeroId;
            public int Floors;
            public float Seconds;
        }

        // A probe's window of about 5 s. [Perf]: frames, p95 and max, frames past 20 and 35 ms, the managed allocation
        // (KB). [RenderStats]: p95 and max, garbage a frame (bytes), GPU ms and draw calls, per-frame averages. Play: the
        // time scale 1 inside a run past its opening (its load and first wave); Alive: the most enemies the telemetry's
        // horde_sample (horde and node waves) or a [Perf] wave line counted in it, -1 when none did.
        internal sealed class DeviceWindow
        {
            public int Frames;
            public float P95 = float.NaN;
            public float Max = float.NaN;
            public int Over20 = -1;
            public int Over35 = -1;
            public float AllocatedKb = float.NaN;
            public float GarbageBytes = float.NaN;
            public float GpuMs = float.NaN;
            public float DrawCalls = float.NaN;
            public bool Play;
            public int Alive = -1;
            // In play in the finale's swarm, which writes no horde_sample.
            public bool Finale;
        }

        // A frame past 35 ms a [Perf] line names: a long frame, or the frame a wave entered on; Ramp, the frame a ground
        // projection line says did its one-time work at a ramp.
        internal sealed class DeviceFrame
        {
            public float Ms;
            public bool Wave;
            public bool Ramp;
            public bool Play;
            public int Alive = -1;
        }

        internal sealed class Evidence
        {
            public List<EditorFile> Files = new List<EditorFile>();
            public EditorFrames Frames;
            // Floor 1's asset as read: its name, and the asset of the floor it leads to (null when it leads nowhere).
            // FloorRead is false when nothing read it.
            public bool FloorRead;
            public string FloorAsset;
            public string NextFloor;
            // Null when no pull of the phone's was read.
            public DeviceEvidence Device;

            public EditorFile HeroFile(string heroId) => Files.FirstOrDefault(f => f.HeroId == heroId && f.WeaponId == null);

            public EditorFile WeaponFile(string weaponId) => Files.FirstOrDefault(f => f.WeaponId == weaponId);
        }

        // ---------------------------------------------------------------------------------------------------------
        // The rows
        // ---------------------------------------------------------------------------------------------------------

        // heroes: each hero's batch on the shipped floor, the Vanguard's among them; weapons: the Vanguard started with each
        // weapon (FoundryBatch.RunWeapons), empty where they were not run.
        public static List<Row> Rows(IReadOnlyList<FoundryBatch.Batch> heroes, IReadOnlyList<FoundryBatch.Batch> weapons,
            Evidence evidence)
        {
            if (heroes == null || heroes.Count == 0)
                throw new ArgumentException("The gate reads at least one hero's batch.", nameof(heroes));
            evidence = evidence ?? new Evidence();
            weapons = weapons ?? new FoundryBatch.Batch[0];
            FoundryBatch.Batch v01 = heroes.FirstOrDefault(b => b.Hero.Id == V01HeroId) ?? heroes[0];
            var gate = new Reading { Heroes = heroes, V01 = v01, Evidence = evidence };
            string gateClock = Clock(v01.Levers.GateNotBeforeSeconds);
            string overrun = F(HordeClock.TargetSeconds);

            return new List<Row>
            {
                PerHero(gate, FloorTime, $"P50 {F(FloorLow)}-{F(FloorHigh)} s (4-6 min), over every run",
                    "Active seconds from the floor's first frame to the gate held or a death (docs/41 step 2, docs/40 section 9.6): a death ends a floor early, so the P50 of every run falls with the deaths. A clear's floor counts the wait for the gate (the next row).",
                    b => Band(b.Runs.Select(r => r.FloorSeconds), FloorLow, FloorHigh, $"s, clears' P50 {F(Median(b.Cleared.Select(r => r.FloorSeconds)))} s"),
                    e => BandEditor(e.Seeds.Select(s => s.Floor), FloorLow, FloorHigh,
                        $"s ({Many(e.Seeds.Count, "seed")}), clears' {F(Median(e.Seeds.Where(s => s.Cleared).Select(s => s.Floor)))} s"),
                    note: b => ClearsNote(b, Median(b.Runs.Select(r => r.FloorSeconds)), Median(b.Cleared.Select(r => r.FloorSeconds)),
                        p50 => p50 >= FloorLow && p50 <= FloorHigh, "0", " s")),
                PerHero(gate, GateWait, $"none set: the gate opens at the floor's {gateClock} (FloorDefinition's foundry gate time), a part of the 4-6 min",
                    $"The cleared room before the gate holds, the horde still on, until the floor's clock reads {gateClock} (docs/41's 2026-11-02 status); the floor's time counts the wait.",
                    b => (WaitText(b), (bool?)null),
                    e => (EditorWaitText(e), null), Reported),
                OwnersRow(gate),
                PerHero(gate, CombatUptime, $">= {F(UptimeTarget, "0.00")} of active time with an enemy alive (docs/41 step 2), over every run",
                    "HordePacingMeasurement's uptime and the simulation's: with the horde on, some enemy stands nearly always, so it says little about fighting.",
                    b => AtLeast(b.Runs.Select(r => r.Uptime), b.Cleared.Select(r => r.Uptime), UptimeTarget),
                    e => AtLeastEditor(e.Seeds.Select(s => s.Uptime), e.Seeds.Where(s => s.Cleared).Select(s => s.Uptime), UptimeTarget),
                    note: b => ClearsNote(b, Median(b.Runs.Select(r => r.Uptime)), Median(b.Cleared.Select(r => r.Uptime)),
                        p50 => p50 >= UptimeTarget, "0.00")),
                PerHero(gate, EngagedUptime, $">= {F(UptimeTarget, "0.00")} over every run (proposed: a strike of any weapon held landed, or a hit taken, in the last {F(DescentSimulation.EngagedSeconds, "0.0")} s - docs/40 section 8.4's attack and target-finding uptime, section 9.6's attack uptime)",
                    "The lead's stricter reading of docs/41 step 2's uptime, the one its 2026-11-02 status lists as open. Until 2026-11-11 it read an enemy within the first weapon's reach and a unit: that read how long the horde, which falls to a strike or two, stood near the hero rather than whether the hero fought, and it moved with the Sword's reach line (docs/41's status of that day). The Editor's engaged_strike column is the same rule; a pacing file written before it has none. A run that dies early fought most of its short floor, so the clears' P50 stands beside.",
                    b => AtLeast(b.Runs.Select(r => r.Engaged), b.Cleared.Select(r => r.Engaged), UptimeTarget),
                    e => e.Seeds.Any(s => !float.IsNaN(s.Engaged))
                        ? AtLeastEditor(e.Seeds.Select(s => s.Engaged), e.Seeds.Where(s => s.Cleared).Select(s => s.Engaged), UptimeTarget)
                        : ("not in this file (written before 2026-11-11's rule)", (bool?)null),
                    note: b => ClearsNote(b, Median(b.Runs.Select(r => r.Engaged)), Median(b.Cleared.Select(r => r.Engaged)),
                        p50 => p50 >= UptimeTarget, "0.00")),
                PerHero(gate, FirstCombat, $"<= {F(FirstCombatSeconds)} s (docs/41 step 2, docs/40 section 9.6), read as the P90",
                    "The hero's first landed strike, in active seconds; a run that never struck counts as its whole floor.",
                    b =>
                    {
                        double p90 = Percentile(b.Runs.Select(r => r.FirstCombatSeconds), 90);
                        return ($"P50 {F(Median(b.Runs.Select(r => r.FirstCombatSeconds)), "0.0")} s, P90 {F(p90, "0.0")} s",
                            double.IsNaN(p90) ? (bool?)null : p90 <= FirstCombatSeconds);
                    },
                    e => ("not in the pacing file", null)),
                Roles(weapons, evidence),
                SynergyRow(gate),
                PerHero(gate, WardenFight, $"P50 {F(WardenLow)}-{F(WardenHigh)} s of the felled fights (docs/41 step 4; docs/40 section 17.5: about 45-60)",
                    "From walking out of the gate to falling, the 2.6 s reveal included.",
                    b => Band(Felled(b).Select(r => r.BossSeconds), WardenLow, WardenHigh, $"s ({Felled(b).Length} felled)"),
                    e => BandEditor(e.Seeds.Where(s => s.Cleared).Select(s => s.Boss), WardenLow, WardenHigh,
                        $"s ({e.Seeds.Count(s => s.Cleared && !float.IsNaN(s.Boss))} felled)")),
                PerHero(gate, WardenFast, $"near 0 (read as at most {F(WardenFastShare * 100)} % of the felled fights)",
                    "docs/41 step 4 and docs/40 section 9.6: a boss dead in 5 s near zero in the normal cohort.",
                    b =>
                    {
                        DescentSimulation.FoundryResult[] felled = Felled(b);
                        int fast = felled.Count(r => r.BossSeconds <= WardenFastSeconds);
                        return ($"{fast} of {felled.Length}", felled.Length == 0 ? (bool?)null : fast <= felled.Length * WardenFastShare);
                    },
                    e =>
                    {
                        EditorSeed[] felled = e.Seeds.Where(s => s.Cleared && !float.IsNaN(s.Boss)).ToArray();
                        int fast = felled.Count(s => s.Boss <= WardenFastSeconds);
                        return ($"{fast} of {felled.Length}", felled.Length == 0 ? (bool?)null : fast <= felled.Length * WardenFastShare);
                    }),
                PerHero(gate, WardenCost, "reported, not targeted (docs/41 step 4; the owner's cost was 6-11 health before V0.1)",
                    "The autopilot's, mean over the runs that reached the Warden; the owner's own cost is not measured: boss_start and boss_end hero_hp in the owner's telemetry on a current APK would measure it.",
                    b => (CostText(b), null),
                    e => ("the pacing file keeps no cost", null), Reported),
                PerHero(gate, Clears, "none set (docs/41's 2026-11-02 status lists the Vanguard's deaths as open against the gate)",
                    "Where: the kind of room the hero died in, the walk to it included, and apart the wait for the gate in the cleared room before it and the exit after the Warden (an Editor file of another floor: its room numbers).",
                    b => (ClearsText(b), null),
                    e => (EditorClearsText(e, e.OtherFloor == null ? v01.Runs.FirstOrDefault()?.Kinds : null), null), Reported),
                PerHero(gate, Overrun, $"none set: the owner's call how many clears may end past the overrun at {overrun} s (docs/41's 2026-11-03 status)",
                    "The floor's clock as the Warden fell (HordeClock); past the overrun the horde hardens.",
                    b => (OverrunText(b.Cleared.Select(r => r.Clock).ToArray()), null),
                    e => (OverrunText(e.Seeds.Where(s => s.Cleared && !float.IsNaN(s.Clock)).Select(s => s.Clock).ToArray()), null),
                    Reported),
                ExtractRow(gate),
                FramesRow(evidence)
            };
        }

        // The batches and files a row reads, and the hero whose batch decides it.
        private sealed class Reading
        {
            public IReadOnlyList<FoundryBatch.Batch> Heroes;
            public FoundryBatch.Batch V01;
            public Evidence Evidence;
        }

        // A row read on every hero's batch and Editor file. Its status is the V0.1 hero's simulation (a fixed one for a
        // reported row); its basis adds where another hero, or the V0.1 hero's Editor file of the simulated floor, reads
        // otherwise, and what note says of the V0.1 hero's batch.
        private static Row PerHero(Reading gate, string criterion, string target, string basis,
            Func<FoundryBatch.Batch, (string Text, bool? Met)> sim, Func<EditorFile, (string Text, bool? Met)> editor,
            string fixedStatus = null, Func<FoundryBatch.Batch, string> note = null)
        {
            var simCells = new List<string>();
            var editorCells = new List<string>();
            var notes = new List<string>();
            string status = null;
            foreach (FoundryBatch.Batch b in gate.Heroes)
            {
                (string text, bool? met) = sim(b);
                simCells.Add($"{b.Hero.Name} {text}");
                string heroStatus = fixedStatus ?? StatusOf(met);
                if (ReferenceEquals(b, gate.V01))
                    status = heroStatus;

                EditorFile file = gate.Evidence.HeroFile(b.Hero.Id);
                if (file == null || file.Seeds.Count == 0)
                    continue;
                (string editorText, bool? editorMet) = editor(file);
                editorCells.Add($"{b.Hero.Name} {editorText}");
                if (fixedStatus == null && ReferenceEquals(b, gate.V01) && file.OtherFloor == null && editorMet.HasValue &&
                    StatusOf(editorMet) != heroStatus)
                    notes.Add($"the Editor's {Many(file.Seeds.Count, "seed")} read {StatusOf(editorMet)}");
            }
            if (fixedStatus == null)
                foreach (FoundryBatch.Batch b in gate.Heroes)
                {
                    if (ReferenceEquals(b, gate.V01))
                        continue;
                    string other = StatusOf(sim(b).Met);
                    if (other != status)
                        notes.Insert(0, $"{b.Hero.Name}: {other}");
                }
            string own = note?.Invoke(gate.V01);
            if (!string.IsNullOrEmpty(own))
                notes.Insert(0, own);
            return new Row
            {
                Criterion = criterion,
                Target = target,
                Simulation = string.Join("; ", simCells),
                Editor = editorCells.Count > 0 ? string.Join("; ", editorCells) : "no Editor file",
                Status = status,
                Basis = notes.Count > 0 ? basis + " " + Sentence(string.Join("; ", notes)) : basis
            };
        }

        private static Row Unmeasured(string criterion, string target, string basis) => new Row
        {
            Criterion = criterion, Target = target, Simulation = "-", Editor = "-", Status = NotMeasured, Basis = basis
        };

        // docs/40 section 17.5's three weapons with distinct roles, read as section 17.3's weapon_effectiveness: each
        // weapon's efficiency on three jobs when the Vanguard starts with it - its own damage on the horde a second of the
        // floor, on the elite enemies (the elite rooms' Grunt Captains) a second of the elite rooms' fights, and on the
        // Warden a second of the fight after the reveal - and a weapon's role is a job on which it leads every other weapon
        // by more than RoleMargin. Three jobs, so that three weapons can each lead one (docs/41, status 2026-11-10 night).
        // The elite job reads the enemies since 2026-11-11 (the lead's decision, docs/41); the elite rooms' whole waves
        // stand beside it in the row.
        private static Row Roles(IReadOnlyList<FoundryBatch.Batch> weapons, Evidence evidence)
        {
            const string criterion = WeaponRoles;
            string target = $"Sword, Staff and Daggers each lead every other by more than {F(RoleMargin * 100)} % on a job of its own: the horde, the elites or the Warden (docs/40 section 17.5's roles, read as section 17.3's horde and boss efficiency with the elites beside them; the {F(RoleMargin * 100)} % is proposed)";
            DescentSimulation.HeroWeapon[] catalogue = DescentSimulation.WeaponCatalogue();
            var editorCells = new List<string>();
            foreach (DescentSimulation.HeroWeapon weapon in catalogue)
            {
                EditorFile file = evidence.WeaponFile(weapon.Id);
                if (file != null && file.Seeds.Count > 0)
                    editorCells.Add($"{weapon.DisplayName} start ({file.Source}{(file.OtherFloor != null ? ", another floor" : string.Empty)}): " +
                                    $"{file.Seeds.Count(s => s.Cleared)}/{file.Seeds.Count} cleared, floor P50 {F(Median(file.Seeds.Select(s => s.Floor)))} s, " +
                                    $"Warden P50 {F(Median(file.Seeds.Where(s => s.Cleared).Select(s => s.Boss)))} s");
            }
            string editor = editorCells.Count > 0 ? string.Join("; ", editorCells) : "no Editor file started with a weapon";
            var rows = new List<(string Name, double[] Jobs, double Waves)>();
            foreach (DescentSimulation.HeroWeapon weapon in catalogue)
            {
                FoundryBatch.Batch b = weapons.FirstOrDefault(w => w.Hero.Weapon.Id == weapon.Id);
                if (b == null)
                    continue;
                (double horde, double elites, double warden) = Efficiency(b);
                rows.Add((weapon.DisplayName, new[] { horde, elites, warden }, EliteWaves(b)));
            }
            string simulation = rows.Count > 0
                ? string.Join("; ", rows.Select(r =>
                    $"{r.Name} horde {F(r.Jobs[0])}, elite enemies {F(r.Jobs[1])} (elite rooms' waves {F(r.Waves)}), Warden {F(r.Jobs[2])} a second"))
                : "-";
            string how = "The Vanguard started with each weapon on the batch's seeds, the others still offered (the weapons table below); each weapon's own damage, what it picked up apart, P50s: " +
                         "horde, its damage on the horde a second of the floor it held it; elites, on the elite enemies - the Grunt Captain each elite room (RoomKind.Elite) is built round, the first enemy of its wave; the halls hold none - a second of those rooms' fights, from the wave's spawn to its last fall; " +
                         $"Warden, on the Warden a second of the fight after the reveal. A weapon's role is a job on which it leads every other weapon by more than {F(RoleMargin * 100)} %, and the three have distinct roles when each has one (at most one weapon leads a job). " +
                         "The elite job's reading: the Captains alone were first proposed on 2026-11-10, after the elite rooms' whole waves (the Captain with its escort of a Grunt and two Mites) had failed to give the Daggers a lead; the lead took the Captains' reading on 2026-11-11, since docs/40 section 4.1 names the elite enemy as the Riftblade's (the Daggers') strength and the whole wave folds the escort's ordinary Grunt and two Mites into the elite job, where the horde weapon's area leads by construction. The elite rooms' whole waves stand beside each weapon's figure in the simulation's cell.";
            if (rows.Count < catalogue.Length || rows.Any(r => r.Jobs.Any(double.IsNaN)))
                return new Row
                {
                    Criterion = criterion, Target = target, Simulation = simulation, Editor = editor, Status = NotMeasured,
                    Basis = "The batch did not run every weapon, or a weapon never met the elites or the Warden: FoundryBatch.RunWeapons on seeds that reach them would measure it."
                };

            // Each weapon's role: the job on which it leads every other by more than the margin.
            var roles = new List<string>();
            var without = new List<string>();
            foreach ((string Name, double[] Jobs, double Waves) a in rows)
            {
                (string Name, double[] Jobs, double Waves)[] others = rows.Where(b => b.Name != a.Name).ToArray();
                int job = LeadsJob(a.Jobs, others.Select(b => b.Jobs).ToArray());
                if (job >= 0)
                {
                    roles.Add($"the {a.Name} {JobRoles[job]}");
                    continue;
                }
                string[] behind = Enumerable.Range(0, JobNames.Length).Select(j =>
                {
                    (string Name, double[] Jobs, double Waves) best = others.OrderByDescending(b => b.Jobs[j]).First();
                    return $"{JobNames[j]} {F(a.Jobs[j])} to the {best.Name}'s {F(best.Jobs[j])}";
                }).ToArray();
                without.Add($"the {a.Name} ({string.Join(", ", behind)})");
            }
            string verdict = without.Count == 0
                ? $"Roles: {string.Join(", ", roles)}."
                : $"No job of its own, another weapon ahead or within {F(RoleMargin * 100)} % on each: {string.Join("; ", without)}" +
                  (roles.Count > 0 ? $". Roles: {string.Join(", ", roles)}." : ".");
            return new Row
            {
                Criterion = criterion, Target = target, Simulation = simulation, Editor = editor,
                Status = without.Count == 0 ? Met : NotMet, Basis = how + " " + verdict
            };
        }

        // The roles row's jobs, in Efficiency's order, and a weapon's role on each.
        public static readonly string[] JobNames = { "horde", "elites", "Warden" };
        private static readonly string[] JobRoles = { "the horde's", "the elites'", "the Warden's" };

        // The job (an index of JobNames) on which jobs lead each of others by more than RoleMargin; -1 for none. At most one
        // weapon leads a job so, so weapons that each have one have distinct roles.
        public static int LeadsJob(double[] jobs, IReadOnlyList<double[]> others)
        {
            for (int j = 0; j < jobs.Length; j++)
                if (!double.IsNaN(jobs[j]) && others.All(o => jobs[j] > o[j] * (1 + RoleMargin)))
                    return j;
            return -1;
        }

        // P50s over the batch of the starting weapon's own damage: on the horde a second it was held; on the elite enemies -
        // the elite rooms' Grunt Captains, FoundryWeaponWork.DealtEliteLeader - a second of the elite rooms' fights
        // (FoundryResult.EliteFought), over the runs that met one; and on the Warden a second of the fight after the
        // reveal, over the runs that reached it.
        public static (double Horde, double Elites, double Warden) Efficiency(FoundryBatch.Batch b)
        {
            string id = b.Hero.Weapon.Id;
            var horde = new List<float>();
            var elites = new List<float>();
            var warden = new List<float>();
            foreach (DescentSimulation.FoundryResult r in b.Runs)
            {
                DescentSimulation.FoundryWeaponWork w = r.WeaponWork.FirstOrDefault(x => x.Id == id);
                if (w == null)
                    continue;
                float held = r.FloorSeconds - w.HeldFrom;
                if (held > 0f)
                    horde.Add(w.DealtHorde / held);
                if (r.EliteFought > 0f)
                    elites.Add(w.DealtEliteLeader / r.EliteFought);
                if (r.WardenFought > 0f)
                    warden.Add(w.DealtWarden / r.WardenFought);
            }
            return (Median(horde), Median(elites), Median(warden));
        }

        // The elite job's other reading, printed beside it: P50 over the batch of the starting weapon's own damage on the
        // elite rooms' whole waves (FoundryWeaponWork.DealtElite, the Captain and its escort) a second of those rooms' fights.
        public static double EliteWaves(FoundryBatch.Batch b)
        {
            string id = b.Hero.Weapon.Id;
            return Median(b.Runs.Where(r => r.EliteFought > 0f).Select(r =>
                r.WeaponWork.Where(w => w.Id == id).Sum(w => w.DealtElite) / r.EliteFought));
        }

        // docs/41 step 3's visible synergy - a tome that changes a weapon's kill pattern, not only its number - is the
        // game's weapon evolution (EvolutionRule: a weapon at level 5 with its tome at level 2), each a behaviour; read as
        // docs/40 section 9.3's share of runs, at the floor's end over the clears.
        private static Row SynergyRow(Reading gate)
        {
            string target = $"a tome's evolution that changes a weapon's kill pattern (docs/41 step 3) in >= {F(SynergyShare * 100)} % of the Vanguard's clears by the floor's end (docs/40 section 9.3's share, read there at minute 10)";
            string built = "Built: " + string.Join(", ", DescentSimulation.WeaponCatalogue().Where(w => w.Evolution != null)
                .Select(w => $"{w.DisplayName} + {TomeName(w.EvolvesWithTome)} -> {w.Evolution.DisplayName} ({Behaviour(w.Evolution.Stat)})")) +
                $", at weapon level {EvolutionRule.WeaponEvolutionLevel} and tome level {EvolutionRule.WeaponEvolutionTomeLevel}; the evolutions table below.";
            return PerHero(gate, Synergy, target, built,
                b =>
                {
                    Evolving e = Evolutions(b);
                    bool? met = e.Clears == 0 ? (bool?)null : e.EvolvedClears >= e.Clears * SynergyShare && e.ProcKills > 0;
                    return ($"{e.EvolvedClears} of {Many(e.Clears, "clear")} ({Pct(e.EvolvedClears, e.Clears, "0.0")}), first at P50 {F(e.FirstP50)} s; " +
                            $"procs land {Pct(e.ProcKills, e.KillsAfter)} of the evolved weapons' kills after", met);
                },
                file =>
                {
                    EditorSeed[] read = file.Seeds.Where(s => s.Evolutions >= 0).ToArray();
                    if (read.Length == 0)
                        return ("no telemetry of this file's runs", null);
                    int clears = read.Count(s => s.Cleared);
                    int evolvedClears = read.Count(s => s.Cleared && s.Evolutions > 0);
                    return ($"{read.Count(s => s.Evolutions > 0)} of {Many(read.Length, "seed")} evolved ({evolvedClears} of {Many(clears, "clear")})",
                        clears == 0 ? (bool?)null : evolvedClears >= clears * SynergyShare);
                });
        }

        private static Row ExtractRow(Reading gate)
        {
            Evidence evidence = gate.Evidence;
            string status = !evidence.FloorRead ? NotMeasured : evidence.NextFloor != null ? Met : NotMet;
            string basis = !evidence.FloorRead
                ? "Floor 1's asset was not read: FloorFlowTests (Unity PlayMode) holds floor 1's checkpoint and Extract's bank."
                : evidence.NextFloor != null
                    ? $"Built: the gate's hold raises FloorCleared (GateBossFlowTests), and CombatSetup.OnFloorCleared offers Extract or Climb while the floor leads on - {evidence.FloorAsset} leads to {evidence.NextFloor}; FloorFlowTests holds the offer and Extract's bank on the hall arena's floor 1. Offered at the clear only, and neither measurement chooses it."
                    : $"{evidence.FloorAsset} leads nowhere: its clear ends the run as a victory, with no choice to make.";
            return PerHero(gate, Extract, "offered once floor 1 is cleared (docs/40 section 17.5: a selectable Extract)", basis,
                b => ($"cleared, so offered, in {Pct(b.ClearedCount, b.Runs.Length)}", null),
                e => ($"{e.Seeds.Count(s => s.Cleared)} of {e.Seeds.Count} cleared", null), status);
        }

        // docs/41 step 2's floor time on the owner's own play: every floor of the owner's runs on the installed APK, pulled
        // from the phone (Tools/Device/Pull-DeviceEvidence.ps1), by hero and floor; the V0.1 hero's floor 1 decides, over
        // every run as in the autopilot's row. Without a pull it is not measured, as before one existed.
        private static Row OwnersRow(Reading gate)
        {
            string target = $"P50 {F(FloorLow)}-{F(FloorHigh)} s on the owner too (docs/41 step 2)";
            DeviceEvidence device = gate.Evidence.Device;
            if (device == null)
                return Unmeasured(OwnersFloor, target,
                    "This report reads no owner telemetry: floor_complete and run_end active_sec from the owner's runs on a current APK would measure it.");

            var heroes = new List<string>();
            foreach (IGrouping<string, DeviceFloor> hero in device.Floors.GroupBy(f => f.HeroId)
                         .OrderBy(g => HeroIndex(gate, g.Key)).ThenBy(g => g.Key, StringComparer.Ordinal))
                heroes.Add(HeroName(gate, hero.Key) + " " + string.Join(", ", hero.GroupBy(f => f.Floor).OrderBy(g => g.Key).Select(floor =>
                {
                    float[] clears = floor.Where(f => f.Cleared).Select(f => f.Seconds).ToArray();
                    return $"{(floor.Any(f => f.Finale) ? "the finale (floor " + floor.Key + ")" : "floor " + floor.Key)} P50 {F(Median(floor.Select(f => f.Seconds)))} s over {Many(floor.Count(), "run")} " +
                           $"({clears.Length} cleared{(clears.Length > 0 ? $", P50 {F(Median(clears))} s" : string.Empty)})";
                })));
            string v01 = gate.V01.Hero.Name;
            double p50 = Median(device.Floors.Where(f => f.HeroId == gate.V01.Hero.Id && f.Floor == 1).Select(f => f.Seconds));
            double floorTwo = Median(device.Floors.Where(f => f.HeroId == gate.V01.Hero.Id && f.Floor == 2).Select(f => f.Seconds));
            DeviceFloor[] deaths = device.Floors.Where(f => !f.Cleared).ToArray();
            string extra =
                (double.IsNaN(floorTwo) ? string.Empty
                    : $" The {v01}'s floor 2, its gate open at 210 s as floor 1's: P50 {F(floorTwo)} s, {(floorTwo >= FloorLow && floorTwo <= FloorHigh ? "within" : "outside")} {F(FloorLow)}-{F(FloorHigh)} s (beside the row; floor 1 decides).") +
                (deaths.Length == 0 ? string.Empty
                    : " Deaths by run_end's cause: " + string.Join(", ", deaths.GroupBy(f => f.Cause ?? "not named").OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
                        .Select(g => $"{g.Key} {g.Count()} ({string.Join(", ", g.GroupBy(f => HeroName(gate, f.HeroId) + (f.Finale ? " the finale" : " floor " + f.Floor)).Select(h => h.Key + (h.Count() > 1 ? " x" + h.Count() : string.Empty)))})")) + ".") +
                (device.Descents.Count == 0 ? string.Empty
                    : " Whole Descents (run_end victory, its active_sec): " + string.Join("; ", device.Descents.GroupBy(d => d.HeroId)
                        .OrderBy(g => HeroIndex(gate, g.Key)).ThenBy(g => g.Key, StringComparer.Ordinal)
                        .Select(g => $"{HeroName(gate, g.Key)} {g.Count()}, P50 {F(Median(g.Select(d => d.Seconds)))} s ({F(Median(g.Select(d => d.Seconds)) / 60, "0.0")} min)")) + ".");
            var left = new List<string>();
            if (device.EarlierRuns > 0)
                left.Add($"{device.EarlierRuns} begun before the install (another APK)");
            if (device.ProbeRuns > 0)
                left.Add($"{device.ProbeRuns} of the density probe (development/horde-probe.txt, its hero at a million health)");
            if (device.DeeperStartRuns > 0)
                left.Add($"{device.DeeperStartRuns} begun on a deeper map (the map choice's floor 2 or 3, its hero caught up)");
            if (device.TieredRuns > 0)
                left.Add($"{device.TieredRuns} on a difficulty tier above Forged (run_start's tier; the simulation plays Forged)");
            if (device.GearedRuns > 0)
                left.Add($"{device.GearedRuns} wearing gear (run_start's gear_power; the simulation plays ungeared)");
            if (device.UnfinishedFloors > 0)
                left.Add($"{Many(device.UnfinishedFloors, "floor")} never finished (the app closed, the run still on at the pull, or its lines rotated away on the phone)");
            string basis =
                $"The owner's runs pulled from the phone ({device.Source}{(device.Model != null ? ", " + device.Model : string.Empty)}), {Many(device.Runs, "run")} on {ApkText(device)}: " +
                (heroes.Count > 0 ? string.Join("; ", heroes) + "." : "no floor finished or died on.") +
                (device.ResumedRuns > 0
                    ? $" {Many(device.ResumedRuns, "run")} of them killed and resumed ({Many(device.Resumes, "resume")}), each read as one run: its floors from the parts after each resume, the floor resumed played again from its start."
                    : string.Empty) + extra +
                (double.IsNaN(p50) ? $" No run of the {v01}'s finished floor 1 or died on it, and the {v01}'s floor 1 decides." : string.Empty) +
                " A floor's active seconds: floor_complete's active_sec where it was cleared, run_end's less the floors before it where the run died on it - the autopilot's row's floor, from its first frame to the gate held or a death - over every run, the deaths with the clears." +
                (device.InstalledUtc.HasValue
                    ? " The telemetry names no build (session_start's app_version is the project's bundle version, the same on every APK), so a run is the installed APK's when it began after the install (dumpsys package's lastUpdateTime at the newest pull)."
                    : " The newest pull read no install time, so every run is read, whatever APK it ran on (the telemetry names no build).") +
                (left.Count > 0 ? " Left out: " + string.Join("; ", left) + "." : string.Empty) +
                (device.Flags.Contains("autopilot.txt") ? " development/autopilot.txt was on the phone at the pull: the autopilot's runs read as the owner's." : string.Empty);
            return new Row
            {
                Criterion = OwnersFloor, Target = target, Simulation = "-", Editor = "-",
                Status = double.IsNaN(p50) ? NotMeasured : StatusOf(p50 >= FloorLow && p50 <= FloorHigh), Basis = basis
            };
        }

        private static int HeroIndex(Reading gate, string heroId)
        {
            for (int i = 0; i < gate.Heroes.Count; i++)
                if (gate.Heroes[i].Hero.Id == heroId)
                    return i;
            return gate.Heroes.Count;
        }

        private static string HeroName(Reading gate, string heroId) =>
            gate.Heroes.FirstOrDefault(b => b.Hero.Id == heroId)?.Hero.Name ?? heroId;

        private static Row FramesRow(Evidence evidence)
        {
            const string target = "the S23: p95 <= 20 ms at the chosen crowd, no frame over 35 ms in a steady fight, garbage per frame flat (docs/41 step 1)";
            EditorFrames frames = evidence.Frames;
            string editor = frames == null || frames.Windows.Count == 0
                ? "no perf probe file"
                : string.Join("; ", frames.Windows.Select(w =>
                    $"{w.Name}: p95 {F(w.P95, "0.0")} ms, max {F(w.Max, "0.0")} ms, {Count(w.Over16)} of {w.Frames} frames over 16.7 ms and {Count(w.Over33)} over 33.3 ms, up to {F(w.AliveMax)} alive")) +
                  $" ({frames.Source}: {frames.Machine})";
            if (evidence.Device != null)
            {
                (string status, string reading) = DeviceFramesReading(evidence.Device);
                return new Row
                {
                    Criterion = DeviceFrames, Target = target, Simulation = "-", Editor = editor, Status = status,
                    Basis = reading + " The Editor's column is the perf probe's on a desktop CPU, for comparing builds, not the phone (its own caution)."
                };
            }
            return new Row
            {
                Criterion = DeviceFrames,
                Target = target,
                Simulation = "-",
                Editor = editor,
                Status = NotMeasured,
                Basis = "The perf probe's times are the Editor's on a desktop CPU, for comparing builds, not the phone (its own caution). RenderStatsProbe (development/render-stats.txt) on the S23 with a current APK at 30-40 enemies alive would measure it; docs/21 has the S23's last reading at 10-40, on 2026-10-26, before V0.1's floor."
            };
        }

        // The S23's frames from the pulled logcat (docs/41 step 1): FrameTimeProbe's [Perf] windows, which every development
        // player logs, set against the telemetry by the phone's clock (play, alive); RenderStatsProbe's [RenderStats] beside
        // them when development/render-stats.txt was on. A criterion a window measured and missed is not met; one nothing
        // measured leaves the row not measured.
        private static (string Status, string Basis) DeviceFramesReading(DeviceEvidence device)
        {
            string source = $"The phone's own frames ({device.FrameSource ?? device.Source}{(device.Model != null ? ", " + device.Model : string.Empty)}, {ApkText(device)})";
            if (device.Windows.Count == 0)
                return (NotMeasured, source + ": no [Perf] window" +
                                     (device.EarlierWindows > 0 ? $" ({Many(device.EarlierWindows, "window")} from before the install)" : string.Empty) +
                                     ". FrameTimeProbe logs one every 5 s in a development player only, and the phone's log keeps its last minutes, so the pull follows the session (docs/23, 2026-11-11).");
            DeviceWindow[] play = device.Windows.Where(w => w.Play).ToArray();
            DeviceWindow[] crowd = play.Where(w => w.Alive >= DeviceCrowd).ToArray();
            int crowdFrames = crowd.Sum(w => w.Frames);
            bool? slow = crowd.Length == 0 ? (bool?)null : crowd.Sum(w => w.Over20) <= crowdFrames * DeviceSlowShare;
            bool? steady = play.Length == 0 ? (bool?)null : play.Sum(w => w.Over35) == 0;
            (double earlier, double later) = Halves(crowd);
            bool? flat = double.IsNaN(earlier) || double.IsNaN(later) ? (bool?)null : later <= earlier * (1 + GarbageFlatShare) + GarbageFlatKb;
            string status = slow == false || steady == false || flat == false ? NotMet
                : slow == null || steady == null || flat == null ? NotMeasured : Met;

            int most = device.Windows.Where(w => w.Play).Select(w => w.Alive).DefaultIfEmpty(-1).Max();
            DeviceFrame[] spikes = device.LongFrames.Where(f => f.Play).OrderByDescending(f => f.Ms).ToArray();
            var verdict = new List<string>
            {
                slow == null
                    ? (play.Length == 0 ? "no window in play" : most < 0 ? "no window in play with an alive count" : $"no window in play at the crowd (at most {most} alive): development/horde-probe.txt pads the first wave to it (docs/23)")
                    : slow.Value ? "p95 at most 20 ms at the crowd" : "p95 past 20 ms at the crowd",
                steady == null ? "no frame read in play" : steady.Value ? "no frame past 35 ms in play" : $"{Many(play.Sum(w => w.Over35), "frame")} past 35 ms in play",
                flat == null
                    ? (crowd.Length == 1 ? "one window at the crowd cannot show garbage flat" : "garbage not read at the crowd")
                    : flat.Value ? "garbage flat at the crowd" : "garbage growing at the crowd"
            };
            DeviceWindow[] stats = device.RenderWindows.Where(w => w.Play && w.Alive >= DeviceCrowd).ToArray();
            string statsWhere = "at the crowd";
            if (stats.Length == 0)
            {
                stats = device.RenderWindows.Where(w => w.Play).ToArray();
                statsWhere = "in play";
            }
            string render = device.RenderWindows.Count == 0
                ? "No [RenderStats] line: development/render-stats.txt was off."
                : stats.Length == 0
                    ? $"[RenderStats]: {Many(device.RenderWindows.Count, "window")}, none in play."
                    : $"[RenderStats] {statsWhere} ({Many(stats.Length, "window")}), P50s: GPU {F(Median(stats.Select(w => w.GpuMs)), "0.0")} ms, {F(Median(stats.Select(w => w.DrawCalls)))} draw calls, " +
                      $"garbage {F(Median(stats.Select(w => w.GarbageBytes)))} B a frame, p95 {F(Median(stats.Select(w => w.P95)), "0.0")} ms.";
            string basis = source + ": FrameTimeProbe's [Perf] windows of 5 s, set against the telemetry by the phone's clock - in play, the time scale 1 inside a run past its opening (its load and first wave); alive, the most enemies the telemetry's horde_sample (horde and node waves) or a [Perf] wave line counted in the window. " +
                           (device.Placed ? string.Empty : "The log's times could not be set against the telemetry's (no year or zone, and the pull named no UTC offset), so no window is in play. ") +
                           $"At the crowd ({DeviceCrowd} alive and more, the owner's 30-40 on the S23; HordeRule.SceneCap {HordeRule.SceneCap}): {FrameWindows(crowd)}. Every window in play: {FrameWindows(play)}. " +
                           (spikes.Length > 0
                               ? "Past 35 ms in play: " + string.Join(", ", spikes.Take(5).Select(f => $"{F(f.Ms, "0.0")} ms ({(f.Wave ? "a wave entering" : f.Ramp ? "a long frame at a ramp's first entry" : "a long frame")}{(f.Alive >= 0 ? $", {f.Alive} alive" : string.Empty)})")) +
                                 (spikes.Length > 5 ? $" and {spikes.Length - 5} more. " : ". ")
                               : string.Empty) +
                           GroundAndQuiet(device, play) +
                           render + " Read: " + string.Join("; ", verdict) + "." +
                           (device.EarlierWindows > 0 ? $" Left out: {Many(device.EarlierWindows, "window")} from before the install." : string.Empty) +
                           $" The device's probe counts frames past 20 and 35 ms, the target's own lines, where the Editor's counts 16.7 and 33.3; garbage flat reads the later half of the crowd's windows within {F(GarbageFlatShare * 100)} %, or {F(GarbageFlatKb, "0.0")} KB a frame, of the earlier (proposed).";
            return (status, basis);
        }

        // What the frames row adds where the log holds it: the ground projection's one-time work (the load's pre-warm, left
        // out; any at a ramp's first entry, the stall it removes), the frames past 35 ms out of play, and the windows in the
        // finale's swarm, which has no horde_sample to count its alive.
        private static string GroundAndQuiet(DeviceEvidence device, DeviceWindow[] play)
        {
            var text = new StringBuilder();
            if (device.GroundLoad > 0 || device.RampWork.Count > 0)
                text.Append($"The ground projection's one-time work: {Many(device.GroundLoad, "load")} with the pre-warm (left out)")
                    .Append(device.RampWork.Count == 0
                        ? ", none at a ramp. "
                        : $"; {device.RampWork.Count} at a ramp's first entry, the pre-warm missing it, in frames of {string.Join(", ", device.RampWork.Select(f => F(f.Ms, "0.0") + " ms" + (f.Play ? string.Empty : " (not in play)")))}. ");
            DeviceFrame[] quiet = device.LongFrames.Where(f => !f.Play && !f.Wave).ToArray();
            if (quiet.Length > 0)
                text.Append($"Past 35 ms out of play (loads, menus, card offers; not judged): {Many(quiet.Length, "frame")}, the longest {F(quiet.Max(f => f.Ms), "0.0")} ms. ");
            int finale = play.Count(w => w.Finale);
            if (finale > 0)
                text.Append($"{Many(finale, "window")} in play in the finale's swarm, which writes no horde_sample: alive only where a [Perf] wave line counted it ({play.Count(w => w.Finale && w.Alive >= 0)} did). ");
            return text.ToString();
        }

        // A set of [Perf] windows as the frames row reads them.
        private static string FrameWindows(DeviceWindow[] windows)
        {
            if (windows.Length == 0)
                return "none";
            int frames = windows.Sum(w => w.Frames);
            int over20 = windows.Sum(w => w.Over20);
            int[] alive = windows.Where(w => w.Alive >= 0).Select(w => w.Alive).ToArray();
            (double earlier, double later) = Halves(windows);
            return $"{Many(windows.Length, "window")}, {frames} frames" +
                   (alive.Length > 0 ? $", {alive.Min()}-{alive.Max()} alive (P50 {F(Median(alive.Select(a => (float)a)))})" : ", no alive count") +
                   $": past 20 ms {over20} ({Pct(over20, frames, "0.0")}), past 35 ms {windows.Sum(w => w.Over35)}, max {F(windows.Max(w => w.Max), "0.0")} ms, " +
                   $"the windows' p95 P50 {F(Median(windows.Select(w => w.P95)), "0.0")} and max {F(windows.Max(w => w.P95), "0.0")} ms; " +
                   $"garbage {F(Median(windows.Select(GarbageKb)), "0.00")} KB a frame P50" +
                   (double.IsNaN(earlier) ? string.Empty : $" (earlier half {F(earlier, "0.00")}, later {F(later, "0.00")})");
        }

        private static float GarbageKb(DeviceWindow w) => w.Frames > 0 ? w.AllocatedKb / w.Frames : float.NaN;

        // The P50 garbage a frame of the windows' earlier half and of their later half, in time order; NaN under two windows.
        private static (double Earlier, double Later) Halves(DeviceWindow[] windows)
        {
            int half = windows.Length / 2;
            if (half == 0)
                return (double.NaN, double.NaN);
            return (Median(windows.Take(half).Select(GarbageKb)), Median(windows.Skip(windows.Length - half).Select(GarbageKb)));
        }

        // The APK a pull's runs and frames are read on: the installed one's SHA-256 and install time, where the pull read them.
        private static string ApkText(DeviceEvidence device) =>
            (device.ApkSha256 != null ? "the APK " + device.ApkSha256.Substring(0, Math.Min(12, device.ApkSha256.Length)) : "the installed APK") +
            (device.InstalledUtc.HasValue
                ? " installed " + device.InstalledUtc.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC"
                : " (its install time not read)");

        // ---------------------------------------------------------------------------------------------------------
        // What the rows read
        // ---------------------------------------------------------------------------------------------------------

        private static DescentSimulation.FoundryResult[] Felled(FoundryBatch.Batch b) =>
            b.Runs.Where(r => r.LevelAtGate >= 0 && r.BossSeconds >= 0f).ToArray();

        private static DescentSimulation.FoundryResult[] Reached(FoundryBatch.Batch b) =>
            b.Runs.Where(r => r.LevelAtGate >= 0).ToArray();

        private static string WaitText(FoundryBatch.Batch b)
        {
            DescentSimulation.FoundryResult[] cleared = b.Cleared.ToArray();
            if (cleared.Length == 0)
                return "no clear";
            float floor = cleared.Sum(r => r.FloorSeconds);
            float wait = cleared.Sum(r => r.GateWaitSeconds);
            return $"{Spread(cleared.Select(r => r.GateWaitSeconds))} s of the clears ({Pct(wait, floor)} of their floor time), " +
                   $"clears less the wait P50 {F(Median(cleared.Select(r => r.FloorSeconds - r.GateWaitSeconds)))} s";
        }

        private static string EditorWaitText(EditorFile file)
        {
            EditorSeed[] cleared = file.Seeds.Where(s => s.Cleared && !float.IsNaN(s.GateWait)).ToArray();
            if (cleared.Length == 0)
                return file.Seeds.Any(s => s.Cleared) ? "not in this file's telemetry (written before 2026-11-03)" : "no clear";
            return $"P50 {F(Median(cleared.Select(s => s.GateWait)))} s of {Many(cleared.Length, "clear")}";
        }

        private static string CostText(FoundryBatch.Batch b)
        {
            DescentSimulation.FoundryResult[] reached = Reached(b);
            if (reached.Length == 0)
                return "never reached the Warden";
            int died = reached.Count(r => r.DiedAtWarden);
            double Mean(Func<DescentSimulation.FoundryResult, float> part) => reached.Average(part);
            return $"{F(Mean(r => r.TakenFromWarden + r.TakenFromSlams + r.FightTakenFromHorde + r.FightTakenFromPit))} health lost of " +
                   $"{F(Median(reached.Select(r => r.HeroMaximumAtGate)))} (Warden {F(Mean(r => r.TakenFromWarden))}, slams {F(Mean(r => r.TakenFromSlams))}, " +
                   $"horde {F(Mean(r => r.FightTakenFromHorde))}, pit {F(Mean(r => r.FightTakenFromPit))}); died there {died} of {reached.Length}";
        }

        private static string ClearsText(FoundryBatch.Batch b)
        {
            DescentSimulation.FoundryResult[] died = b.Runs.Where(r => r.Outcome == DescentSimulation.FoundryOutcome.Died).ToArray();
            int timedOut = b.Runs.Count(r => r.Outcome == DescentSimulation.FoundryOutcome.Timeout);
            string where = string.Join(", ", died.GroupBy(DeathPlace).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"));
            return $"cleared {b.ClearedCount} of {b.Runs.Length} ({Pct(b.ClearedCount, b.Runs.Length)}); died {died.Length}" +
                   (where.Length > 0 ? ": " + where : string.Empty) + (timedOut > 0 ? $"; timed out {timedOut}" : string.Empty);
        }

        internal static string DeathPlace(DescentSimulation.FoundryResult r) =>
            r.DeathPhase == "exit" ? "exit"
            : r.DeathPhase == DescentSimulation.GateWaitPhase ? "the gate's wait"
            : RoomPlace(r.Kinds, r.DeathRoom);

        // A room by its kind, 1-based: "halls", "elites", "Warden".
        private static string RoomPlace(RoomKind[] kinds, int room)
        {
            if (kinds == null || room < 1 || room > kinds.Length)
                return "?";
            switch (kinds[room - 1])
            {
                case RoomKind.Combat:
                    return "halls";
                case RoomKind.Elite:
                    return "elites";
                case RoomKind.Boss:
                    return "Warden";
                default:
                    return kinds[room - 1].ToString().ToLowerInvariant();
            }
        }

        // An Editor file's clears and deaths: the deaths by kind of room where the file is the simulated floor (kinds),
        // else by the rooms' numbers.
        private static string EditorClearsText(EditorFile file, RoomKind[] kinds)
        {
            EditorSeed[] died = file.Seeds.Where(s => !s.Cleared).ToArray();
            string where = kinds != null
                ? string.Join(", ", died.GroupBy(s => RoomPlace(kinds, s.LastRoom)).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}"))
                : "rooms " + string.Join(", ", died.Select(s => s.LastRoom > 0 ? s.LastRoom.ToString(CultureInfo.InvariantCulture) : "?"));
            return $"cleared {file.Seeds.Count(s => s.Cleared)} of {file.Seeds.Count}" + (died.Length > 0 ? $"; died {died.Length}: {where}" : string.Empty);
        }

        private static string OverrunText(float[] clocks)
        {
            if (clocks.Length == 0)
                return "no clear";
            int past = clocks.Count(c => c >= HordeClock.TargetSeconds);
            return $"P50 {F(Median(clocks))} / P90 {F(Percentile(clocks, 90))} s; past {F(HordeClock.TargetSeconds)} s {past} of {Many(clocks.Length, "clear")} ({Pct(past, clocks.Length)})";
        }

        // A batch's evolutions: the clears that took one, when the first was taken, and after each weapon's, how much of
        // its damage and its kills its procs - the pulse, the splinter, the kill burst - dealt.
        private sealed class Evolving
        {
            public int Runs;
            public int Evolved;
            public int Clears;
            public int EvolvedClears;
            public double FirstP50 = double.NaN;
            public int ProcKills;
            public int KillsAfter;
            public float ProcDealt;
            public float DealtAfter;
            public Dictionary<string, int> Which = new Dictionary<string, int>();
        }

        private static Evolving Evolutions(FoundryBatch.Batch b)
        {
            var e = new Evolving { Runs = b.Runs.Length, Clears = b.ClearedCount };
            var first = new List<float>();
            foreach (DescentSimulation.FoundryResult r in b.Runs)
            {
                DescentSimulation.FoundryWeaponWork[] evolved = r.WeaponWork.Where(w => w.EvolvedAt >= 0f).ToArray();
                if (evolved.Length == 0)
                    continue;
                e.Evolved++;
                if (r.Cleared)
                    e.EvolvedClears++;
                first.Add(evolved.Min(w => w.EvolvedAt));
                foreach (DescentSimulation.FoundryWeaponWork w in evolved)
                {
                    e.Which[w.Id] = e.Which.TryGetValue(w.Id, out int n) ? n + 1 : 1;
                    e.ProcDealt += w.DealtByProcs;
                    e.DealtAfter += w.DealtAfterEvolving;
                    foreach (DescentSimulation.FoundryKill k in r.Kills)
                        if (k.By == w.Id && k.At > w.EvolvedAt)
                        {
                            e.KillsAfter++;
                            if (k.Proc)
                                e.ProcKills++;
                        }
                }
            }
            e.FirstP50 = Median(first);
            return e;
        }

        private static string TomeName(string id) =>
            DescentSimulation.Tomes().FirstOrDefault(t => t.Id == id)?.DisplayName ?? id;

        private static string Behaviour(UpgradeStat stat)
        {
            switch (stat)
            {
                case UpgradeStat.PulseDamage:
                    return "a pulse every 4th strike";
                case UpgradeStat.CritSplash:
                    return "crits splinter";
                case UpgradeStat.KillBurst:
                    return "kills burst";
                default:
                    return stat.ToString();
            }
        }

        // ---------------------------------------------------------------------------------------------------------
        // The section
        // ---------------------------------------------------------------------------------------------------------

        public static string Section(IReadOnlyList<FoundryBatch.Batch> heroes, IReadOnlyList<FoundryBatch.Batch> weapons,
            Evidence evidence)
        {
            evidence = evidence ?? new Evidence();
            weapons = weapons ?? new FoundryBatch.Batch[0];
            List<Row> rows = Rows(heroes, weapons, evidence);
            FoundryBatch.Batch v01 = heroes.FirstOrDefault(b => b.Hero.Id == V01HeroId) ?? heroes[0];
            var md = new StringBuilder();
            md.AppendLine("## V0.1 gate (docs/41 step 5, docs/40 section 17.5)").AppendLine();
            md.AppendLine("One row a criterion of docs/41 step 5's gate and of steps 1-4's acceptance lines. Simulation: DescentSimulation.RunFoundry, the development autopilot's policy, " +
                          $"{v01.Runs.Length} seeds a hero, P10 / P50 / P90 where three figures stand. Editor: HordePacingMeasurement's newest file a hero, its own seeds (below). " +
                          $"The status reads V0.1's hero, the {v01.Hero.Name} (docs/27 decision 12), in the simulation; the basis names a hero, or an Editor file of the simulated floor, that reads otherwise. " +
                          "Reported: a number the plan asks for without a target. Nothing here is estimated: what nothing measures is not measured, with what would measure it.").AppendLine();
            md.AppendLine(Summary(rows, v01.Hero.Name)).AppendLine();
            md.AppendLine(EditorLine(heroes, evidence)).AppendLine();
            if (evidence.Device != null)
                md.AppendLine(DeviceLine(evidence.Device)).AppendLine();
            if (evidence.Device != null && evidence.Device.Skills.Count > 0)
                md.AppendLine(SkillsLine(evidence.Device, heroes)).AppendLine();
            md.AppendLine("| Criterion | Target | Simulation | Editor | Status | Basis |");
            md.AppendLine("|---|---|---|---|---|---|");
            foreach (Row row in rows)
                md.AppendLine($"| {Cell(row.Criterion)} | {Cell(row.Target)} | {Cell(row.Simulation)} | {Cell(row.Editor)} | " +
                              $"{(row.Status == NotMet ? "**" + row.Status + "**" : row.Status)} | {Cell(row.Basis)} |");
            md.AppendLine();
            WeaponTable(md, weapons);
            EvolutionTable(md, heroes.Concat(weapons.Where(w => !heroes.Contains(w))).ToArray());
            return md.ToString();
        }

        private static string Summary(List<Row> rows, string hero)
        {
            string Of(string status)
            {
                string[] named = rows.Where(r => r.Status == status).Select(r => r.Criterion).ToArray();
                return $"{status} {named.Length}" + (named.Length > 0 ? " (" + string.Join(", ", named) + ")" : string.Empty);
            }

            return $"**Where V0.1 stands, the {hero}'s floor:** {Of(Met)}; {Of(NotMet)}; {Of(NotMeasured)}; {Of(Reported)}.";
        }

        private static string EditorLine(IReadOnlyList<FoundryBatch.Batch> heroes, Evidence evidence)
        {
            var parts = new List<string>();
            foreach (FoundryBatch.Batch b in heroes)
            {
                EditorFile file = evidence.HeroFile(b.Hero.Id);
                parts.Add(file == null
                    ? $"{b.Hero.Name}: none"
                    : $"{b.Hero.Name}: {file.Source}, {Many(file.Seeds.Count, "seed")}" +
                      (file.OtherFloor != null ? " - **another floor**: " + file.OtherFloor : " - the simulated floor's levers"));
            }
            return "Editor files: " + string.Join("; ", parts) + ". A file names its floor's levers (surges, extra elites, the gate's time, the weapon roster, the gate boss's share and scales), not the Warden's rules or the autopilot's.";
        }

        // docs/57 section 5.3's skills on the phone, for the S23 session to read against the autopilot's numbers (section
        // 13): reported, not a criterion, and only where a run of schema 2 was read - an older pull's report is unchanged.
        internal static string SkillsLine(DeviceEvidence device, IReadOnlyList<FoundryBatch.Batch> heroes)
        {
            int Order(string heroId)
            {
                for (int i = 0; i < heroes.Count; i++)
                    if (heroes[i].Hero.Id == heroId)
                        return i;
                return heroes.Count;
            }

            string Name(string heroId) => heroes.FirstOrDefault(b => b.Hero.Id == heroId)?.Hero.Name ?? heroId ?? "a hero not named";
            var parts = new List<string>();
            foreach (IGrouping<string, DeviceSkill> hero in device.Skills.GroupBy(s => s.HeroId)
                         .OrderBy(g => Order(g.Key)).ThenBy(g => g.Key, StringComparer.Ordinal))
                parts.Add(Name(hero.Key) + " - " + string.Join("; ", hero.OrderBy(s => s.Slot).Select(s =>
                    $"skill {s.Slot} ({s.AbilityId ?? "shown locked"}): {Many(s.Uses, "use")} in {Many(s.Runs, "run")} carrying it" +
                    (s.Seconds > 0f ? $", {F(s.TimedUses / (s.Seconds / 60.0), "0.0")} a minute of active play" : string.Empty) +
                    $", {Many(s.Cooling + s.Held + s.Locked + s.Planted, "tap")} refused ({s.Cooling} cooling, {s.Held} held, {s.Locked} locked, {s.Planted} planted), " +
                    $"{s.Wasted} wasted (nothing in its reach), {Many(s.Drags, "drag")} begun on its button ({s.DragsOneThumb} with no finger on the stick)")));
            return "Skills on the device (docs/57 section 5.3, the owner's schema 2 runs on that APK; reported, no criterion): " +
                   string.Join(". ", parts) + ". A refused tap fired nothing; a wasted use is a use. The autopilot's careful pilot " +
                   "fires the Burst 2.0-3.1 times a minute and the Vent 0.7-1.0 (docs/57 section 2).";
        }

        // What the two device rows read, where a pull of the phone's was read.
        private static string DeviceLine(DeviceEvidence device) =>
            $"Device: {device.Source}{(device.Model != null ? " (" + device.Model + ")" : string.Empty)}, read on {ApkText(device)}: " +
            $"{Many(device.Runs, "run")} of the owner's ({Many(device.Floors.Count, "floor")}), {Many(device.Windows.Count, "[Perf] window")} and " +
            $"{Many(device.RenderWindows.Count, "[RenderStats] window")}.";

        // docs/40 section 17.3's weapon_effectiveness for the gate's roles row: the Vanguard started with each weapon, and
        // that weapon's own work in those runs.
        private static void WeaponTable(StringBuilder md, IReadOnlyList<FoundryBatch.Batch> weapons)
        {
            if (weapons.Count == 0)
                return;
            md.AppendLine("### Weapons: the Vanguard started with each (weapon_effectiveness, the roles row)").AppendLine();
            md.AppendLine("The starting weapon's own work, the weapons the offers brought later apart. Share: of the weapons' damage. Horde, elites and Warden: its damage on the horde a second it was held, on the elite enemies (the elite rooms' Grunt Captains; their whole waves beside) a second of those rooms' fights (the runs that met one), and on the Warden a second of the fight after the reveal (the runs that reached it), P50 (P10-P90). " +
                          "Hit a strike: the enemies its strikes landed on (target, splash or cleave), its evolution's procs apart. Blows: the kills it landed a run. Under fire: from an enemy's first damage to its fall, of the enemies it finished.").AppendLine();
            md.AppendLine("| Starting weapon | Runs (cleared) | Floor P50 | Warden fight P50 | Weapons at the gate P50 | Share | Its damage: horde / node waves / Warden | Horde a second | Elite enemies a second | Elite rooms' waves a second | Warden a second | Hit a strike | Blows a run P50 (horde) | Under fire P50: node / horde | Evolved |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (FoundryBatch.Batch b in weapons)
            {
                string id = b.Hero.Weapon.Id;
                var work = b.Runs.Select(r => (Run: r, Work: r.WeaponWork.FirstOrDefault(w => w.Id == id))).Where(x => x.Work != null).ToArray();
                float dealt = work.Sum(x => x.Work.Dealt);
                float all = b.Runs.Sum(r => r.DealtByWeapons);
                DescentSimulation.FoundryKill[] blows = b.Runs.SelectMany(r => r.Kills).Where(k => k.By == id).ToArray();
                int strikes = work.Sum(x => x.Work.Strikes);
                int landings = work.Sum(x => x.Work.Landings);
                string Rate(IEnumerable<float> values)
                {
                    float[] list = values.ToArray();
                    return list.Length == 0 ? "-" : $"{F(Percentile(list, 50))} ({F(Percentile(list, 10))}-{F(Percentile(list, 90))})";
                }

                md.AppendLine($"| {b.Hero.Weapon.DisplayName} | {b.Runs.Length} ({Pct(b.ClearedCount, b.Runs.Length)}) | {F(Median(b.Runs.Select(r => r.FloorSeconds)))} s | " +
                              $"{F(Median(Felled(b).Select(r => r.BossSeconds)))} s | {F(Median(Reached(b).Select(r => (float)r.WeaponsAtGate)))} | {Pct(dealt, all)} | " +
                              $"{Pct(work.Sum(x => x.Work.DealtHorde), dealt)} / {Pct(work.Sum(x => x.Work.DealtNode), dealt)} / {Pct(work.Sum(x => x.Work.DealtWarden), dealt)} | " +
                              $"{Rate(work.Where(x => x.Run.FloorSeconds > x.Work.HeldFrom).Select(x => x.Work.DealtHorde / (x.Run.FloorSeconds - x.Work.HeldFrom)))} | " +
                              $"{Rate(work.Where(x => x.Run.EliteFought > 0f).Select(x => x.Work.DealtEliteLeader / x.Run.EliteFought))} | " +
                              $"{Rate(work.Where(x => x.Run.EliteFought > 0f).Select(x => x.Work.DealtElite / x.Run.EliteFought))} | " +
                              $"{Rate(work.Where(x => x.Run.WardenFought > 0f).Select(x => x.Work.DealtWarden / x.Run.WardenFought))} | " +
                              $"{(strikes == 0 ? "-" : F((double)landings / strikes, "0.00"))} | " +
                              $"{F(Median(b.Runs.Select(r => (float)r.Kills.Count(k => k.By == id))))} ({Pct(blows.Count(k => k.Horde), blows.Length)}) | " +
                              $"{F(Median(blows.Where(k => !k.Horde).Select(k => k.UnderFire)), "0.0")} / {F(Median(blows.Where(k => k.Horde).Select(k => k.UnderFire)), "0.0")} s | " +
                              $"{Pct(work.Count(x => x.Work.EvolvedAt >= 0f), b.Runs.Length)} |");
            }
            md.AppendLine();
        }

        // The gate's synergy row in full: per batch, the runs that evolved, which weapon, when, and what the evolution's
        // procs dealt after it.
        private static void EvolutionTable(StringBuilder md, IReadOnlyList<FoundryBatch.Batch> batches)
        {
            md.AppendLine("### Evolutions (the synergy row)").AppendLine();
            md.AppendLine("Evolved: runs that took a weapon's evolution before the floor ended, and the clears among them. First: the active second of a run's first. After it: the evolved weapons' damage and kills from their evolution on, and the share of each its procs dealt.").AppendLine();
            md.AppendLine("| Batch | Evolved: runs / clears | Which (runs) | First P50 | After it, procs' share: damage / kills |");
            md.AppendLine("|---|---|---|---|---|");
            foreach (FoundryBatch.Batch b in batches)
            {
                Evolving e = Evolutions(b);
                string which = string.Join(", ", e.Which.OrderByDescending(p => p.Value).Select(p => $"{WeaponName(p.Key)} {p.Value}"));
                md.AppendLine($"| {b.Hero.Name} | {e.Evolved} of {e.Runs} ({Pct(e.Evolved, e.Runs)}) / {e.EvolvedClears} of {e.Clears} ({Pct(e.EvolvedClears, e.Clears, "0.0")}) | " +
                              $"{(which.Length > 0 ? which : "-")} | {F(e.FirstP50)} s | {Pct(e.ProcDealt, e.DealtAfter)} / {Pct(e.ProcKills, e.KillsAfter)} |");
            }
            md.AppendLine();
        }

        private static string WeaponName(string id) =>
            DescentSimulation.WeaponCatalogue().FirstOrDefault(w => w.Id == id)?.DisplayName ?? id;

        // ---------------------------------------------------------------------------------------------------------
        // Numbers
        // ---------------------------------------------------------------------------------------------------------

        private static (string Text, bool? Met) Band(IEnumerable<float> values, float low, float high, string unit)
        {
            float[] list = values.ToArray();
            double p50 = Median(list);
            return ($"{Spread(list)} {unit}", double.IsNaN(p50) ? (bool?)null : p50 >= low && p50 <= high);
        }

        private static (string Text, bool? Met) BandEditor(IEnumerable<float> values, float low, float high, string unit)
        {
            double p50 = Median(values);
            return ($"{F(p50)} {unit}", double.IsNaN(p50) ? (bool?)null : p50 >= low && p50 <= high);
        }

        // Where a batch's clears read otherwise than its every run, which decides the status: deaths shorten floors and
        // fill them with fighting.
        private static string ClearsNote(FoundryBatch.Batch b, double all, double clears, Func<double, bool> meets, string format,
            string unit = "")
        {
            if (double.IsNaN(all) || double.IsNaN(clears) || meets(all) == meets(clears))
                return null;
            return $"the {b.Hero.Name}'s clears read {StatusOf(meets(clears))} (P50 {F(clears, format)}{unit}) where every run reads {StatusOf(meets(all))}";
        }

        // A share over every run (the status) with the clears' P50 beside it.
        private static (string Text, bool? Met) AtLeast(IEnumerable<float> values, IEnumerable<float> clears, float target)
        {
            float[] list = values.ToArray();
            double p50 = Median(list);
            return ($"{Spread(list, "0.00")}, clears' P50 {F(Median(clears), "0.00")}", double.IsNaN(p50) ? (bool?)null : p50 >= target);
        }

        private static (string Text, bool? Met) AtLeastEditor(IEnumerable<float> values, IEnumerable<float> clears, float target)
        {
            double p50 = Median(values);
            return ($"P50 {F(p50, "0.00")}, clears' {F(Median(clears), "0.00")}", double.IsNaN(p50) ? (bool?)null : p50 >= target);
        }

        public static string StatusOf(bool? met) => met == null ? NotMeasured : met.Value ? Met : NotMet;

        // The percentiles skip what was never measured (NaN, and the simulation's -1 for "never").
        private static double Percentile(IEnumerable<float> values, double p) =>
            FoundryBatch.Percentile(values.Where(v => !float.IsNaN(v) && v >= 0f), p);

        private static double Median(IEnumerable<float> values) => Percentile(values, 50);

        private static string Spread(IEnumerable<float> values, string format = "0")
        {
            float[] list = values.Where(v => !float.IsNaN(v) && v >= 0f).ToArray();
            return list.Length == 0
                ? "-"
                : $"{F(Percentile(list, 10), format)} / {F(Percentile(list, 50), format)} / {F(Percentile(list, 90), format)}";
        }

        private static string F(double value, string format = "0") =>
            double.IsNaN(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);

        // A share in whole percent; one decimal where it is set against a threshold, so the figure never rounds across it.
        private static string Pct(double part, double whole, string format = "0") =>
            whole <= 0 ? "-" : (100.0 * part / whole).ToString(format, CultureInfo.InvariantCulture) + "%";

        private static string Count(int value) => value < 0 ? "-" : value.ToString(CultureInfo.InvariantCulture);

        private static string Many(int count, string noun) =>
            count.ToString(CultureInfo.InvariantCulture) + " " + noun + (count == 1 ? string.Empty : "s");

        private static string Clock(float seconds)
        {
            int whole = (int)Math.Round(seconds);
            return $"{whole / 60}:{whole % 60:00}";
        }

        private static string Sentence(string text) =>
            string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1) + (text.EndsWith(".") ? string.Empty : ".");

        private static string Cell(string text) => (text ?? string.Empty).Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
    }
}
