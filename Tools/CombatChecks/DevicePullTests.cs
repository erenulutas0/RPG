using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The gate's two device rows on two sample pulls (DeviceSamples/, written in the formats the phone writes: RunTelemetry's
    // lines, FrameTimeProbe's and RenderStatsProbe's logcat lines, the pull script's pull.txt). The older pull is the old
    // APK's, its log in plain -v time (the phone's local time, as the device sessions before the script kept it); the
    // newer was pulled after a 17:00 UTC install and holds the tail of the old session (its head rotated away), the
    // owner's four runs and the density probe's run, its log in -v time -v epoch as Tools/Device/Pull-DeviceEvidence.ps1
    // dumps it. docs/23 (2026-11-11) has the session they stand for.
    public sealed class DevicePullTests
    {
        private const string Older = "device-20261112-163000";
        private const string Newer = "device-20261112-182500";

        private static string Samples()
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            while (directory != null && !Directory.Exists(Path.Combine(directory, "Assets", "_Project")))
                directory = Path.GetDirectoryName(directory);
            Assert.That(directory, Is.Not.Null, "the repository holding Assets/_Project");
            return Path.Combine(directory, "Tools", "CombatChecks", "DeviceSamples");
        }

        private static FoundryGate.DeviceEvidence ReadBoth() =>
            DevicePull.Read(DevicePull.Folders(Samples(), null));

        [Test]
        public void TheDefaultReadsOnlyThePullScriptsFolders()
        {
            Assert.That(DevicePull.Folders(Samples(), null).Select(Path.GetFileName), Is.EqualTo(new[] { Older, Newer }), "oldest first");
            Assert.That(DevicePull.Folders(Samples(), "none"), Is.Empty);
            Assert.That(DevicePull.Folders(Samples(), Newer).Single(), Is.EqualTo(Path.Combine(Samples(), Newer)), "within the Editor folder");
            Assert.That(DevicePull.Read(DevicePull.Folders(Samples(), "none")), Is.Null, "nothing pulled, nothing read");
            Assert.Throws<DirectoryNotFoundException>(() => DevicePull.Folders(Samples(), "device-missing"));

            // The device sessions' folders from before the script hold no pull.txt, telemetry or not: never read by default.
            string root = Path.Combine(Path.GetTempPath(), "cryptforge-device-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "device-telemetry", "telemetry"));
                File.WriteAllText(Path.Combine(root, "device-telemetry", "telemetry", "events.jsonl"), "{}\n");
                Directory.CreateDirectory(Path.Combine(root, "device-perf"));
                Assert.That(DevicePull.Folders(root, null), Is.Empty);
                Directory.CreateDirectory(Path.Combine(root, "device-20261113-090000"));
                File.WriteAllText(Path.Combine(root, "device-20261113-090000", DevicePull.ManifestName), "pulled_utc: 2026-11-13T09:00:00Z\n");
                Assert.That(DevicePull.Folders(root, null).Select(Path.GetFileName), Is.EqualTo(new[] { "device-20261113-090000" }));
                Assert.That(DevicePull.Folders(Path.Combine(root, "missing"), null), Is.Empty, "no Editor folder, no pull");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        // A line two pulls share is read once: the old session's last three lines are in both pulls.
        [Test]
        public void TheTelemetryOfEveryPullIsReadOnce()
        {
            List<DevicePull.TelemetryEvent> events = DevicePull.ReadEvents(new[] { Older, Newer }.Select(p => Path.Combine(Samples(), p, "telemetry")));
            Assert.That(events.Count, Is.EqualTo(51));
            Assert.That(events.Where(e => e.Session == "5f0c2d9e8b7a4c31a2e6d0f4b9c8e712").Select(e => e.Seq), Is.EqualTo(new long[] { 1, 2, 3, 4, 5, 6 }));

            List<DevicePull.RunRecord> runs = DevicePull.Runs(events);
            Assert.That(runs.Count, Is.EqualTo(6));
            DevicePull.RunRecord old = runs[0];
            Assert.That(old.HeroId, Is.EqualTo(FoundryGate.V01HeroId));
            Assert.That(old.DiedFloor, Is.EqualTo(2), "the old run died on floor 2");
            Assert.That(old.DiedSeconds, Is.EqualTo(420.5f - 301.25f).Within(1e-3f));
            DevicePull.RunRecord probe = runs[5];
            Assert.That(probe.Probe, Is.True, "horde-probe.txt's hero, a million health more");
            Assert.That(probe.Result, Is.EqualTo("interrupted"));
            Assert.That(probe.OpeningEnd, Is.EqualTo(new DateTime(2026, 11, 12, 18, 20, 1, 20, DateTimeKind.Utc)), "its first wave and a second");
            Assert.That(probe.Samples.Select(s => s.Alive).Take(3), Is.EqualTo(new[] { 41, 41, 40 }), "horde_alive and wave_alive");

            // Read alone, the newer pull's old run has lost its start: no hero to read it under.
            List<DevicePull.RunRecord> alone = DevicePull.Runs(DevicePull.ReadEvents(new[] { Path.Combine(Samples(), Newer, "telemetry") }));
            Assert.That(alone.First().Started, Is.False);
        }

        [Test]
        public void TheOwnersFloorsAreTheInstalledApksRunsByHeroAndFloor()
        {
            FoundryGate.DeviceEvidence device = ReadBoth();
            Assert.That(device.Source, Is.EqualTo(Newer + " and 1 earlier pull"));
            Assert.That(device.Model, Is.EqualTo("SM-S911B"));
            Assert.That(device.ApkSha256, Does.StartWith("9c1e5b7a"), "the newest pull's APK");
            Assert.That(device.InstalledUtc, Is.EqualTo(new DateTime(2026, 11, 12, 17, 0, 0, DateTimeKind.Utc)));
            Assert.That(device.Flags, Is.EqualTo(new[] { "horde-probe.txt", "render-stats.txt" }));

            Assert.That(device.Runs, Is.EqualTo(4), "the owner's four runs after the install");
            Assert.That(device.EarlierRuns, Is.EqualTo(1), "the old APK's run");
            Assert.That(device.ProbeRuns, Is.EqualTo(1), "the density probe's");
            Assert.That(device.UnfinishedFloors, Is.EqualTo(1), "the fourth run's floor 2, the app closed on it");
            string Floors(string hero, int floor) => string.Join(" ", device.Floors.Where(f => f.HeroId == hero && f.Floor == floor)
                .Select(f => (f.Cleared ? "cleared " : "died ") + f.Seconds.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(Floors(FoundryGate.V01HeroId, 1), Is.EqualTo("cleared 310.5 died 150.25 cleared 290"));
            Assert.That(Floors(FoundryGate.V01HeroId, 2), Is.EqualTo("died 220"), "run_end's 530.5 less floor 1's 310.5");
            Assert.That(Floors("hero_cinder_arcanist", 1), Is.EqualTo("cleared 280"), "an extract after floor 1 adds no floor");
        }

        [Test]
        public void TheFramesAreTheProbesWindowsSetAgainstTheTelemetry()
        {
            FoundryGate.DeviceEvidence device = ReadBoth();
            Assert.That(device.Placed, Is.True);
            Assert.That(device.FrameSource, Is.EqualTo(Newer + "/logcat-unity.txt"));
            Assert.That(device.EarlierWindows, Is.EqualTo(2), "the old pull's log, local time at +0300, before the install");
            Assert.That(device.Windows.Count, Is.EqualTo(15));
            Assert.That(device.RenderWindows.Count, Is.EqualTo(15));

            FoundryGate.DeviceWindow[] w = device.Windows.ToArray();
            Assert.That(new[] { w[0].Frames, w[0].Over20, w[0].Over35 }, Is.EqualTo(new[] { 280, 3, 1 }));
            Assert.That(w[0].P95, Is.EqualTo(33.4f));
            Assert.That(w[0].Max, Is.EqualTo(52.1f));
            Assert.That(w[0].AllocatedKb, Is.EqualTo(18234.5f));
            Assert.That(w[0].Play, Is.False, "the run's load and first wave");
            Assert.That(w[0].Alive, Is.EqualTo(41), "the [Perf] wave line");
            Assert.That(w.Select(x => x.Play), Is.EqualTo(new[] { false, true, true, true, true, true, true, true, false, true, true, true, true, false, false }),
                "the card offer's window ends at time scale 0, and the last two end after the run");
            Assert.That(w.Select(x => x.Alive), Is.EqualTo(new[] { 41, 41, 41, 40, 40, 39, 39, 38, -1, 37, 36, 35, 26, 22, -1 }),
                "no horde_sample while the card's offer stops the run's clock");

            FoundryGate.DeviceWindow r = device.RenderWindows[1];
            Assert.That(new[] { r.P95, r.Max, r.GarbageBytes, r.GpuMs, r.DrawCalls }, Is.EqualTo(new[] { 16.7f, 17.1f, 622f, 3.8f, 132f }));
            Assert.That(r.Frames, Is.EqualTo(300), "fps 59.9 over the start line's 5 s");
            Assert.That(device.RenderWindows.Select(x => x.Play), Is.EqualTo(w.Select(x => x.Play)));

            // The frames past 35 ms its lines name: the run's load and the card offer's, neither in play; the wave's 33.4 ms
            // frame is not past 35.
            Assert.That(device.LongFrames.Select(f => (f.Ms, f.Wave, f.Play)), Is.EqualTo(new[] { (52.1f, false, false), (41.0f, false, false) }));
        }

        // RunTelemetry and logcat formats: -v time (the phone's local time, no year), threadtime, -v year, -v UTC and
        // -v epoch.
        [Test]
        public void ALogLinesTimeIsReadInEveryFormatAdbWrites()
        {
            var expected = new DateTime(2026, 11, 12, 18, 20, 3, 500, DateTimeKind.Utc);
            TimeSpan offset = TimeSpan.FromHours(3);
            DateTime pulled = new DateTime(2026, 11, 12, 18, 25, 0, DateTimeKind.Utc);
            Assert.That(DevicePull.LineTime("2026-11-12 18:20:03.500 +0000 I/Unity   (23456): [Perf] window 3", null, null), Is.EqualTo(expected));
            Assert.That(DevicePull.LineTime("11-12 21:20:03.500 I/Unity   (23456): [Perf] window 3", offset, pulled), Is.EqualTo(expected));
            Assert.That(DevicePull.LineTime("11-12 21:20:03.500 23456 23480 I Unity   : [Perf] window 3", offset, pulled), Is.EqualTo(expected));
            Assert.That(DevicePull.LineTime("2026-11-12 21:20:03.500 I/Unity   (23456): [Perf] window 3", offset, null), Is.EqualTo(expected));
            Assert.That(DevicePull.LineTime("2026-11-12 21:20:03.500 +0300 I/Unity   (23456): [Perf] window 3", null, null), Is.EqualTo(expected));
            long epoch = new DateTimeOffset(expected).ToUnixTimeSeconds();
            Assert.That(DevicePull.LineTime($"{epoch}.500 I/Unity   (23456): [Perf] window 3", null, null), Is.EqualTo(expected));
            Assert.That(DevicePull.LineTime("11-12 21:20:03.500 I/Unity   (23456): [Perf] window 3", null, pulled), Is.Null, "no zone and no offset");
            Assert.That(DevicePull.LineTime("--------- beginning of main", offset, pulled), Is.Null);
            // A line from December read in a January pull is the year before.
            Assert.That(DevicePull.LineTime("12-31 23:59:59.000 I/Unity   (1): x", TimeSpan.Zero, new DateTime(2027, 1, 1, 0, 10, 0, DateTimeKind.Utc)),
                Is.EqualTo(new DateTime(2026, 12, 31, 23, 59, 59, DateTimeKind.Utc)));
            Assert.That(DevicePull.ParseOffset("-0430"), Is.EqualTo(-new TimeSpan(4, 30, 0)));
        }

        // The gate's two rows on the sample pulls: the Vanguard's floor 1 P50 decides the owner's row, and the probe's
        // windows at 30 alive and more the frames row.
        [Test]
        public void TheGatesDeviceRowsReadThePulls()
        {
            var evidence = new FoundryGate.Evidence { Device = ReadBoth() };
            Dictionary<string, FoundryGate.Row> rows = FoundryGate.Rows(Batches(), null, evidence).ToDictionary(r => r.Criterion);

            FoundryGate.Row owner = rows[FoundryGate.OwnersFloor];
            Assert.That(owner.Status, Is.EqualTo(FoundryGate.Met), "P50 290 s");
            Assert.That(owner.Simulation, Is.EqualTo("-"));
            Assert.That(owner.Basis, Does.Contain("(" + Newer + " and 1 earlier pull, SM-S911B), 4 runs on the APK 9c1e5b7a3f02 installed 2026-11-12 17:00 UTC: " +
                                                  "Vanguard floor 1 P50 290 s over 3 runs (2 cleared, P50 300 s), floor 2 P50 220 s over 1 run (0 cleared); " +
                                                  "Ilya floor 1 P50 280 s over 1 run (1 cleared, P50 280 s)."));
            Assert.That(owner.Basis, Does.Contain("Left out: 1 begun before the install (another APK); 1 of the density probe")
                .And.Contain("1 floor never finished").And.Contain("The telemetry names no build"));
            Assert.That(owner.Basis, Does.Not.Contain("autopilot.txt"));

            FoundryGate.Row frames = rows[FoundryGate.DeviceFrames];
            Assert.That(frames.Status, Is.EqualTo(FoundryGate.Met));
            Assert.That(frames.Editor, Is.EqualTo("no perf probe file"));
            Assert.That(frames.Basis, Does.Contain("At the crowd (30 alive and more, the owner's 30-40 on the S23; HordeRule.SceneCap 40): " +
                                                   "10 windows, 2998 frames, 35-41 alive (P50 39): past 20 ms 3 (0.1%), past 35 ms 0, max 33.4 ms"));
            Assert.That(frames.Basis, Does.Contain("Every window in play: 11 windows, 3298 frames, 26-41 alive"));
            Assert.That(frames.Basis, Does.Contain("garbage 0.60 KB a frame P50 (earlier half 0.59, later 0.60)"));
            Assert.That(frames.Basis, Does.Contain("[RenderStats] at the crowd (10 windows), P50s: GPU"));
            Assert.That(frames.Basis, Does.Contain("Read: p95 at most 20 ms at the crowd; no frame past 35 ms in play; garbage flat at the crowd."));
            Assert.That(frames.Basis, Does.Contain("Left out: 2 windows from before the install."));

            string section = FoundryGate.Section(Batches(), null, evidence);
            Assert.That(section, Does.Contain("Device: " + Newer + " and 1 earlier pull (SM-S911B), read on the APK 9c1e5b7a3f02 installed 2026-11-12 17:00 UTC: " +
                                              "4 runs of the owner's (5 floors), 15 [Perf] windows and 15 [RenderStats] windows."));
        }

        // Without a pull both rows read as they did before the pull script, word for word, and the section names no device.
        [Test]
        public void WithoutAPullBothRowsReadAsBefore()
        {
            foreach (FoundryGate.Evidence evidence in new[] { null, new FoundryGate.Evidence() })
            {
                Dictionary<string, FoundryGate.Row> rows = FoundryGate.Rows(Batches(), null, evidence).ToDictionary(r => r.Criterion);
                FoundryGate.Row owner = rows[FoundryGate.OwnersFloor];
                Assert.That(new[] { owner.Target, owner.Simulation, owner.Editor, owner.Status, owner.Basis }, Is.EqualTo(new[]
                {
                    "P50 240-360 s on the owner too (docs/41 step 2)", "-", "-", FoundryGate.NotMeasured,
                    "This report reads no owner telemetry: floor_complete and run_end active_sec from the owner's runs on a current APK would measure it."
                }));
                FoundryGate.Row frames = rows[FoundryGate.DeviceFrames];
                Assert.That(new[] { frames.Target, frames.Simulation, frames.Editor, frames.Status, frames.Basis }, Is.EqualTo(new[]
                {
                    "the S23: p95 <= 20 ms at the chosen crowd, no frame over 35 ms in a steady fight, garbage per frame flat (docs/41 step 1)",
                    "-", "no perf probe file", FoundryGate.NotMeasured,
                    "The perf probe's times are the Editor's on a desktop CPU, for comparing builds, not the phone (its own caution). RenderStatsProbe (development/render-stats.txt) on the S23 with a current APK at 30-40 enemies alive would measure it; docs/21 has the S23's last reading at 10-40, on 2026-10-26, before V0.1's floor."
                }));
                Assert.That(FoundryGate.Section(Batches(), null, evidence), Does.Not.Contain("Device:"));
            }
        }

        // What a pull measured and missed is not met; what it could not measure leaves the row not measured (constructed).
        [Test]
        public void ARowReadsNotMetOnAMissAndNotMeasuredOnAGap()
        {
            FoundryGate.DeviceWindow Window(int alive, int over20 = 0, int over35 = 0, float kb = 180f, bool play = true) => new FoundryGate.DeviceWindow
            {
                Frames = 300, P95 = over20 > 15 ? 21f : 16.7f, Max = over35 > 0 ? 40f : over20 > 0 ? 25f : 17f, Over20 = over20, Over35 = over35,
                AllocatedKb = kb, Play = play, Alive = alive
            };
            (string Status, string Basis) Frames(params FoundryGate.DeviceWindow[] windows)
            {
                var device = new FoundryGate.DeviceEvidence { Source = "device-test", Placed = true };
                device.Windows.AddRange(windows);
                FoundryGate.Row row = FoundryGate.Rows(Batches(), null, new FoundryGate.Evidence { Device = device }).Single(r => r.Criterion == FoundryGate.DeviceFrames);
                return (row.Status, row.Basis);
            }

            Assert.That(Frames(Window(40), Window(38), Window(36), Window(35)).Status, Is.EqualTo(FoundryGate.Met));
            Assert.That(Frames(Window(40), Window(38, over35: 1), Window(36), Window(35)).Basis, Does.Contain("1 frame past 35 ms in play"));
            Assert.That(Frames(Window(40), Window(38), Window(20, over35: 1), Window(35)).Status, Is.EqualTo(FoundryGate.NotMet),
                "past 35 ms in any fight, at the crowd or not");
            Assert.That(Frames(Window(40), Window(38), Window(10, over35: 1, play: false), Window(35)).Status, Is.EqualTo(FoundryGate.Met),
                "not in play: a load, a menu or a card's offer");
            Assert.That(Frames(Window(40, over20: 30), Window(38, over20: 30), Window(36), Window(35)).Status, Is.EqualTo(FoundryGate.Met),
                "60 of 1200 frames past 20 ms is a twentieth: p95 at 20 ms");
            Assert.That(Frames(Window(40, over20: 31), Window(38, over20: 30), Window(36), Window(35)).Basis, Does.Contain("p95 past 20 ms at the crowd"),
                "61 is more than a twentieth");
            Assert.That(Frames(Window(40, over20: 31), Window(38, over20: 30), Window(36), Window(35)).Status, Is.EqualTo(FoundryGate.NotMet));
            Assert.That(Frames(Window(40, kb: 150), Window(38, kb: 150), Window(36, kb: 300), Window(35, kb: 300)).Basis, Does.Contain("garbage growing at the crowd"),
                "0.5 KB a frame to 1 KB");
            (string status, string basis) = Frames(Window(25), Window(22), Window(-1));
            Assert.That(status, Is.EqualTo(FoundryGate.NotMeasured));
            Assert.That(basis, Does.Contain("no window in play at the crowd (at most 25 alive)"));
            Assert.That(Frames(Window(40)).Basis, Does.Contain("one window at the crowd cannot show garbage flat"));
            Assert.That(Frames(Window(40)).Status, Is.EqualTo(FoundryGate.NotMeasured));
            Assert.That(Frames().Basis, Does.Contain("no [Perf] window"));

            (string Status, string Basis) Owner(params float[] vanguardFloorOne)
            {
                var device = new FoundryGate.DeviceEvidence { Source = "device-test" };
                device.Floors.AddRange(vanguardFloorOne.Select(s => new FoundryGate.DeviceFloor { HeroId = FoundryGate.V01HeroId, Floor = 1, Cleared = true, Seconds = s }));
                device.Floors.Add(new FoundryGate.DeviceFloor { HeroId = "hero_cinder_arcanist", Floor = 1, Cleared = true, Seconds = 300f });
                device.Flags.Add("autopilot.txt");
                FoundryGate.Row row = FoundryGate.Rows(Batches(), null, new FoundryGate.Evidence { Device = device }).Single(r => r.Criterion == FoundryGate.OwnersFloor);
                return (row.Status, row.Basis);
            }

            Assert.That(Owner(400f, 420f, 380f).Status, Is.EqualTo(FoundryGate.NotMet), "P50 400 s");
            Assert.That(Owner(400f, 420f, 380f).Basis, Does.Contain("development/autopilot.txt was on the phone at the pull"));
            Assert.That(Owner().Status, Is.EqualTo(FoundryGate.NotMeasured), "Ilya's runs alone");
            Assert.That(Owner().Basis, Does.Contain("No run of the Vanguard's finished floor 1 or died on it").And.Contain("its install time not read"));
        }

        // ---------------------------------------------------------------------------------------------------------
        // Today's formats (2026-11-12): the Descent's three floors, a pit death, the held telemetry file, the ground
        // projection's [Perf] lines, several runs and heroes in one pull.
        // ---------------------------------------------------------------------------------------------------------

        private static readonly DateTime Day = new DateTime(2026, 11, 13, 9, 0, 0, DateTimeKind.Utc);

        // A telemetry line as RunTelemetry writes it; v the schema (1 before docs/57 5.3's skills telemetry, 2 since).
        private static string Event(string session, int seq, double seconds, string run, string name, string fields = "", int v = 1) =>
            $"{{\"v\":{v},\"seq\":{seq},\"t\":\"{Day.AddSeconds(seconds):yyyy-MM-dd'T'HH:mm:ss.fff'Z'}\",\"st\":{seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)},\"session\":\"{session}\"" +
            (run != null ? $",\"run\":\"{run}\"" : string.Empty) + $",\"event\":\"{name}\"" + (fields.Length > 0 ? "," + fields : string.Empty) + "}";

        private static string Room(int floor, string kind) =>
            $"\"floor_index\":{floor},\"floor_id\":\"f{floor}\",\"room_index\":1,\"room_kind\":\"{kind}\",\"hero_hp\":100.000,\"hero_max_hp\":100.000";

        private static string Log(double seconds, string text) =>
            (new DateTimeOffset(Day.AddSeconds(seconds)).ToUnixTimeMilliseconds() / 1000.0).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) +
            " I/Unity   (23456): " + text;

        // One pull of a session of two runs - the Vanguard's whole Descent and Ilya's death to the pit on floor 2 - rotated
        // into events.1.jsonl, and a second session's Vanguard run still on in events.jsonl, which the game holds open.
        private static string TodaysPull(string root, params string[] log)
        {
            string folder = Path.Combine(root, "device-20261113-094000");
            Directory.CreateDirectory(Path.Combine(folder, "telemetry"));
            File.WriteAllLines(Path.Combine(folder, "telemetry", "events.1.jsonl"), new[]
            {
                Event("s1", 1, 0, null, "session_start", "\"schema\":1,\"app_version\":\"0.1.0\",\"platform\":\"android\",\"development\":true"),
                Event("s1", 2, 1, "s1-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\""),
                Event("s1", 3, 1, "s1-1", "room_start", Room(1, "combat")),
                Event("s1", 4, 2, "s1-1", "wave_start", "\"floor_index\":1,\"room_index\":1,\"wave_index\":1,\"enemy_count\":2"),
                Event("s1", 5, 30, "s1-1", "horde_sample", "\"floor_index\":1,\"horde_alive\":20,\"wave_alive\":5"),
                Event("s1", 6, 300, "s1-1", "floor_complete", "\"floor_index\":1,\"floor_id\":\"f1\",\"active_sec\":280.000,\"rooms\":7"),
                Event("s1", 7, 310, "s1-1", "room_start", Room(2, "combat")),
                Event("s1", 8, 600, "s1-1", "floor_complete", "\"floor_index\":2,\"floor_id\":\"f2\",\"active_sec\":270.000,\"rooms\":6"),
                Event("s1", 9, 605, "s1-1", "room_start", Room(3, "swarm")),
                Event("s1", 10, 675, "s1-1", "floor_complete", "\"floor_index\":3,\"floor_id\":\"floor_final_swarm\",\"active_sec\":68.000,\"rooms\":1"),
                Event("s1", 11, 676, "s1-1", "run_end", "\"result\":\"victory\",\"cause\":\"cleared\",\"floors_completed\":3,\"active_sec\":618.000"),
                Event("s1", 12, 720, "s1-2", "run_start", "\"run_ordinal\":2,\"hero_id\":\"hero_cinder_arcanist\""),
                Event("s1", 13, 720, "s1-2", "room_start", Room(1, "combat")),
                Event("s1", 14, 721, "s1-2", "wave_start", "\"floor_index\":1,\"room_index\":1,\"wave_index\":1,\"enemy_count\":2"),
                Event("s1", 15, 990, "s1-2", "floor_complete", "\"floor_index\":1,\"floor_id\":\"f1\",\"active_sec\":265.000,\"rooms\":7"),
                Event("s1", 16, 1000, "s1-2", "room_start", Room(2, "combat")),
                Event("s1", 17, 1140, "s1-2", "run_end", "\"result\":\"defeat\",\"cause\":\"killed_by:pit_eruption\",\"floors_completed\":1,\"active_sec\":400.000")
            });
            File.WriteAllLines(Path.Combine(folder, "telemetry", "events.jsonl"), new[]
            {
                Event("s2", 1, 1800, null, "session_start", "\"schema\":1"),
                Event("s2", 2, 1801, "s2-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\""),
                Event("s2", 3, 1801, "s2-1", "room_start", Room(1, "combat")),
                Event("s2", 4, 1802, "s2-1", "wave_start", "\"floor_index\":1,\"room_index\":1,\"wave_index\":1,\"enemy_count\":2"),
                Event("s2", 5, 2090, "s2-1", "floor_complete", "\"floor_index\":1,\"floor_id\":\"f1\",\"active_sec\":290.000,\"rooms\":7"),
                Event("s2", 6, 2100, "s2-1", "room_start", Room(2, "combat"))
            });
            File.WriteAllLines(Path.Combine(folder, DevicePull.ManifestName), new[]
            {
                "pulled_utc: 2026-11-13T09:40:00Z", "model: SM-S911B", "apk_sha256: da3d13fd515c89866dbf2724091a36227d362d679cf664a4534d38461df7b5b4",
                "installed_utc: 2026-11-13T08:00:00Z", "device_utc_offset: +0300", "game_running: yes", "development_flags: none", "logcat_offset: +0000"
            });
            File.WriteAllLines(Path.Combine(folder, "logcat-unity.txt"), log);
            return folder;
        }

        private const string Window = "[Perf] window 24: 299 frames in 5.00 s (59.8 fps), avg 16.8 ms, p50 16.7, p95 17.0, p99 18.0, max {0} ms, over 20 ms {1}, over 35 ms {1}; main thread max 12.0 ms; allocated 150.0 KB, most in a frame 10.0 KB, GC runs 0; managed 2.6 MB, total 152.3 MB; time scale 1";

        private static T InTemp<T>(Func<string, T> body)
        {
            string root = Path.Combine(Path.GetTempPath(), "cryptforge-device-" + Guid.NewGuid().ToString("N"));
            try
            {
                return body(root);
            }
            finally
            {
                if (Directory.Exists(root))
                    Directory.Delete(root, true);
            }
        }

        // A run begun on a deeper map (the map choice; run_start's start_floor) is left out of the owner's floors and runs and
        // counted apart, so a caught-up hero's floor 3 never reads as a floor the owner walked down to; the pull's other runs
        // read exactly as without it.
        [Test]
        public void ARunBegunOnADeeperMapIsLeftOutOfTheOwnersFloors()
        {
            InTemp(root =>
            {
                string folder = TodaysPull(root);
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.2.jsonl"), new[]
                {
                    Event("s0", 1, -900, null, "session_start", "\"schema\":1"),
                    Event("s0", 2, -899, "s0-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"seed\":5,\"start_floor\":3"),
                    Event("s0", 3, -899, "s0-1", "room_start", Room(3, "combat")),
                    Event("s0", 4, -600, "s0-1", "floor_complete", "\"floor_index\":3,\"floor_id\":\"f3\",\"active_sec\":299.000,\"rooms\":6"),
                    Event("s0", 5, -590, "s0-1", "room_start", Room(4, "swarm")),
                    Event("s0", 6, -500, "s0-1", "run_end", "\"result\":\"victory\",\"cause\":\"cleared\",\"floors_completed\":2,\"active_sec\":390.000")
                });
                List<DevicePull.RunRecord> runs = DevicePull.Runs(DevicePull.ReadEvents(new[] { Path.Combine(folder, "telemetry") }));
                Assert.That(runs.Single(r => r.Id == "s0-1").StartFloor, Is.EqualTo(3));
                Assert.That(runs.Where(r => r.Id != "s0-1").Select(r => r.StartFloor), Is.All.EqualTo(1), "No start_floor reads as floor 1.");

                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { folder });
                Assert.That(device.DeeperStartRuns, Is.EqualTo(1));
                Assert.That(device.Runs, Is.EqualTo(3), "The pull's own three runs, as without it.");
                Assert.That(device.Floors.Count(f => f.Seconds == 299f || f.Seconds == 91f), Is.EqualTo(0), "None of its floors.");
                Assert.That(device.Descents.Select(d => d.Seconds), Is.EqualTo(new[] { 618f }), "Nor its finale as a whole Descent.");
                return 0;
            });
        }

        // A run that wore gear (run_start's gear_power and gear_levels, docs/54 section 12) is read with what it wore, left out
        // of the owner's floors and runs and counted apart, since the simulation those floors are read against plays
        // ungeared; the pull's other runs read exactly as without it.
        [Test]
        public void AGearedRunIsLeftOutOfTheOwnersFloors()
        {
            InTemp(root =>
            {
                string folder = TodaysPull(root);
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.2.jsonl"), new[]
                {
                    Event("s0", 1, -900, null, "session_start", "\"schema\":1"),
                    Event("s0", 2, -899, "s0-1", "run_start",
                        "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"seed\":5,\"gear_power\":4190,\"gear_levels\":\"9,9,9,9\""),
                    Event("s0", 3, -899, "s0-1", "room_start", Room(1, "combat")),
                    Event("s0", 4, -600, "s0-1", "floor_complete", "\"floor_index\":1,\"floor_id\":\"f1\",\"active_sec\":244.000,\"rooms\":6"),
                    Event("s0", 5, -500, "s0-1", "run_end", "\"result\":\"defeat\",\"cause\":\"killed\",\"floors_completed\":1,\"active_sec\":390.000")
                });
                List<DevicePull.RunRecord> runs = DevicePull.Runs(DevicePull.ReadEvents(new[] { Path.Combine(folder, "telemetry") }));
                DevicePull.RunRecord geared = runs.Single(r => r.Id == "s0-1");
                Assert.That((geared.GearPower, geared.GearLevels), Is.EqualTo((4190, "9,9,9,9")));
                Assert.That(runs.Where(r => r.Id != "s0-1").Select(r => r.GearPower), Is.All.EqualTo(-1), "No gear_power reads as ungeared.");

                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { folder });
                Assert.That(device.GearedRuns, Is.EqualTo(1));
                Assert.That(device.Runs, Is.EqualTo(3), "The pull's own three runs, as without it.");
                Assert.That(device.Floors.Count(f => f.Seconds == 244f), Is.EqualTo(0), "None of its floors.");
                return 0;
            });
        }

        // A run played on a difficulty tier above Forged (run_start's tier, docs/54 section 21) is read with its tier, left out
        // of the owner's floors and runs and counted apart, since the simulation those floors are read against plays Forged;
        // a run without the key is Forged, and the pull's other runs read exactly as without it.
        [Test]
        public void ATieredRunIsLeftOutOfTheOwnersFloors()
        {
            InTemp(root =>
            {
                string folder = TodaysPull(root);
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.2.jsonl"), new[]
                {
                    Event("s0", 1, -900, null, "session_start", "\"schema\":1"),
                    Event("s0", 2, -899, "s0-1", "run_start",
                        "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"seed\":5,\"tier\":\"tempered\""),
                    Event("s0", 3, -899, "s0-1", "room_start", Room(1, "combat")),
                    Event("s0", 4, -600, "s0-1", "floor_complete", "\"floor_index\":1,\"floor_id\":\"f1\",\"active_sec\":233.000,\"rooms\":6"),
                    Event("s0", 5, -500, "s0-1", "run_end", "\"result\":\"defeat\",\"cause\":\"killed\",\"floors_completed\":1,\"active_sec\":390.000")
                });
                List<DevicePull.RunRecord> runs = DevicePull.Runs(DevicePull.ReadEvents(new[] { Path.Combine(folder, "telemetry") }));
                Assert.That(runs.Single(r => r.Id == "s0-1").Tier, Is.EqualTo("tempered"));
                Assert.That(runs.Where(r => r.Id != "s0-1").Select(r => r.Tier), Is.All.Null, "No tier reads as Forged.");

                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { folder });
                Assert.That(device.TieredRuns, Is.EqualTo(1));
                Assert.That(device.GearedRuns, Is.Zero);
                Assert.That(device.Runs, Is.EqualTo(3), "The pull's own three runs, as without it.");
                Assert.That(device.Floors.Count(f => f.Seconds == 233f), Is.EqualTo(0), "None of its floors.");
                return 0;
            });
        }

        // Several runs and heroes in one pull, across a rotation: each floor under its run's hero, the finale (the swarm
        // room, floor 3) named, floor 2 - its gate at 210 s as floor 1's - read beside the row, the pit's death by its
        // cause, the whole Descent by run_end's active_sec, and the run still on as a floor never finished.
        [Test]
        public void ThreeFloorsAPitDeathAndTwoHeroesInOnePullAreRead()
        {
            InTemp(root =>
            {
                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { TodaysPull(root) });
                Assert.That(device.Runs, Is.EqualTo(3));
                Assert.That(device.UnfinishedFloors, Is.EqualTo(1), "the second session's floor 2, still on at the pull");
                Assert.That(device.Floors.Select(f => (f.HeroId, f.Floor, f.Cleared, f.Seconds, f.Finale, f.Cause)), Is.EquivalentTo(new[]
                {
                    ("hero_vanguard", 1, true, 280f, false, (string)null), ("hero_vanguard", 2, true, 270f, false, null), ("hero_vanguard", 3, true, 68f, true, null),
                    ("hero_cinder_arcanist", 1, true, 265f, false, null), ("hero_cinder_arcanist", 2, false, 135f, false, "killed_by:pit_eruption"),
                    ("hero_vanguard", 1, true, 290f, false, null)
                }));
                Assert.That(device.Descents.Select(d => (d.HeroId, d.Floors, d.Seconds)), Is.EqualTo(new[] { ("hero_vanguard", 3, 618f) }));

                FoundryGate.Row owner = FoundryGate.Rows(Batches(), null, new FoundryGate.Evidence { Device = device }).Single(r => r.Criterion == FoundryGate.OwnersFloor);
                Assert.That(owner.Status, Is.EqualTo(FoundryGate.Met), "the Vanguard's floor 1 P50 285 s");
                Assert.That(owner.Basis, Does.Contain("Vanguard floor 1 P50 285 s over 2 runs (2 cleared, P50 285 s), floor 2 P50 270 s over 1 run (1 cleared, P50 270 s), " +
                                                      "the finale (floor 3) P50 68 s over 1 run (1 cleared, P50 68 s); Ilya floor 1 P50 265 s over 1 run (1 cleared, P50 265 s), floor 2 P50 135 s over 1 run (0 cleared)."));
                Assert.That(owner.Basis, Does.Contain("The Vanguard's floor 2, its gate open at 210 s as floor 1's: P50 270 s, within 240-360 s (beside the row; floor 1 decides)."));
                Assert.That(owner.Basis, Does.Contain("Deaths by run_end's cause: killed_by:pit_eruption 1 (Ilya floor 2)."));
                Assert.That(owner.Basis, Does.Contain("Whole Descents (run_end victory, its active_sec): Vanguard 1, P50 618 s (10.3 min)."));
                Assert.That(owner.Basis, Does.Contain("1 floor never finished"));
                return 0;
            });
        }

        // FileTelemetryStore holds events.jsonl open while the game runs, sharing only reading and deletion: the pull's
        // reader shares writing, so a folder the game still writes reads the same.
        [Test]
        public void ATelemetryFileTheGameHoldsOpenIsRead()
        {
            InTemp(root =>
            {
                string folder = TodaysPull(root);
                string current = Path.Combine(folder, "telemetry", "events.jsonl");
                using (new FileStream(current, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read | FileShare.Delete, 1))
                {
                    Assert.That(DevicePull.ReadEvents(new[] { Path.Combine(folder, "telemetry") }).Count(e => e.Session == "s2"), Is.EqualTo(6));
                    Assert.That(DevicePull.Read(new[] { folder }).Runs, Is.EqualTo(3));
                }
                return 0;
            });
        }

        // The ground projection's [Perf] lines: the load's pre-warm is left out; one-time work at a ramp is named, and the
        // long frame it ran in is named as the ramp's. Frames past 35 ms out of play are counted apart, and a window in the
        // finale's swarm (no horde_sample) is named as having no alive count.
        [Test]
        public void TheGroundProjectionAndLongFramesAreReadAtLoadAtARampAndOutOfPlay()
        {
            InTemp(root =>
            {
                FoundryGate.Row Frames(FoundryGate.DeviceEvidence device) =>
                    FoundryGate.Rows(Batches(), null, new FoundryGate.Evidence { Device = device }).Single(r => r.Criterion == FoundryGate.DeviceFrames);
                string[] load =
                {
                    Log(.5, "[Perf] ground projection: prewarm 4.12 ms, material 1.05 ms, grids 2.31 ms; frame 46.8 ms, main thread 44.9 ms, allocated 612.4 KB"),
                    Log(.5, "[Perf] long frame 46.8 ms, main thread 44.9 ms, allocated 612.4 KB, time scale 1"),
                    Log(125, string.Format(System.Globalization.CultureInfo.InvariantCulture, Window, "18.0", 0)),
                    Log(630, string.Format(System.Globalization.CultureInfo.InvariantCulture, Window, "18.0", 0))
                };

                FoundryGate.DeviceEvidence clean = DevicePull.Read(new[] { TodaysPull(Path.Combine(root, "clean"), load) });
                Assert.That(clean.GroundLoad, Is.EqualTo(1));
                Assert.That(clean.RampWork, Is.Empty);
                Assert.That(clean.LongFrames.Select(f => (f.Ms, f.Play, f.Ramp)), Is.EqualTo(new[] { (46.8f, false, false) }), "the load's, before the first wave");
                Assert.That(clean.Windows.Select(w => (w.Play, w.Finale, w.Alive)), Is.EqualTo(new[] { (true, false, -1), (true, true, -1) }));
                string basis = Frames(clean).Basis;
                Assert.That(basis, Does.Contain("The ground projection's one-time work: 1 load with the pre-warm (left out), none at a ramp."));
                Assert.That(basis, Does.Contain("Past 35 ms out of play (loads, menus, card offers; not judged): 1 frame, the longest 46.8 ms."));
                Assert.That(basis, Does.Contain("1 window in play in the finale's swarm, which writes no horde_sample: alive only where a [Perf] wave line counted it (0 did)."));
                Assert.That(basis, Does.Contain("no frame past 35 ms in play"));

                // A long frame in a run's last second of slack, with no run loading, stays in play.
                string[] back = { Log(676.5, "[Perf] long frame 44.0 ms, main thread 42.0 ms, allocated 300.0 KB, time scale 1") };
                Assert.That(DevicePull.Read(new[] { TodaysPull(Path.Combine(root, "back"), back) }).LongFrames.Single().Play, Is.True,
                    "inside s1-1's slack and no run's load: read in play");

                string[] ramp = load.Concat(new[]
                {
                    Log(120, "[Perf] ground projection: prewarm 0.00 ms, material 1.20 ms, grids 2.40 ms; frame 41.3 ms, main thread 39.0 ms, allocated 80.2 KB"),
                    Log(120, "[Perf] long frame 41.3 ms, main thread 39.0 ms, allocated 80.2 KB, time scale 1"),
                    Log(123, string.Format(System.Globalization.CultureInfo.InvariantCulture, Window, "41.3", 1))
                }).ToArray();
                FoundryGate.DeviceEvidence stall = DevicePull.Read(new[] { TodaysPull(Path.Combine(root, "stall"), ramp) });
                Assert.That(stall.RampWork.Select(f => (f.Ms, f.Play)), Is.EqualTo(new[] { (41.3f, true) }));
                Assert.That(stall.LongFrames.Where(f => f.Play).Select(f => (f.Ms, f.Ramp)), Is.EqualTo(new[] { (41.3f, true) }));
                FoundryGate.Row row = Frames(stall);
                Assert.That(row.Status, Is.EqualTo(FoundryGate.NotMet), "a frame past 35 ms in play");
                Assert.That(row.Basis, Does.Contain("Past 35 ms in play: 41.3 ms (a long frame at a ramp's first entry)."));
                Assert.That(row.Basis, Does.Contain("1 load with the pre-warm (left out); 1 at a ramp's first entry, the pre-warm missing it, in frames of 41.3 ms."));
                return 0;
            });
        }

        // A ramp's one-time work and its long frame inside the next run's load, which falls in the last run's second of
        // slack, are read by the same rule: neither is in play.
        [Test]
        public void RampWorkAndLongFramesInTheNextRunsLoadAreNotInPlay()
        {
            InTemp(root =>
            {
                string folder = Path.Combine(root, "device-20261113-094000");
                Directory.CreateDirectory(Path.Combine(folder, "telemetry"));
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.jsonl"), new[]
                {
                    Event("s1", 1, 0, null, "session_start", "\"schema\":1"),
                    Event("s1", 2, 0, "s1-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\""),
                    Event("s1", 3, 0, "s1-1", "room_start", Room(1, "combat")),
                    Event("s1", 4, 1, "s1-1", "wave_start", "\"floor_index\":1,\"room_index\":1,\"wave_index\":1,\"enemy_count\":2"),
                    Event("s1", 5, 100, "s1-1", "run_end", "\"result\":\"extracted\",\"cause\":\"extracted\",\"floors_completed\":0,\"active_sec\":99.000"),
                    Event("s1", 6, 101.5, "s1-2", "run_start", "\"run_ordinal\":2,\"hero_id\":\"hero_vanguard\""),
                    Event("s1", 7, 101.5, "s1-2", "room_start", Room(1, "combat")),
                    Event("s1", 8, 102.5, "s1-2", "wave_start", "\"floor_index\":1,\"room_index\":1,\"wave_index\":1,\"enemy_count\":2")
                });
                File.WriteAllLines(Path.Combine(folder, DevicePull.ManifestName), new[] { "pulled_utc: 2026-11-13T09:40:00Z", "logcat_offset: +0000" });
                File.WriteAllLines(Path.Combine(folder, "logcat-unity.txt"), new[]
                {
                    Log(50, "[Perf] ground projection: prewarm 0.00 ms, material 1.20 ms, grids 2.40 ms; frame 41.3 ms, main thread 39.0 ms, allocated 80.2 KB"),
                    Log(50, "[Perf] long frame 41.3 ms, main thread 39.0 ms, allocated 80.2 KB, time scale 1"),
                    Log(100.8, "[Perf] ground projection: prewarm 0.00 ms, material 1.10 ms, grids 2.20 ms; frame 39.9 ms, main thread 38.0 ms, allocated 70.1 KB"),
                    Log(100.8, "[Perf] long frame 39.9 ms, main thread 38.0 ms, allocated 70.1 KB, time scale 1")
                });

                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { folder });
                Assert.That(device.RampWork.Select(f => (f.Ms, f.Play)), Is.EqualTo(new[] { (41.3f, true), (39.9f, false) }));
                Assert.That(device.LongFrames.Select(f => (f.Ms, f.Ramp, f.Play)), Is.EqualTo(new[] { (41.3f, true, true), (39.9f, true, false) }));
                return 0;
            });
        }

        // docs/57 section 5.3's skills (schema 2), read run by run and summed by hero and slot over the owner's runs: each
        // slot's uses, the taps the HUD refused by reason, the uses that found nothing in reach and the drags begun on a
        // button. A schema 1 ability_used names no slot and is read as skill 1's (the only one that could write it), but a
        // schema 1 run is left out of the skills' line, which it could never have filled; with none of schema 2 the report
        // says nothing of the skills, so an older pull's report reads as it did.
        [Test]
        public void TheSkillsOfSchemaTwoAreReadSlotBySlot()
        {
            const string Place = "\"floor_index\":1,\"room_index\":1,\"room_active_sec\":12.000";
            const string Burst = "\"slot\":1,\"ability_id\":\"ability_forge_burst\"";
            string[] schemaOne =
            {
                Event("s1", 1, 0, null, "session_start", "\"schema\":1"),
                Event("s1", 2, 1, "s1-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"ability_id\":\"ability_forge_burst\""),
                Event("s1", 3, 20, "s1-1", "ability_used", "\"ability_id\":\"ability_forge_burst\"," + Place),
                Event("s1", 4, 30, "s1-1", "ability_used", "\"ability_id\":\"ability_forge_burst\"," + Place),
                Event("s1", 5, 60, "s1-1", "run_end", "\"result\":\"defeat\",\"cause\":\"killed\",\"floors_completed\":0,\"active_sec\":59.000")
            };
            string[] schemaTwo =
            {
                Event("s2", 1, 100, null, "session_start", "\"schema\":2", 2),
                Event("s2", 2, 101, "s2-1", "run_start",
                    "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"ability_id\":\"ability_forge_burst\",\"deepest_floor\":3,\"seed\":5,\"skill_2_id\":\"ability_iron_resolve\"", 2),
                Event("s2", 3, 110, "s2-1", "ability_used", "\"ability_id\":\"ability_forge_burst\"," + Place + ",\"slot\":1", 2),
                Event("s2", 4, 110, "s2-1", "ability_wasted", Burst + "," + Place + ",\"hero_hp\":80.000,\"hero_max_hp\":100.000", 2),
                Event("s2", 5, 111, "s2-1", "ability_refused", Burst + ",\"reason\":\"cooling\",\"cooldown_sec\":7.000," + Place, 2),
                Event("s2", 6, 112, "s2-1", "ability_refused", Burst + ",\"reason\":\"held\",\"cooldown_sec\":6.000," + Place, 2),
                Event("s2", 7, 120, "s2-1", "ability_used", "\"ability_id\":\"ability_iron_resolve\"," + Place + ",\"slot\":2", 2),
                Event("s2", 8, 125, "s2-1", "stick_on_button", "\"slot\":2,\"ability_id\":\"ability_iron_resolve\",\"stick_held\":false," + Place, 2),
                Event("s2", 9, 126, "s2-1", "stick_on_button", Burst + ",\"stick_held\":true," + Place, 2),
                Event("s2", 10, 127, "s2-1", "ability_refused", "\"slot\":3,\"ability_id\":null,\"reason\":\"locked\",\"cooldown_sec\":0.000," + Place, 2),
                Event("s2", 11, 160, "s2-1", "ability_used", "\"ability_id\":\"ability_forge_burst\"," + Place + ",\"slot\":1", 2),
                Event("s2", 12, 220, "s2-1", "run_end",
                    "\"result\":\"defeat\",\"cause\":\"killed\",\"floors_completed\":0,\"active_sec\":120.000,\"skill_1_uses\":2,\"skill_2_uses\":1", 2)
            };

            InTemp(root =>
            {
                string folder = Path.Combine(root, "device-20261126-120000");
                Directory.CreateDirectory(Path.Combine(folder, "telemetry"));
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.jsonl"), schemaOne.Concat(schemaTwo));
                File.WriteAllLines(Path.Combine(folder, DevicePull.ManifestName), new[] { "pulled_utc: 2026-11-13T12:00:00Z", "logcat_offset: +0000" });

                List<DevicePull.RunRecord> runs = DevicePull.Runs(DevicePull.ReadEvents(new[] { Path.Combine(folder, "telemetry") }));
                Assert.That(runs.Select(r => (r.Id, r.Schema)), Is.EqualTo(new[] { ("s1-1", 1), ("s2-1", 2) }));
                Assert.That(runs[0].Skills[0].Uses, Is.EqualTo(2), "a schema 1 ability_used is skill 1's");
                Assert.That(runs[0].SkillIds, Is.EqualTo(new[] { "ability_forge_burst", null, null }));
                DevicePull.RunRecord two = runs[1];
                Assert.That(two.SkillIds, Is.EqualTo(new[] { "ability_forge_burst", "ability_iron_resolve", null }));
                Assert.That(two.Skills.Select(s => (s.Uses, s.Cooling, s.Held, s.Locked, s.Wasted, s.Drags, s.DragsOneThumb)),
                    Is.EqualTo(new[] { (2, 1, 1, 0, 1, 1, 0), (1, 0, 0, 0, 0, 1, 1), (0, 0, 0, 1, 0, 0, 0) }));
                Assert.That(two.ActiveSeconds, Is.EqualTo(120f));

                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { folder });
                Assert.That(device.Runs, Is.EqualTo(2), "the floors read both runs, whatever their schema");
                Assert.That(device.Skills.Select(s => (s.HeroId, s.Slot, s.AbilityId, s.Runs, s.Seconds, s.Uses)), Is.EqualTo(new[]
                {
                    ("hero_vanguard", 1, "ability_forge_burst", 1, 120f, 2), ("hero_vanguard", 2, "ability_iron_resolve", 1, 120f, 1),
                    ("hero_vanguard", 3, (string)null, 0, 0f, 0)
                }), "the schema 2 run alone");
                string section = FoundryGate.Section(Batches(), null, new FoundryGate.Evidence { Device = device });
                Assert.That(section, Does.Contain(
                    "Skills on the device (docs/57 section 5.3, the owner's schema 2 runs on that APK; reported, no criterion): Vanguard - " +
                    "skill 1 (ability_forge_burst): 2 uses in 1 run carrying it, 1.0 a minute of active play, 2 taps refused (1 cooling, 1 held, 0 locked, 0 planted), " +
                    "1 wasted (nothing in its reach), 1 drag begun on its button (0 with no finger on the stick); " +
                    "skill 2 (ability_iron_resolve): 1 use in 1 run carrying it, 0.5 a minute of active play, 0 taps refused (0 cooling, 0 held, 0 locked, 0 planted), " +
                    "0 wasted (nothing in its reach), 1 drag begun on its button (1 with no finger on the stick); " +
                    "skill 3 (shown locked): 0 uses in 0 runs carrying it, 1 tap refused (0 cooling, 0 held, 1 locked, 0 planted), " +
                    "0 wasted (nothing in its reach), 0 drags begun on its button (0 with no finger on the stick)."));

                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.jsonl"), schemaOne);
                FoundryGate.DeviceEvidence older = DevicePull.Read(new[] { folder });
                Assert.That(older.Skills, Is.Empty);
                Assert.That(FoundryGate.Section(Batches(), null, new FoundryGate.Evidence { Device = older }), Does.Not.Contain("Skills on the device"));
                return 0;
            });
        }

        // A run with no closing line (the app swiped away or the phone pulled mid-run) has no active seconds: its uses are
        // counted, but the minute rate reads only the runs whose time is known, so it is not inflated by uses against no time.
        [Test]
        public void ARunWithNoClosingLineDoesNotInflateTheSkillsRate()
        {
            const string Place = "\"floor_index\":1,\"room_index\":1,\"room_active_sec\":12.000";
            var lines = new List<string>
            {
                Event("s2", 1, 100, null, "session_start", "\"schema\":2", 2),
                Event("s2", 2, 101, "s2-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"ability_id\":\"ability_forge_burst\"", 2),
                Event("s2", 3, 110, "s2-1", "ability_used", "\"ability_id\":\"ability_forge_burst\"," + Place + ",\"slot\":1", 2),
                Event("s2", 4, 160, "s2-1", "ability_used", "\"ability_id\":\"ability_forge_burst\"," + Place + ",\"slot\":1", 2),
                Event("s2", 5, 220, "s2-1", "run_end",
                    "\"result\":\"defeat\",\"cause\":\"killed\",\"floors_completed\":0,\"active_sec\":120.000,\"skill_1_uses\":2", 2),
                Event("s3", 1, 300, null, "session_start", "\"schema\":2", 2),
                Event("s3", 2, 301, "s3-1", "run_start", "\"run_ordinal\":2,\"hero_id\":\"hero_vanguard\",\"ability_id\":\"ability_forge_burst\"", 2)
            };
            for (int i = 0; i < 10; i++)
                lines.Add(Event("s3", 3 + i, 310 + i * 5, "s3-1", "ability_used", "\"ability_id\":\"ability_forge_burst\"," + Place + ",\"slot\":1", 2));

            InTemp(root =>
            {
                string folder = Path.Combine(root, "device-20261126-130000");
                Directory.CreateDirectory(Path.Combine(folder, "telemetry"));
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.jsonl"), lines);
                File.WriteAllLines(Path.Combine(folder, DevicePull.ManifestName), new[] { "pulled_utc: 2026-11-13T12:00:00Z", "logcat_offset: +0000" });

                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { folder });
                FoundryGate.DeviceSkill burst = device.Skills.Single(s => s.Slot == 1);
                Assert.That((burst.Uses, burst.TimedUses, burst.Seconds), Is.EqualTo((12, 2, 120f)));
                Assert.That(FoundryGate.Section(Batches(), null, new FoundryGate.Evidence { Device = device }),
                    Does.Contain("1.0 a minute of active play"), "2 uses over 2 timed minutes, the open run's 10 left out of the rate");
                return 0;
            });
        }

        // The follow-up to the review of 2026-12-04: a tap on the Shield Rush greyed by Myrr's roots is ability_refused with
        // reason "planted" (a fourth reason, schema 2 still), tallied apart from the other three and said in the skills'
        // line; it had been read as cooling, the reader's word for a reason it does not know.
        [Test]
        public void APlantedRefusalIsTalliedApart()
        {
            const string Place = "\"floor_index\":3,\"room_index\":4,\"room_active_sec\":12.000";
            const string Rush = "\"slot\":3,\"ability_id\":\"ability_shield_rush\"";
            string[] lines =
            {
                Event("s2", 1, 100, null, "session_start", "\"schema\":2", 2),
                Event("s2", 2, 101, "s2-1", "run_start",
                    "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"ability_id\":\"ability_forge_burst\",\"deepest_floor\":3,\"seed\":5," +
                    "\"skill_2_id\":\"ability_iron_resolve\",\"skill_3_id\":\"ability_shield_rush\"", 2),
                Event("s2", 3, 110, "s2-1", "ability_refused", Rush + ",\"reason\":\"planted\",\"cooldown_sec\":0.000," + Place, 2),
                Event("s2", 4, 111, "s2-1", "ability_refused", Rush + ",\"reason\":\"planted\",\"cooldown_sec\":4.500," + Place, 2),
                Event("s2", 5, 112, "s2-1", "ability_refused", Rush + ",\"reason\":\"cooling\",\"cooldown_sec\":3.500," + Place, 2),
                Event("s2", 6, 160, "s2-1", "run_end",
                    "\"result\":\"defeat\",\"cause\":\"killed\",\"floors_completed\":2,\"active_sec\":60.000,\"skill_1_uses\":0,\"skill_2_uses\":0,\"skill_3_uses\":0", 2)
            };

            InTemp(root =>
            {
                string folder = Path.Combine(root, "device-20261204-120000");
                Directory.CreateDirectory(Path.Combine(folder, "telemetry"));
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.jsonl"), lines);
                File.WriteAllLines(Path.Combine(folder, DevicePull.ManifestName), new[] { "pulled_utc: 2026-12-04T12:00:00Z", "logcat_offset: +0000" });

                DevicePull.SkillTally rush = DevicePull.Runs(DevicePull.ReadEvents(new[] { Path.Combine(folder, "telemetry") }))[0].Skills[2];
                Assert.That((rush.Cooling, rush.Held, rush.Locked, rush.Planted, rush.Any), Is.EqualTo((1, 0, 0, 2, true)));

                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { folder });
                FoundryGate.DeviceSkill row = device.Skills.Single(s => s.Slot == 3);
                Assert.That((row.AbilityId, row.Cooling, row.Planted), Is.EqualTo(("ability_shield_rush", 1, 2)));
                Assert.That(FoundryGate.Section(Batches(), null, new FoundryGate.Evidence { Device = device }), Does.Contain(
                    "skill 3 (ability_shield_rush): 0 uses in 1 run carrying it, 0.0 a minute of active play, " +
                    "3 taps refused (1 cooling, 0 held, 0 locked, 2 planted), "));
                return 0;
            });
        }

        // The review of 2026-12-04's lines, all additive within schema 2: session_start's launch_ordinal and first_open,
        // run_start's lifetime_run last, first_death after its run_end and first_basma after its anvil_attempt (outside any
        // run), store_purchase restored - and a later launch's reward_result "left" under an earlier run's id (docs/58 7.3),
        // which is read as no line of that run, and as no run of its own where the earlier run's lines rotated away. The
        // pull reads exactly as without them.
        [Test]
        public void TheInstallsLinesAndALaterLaunchsLeftOfferReadAsBefore()
        {
            string[] Session(bool lifetime)
            {
                var lines = new List<string>();
                int seq = 0;
                void Add(double seconds, string run, string name, string fields) => lines.Add(Event("s0", ++seq, seconds, run, name, fields, 2));
                Add(-900, null, "session_start", "\"schema\":2,\"app_version\":\"0.1.0\"" + (lifetime ? ",\"launch_ordinal\":1" : string.Empty));
                if (lifetime)
                    Add(-900, null, "first_open", string.Empty);
                Add(-899, "s0-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"seed\":5" + (lifetime ? ",\"lifetime_run\":1" : string.Empty));
                Add(-899, "s0-1", "room_start", Room(1, "combat"));
                Add(-600, "s0-1", "floor_complete", "\"floor_index\":1,\"floor_id\":\"f1\",\"active_sec\":281.000,\"rooms\":7");
                Add(-590, "s0-1", "room_start", Room(2, "combat"));
                Add(-500, "s0-1", "run_end", "\"result\":\"defeat\",\"cause\":\"killed\",\"floors_completed\":1,\"active_sec\":390.000,\"skill_1_uses\":0");
                if (lifetime)
                    Add(-500, null, "first_death", "\"lifetime_run\":1,\"floor_index\":2,\"active_sec\":390.000,\"cause\":\"killed\"");
                Add(-499, "s0-1", "reward_offer", "\"offer\":\"video\",\"run_gold\":40,\"bonus_gold\":20,\"multiplier_pct\":150,\"completed_runs\":2");
                Add(-480, null, "anvil_attempt", "\"item_uid\":3,\"item_id\":\"item_cinder_ring\",\"slot\":\"ring\",\"level\":1,\"from_level\":0,\"success\":true");
                if (lifetime)
                {
                    Add(-480, null, "first_basma", "\"item_uid\":3,\"item_id\":\"item_cinder_ring\",\"slot\":\"ring\",\"level\":1,\"from_level\":0,\"success\":true,\"lifetime_run\":1");
                    Add(-470, null, "store_purchase", "\"product\":\"skip_reward_videos\",\"result\":\"restored\"");
                }
                return lines.ToArray();
            }

            InTemp(root =>
            {
                string Pull(string name, bool lifetime, params string[] later)
                {
                    string folder = TodaysPull(Path.Combine(root, name));
                    File.WriteAllLines(Path.Combine(folder, "telemetry", "events.2.jsonl"), Session(lifetime).Concat(later));
                    return folder;
                }

                string plainFolder = Pull("plain", false);
                string fullFolder = Pull("full", true,
                    Event("s3", 1, 2400, null, "session_start", "\"schema\":2,\"launch_ordinal\":2", 2),
                    Event("s3", 2, 2400, "s0-1", "reward_result", "\"result\":\"left\",\"credited\":false,\"bonus_gold\":0", 2),
                    Event("s3", 3, 2400, "s9-4", "reward_result", "\"result\":\"left\",\"credited\":false,\"bonus_gold\":0", 2));
                FoundryGate.DeviceEvidence plain = DevicePull.Read(new[] { plainFolder });
                FoundryGate.DeviceEvidence full = DevicePull.Read(new[] { fullFolder });
                Assert.That(full.Runs, Is.EqualTo(4), "The pull's own three runs and s0's.");
                Assert.That((full.Runs, full.UnfinishedFloors, full.EarlierRuns, full.Descents.Count),
                    Is.EqualTo((plain.Runs, plain.UnfinishedFloors, plain.EarlierRuns, plain.Descents.Count)));
                Assert.That(full.Floors.Select(f => (f.HeroId, f.Floor, f.Cleared, f.Seconds, f.Cause)),
                    Is.EqualTo(plain.Floors.Select(f => (f.HeroId, f.Floor, f.Cleared, f.Seconds, f.Cause))));

                List<DevicePull.RunRecord> runs = DevicePull.Runs(DevicePull.ReadEvents(new[] { Path.Combine(fullFolder, "telemetry") }));
                Assert.That(runs.Select(r => r.Id), Has.No.Member("s9-4"), "A left offer's line alone is no run.");
                DevicePull.RunRecord s0 = runs.Single(r => r.Id == "s0-1");
                Assert.That((s0.Started, s0.Result, s0.End, s0.DiedFloor, s0.DiedSeconds, s0.Schema),
                    Is.EqualTo((true, "defeat", Day.AddSeconds(-500), 2, 109f, 2)), "The later launch's line moves nothing of the run.");
                return 0;
            });
        }

        // docs/75 section 13 (development/resume.txt): a climb killed below a gate and resumed in a later launch is one run.
        // The Vanguard's is killed on floor 2 and resumed once, through to its victory; Ilya's is killed on floor 3, resumed,
        // killed again at floor 3's gate after its floor_complete (the checkpoint still floor 3's), resumed again and dies on
        // floor 3. Each later session's lines from its run_resume on are the run's: no run_interrupted reads as an end, the
        // floor resumed counts once (its replay's), and run_end's counters - the whole climb's, carried through the
        // checkpoint - set the floor died on. A long frame while the app was dead or loading the resume is out of play.
        [Test]
        public void AKilledAndResumedClimbIsReadAsOneRunWithItsResumes()
        {
            string[] lines =
            {
                Event("s1", 1, 0, null, "session_start", "\"schema\":2", 2),
                Event("s1", 2, 1, "s1-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"ability_id\":\"ability_forge_burst\"", 2),
                Event("s1", 3, 1, "s1-1", "room_start", Room(1, "combat"), 2),
                Event("s1", 4, 2, "s1-1", "wave_start", "\"floor_index\":1,\"room_index\":1,\"wave_index\":1,\"enemy_count\":2", 2),
                Event("s1", 5, 300, "s1-1", "floor_complete", "\"floor_index\":1,\"floor_id\":\"f1\",\"active_sec\":280.000,\"rooms\":7", 2),
                Event("s1", 6, 310, "s1-1", "room_start", Room(2, "combat"), 2),
                Event("s1", 7, 320, "s1-1", "ability_used", "\"ability_id\":\"ability_forge_burst\",\"floor_index\":2,\"room_index\":1,\"slot\":1", 2),
                Event("s1", 8, 330, "s1-1", "run_interrupted", "\"reason\":\"scene_unloaded\",\"floor_index\":2,\"room_index\":1,\"active_sec\":300.000", 2),
                // The next launch resumes floor 2 from its start; the climb's clock goes on from the gate's 280 s.
                Event("s2", 1, 400, null, "session_start", "\"schema\":2", 2),
                Event("s2", 2, 405, "s1-1", "run_resume", "\"floor_index\":2,\"start_floor\":1,\"hero_id\":\"hero_vanguard\",\"seed\":5,\"tier\":\"forged\",\"run_level\":12", 2),
                Event("s2", 3, 405, "s1-1", "room_start", Room(2, "combat"), 2),
                Event("s2", 4, 406, "s1-1", "wave_start", "\"floor_index\":2,\"room_index\":1,\"wave_index\":1,\"enemy_count\":2", 2),
                Event("s2", 5, 700, "s1-1", "floor_complete", "\"floor_index\":2,\"floor_id\":\"f2\",\"active_sec\":270.000,\"rooms\":6", 2),
                Event("s2", 6, 705, "s1-1", "room_start", Room(3, "swarm"), 2),
                Event("s2", 7, 775, "s1-1", "floor_complete", "\"floor_index\":3,\"floor_id\":\"floor_final_swarm\",\"active_sec\":68.000,\"rooms\":1", 2),
                Event("s2", 8, 776, "s1-1", "run_end",
                    "\"result\":\"victory\",\"cause\":\"cleared\",\"floors_completed\":3,\"active_sec\":618.000,\"skill_1_uses\":0", 2),
                // Ilya's climb: floors 1 and 2, killed on floor 3.
                Event("s2", 9, 800, "s2-1", "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_cinder_arcanist\"", 2),
                Event("s2", 10, 800, "s2-1", "room_start", Room(1, "combat"), 2),
                Event("s2", 11, 1070, "s2-1", "floor_complete", "\"floor_index\":1,\"floor_id\":\"f1\",\"active_sec\":265.000,\"rooms\":7", 2),
                Event("s2", 12, 1080, "s2-1", "room_start", Room(2, "combat"), 2),
                Event("s2", 13, 1330, "s2-1", "floor_complete", "\"floor_index\":2,\"floor_id\":\"f2\",\"active_sec\":250.000,\"rooms\":6", 2),
                Event("s2", 14, 1340, "s2-1", "room_start", Room(3, "swarm"), 2),
                Event("s2", 15, 1360, "s2-1", "run_interrupted", "\"reason\":\"scene_unloaded\",\"floor_index\":3,\"active_sec\":535.000", 2),
                // Resumed at floor 3, which it clears; killed at the gate before the Descend: the checkpoint is still floor 3's.
                Event("s3", 1, 1500, null, "session_start", "\"schema\":2", 2),
                Event("s3", 2, 1505, "s2-1", "run_resume", "\"floor_index\":3,\"start_floor\":1,\"hero_id\":\"hero_cinder_arcanist\",\"seed\":7,\"tier\":\"forged\",\"run_level\":20", 2),
                Event("s3", 3, 1505, "s2-1", "room_start", Room(3, "swarm"), 2),
                Event("s3", 4, 1545, "s2-1", "floor_complete", "\"floor_index\":3,\"floor_id\":\"floor_final_swarm\",\"active_sec\":40.000,\"rooms\":1", 2),
                Event("s3", 5, 1550, "s2-1", "run_interrupted", "\"reason\":\"scene_unloaded\",\"floor_index\":3,\"active_sec\":560.000", 2),
                // Resumed at floor 3 again, and dies on it to the pit.
                Event("s4", 1, 1700, null, "session_start", "\"schema\":2", 2),
                Event("s4", 2, 1705, "s2-1", "run_resume", "\"floor_index\":3,\"start_floor\":1,\"hero_id\":\"hero_cinder_arcanist\",\"seed\":7,\"tier\":\"forged\",\"run_level\":20", 2),
                Event("s4", 3, 1705, "s2-1", "room_start", Room(3, "swarm"), 2),
                Event("s4", 4, 1706, "s2-1", "wave_start", "\"floor_index\":3,\"room_index\":1,\"wave_index\":1,\"enemy_count\":2", 2),
                Event("s4", 5, 1800, "s2-1", "run_end",
                    "\"result\":\"defeat\",\"cause\":\"killed_by:pit_eruption\",\"floors_completed\":2,\"active_sec\":600.000", 2)
            };

            InTemp(root =>
            {
                string folder = Path.Combine(root, "device-20261217-120000");
                Directory.CreateDirectory(Path.Combine(folder, "telemetry"));
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.jsonl"), lines);
                File.WriteAllLines(Path.Combine(folder, DevicePull.ManifestName), new[] { "pulled_utc: 2026-11-13T12:00:00Z", "logcat_offset: +0000" });
                File.WriteAllLines(Path.Combine(folder, "logcat-unity.txt"), new[]
                {
                    Log(200, "[Perf] long frame 41.3 ms, main thread 39.0 ms, allocated 80.2 KB, time scale 1"),
                    Log(360, "[Perf] long frame 52.0 ms, main thread 50.0 ms, allocated 80.2 KB, time scale 1"),
                    Log(404, "[Perf] long frame 61.0 ms, main thread 60.0 ms, allocated 80.2 KB, time scale 1"),
                    Log(500, "[Perf] long frame 44.0 ms, main thread 40.0 ms, allocated 80.2 KB, time scale 1")
                });

                List<DevicePull.RunRecord> runs = DevicePull.Runs(DevicePull.ReadEvents(new[] { Path.Combine(folder, "telemetry") }));
                Assert.That(runs.Select(r => (r.Id, r.Started, r.Resumes, r.Result)),
                    Is.EqualTo(new[] { ("s1-1", true, 1, "victory"), ("s2-1", true, 2, "defeat") }), "Two runs, each once.");
                DevicePull.RunRecord vanguard = runs[0];
                Assert.That(vanguard.Cleared, Is.EqualTo(new[] { (1, 280f), (2, 270f), (3, 68f) }), "Floor 2 once: its replay's.");
                Assert.That((vanguard.Start, vanguard.End, vanguard.Seconds), Is.EqualTo((Day.AddSeconds(1), Day.AddSeconds(776), 618f)));
                Assert.That(vanguard.FinaleStart, Is.EqualTo(Day.AddSeconds(705)));
                Assert.That(vanguard.Skills[0].Uses, Is.Zero, "The use on floor 2 before the kill was played again: not in run_end's carried count.");
                Assert.That(vanguard.Gaps, Is.EqualTo(new[] { (Day.AddSeconds(330), Day.AddSeconds(407)) }),
                    "From the killed part's last line to the resumed part's first wave and a second.");
                DevicePull.RunRecord ilya = runs[1];
                Assert.That(ilya.Cleared, Is.EqualTo(new[] { (1, 265f), (2, 250f) }), "Floor 3's clear before the second kill is played again.");
                Assert.That((ilya.DiedFloor, ilya.DiedSeconds, ilya.Cause, ilya.Unfinished), Is.EqualTo((3, 85f, "killed_by:pit_eruption", false)),
                    "run_end's 600 s, the whole climb's, less floors 1 and 2.");
                Assert.That(ilya.Gaps.Count, Is.EqualTo(2));

                FoundryGate.DeviceEvidence device = DevicePull.Read(new[] { folder });
                Assert.That((device.Runs, device.ResumedRuns, device.Resumes, device.UnfinishedFloors), Is.EqualTo((2, 2, 3, 0)));
                Assert.That(device.Floors.Select(f => (f.HeroId, f.Floor, f.Cleared, f.Seconds)), Is.EqualTo(new[]
                {
                    ("hero_vanguard", 1, true, 280f), ("hero_vanguard", 2, true, 270f), ("hero_vanguard", 3, true, 68f),
                    ("hero_cinder_arcanist", 1, true, 265f), ("hero_cinder_arcanist", 2, true, 250f), ("hero_cinder_arcanist", 3, false, 85f)
                }));
                Assert.That(device.Descents.Select(d => (d.HeroId, d.Floors, d.Seconds)), Is.EqualTo(new[] { ("hero_vanguard", 3, 618f) }));
                Assert.That(device.LongFrames.Select(f => (f.Ms, f.Play)),
                    Is.EqualTo(new[] { (41.3f, true), (52f, false), (61f, false), (44f, true) }),
                    "In play before the kill and after the resume's opening; not while the app was dead or loading.");
                Assert.That(FoundryGate.Section(Batches(), null, new FoundryGate.Evidence { Device = device }),
                    Does.Contain("2 runs of them killed and resumed (3 resumes), each read as one run"));
                return 0;
            });
        }

        // docs/73 section 8.8: the skills' tallies of the play between a resumed run's checkpoint and its kill are not the run's
        // (that play was lost and played again), so what is counted is run_end's carried skill uses. Four kills: after floor
        // 1's Descend, in the resumed part before its next gate, after floor 2's Descend, and on floor 3 with its checkpoint
        // damaged, so the climb goes on from the backup, floor 2's.
        [Test]
        public void TheSkillUsesLostToAKillAreNotCounted()
        {
            const string Hero = "\"start_floor\":1,\"hero_id\":\"hero_vanguard\",\"seed\":5,\"tier\":\"forged\",\"run_level\":12";
            var lines = new List<string>();
            int seq = 0;
            string session = "s1";
            void Launch(string id, double at)
            {
                session = id;
                seq = 0;
                lines.Add(Event(session, ++seq, at, null, "session_start", "\"schema\":2", 2));
            }
            void Write(double at, string name, string fields) => lines.Add(Event(session, ++seq, at, "s1-1", name, fields, 2));
            void Use(double at, int floor) => Write(at, "ability_used", $"\"ability_id\":\"ability_forge_burst\",\"floor_index\":{floor},\"room_index\":1,\"slot\":1");
            void Refuse(double at, int floor) =>
                Write(at, "ability_refused", $"\"slot\":1,\"ability_id\":\"ability_forge_burst\",\"reason\":\"cooling\",\"cooldown_sec\":2.000,\"floor_index\":{floor},\"room_index\":1");
            void Descend(double at, int floor) => Write(at, "extract_choice", $"\"choice\":\"descend\",\"floor_index\":{floor}");

            Launch("s1", 0);
            Write(1, "run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\",\"ability_id\":\"ability_forge_burst\"");
            Use(10, 1);
            Use(20, 1);
            Refuse(21, 1);
            Descend(100, 1);
            Use(110, 2);
            Refuse(111, 2);
            Launch("s2", 200);
            Write(201, "run_resume", "\"floor_index\":2," + Hero);
            Use(210, 2);
            Launch("s3", 300);
            Write(301, "run_resume", "\"floor_index\":2," + Hero);
            Use(310, 2);
            Descend(400, 2);
            Use(410, 3);
            Launch("s4", 500);
            Write(501, "run_resume", "\"floor_index\":3," + Hero);
            Use(510, 3);
            Launch("s5", 600);
            Write(601, "run_resume", "\"floor_index\":2," + Hero);
            Use(610, 2);
            Descend(650, 2);
            Use(660, 3);
            Write(700, "run_end", "\"result\":\"defeat\",\"cause\":\"killed\",\"floors_completed\":2,\"active_sec\":300.000,\"skill_1_uses\":4");

            InTemp(root =>
            {
                string telemetry = Path.Combine(root, "device-20261217-120000", "telemetry");
                Directory.CreateDirectory(telemetry);
                File.WriteAllLines(Path.Combine(telemetry, "events.jsonl"), lines);
                DevicePull.RunRecord run = DevicePull.Runs(DevicePull.ReadEvents(new[] { telemetry })).Single();
                Assert.That((run.Resumes, run.Skills[0].Uses, run.Skills[0].Cooling), Is.EqualTo((4, 4, 1)), "run_end's skill_1_uses, and floor 1's refusal alone");
                return 0;
            });
        }

        // docs/73 section 8.8: the pull script's count by eye. A run is interrupted when its last run line is run_interrupted: a
        // run killed hard (no run_interrupted written), resumed, then left for good is one, where run_interrupted lines less
        // run_resume lines made none; one interrupted, resumed and ended is not. Its own session comes first though the phone's
        // clock went back a day before the resume.
        [Test]
        public void ThePullScriptReadsAnInterruptedRunByItsLastLine()
        {
            string script = Path.Combine(Samples(), "..", "..", "Device", "Pull-DeviceEvidence.ps1");
            InTemp(root =>
            {
                string folder = Path.Combine(root, "device-20261217-120000");
                Directory.CreateDirectory(Path.Combine(folder, "telemetry"));
                const string Resume = "\"floor_index\":2,\"hero_id\":\"hero_vanguard\"";
                const string Left = "\"reason\":\"scene_unloaded\",\"active_sec\":60.000";
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.1.jsonl"), new[]
                {
                    Event("s1", 1, 1, "s1-1", "run_start", "\"hero_id\":\"hero_vanguard\"", 2),
                    Event("s1", 2, 90, "s1-2", "run_start", "\"hero_id\":\"hero_vanguard\"", 2),
                    Event("s1", 3, 100, "s1-2", "run_interrupted", Left, 2),
                    Event("s1", 4, 110, "s1-3", "run_start", "\"hero_id\":\"hero_vanguard\"", 2)
                });
                File.WriteAllLines(Path.Combine(folder, "telemetry", "events.jsonl"), new[]
                {
                    Event("s2", 1, -86400, "s1-1", "run_resume", Resume, 2),
                    Event("s2", 2, -86300, "s1-1", "run_interrupted", Left, 2),
                    Event("s2", 3, -86200, "s1-2", "run_resume", Resume, 2),
                    Event("s2", 4, -86100, "s1-2", "run_end", "\"result\":\"defeat\",\"cause\":\"killed\"", 2)
                });
                var start = new System.Diagnostics.ProcessStartInfo("pwsh") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                foreach (string argument in new[] { "-NoProfile", "-File", script, "-FromFolder", folder })
                    start.ArgumentList.Add(argument);
                System.Diagnostics.Process process = null;
                try
                {
                    process = System.Diagnostics.Process.Start(start);
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    Assert.Ignore("No PowerShell 7 (pwsh) here: the script cannot run.");
                }
                using (process)
                {
                    System.Threading.Tasks.Task<string> errors = process.StandardError.ReadToEndAsync();
                    string output = process.StandardOutput.ReadToEnd();
                    process.WaitForExit();
                    Assert.That(process.ExitCode, Is.Zero, errors.Result);
                    Assert.That(output, Does.Contain("runs begun: hero_vanguard 3; ended: defeat 1, interrupted 1;"));
                }
                return 0;
            });
        }

        // The sample pulls' two frames past 35 ms are both out of play: counted apart, never judged.
        [Test]
        public void LongFramesOutOfPlayAreCountedApart()
        {
            FoundryGate.Row frames = FoundryGate.Rows(Batches(), null, new FoundryGate.Evidence { Device = ReadBoth() }).Single(r => r.Criterion == FoundryGate.DeviceFrames);
            Assert.That(frames.Basis, Does.Contain("Past 35 ms out of play (loads, menus, card offers; not judged): 2 frames, the longest 52.1 ms."));
            Assert.That(frames.Basis, Does.Not.Contain("ground projection"), "no ground line in the samples");
        }

        // Both heroes' constructed batches: the device rows read the pulls, not the simulation.
        private static FoundryBatch.Batch[] Batches()
        {
            FoundryBatch.Batch Batch(DescentSimulation.FoundryHero hero) => new FoundryBatch.Batch
            {
                Hero = hero, Levers = FoundryBatch.Shipped(),
                Runs = new[]
                {
                    new DescentSimulation.FoundryResult
                    {
                        Seed = 1, Hero = hero.Id, Outcome = DescentSimulation.FoundryOutcome.Cleared, Kinds = new[] { RoomKind.Combat, RoomKind.Boss },
                        FloorSeconds = 280f, RoomSeconds = new[] { 200f, 80f }, WalkSeconds = new[] { 5f, -1f }, WaveSeconds = new[] { 150f, -1f },
                        LevelAtGate = 20, BossSeconds = 50f, WardenSeconds = 50f
                    }
                }
            };

            return new[] { Batch(DescentSimulation.Vanguard()), Batch(DescentSimulation.CinderArcanist()) };
        }
    }
}
