using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Analytics;
using Cryptforge.Core;
using Cryptforge.Progression.Achievements;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 50: the achievements from real events. The adapter's two front-ends - the game's telemetry lines
    // (AchievementTelemetry) and the simulation's record of a run (AchievementRecord) - over one feed (AchievementRunFeed),
    // and the proof that a run's telemetry and its record earn the same.
    public sealed class AchievementAdapterTests
    {
        private static readonly string[] Cohorts = { "careful", "first-card", "clumsy" };

        private static DescentSimulation.FoundryLevers Levers(string cohort) =>
            FoundryCohorts.Levers(AutopilotCohort.Cohorts.First(c => c.Name == cohort), DescentSimulation.FinaleFloor, PilotRealism.Named("typical"));

        private static List<AchievementEvent> Record(DescentSimulation.FoundryResult result, string heroId, string runId)
        {
            var events = new List<AchievementEvent>();
            AchievementRecord.Feed(result, heroId, runId, events.Add);
            return events;
        }

        private static HashSet<string> Grants(IEnumerable<AchievementEvent> events)
        {
            var engine = new AchievementEngine(AchievementCatalogue.All());
            foreach (AchievementEvent e in events)
                engine.Feed(e);
            return new HashSet<string>(engine.Granted, StringComparer.Ordinal);
        }

        // The moments both front-ends feed, floor by floor (the counts carry no moment within their floor in the record): since
        // boss_end carries the gate boss's harm (docs/76 section 3.1), its blows on the hero, its slams landed and a boss kill's
        // harm_read too.
        private static readonly HashSet<string> SharedKinds = new HashSet<string>(StringComparer.Ordinal)
        {
            AchievementEvents.RunStarted, AchievementEvents.FloorEntered, AchievementEvents.AltarTaken, AchievementEvents.ChestOpened,
            AchievementEvents.ForgeUsed, AchievementCatalogue.UpgradeSelected, AchievementEvents.HazardResolved, AchievementEvents.BossKilled,
            AchievementEvents.FloorCompleted, AchievementEvents.ExtractCompleted, AchievementEvents.WeaponEvolved, AchievementEvents.RunEnded,
            AchievementEvents.PlayerDamaged, AchievementCatalogue.SlamHit
        };

        private static List<string> Moments(IEnumerable<AchievementEvent> events) =>
            events.Where(e => SharedKinds.Contains(e.Kind))
                .Select(e => $"{e.FloorId}|{e.Kind}|{e.Subject}|{e.Value}|{string.Join(",", e.Tags)}")
                .OrderBy(s => s, StringComparer.Ordinal).ToList();

        // ---- The proof ----------------------------------------------------------------------------------------------

        // One seed's proof: its record and its telemetry, the moments both feed and the achievements; what differs, or null.
        private static string Prove(string cohort, DescentSimulation.FoundryHero hero, int seed, HashSet<string> earned, HashSet<string> recordOnly,
            ref int floorsCleared)
        {
            SimulationTelemetry written = SimulationTelemetry.Play(hero, seed, Levers(cohort));
            List<AchievementEvent> fromRecord = Record(written.Result, hero.Id, written.RunId);
            List<AchievementEvent> fromTelemetry = AchievementTelemetry.Events(written.Lines());
            string where = $"{cohort} {hero.Id} seed {seed}";
            List<string> byRecordMoments = Moments(fromRecord), byTelemetryMoments = Moments(fromTelemetry);
            if (!byRecordMoments.SequenceEqual(byTelemetryMoments))
                return $"{where}: the moments differ - record only: {string.Join("; ", byRecordMoments.Except(byTelemetryMoments))}, " +
                       $"telemetry only: {string.Join("; ", byTelemetryMoments.Except(byRecordMoments))}, counts {byRecordMoments.Count} and {byTelemetryMoments.Count}";
            HashSet<string> byRecord = Grants(fromRecord), byTelemetry = Grants(fromTelemetry);
            if (byTelemetry.Any(AchievementRecord.RecordOnly.Contains))
                return $"{where}: the telemetry granted what it cannot read: {string.Join(", ", byTelemetry.Where(AchievementRecord.RecordOnly.Contains))}";
            var shared = new HashSet<string>(byRecord.Where(id => !AchievementRecord.RecordOnly.Contains(id)), StringComparer.Ordinal);
            if (!shared.SetEquals(byTelemetry))
                return $"{where}: the achievements differ - record {string.Join(", ", shared.OrderBy(x => x))}; telemetry {string.Join(", ", byTelemetry.OrderBy(x => x))}";
            lock (earned)
            {
                earned.UnionWith(byTelemetry);
                recordOnly.UnionWith(byRecord.Where(AchievementRecord.RecordOnly.Contains));
                for (DescentSimulation.FoundryResult floor = written.Result; floor != null; floor = floor.NextFloor)
                    floorsCleared += floor.Cleared ? 1 : 0;
            }
            return null;
        }

        private static void ProveOn(int seeds, int parallel)
        {
            var cases = (from cohort in Cohorts
                         from hero in new[] { "hero_vanguard", "hero_cinder_arcanist" }
                         from seed in Enumerable.Range(1, seeds)
                         select (cohort, hero, seed)).ToList();
            var earned = new HashSet<string>(StringComparer.Ordinal);
            var recordOnly = new HashSet<string>(StringComparer.Ordinal);
            var failures = new System.Collections.Concurrent.ConcurrentBag<string>();
            int cleared = 0;
            System.Threading.Tasks.Parallel.ForEach(cases, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = parallel }, c =>
            {
                DescentSimulation.FoundryHero hero = c.hero == "hero_vanguard" ? DescentSimulation.Vanguard() : DescentSimulation.CinderArcanist();
                int floors = 0;
                string failure = Prove(c.cohort, hero, c.seed, earned, recordOnly, ref floors);
                if (failure != null)
                    failures.Add(failure);
                System.Threading.Interlocked.Add(ref cleared, floors);
            });
            TestContext.Progress.WriteLine($"{cases.Count} runs, {cleared} floors cleared, {failures.Count} differ; earned from both: " +
                                           $"{string.Join(", ", earned.OrderBy(x => x))}; from the record alone: {string.Join(", ", recordOnly.OrderBy(x => x))}");
            Assert.That(failures.OrderBy(f => f, StringComparer.Ordinal), Is.Empty);
            Assert.That(earned.Count, Is.GreaterThanOrEqualTo(10), "the runs reach the conditions");
            Assert.That(cleared, Is.GreaterThan(cases.Count), "the runs go deeper than one floor");
        }

        // docs/73 task 50's "done when": a run's telemetry and the simulation's record of the same seed earn the same
        // achievements. The simulation plays each seed once; its record goes through AchievementRecord, and the same play,
        // written as the game's telemetry by the game's own recorder (SimulationTelemetry), goes through AchievementTelemetry.
        // Both front-ends feed the same moments floor by floor, and both engines grant the same - but for what the telemetry
        // cannot read today (AchievementRecord.RecordOnly), which it never grants. Both shipped heroes, the three cohorts,
        // seeds 1-4 here; ARunsTelemetryAndItsRecordEarnTheSameOnManySeeds reads many more.
        [Test]
        public void ARunsTelemetryAndItsRecordEarnTheSame() => ProveOn(4, 6);

        // The same on seeds 1 to ACH_PROOF_SEEDS (100) a hero and cohort, FOUNDRY_PARALLEL (9) at once.
        [Test, Explicit("docs/73 task 50: the proof on many seeds; run it by name.")]
        public void ARunsTelemetryAndItsRecordEarnTheSameOnManySeeds() =>
            ProveOn(int.TryParse(Environment.GetEnvironmentVariable("ACH_PROOF_SEEDS"), out int seeds) ? seeds : 100,
                int.TryParse(Environment.GetEnvironmentVariable("FOUNDRY_PARALLEL"), out int parallel) ? parallel : 9);

        // ---- A killed and resumed climb -------------------------------------------------------------------------------

        // A line re-written under another session (a later launch), with the line's own fields.
        private static void Rewrite(TelemetrySession session, TelemetryLogTests.FakeClock clock, AchievementTelemetry.Line line, ref double at)
        {
            if (line.SessionSeconds > at)
            {
                clock.Advance(line.SessionSeconds - at);
                at = line.SessionSeconds;
            }
            var fields = new TelemetryFields();
            foreach (string key in line.Keys)
            {
                if (Array.IndexOf(Envelope, key) < 0)
                    fields.AddToken(key, line.Token(key));
            }
            session.EmitForRun(line.Run, line.Event, fields);
        }

        private static readonly string[] Envelope = { "v", "seq", "t", "st", "session", "run", "event" };

        private sealed class Launch
        {
            public readonly TelemetryLogTests.FakeClock Clock = new TelemetryLogTests.FakeClock();
            public readonly TelemetryLogTests.MemoryStore Store = new TelemetryLogTests.MemoryStore();
            public readonly TelemetrySession Session;
            public double At;

            public Launch(string id, int hoursLater)
            {
                Clock.UtcNow = Clock.UtcNow.AddHours(hoursLater);
                Session = new TelemetrySession(new TelemetryLog(Store, Clock, 1 << 20, 64), Clock, id);
                Session.Start(new TelemetryFields().Add("app_version", "simulation").Add("platform", "android").Add("development", true));
            }

            public void Write(AchievementTelemetry.Line line) => Rewrite(Session, Clock, line, ref At);

            public void Interrupted(string run, double activeSeconds) =>
                Session.EmitForRun(run, AchievementTelemetry.RunInterrupted, new TelemetryFields().Add("floor_index", 0).Add("active_sec", activeSeconds));

            // docs/75 section 12's run_resume: the floor it goes on at, the start floor, the hero, the seed, the tier, the level.
            public void Resume(string run, int floor, string hero) =>
                Session.EmitForRun(run, AchievementTelemetry.RunResume, new TelemetryFields().Add("floor_index", floor).Add("start_floor", 1)
                    .Add("hero_id", hero).Add("seed", 1).Add("tier", "forged").Add("run_level", 20));

            public List<string> Lines()
            {
                Session.Flush();
                return Store.Lines();
            }
        }

        // An uncut climb's lines, read through the adapter's own line reader, and where each floor's play begins (its first
        // room_start) and where its gate's Descend is.
        private static (List<AchievementTelemetry.Line> lines, Dictionary<int, int> firstRoom, Dictionary<int, int> descend) Climb(List<string> text)
        {
            var lines = text.Select(t => AchievementTelemetry.Line.TryParse(t, out AchievementTelemetry.Line l) ? l : null).ToList();
            Assert.That(lines, Has.None.Null, "every line the recorder wrote parses");
            var firstRoom = new Dictionary<int, int>();
            var descend = new Dictionary<int, int>();
            for (int i = 0; i < lines.Count; i++)
            {
                int floor = (int)lines[i].Integer("floor_index", 0);
                if (lines[i].Event == "room_start" && !firstRoom.ContainsKey(floor))
                    firstRoom[floor] = i;
                if (lines[i].Event == AchievementTelemetry.ExtractChoice && lines[i].Text("choice") == "descend")
                    descend[floor] = i;
            }
            return (lines, firstRoom, descend);
        }

        private static List<string> Comparable(IEnumerable<AchievementEvent> events) =>
            events.Select(e => $"{e.RunId}|{e.Sequence}|{e.Kind}|{e.HeroId}|{e.FloorId}|{e.Subject}|{e.Group}|{e.Value}|{string.Join(",", e.Tags)}").ToList();

        // A seed the Vanguard plays down to floor 3 at least.
        private static SimulationTelemetry DeepClimb()
        {
            for (int seed = 1; seed < 40; seed++)
            {
                SimulationTelemetry written = SimulationTelemetry.Play(DescentSimulation.Vanguard(), seed, Levers("careful"));
                int floors = 0;
                for (DescentSimulation.FoundryResult floor = written.Result; floor != null; floor = floor.NextFloor)
                    floors++;
                if (floors >= 3)
                    return written;
            }
            Assert.Fail("No seed reached floor 3.");
            return null;
        }

        // docs/75 sections 12-13: a climb killed after floor 1's Descend, part way into floor 2, resumed in a later launch at
        // floor 2; killed there again before its gate and resumed again; then, past floor 2's Descend, killed part way into
        // floor 3 and resumed at floor 3. Each resumed part writes what follows its checkpoint. Read from the whole log it is
        // one run under one id with no second run_start: the play between each checkpoint and its kill is dropped (it was
        // played again), and the run earns exactly what the uncut climb earns, event for event - its altars and chests
        // counted once. A later launch's line under the run's id before that launch's run_resume (reward_result "left") is not
        // the run's.
        [Test]
        public void AKilledAndResumedClimbIsOneRun()
        {
            SimulationTelemetry written = DeepClimb();
            List<string> uncut = written.Lines();
            (List<AchievementTelemetry.Line> lines, Dictionary<int, int> firstRoom, Dictionary<int, int> descend) = Climb(uncut);
            string run = written.RunId;
            string hero = lines.First(l => l.Event == AchievementTelemetry.RunStart).Text("hero_id");
            int end = lines.FindLastIndex(l => l.Run == run);
            // The kill, part way into a floor: past its first altar or chest where it has one, so the lost play holds what
            // would count twice.
            int KilledIn(int floor, int until)
            {
                int start = firstRoom[floor];
                int counted = Enumerable.Range(start, until - start).FirstOrDefault(i => lines[i].Event == "altar_taken" || lines[i].Event == "chest_opened");
                return Math.Min(until - 1, Math.Max(counted, start + Math.Min(12, (until - start) / 2)));
            }
            int lostOnTwo = KilledIn(2, descend[2]);
            int lostOnTwoAgain = Math.Min(lostOnTwo, firstRoom[2] + 3);
            int lostOnThree = KilledIn(3, end);

            var first = new Launch("s1", 0);
            for (int i = 1; i <= lostOnTwo; i++)
                first.Write(lines[i]);
            first.Interrupted(run, lines[lostOnTwo].SessionSeconds);

            var second = new Launch("k2", 1);
            second.Session.EmitForRun(run, "chest_opened", new TelemetryFields().Add("reward", "gold").Add("floor_index", 2));
            second.Resume(run, 2, hero);
            for (int i = descend[1] + 1; i <= lostOnTwoAgain; i++)
                second.Write(lines[i]);
            second.Interrupted(run, 1);

            var third = new Launch("k3", 2);
            third.Resume(run, 2, hero);
            for (int i = descend[1] + 1; i <= lostOnThree; i++)
                third.Write(lines[i]);
            third.Interrupted(run, 2);

            var fourth = new Launch("k4", 3);
            fourth.Resume(run, 3, hero);
            for (int i = descend[2] + 1; i <= end; i++)
                fourth.Write(lines[i]);

            List<string> killed = first.Lines().Concat(second.Lines()).Concat(third.Lines()).Concat(fourth.Lines()).ToList();
            List<AchievementEvent> whole = AchievementTelemetry.Events(uncut), resumed = AchievementTelemetry.Events(killed);
            Assert.That(Comparable(resumed), Is.EqualTo(Comparable(whole)));
            Assert.That(resumed.Count(e => e.Kind == AchievementEvents.RunStarted), Is.EqualTo(1));
            Assert.That(resumed.Select(e => e.RunId).Distinct(), Is.EqualTo(new[] { run }));
            Assert.That(Grants(resumed).OrderBy(x => x), Is.EqualTo(Grants(whole).OrderBy(x => x)));

            // The lost play held an altar or a chest that the joined run counts once.
            bool Counted(AchievementTelemetry.Line l) => l.Run == run && (l.Event == "altar_taken" || l.Event == "chest_opened");
            List<AchievementTelemetry.Line> parsed = killed.Select(t => AchievementTelemetry.Line.TryParse(t, out AchievementTelemetry.Line l) ? l : null).ToList();
            Assert.That(parsed.Count(Counted), Is.GreaterThan(lines.Count(Counted)), "the killed launches wrote some twice");
            Assert.That(AchievementTelemetry.Runs(parsed).Single().Count(Counted), Is.EqualTo(lines.Count(Counted)), "each altar and chest once");
        }

        // The climb goes on from an older gate than its last resume's: the newer checkpoint was damaged, or could not be written,
        // and the one before it is a gate behind (docs/75 section 16). The floor between is played again, and counts once.
        [Test]
        public void AClimbResumedAtAnOlderGateCountsItsFloorsOnce()
        {
            SimulationTelemetry written = DeepClimb();
            List<string> uncut = written.Lines();
            (List<AchievementTelemetry.Line> lines, Dictionary<int, int> firstRoom, Dictionary<int, int> descend) = Climb(uncut);
            string run = written.RunId;
            string hero = lines.First(l => l.Event == AchievementTelemetry.RunStart).Text("hero_id");
            int end = lines.FindLastIndex(l => l.Run == run);

            var first = new Launch("s1", 0);
            for (int i = 1; i < firstRoom[3] + 3; i++)
                first.Write(lines[i]);
            var second = new Launch("k2", 1);
            second.Resume(run, 3, hero);
            for (int i = descend[2] + 1; i < firstRoom[3] + 3; i++)
                second.Write(lines[i]);
            var third = new Launch("k3", 2);
            third.Resume(run, 2, hero);
            for (int i = descend[1] + 1; i <= end; i++)
                third.Write(lines[i]);
            Assert.That(Comparable(AchievementTelemetry.Events(first.Lines().Concat(second.Lines()).Concat(third.Lines()))),
                Is.EqualTo(Comparable(AchievementTelemetry.Events(uncut))));
        }

        // The phone after a kill reads the resumed part alone, line by line: run_resume goes on under the run's id - no
        // run_start, no second RunStarted - and enters the resumed floor again at its first room.
        [Test]
        public void AResumedPartReadAloneGoesOnUnderItsRunId()
        {
            var events = new List<AchievementEvent>();
            var reader = new AchievementTelemetry.Reader(events.Add);
            string[] part =
            {
                "{\"v\":2,\"seq\":1,\"t\":\"2026-12-17T10:00:00.000Z\",\"st\":0.000,\"session\":\"s2\",\"event\":\"session_start\",\"schema\":2}",
                "{\"v\":2,\"seq\":2,\"t\":\"2026-12-17T10:00:01.000Z\",\"st\":1.000,\"session\":\"s2\",\"run\":\"s1-1\",\"event\":\"run_resume\",\"floor_index\":2,\"start_floor\":1,\"hero_id\":\"hero_vanguard\",\"seed\":7,\"tier\":\"forged\",\"run_level\":20}",
                "{\"v\":2,\"seq\":3,\"t\":\"2026-12-17T10:00:02.000Z\",\"st\":2.000,\"session\":\"s2\",\"run\":\"s1-1\",\"event\":\"room_start\",\"floor_index\":2,\"floor_id\":\"floor_quicksilver_vaults\",\"room_index\":1,\"room_kind\":\"combat\"}",
                "{\"v\":2,\"seq\":4,\"t\":\"2026-12-17T10:00:09.000Z\",\"st\":9.000,\"session\":\"s2\",\"run\":\"s1-1\",\"event\":\"altar_taken\",\"altar\":0,\"floor_index\":2,\"room_index\":1}",
                "{\"v\":2,\"seq\":5,\"t\":\"2026-12-17T10:00:12.000Z\",\"st\":12.000,\"session\":\"s2\",\"run\":\"s1-1\",\"event\":\"run_end\",\"result\":\"defeat\",\"active_sec\":300.000}"
            };
            foreach (string text in part)
            {
                Assert.That(AchievementTelemetry.Line.TryParse(text, out AchievementTelemetry.Line line), Is.True, text);
                reader.Read(line);
            }
            Assert.That(events.Select(e => e.Kind), Is.EqualTo(new[]
            {
                AchievementEvents.FloorEntered, AchievementEvents.AltarTaken, AchievementEvents.Survived, AchievementEvents.RunEnded
            }));
            Assert.That(events.Select(e => (e.RunId, e.Sequence, e.HeroId)), Is.EqualTo(new[]
            {
                ("s1-1", 1L, "hero_vanguard"), ("s1-1", 2L, "hero_vanguard"), ("s1-1", 3L, "hero_vanguard"), ("s1-1", 4L, "hero_vanguard")
            }));
            Assert.That(events[0].Subject, Is.EqualTo(AchievementCatalogue.Vaults));
            Assert.That(events[2].Value, Is.EqualTo(300));
            Assert.That(Grants(events), Is.EquivalentTo(new[] { "ach_upward_bound", "ach_a_better_bargain", "ach_vanguard_first_shift" }));
        }

        private static string Text(string session, int seq, string clock, string run, string name, string fields) =>
            $"{{\"v\":2,\"seq\":{seq},\"t\":\"2026-12-{clock}:00.000Z\",\"st\":{seq}.000,\"session\":\"{session}\",\"run\":\"{run}\",\"event\":\"{name}\",{fields}}}";

        // docs/73 section 8.8: a resumed part read alone never saw the floors before the kill, so "no chest in the run" and "no
        // altar in the run" cannot be told from it: neither is granted. Read with the run's own part, both are judged.
        [Test]
        public void AResumedPartReadAloneNeverGrantsARunWideNone()
        {
            const string First = "\"floor_index\":1,\"floor_id\":\"floor_ember_halls\",\"room_index\":1";
            string[] Own(bool took) => new[]
            {
                Text("s1", 1, "17T10:00", "s1-1", "run_start", "\"hero_id\":\"hero_vanguard\",\"relic_id\":null"),
                Text("s1", 2, "17T10:01", "s1-1", "room_start", First),
                Text("s1", 3, "17T10:02", "s1-1", took ? "altar_taken" : "wave_start", First),
                Text("s1", 4, "17T10:03", "s1-1", took ? "chest_opened" : "wave_start", First),
                Text("s1", 5, "17T10:04", "s1-1", "floor_complete", First + ",\"active_sec\":200.000"),
                Text("s1", 6, "17T10:05", "s1-1", "extract_choice", "\"choice\":\"descend\",\"floor_index\":1")
            };
            string[] Resumed(string day)
            {
                string Floor(int f) => $"\"floor_index\":{f},\"floor_id\":\"floor_{f}\",\"room_index\":1";
                return new[]
                {
                    Text("s2", 1, day + "T11:00", "s1-1", "run_resume", "\"floor_index\":2,\"hero_id\":\"hero_vanguard\""),
                    Text("s2", 2, day + "T11:01", "s1-1", "room_start", Floor(2)),
                    Text("s2", 3, day + "T11:02", "s1-1", "boss_end", Floor(2) + ",\"enemy_id\":\"enemy_glass_regent\",\"result\":\"defeated\""),
                    Text("s2", 4, day + "T11:03", "s1-1", "floor_complete", Floor(2) + ",\"active_sec\":200.000"),
                    Text("s2", 5, day + "T11:04", "s1-1", "room_start", Floor(3)),
                    Text("s2", 6, day + "T11:05", "s1-1", "floor_complete", Floor(3) + ",\"active_sec\":200.000"),
                    Text("s2", 7, day + "T11:06", "s1-1", "run_end", "\"result\":\"extracted\",\"hero_hp\":90.000,\"hero_max_hp\":100.000")
                };
            }
            string[] none = { "ach_found_not_bought", "ach_the_unpaid_debt" };
            HashSet<string> alone = Grants(AchievementTelemetry.Events(Resumed("17")));
            Assert.That(alone.Intersect(none), Is.Empty);
            Assert.That(alone, Does.Contain("ach_a_quiet_bell"), "a floor's own none stands: the resumed floor is played from its start");
            Assert.That(Grants(AchievementTelemetry.Events(Own(false).Concat(Resumed("17")))).Intersect(none), Is.EquivalentTo(none));
            Assert.That(Grants(AchievementTelemetry.Events(Own(true).Concat(Resumed("17")))).Intersect(none), Is.Empty);

            // The phone's clock went back a day before the resume: the run's own session still comes first.
            Assert.That(Grants(AchievementTelemetry.Events(Own(false).Concat(Resumed("16")))).Intersect(none), Is.EquivalentTo(none));
            Assert.That(AchievementTelemetry.Events(Own(true).Concat(Resumed("16"))).Select(e => e.Kind),
                Is.EqualTo(AchievementTelemetry.Events(Own(true).Concat(Resumed("17"))).Select(e => e.Kind)));
        }

        // A damaged run_end's evolutions (a billion, or more than a long) is read no further than MaxEvolutions.
        [Test]
        public void ADamagedEvolutionsCountIsClamped()
        {
            foreach (string count in new[] { "1000000000", "9e18" })
            {
                int evolved = 0;
                var reader = new AchievementTelemetry.Reader(e =>
                {
                    if (e.Kind == AchievementEvents.WeaponEvolved && ++evolved > 1000)
                        throw new InvalidOperationException("the loop is not clamped");
                });
                foreach (string text in new[]
                {
                    Text("s1", 1, "17T10:00", "s1-1", "run_start", "\"hero_id\":\"hero_vanguard\""),
                    Text("s1", 2, "17T10:01", "s1-1", "run_end", "\"result\":\"defeat\",\"evolutions\":" + count)
                })
                {
                    Assert.That(AchievementTelemetry.Line.TryParse(text, out AchievementTelemetry.Line line), Is.True, text);
                    reader.Read(line);
                }
                Assert.That(evolved, Is.InRange(1, 1000));
            }
        }

        // ---- The phone's own lines --------------------------------------------------------------------------------------

        // The sample pulls (DeviceSamples, the phone's formats): every line parses (one cut line excepted, as DevicePull
        // skips it), the runs come in the order they began, a run two pulls share is read once, and the log earns what its
        // floors say. The samples are older than boss_end's harm (docs/76 section 3.1): no boss harm is read from them, so The
        // Unbroken Watch never comes from them.
        [Test]
        public void TheSamplePullsEarnWhatTheirFloorsSay()
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            while (directory != null && !Directory.Exists(Path.Combine(directory, "Assets", "_Project")))
                directory = Path.GetDirectoryName(directory);
            Assert.That(directory, Is.Not.Null, "the repository holding Assets/_Project");
            string samples = Path.Combine(directory, "Tools", "CombatChecks", "DeviceSamples");
            List<string> text = Directory.GetFiles(samples, "*.jsonl", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
                .SelectMany(File.ReadAllLines).Where(l => l.Trim().Length > 0).ToList();
            var parsed = text.Select(t => AchievementTelemetry.Line.TryParse(t, out AchievementTelemetry.Line l) ? l : null).ToList();
            Assert.That(parsed.Count(l => l == null), Is.LessThanOrEqualTo(1));
            List<List<AchievementTelemetry.Line>> runs = AchievementTelemetry.Runs(parsed.Where(l => l != null));
            Assert.That(runs.Select(r => r[0].Run.Substring(r[0].Run.Length - 2)), Is.EqualTo(new[] { "-1", "-1", "-2", "-3", "-4", "-1" }));
            Assert.That(runs[0].Count, Is.EqualTo(5), "the run both pulls hold, once");

            List<AchievementEvent> events = AchievementTelemetry.Events(text);
            Assert.That(Grants(events), Is.EquivalentTo(new[]
            {
                "ach_first_footstep", "ach_vanguard_first_shift", "ach_vanguard_no_easy_debt", "ach_a_quiet_bell", "ach_upward_bound",
                "ach_no_more_waiting", "ach_found_not_bought"
            }));
            Assert.That(events.Where(e => e.Kind == AchievementEvents.BossKilled).Select(e => (e.Subject, e.Tags.Length)),
                Is.EqualTo(new[] { (AchievementCatalogue.Warden, 0) }), "a boss kill from a line never says the harm was read");
            Assert.That(events.Count(e => e.Kind == AchievementEvents.ExtractCompleted && e.Subject == AchievementRunFeed.Gate), Is.EqualTo(1));
            Assert.That(events.Count(e => e.Kind == AchievementEvents.RunEnded && e.Subject == AchievementRunFeed.Death), Is.EqualTo(3));
        }

        // A line as TelemetryJson writes it parses, its escapes read back; a cut line, a nested value, a repeated key or a line
        // without its envelope does not.
        [Test]
        public void ALineReadsAsTelemetryJsonWritesIt()
        {
            var record = new TelemetryRecord(3, new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc), 1.5, "s1", "s1-1", "chest_opened",
                new TelemetryFields().Add("book", "a \"quoted\"\\ book\n\u0001").Add("gold", 12).Add("heal_fraction", .25).Add("relic", (string)null)
                    .Add("hero_burnt", true));
            string json = TelemetryJson.Line(record);
            Assert.That(AchievementTelemetry.Line.TryParse(json, out AchievementTelemetry.Line line), Is.True, json);
            Assert.That((line.Session, line.Sequence, line.Run, line.Event, line.SessionSeconds), Is.EqualTo(("s1", 3L, "s1-1", "chest_opened", 1.5)));
            Assert.That(line.Text("book"), Is.EqualTo("a \"quoted\"\\ book\n\u0001"));
            Assert.That((line.Integer("gold", -1), line.Number("heal_fraction"), line.Text("relic"), line.Has("relic"), line.Flag("hero_burnt")),
                Is.EqualTo((12L, .25, (string)null, true, true)));
            Assert.That(double.IsNaN(line.Number("book")) && double.IsNaN(line.Number("missing")), Is.True);

            foreach (string bad in new[]
            {
                json.Substring(0, json.Length - 5),
                json.Replace("\"gold\":12", "\"gold\":{\"a\":1}"),
                json.Replace("\"gold\":12", "\"gold\":[1]"),
                json.Replace("\"gold\":12", "\"book\":12"),
                json.Replace("\"seq\":3", "\"seq\":0"),
                json.Replace("\"event\":\"chest_opened\"", "\"event\":null"),
                json + "x",
                string.Empty
            })
                Assert.That(AchievementTelemetry.Line.TryParse(bad, out _), Is.False, bad);
        }

        // docs/76 section 3.1: a gate boss's boss_end as RunTelemetry writes it reads the boss's own blows on the hero. Unhurt
        // and never slammed, the Warden's fall grants both harm-free kills; a blow that took health takes The Unbroken Watch; a
        // slam that landed but was turned away (no health lost) takes Never There alone; a fall the hero did not see (hero_died)
        // grants neither, though its harm is read; and a boss_end without the keys (an older log) reads as harm not read.
        [Test]
        public void ABossEndsHarmReadsTheBosssBlows()
        {
            List<AchievementEvent> Fight(string hero, string result, double? harm, int slams)
            {
                var store = new TelemetryLogTests.MemoryStore();
                var clock = new TelemetryLogTests.FakeClock();
                var session = new TelemetrySession(new TelemetryLog(store, clock, 1 << 10, 64), clock, "s1");
                session.Start(new TelemetryFields().Add("app_version", "test").Add("platform", "editor").Add("development", true));
                string run = session.BeginRun();
                session.Emit("run_start", new TelemetryFields().Add("run_ordinal", 1).Add("hero_id", hero).Add("relic_id", (string)null));
                session.Emit("room_start", new TelemetryFields().Add("floor_index", 1).Add("floor_id", AchievementCatalogue.Foundry)
                    .Add("room_index", 7).Add("room_kind", "boss"));
                clock.Advance(30);
                var end = new TelemetryFields().Add("floor_index", 1).Add("room_index", 7).Add("enemy_id", AchievementCatalogue.Warden)
                    .Add("result", result).Add("active_sec", 30.0).Add("hero_hp", 50.0).Add("hero_max_hp", 100.0);
                if (harm.HasValue)
                    end.Add(AchievementTelemetry.BossHarm, harm.Value).Add(AchievementTelemetry.BossSlamHits, slams);
                session.Emit("boss_end", end);
                Assert.That(run, Is.EqualTo("s1-1"));
                session.Flush();
                return AchievementTelemetry.Events(store.Lines());
            }
            const string Watch = "ach_vanguard_the_unbroken_watch", Never = "ach_nix_never_there";
            List<AchievementEvent> clean = Fight(AchievementCatalogue.Vanguard, "defeated", 0.0, 0);
            Assert.That(clean.Single(e => e.Kind == AchievementEvents.BossKilled).Tags, Is.EqualTo(new[] { AchievementCatalogue.HarmRead }));
            Assert.That(Grants(clean), Does.Contain(Watch).And.Contain("ach_no_more_waiting"));
            Assert.That(Grants(Fight(AchievementCatalogue.Nix, "defeated", 0.0, 0)), Does.Contain(Never));

            List<AchievementEvent> hurt = Fight(AchievementCatalogue.Vanguard, "defeated", 12.5, 0);
            Assert.That(hurt.Count(e => e.Kind == AchievementEvents.PlayerDamaged && e.Tags.Contains("boss")), Is.EqualTo(1));
            Assert.That(Grants(hurt), Does.Not.Contain(Watch).And.Contain("ach_no_more_waiting"));
            // The least harm a line writes (RunTelemetry.BossHarmFloor) still reads as harm.
            Assert.That(Grants(Fight(AchievementCatalogue.Vanguard, "defeated", RunTelemetry.BossHarmFloor, 0)), Does.Not.Contain(Watch));

            List<AchievementEvent> turned = Fight(AchievementCatalogue.Nix, "defeated", 0.0, 2);
            Assert.That(turned.Count(e => e.Kind == AchievementCatalogue.SlamHit && e.Subject == AchievementCatalogue.Warden), Is.EqualTo(2));
            Assert.That(Grants(turned), Does.Not.Contain(Never));
            Assert.That(Grants(Fight(AchievementCatalogue.Vanguard, "defeated", 0.0, 2)), Does.Contain(Watch), "a turned slam took no health");

            List<AchievementEvent> died = Fight(AchievementCatalogue.Vanguard, "hero_died", 40.0, 1);
            Assert.That(died.Count(e => e.Kind == AchievementEvents.BossKilled), Is.Zero);
            Assert.That(died.Count(e => e.Kind == AchievementEvents.PlayerDamaged || e.Kind == AchievementCatalogue.SlamHit), Is.EqualTo(2),
                "the fight's harm is read though the hero fell in it, as the record feeds it");

            List<AchievementEvent> older = Fight(AchievementCatalogue.Vanguard, "defeated", null, 0);
            Assert.That(older.Single(e => e.Kind == AchievementEvents.BossKilled).Tags, Is.Empty);
            Assert.That(Grants(older), Does.Not.Contain(Watch).And.Contain("ach_no_more_waiting"));
        }

        // The guard (docs/73 task 50): a harm-free boss kill is granted only on a kill whose source read the boss's blows.
        [Test]
        public void AHarmFreeBossKillNeedsTheHarmRead()
        {
            List<AchievementEvent> Kill(bool harmRead, bool hurt)
            {
                var events = new List<AchievementEvent>();
                var feed = new AchievementRunFeed("r1", AchievementCatalogue.Vanguard, false, events.Add);
                feed.EnteredFloor(1, AchievementCatalogue.Foundry, 0);
                if (hurt)
                    feed.HurtByBoss(10);
                feed.FelledBoss(AchievementCatalogue.Warden, harmRead, 20);
                return events;
            }
            Assert.That(Grants(Kill(false, false)), Does.Not.Contain("ach_vanguard_the_unbroken_watch").And.Contain("ach_no_more_waiting"));
            Assert.That(Grants(Kill(true, true)), Does.Not.Contain("ach_vanguard_the_unbroken_watch"));
            Assert.That(Grants(Kill(true, false)), Does.Contain("ach_vanguard_the_unbroken_watch"));
        }
    }
}
