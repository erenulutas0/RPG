using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Cryptforge.Analytics;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/59 3.3's lifetime counters (the review of 2026-12-04) and their files in the telemetry folder, one for each kind
    // of build, in the reward ledger's shape: a temp file flushed to the disk, a backup, the newest readable copy loaded; a
    // newer build's file never read nor written over; each first once an install, and none for counters that began after
    // it; each kind of build counting its own in its own file, tonight's one lifetime.json migrated once; the same bytes
    // whatever the phone's culture.
    public sealed class LifetimeTelemetryTests
    {
        private const bool Development = true;
        private const bool Release = false;

        private string _root;

        [SetUp]
        public void MakeFolder()
        {
            _root = Path.Combine(Path.GetTempPath(), "cryptforge-lifetime-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        [Test]
        public void EachCountIsSavedAsItIsMadeAndEachFirstIsDueOnce()
        {
            var counters = new LifetimeCounters();
            counters.CountLaunch();
            counters.CountRun();
            counters.CountRun();
            counters.CountDeath();
            counters.CountAnvilAttempt(true);
            counters.CountAnvilAttempt(false);
            Assert.That((counters.Launches, counters.RunsStarted, counters.Deaths, counters.AnvilAttempts, counters.AnvilSuccesses),
                Is.EqualTo((1, 2, 1, 2, 1)));
            Assert.That(counters.TakeFirst(LifetimeCounters.FirstDeath), Is.True);
            Assert.That(counters.TakeFirst(LifetimeCounters.FirstDeath), Is.False);
            Assert.That((counters.HasFirst("first_death"), counters.HasFirst("first_open"), counters.HasFirst(null)), Is.EqualTo((true, false, false)));
            Assert.Throws<ArgumentException>(() => counters.TakeFirst(""));
            counters.TakeEveryFirst();
            Assert.That(counters.Firsts, Is.EqualTo(new[] { "first_death", "first_open", "first_basma" }));

            var saves = new List<int>();
            var lifetime = new LifetimeTelemetry(new LifetimeCounters(),
                c => saves.Add(c.Launches + c.RunsStarted + c.Deaths + c.AnvilAttempts));
            Assert.That((lifetime.Kept, lifetime.LaunchOrdinal, lifetime.RunOrdinal), Is.EqualTo((true, (long?)null, (long?)null)),
                "Nothing counted yet.");
            Assert.That(lifetime.CountLaunch(), Is.True, "first_open is due.");
            Assert.That(lifetime.CountLaunch(), Is.False);
            lifetime.CountRun();
            Assert.That(lifetime.CountDeath(), Is.True, "first_death is due.");
            Assert.That(lifetime.CountDeath(), Is.False);
            Assert.That(lifetime.CountAnvilAttempt(false), Is.True, "first_basma is due: the first strike, held or not.");
            Assert.That(lifetime.CountAnvilAttempt(true), Is.False);
            Assert.That((lifetime.LaunchOrdinal, lifetime.RunOrdinal), Is.EqualTo(((long?)2, (long?)1)));
            Assert.That(saves, Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6, 7 }), "Each count saved as it is made.");
            Assert.That(lifetime.Counters.Firsts, Is.EqualTo(new[] { "first_open", "first_death", "first_basma" }));

            // A save that fails keeps the counts in memory and says why.
            var failing = new LifetimeTelemetry(new LifetimeCounters(), c => throw new IOException("disk full"));
            Assert.That(failing.CountLaunch(), Is.True);
            Assert.That((failing.Counters.Launches, failing.LastPersistError), Is.EqualTo((1, "IOException: disk full")));

            // Counters that are not this build's to keep: no first, every number unknown.
            var unkept = new LifetimeTelemetry(new LifetimeCounters(), null, false);
            Assert.That(unkept.CountLaunch(), Is.False);
            Assert.That(unkept.CountDeath(), Is.False);
            Assert.That(unkept.CountAnvilAttempt(true), Is.False);
            unkept.CountRun();
            Assert.That((unkept.LaunchOrdinal, unkept.RunOrdinal, unkept.Counters.Launches), Is.EqualTo(((long?)null, (long?)null, 1)));
            Assert.That(RecordingAnalytics.Format(null, "run_start", LifetimeTelemetry.AddCount(new TelemetryFields(), "lifetime_run", 3)),
                Is.EqualTo("run_start @- lifetime_run=3"));
            Assert.That(RecordingAnalytics.Format(null, "run_start", LifetimeTelemetry.AddCount(new TelemetryFields(), "lifetime_run", null)),
                Is.EqualTo("run_start @- lifetime_run=null"), "Unknown keeps its column.");
            Assert.Throws<ArgumentNullException>(() => new LifetimeTelemetry(null));
        }

        [Test]
        public void TheFileIsFixedTextAndReadsBack()
        {
            var counters = new LifetimeCounters(LifetimeCounters.ReleaseBuild);
            counters.CountLaunch();
            counters.CountLaunch();
            counters.CountRun();
            counters.CountDeath();
            counters.CountAnvilAttempt(true);
            counters.TakeFirst(LifetimeCounters.FirstOpen);
            string text = LifetimeCountersStore.Write(counters);
            Assert.That(text, Is.EqualTo(
                "{\n" +
                "  \"saveVersion\": 1,\n" +
                "  \"revision\": 0,\n" +
                "  \"build\": \"release\",\n" +
                "  \"launches\": 2,\n" +
                "  \"runsStarted\": 1,\n" +
                "  \"deaths\": 1,\n" +
                "  \"anvilAttempts\": 1,\n" +
                "  \"anvilSuccesses\": 1,\n" +
                "  \"firsts\": [\"first_open\"]\n" +
                "}\n"));

            LifetimeCounters back = LifetimeCountersStore.Read(text);
            Assert.That((back.Launches, back.RunsStarted, back.Deaths, back.AnvilAttempts, back.AnvilSuccesses), Is.EqualTo((2, 1, 1, 1, 1)));
            Assert.That(back.Firsts, Is.EqualTo(new[] { "first_open" }));
            Assert.That(back.Build, Is.EqualTo(LifetimeCounters.ReleaseBuild));
            Assert.That(LifetimeCountersStore.Write(back), Is.EqualTo(text));

            // The kinds of build, as session_start's development flag names them; counters that name none say so.
            Assert.That((LifetimeCounters.BuildKind(true), LifetimeCounters.BuildKind(false)), Is.EqualTo(("development", "release")));
            Assert.That(LifetimeCountersStore.Write(new LifetimeCounters()), Does.Contain("\n  \"build\": null,\n"));
            Assert.That(LifetimeCountersStore.Read("{\"saveVersion\": 1, \"launches\": 3}").Build, Is.Null,
                "A file written before the kinds names none.");
            Assert.That(LifetimeCountersStore.Read("{\"saveVersion\": 1, \"build\": 1}").Build, Is.Null, "A mistyped kind is none.");
            Assert.That(LifetimeCountersStore.Read("{\"saveVersion\": 1, \"build\": \"\"}").Build, Is.Null);

            Assert.That(LifetimeCountersStore.Read("{}"), Is.Null, "No version.");
            Assert.That(LifetimeCountersStore.Read("{\"saveVersion\": 2}"), Is.Null, "A newer version is refused, never guessed at.");
            Assert.That(LifetimeCountersStore.Read("[1]"), Is.Null);
            Assert.That(LifetimeCountersStore.Read("{\"saveVersion\": 1,"), Is.Null);
            Assert.That(LifetimeCountersStore.Read(null), Is.Null);
            LifetimeCounters odd = LifetimeCountersStore.Read(
                "{\"saveVersion\": 1, \"launches\": -3, \"deaths\": 2.5, \"firsts\": [\"first_open\", 4, null, \"first_open\", \"first_spark\"], \"extra\": {\"a\": [1]}}");
            Assert.That((odd.Launches, odd.Deaths, odd.RunsStarted), Is.EqualTo((0, 0, 0)), "Forgiving fields: wrong values read as none.");
            Assert.That(odd.Firsts, Is.EqualTo(new[] { "first_open", "first_spark" }),
                "Duplicates dropped; a first this build does not know is kept, and written back.");
            Assert.That(LifetimeCountersStore.Write(odd), Does.Contain("\"firsts\": [\"first_open\", \"first_spark\"]"));
        }

        [Test]
        public void TheStoreWritesThroughATempFileAndLoadsTheNewestReadableCopy()
        {
            var store = new LifetimeCountersStore(_root, Release);
            LifetimeCounters fresh = store.Load();
            Assert.That((store.LastLoadWasNew, store.IsReadOnly, fresh.Launches, fresh.Firsts.Count, store.LastLoadProblems.Count),
                Is.EqualTo((true, false, 0, 0, 0)), "A new install: every first still to come.");
            Assert.That((store.Build, fresh.Build, store.LastLoadFoundAnotherBuild), Is.EqualTo(("release", "release", false)));

            fresh.CountLaunch();
            store.Save(fresh);
            fresh.CountLaunch();
            store.Save(fresh);
            Assert.That(fresh.Revision, Is.EqualTo(2L));
            string path = Path.Combine(_root, LifetimeCountersStore.ReleaseFileName);
            Assert.That(store.FileName, Is.EqualTo(LifetimeCountersStore.ReleaseFileName));
            Assert.That(File.Exists(path) && File.Exists(path + ".bak") && !File.Exists(path + ".tmp"), Is.True,
                "Written through a temp file; the copy before it kept as the backup.");
            Assert.That(new LifetimeCountersStore(_root, Release).Load().Launches, Is.EqualTo(2));

            // A crash after the backup moved and before the temp file moved in: the temp copy is the newest.
            LifetimeCounters loaded = new LifetimeCountersStore(_root, Release).Load();
            loaded.CountLaunch();
            string elsewhere = Path.Combine(_root, "elsewhere");
            new LifetimeCountersStore(elsewhere, Release).Save(loaded);
            Assert.That(loaded.Revision, Is.EqualTo(3L));
            File.Copy(Path.Combine(elsewhere, LifetimeCountersStore.ReleaseFileName), path + ".tmp");
            File.Delete(path);
            Assert.That(new LifetimeCountersStore(_root, Release).Load().Launches, Is.EqualTo(3));

            // A torn main file: the backup stands, and the problem is reported.
            File.WriteAllText(path, "{\"saveVersion\": 1, \"launc");
            File.Delete(path + ".tmp");
            var torn = new LifetimeCountersStore(_root, Release);
            LifetimeCounters fromBackup = torn.Load();
            Assert.That((fromBackup.Launches, torn.LastLoadWasNew, fromBackup.Firsts.Count), Is.EqualTo((1, false, 0)));
            Assert.That(torn.LastLoadProblems, Is.EqualTo(new[] { "lifetime.release.json is not readable lifetime counters of version 1 or older." }));

            // No copy readable at all: the counters start afresh with every first taken - the install has had them, and a
            // second first_open would put an old player in a new cohort.
            File.WriteAllText(path + ".bak", "not json");
            var lost = new LifetimeCountersStore(_root, Release);
            LifetimeCounters restarted = lost.Load();
            Assert.That((lost.LastLoadWasNew, lost.IsReadOnly, restarted.Launches, lost.LastLoadProblems.Count), Is.EqualTo((true, false, 0, 2)));
            Assert.That(restarted.Firsts, Is.EqualTo(new[] { "first_open", "first_death", "first_basma" }));
            var resumed = new LifetimeTelemetry(restarted, lost.Save);
            Assert.That(resumed.CountLaunch(), Is.False, "No first_open.");
            Assert.That(resumed.LaunchOrdinal, Is.EqualTo((long?)1), "Counted again from this launch.");
            Assert.That(new LifetimeCountersStore(_root, Release).Load().Firsts.Count, Is.EqualTo(3), "Saved so.");

            Assert.Throws<ArgumentException>(() => new LifetimeCountersStore("", Release));
            Assert.Throws<ArgumentNullException>(() => store.Save(null));
        }

        // An older APK installed over a newer one: the newer build's counters, whichever copy of this kind's file holds them
        // (the backup beside a damaged main too), are never read, written over or deleted; the store is read only, and the
        // session writes their numbers as unknown and no first - whatever else stands beside them (anotherBuild: the
        // development build's own file and tonight's lifetime.json, under a release build's store), which is left alone.
        [TestCase(LifetimeCountersStore.ReleaseFileName, false, false)]
        [TestCase(LifetimeCountersStore.ReleaseFileName + ".tmp", false, false)]
        [TestCase(LifetimeCountersStore.ReleaseFileName + ".bak", false, false)]
        [TestCase(LifetimeCountersStore.ReleaseFileName + ".bak", true, false)]
        [TestCase(LifetimeCountersStore.ReleaseFileName, false, true)]
        [TestCase(LifetimeCountersStore.ReleaseFileName + ".bak", true, true)]
        public void ANewerBuildsCountersAreNeverWrittenOver(string newerFile, bool corruptMain, bool anotherBuild)
        {
            Directory.CreateDirectory(_root);
            const string newer = "{\"saveVersion\": 2, \"revision\": 9, \"launches\": 40, \"futureKey\": [\"x\"]}";
            var older = new LifetimeCounters(LifetimeCounters.ReleaseBuild);
            older.CountLaunch();
            string current = LifetimeCountersStore.Write(older);
            Assert.That(LifetimeCountersStore.IsNewerVersion(newer), Is.True);
            Assert.That(LifetimeCountersStore.IsNewerVersion(current), Is.False);
            Assert.That(LifetimeCountersStore.IsNewerVersion("{\"saveVersion\": 1, \"launc"), Is.False, "Damaged, not newer.");
            Assert.That(LifetimeCountersStore.IsNewerVersion(null), Is.False);
            string main = Path.Combine(_root, LifetimeCountersStore.ReleaseFileName);
            foreach (string file in new[] { main, main + ".tmp", main + ".bak" })
            {
                string name = Path.GetFileName(file);
                File.WriteAllText(file, name == newerFile ? newer : corruptMain && file == main ? "{\"saveVersion\": 1, \"launc" : current);
            }
            if (anotherBuild)
            {
                var development = new LifetimeCounters(LifetimeCounters.DevelopmentBuild);
                development.CountLaunch();
                File.WriteAllText(Path.Combine(_root, LifetimeCountersStore.DevelopmentFileName), LifetimeCountersStore.Write(development));
                File.WriteAllText(Path.Combine(_root, LifetimeCountersStore.LegacyFileName), LifetimeCountersStore.Write(older));
            }
            var before = new Dictionary<string, string>();
            foreach (string file in Directory.GetFiles(_root))
                before[Path.GetFileName(file)] = File.ReadAllText(file);

            var store = new LifetimeCountersStore(_root, Release);
            LifetimeCounters counters = store.Load();
            Assert.That((store.IsReadOnly, store.LastLoadWasNew, counters.Launches), Is.EqualTo((true, true, 0)),
                "New counters in memory, not the older copy beside the newer one.");
            Assert.That(store.LastLoadFoundAnotherBuild, Is.False, "The newer build's copy outranks any kind's.");
            Assert.That(counters.Firsts.Count, Is.EqualTo(3), "No first while a newer build's counters stand.");
            Assert.That(store.LastLoadProblems, Has.Some.Contains(newerFile + " was written by a newer build"));
            for (int i = 0; i < 3; i++)
            {
                counters.CountLaunch();
                store.Save(counters);
            }
            Assert.That(store.LastLoadProblems, Has.Exactly(1).Contains("Nothing was written"), "Said once.");

            // The launch's session over them: unknown numbers, no first, nothing written.
            LifetimeTelemetry lifetime = LifetimeTelemetry.Open(_root, Release);
            Assert.That(lifetime.Kept, Is.False);
            var clock = new TelemetryLogTests.FakeClock();
            var lines = new TelemetryLogTests.MemoryStore();
            var session = new TelemetrySession(new TelemetryLog(lines, clock), clock, "s1", lifetime);
            session.Start(null);
            lifetime.CountRun();
            Assert.That(lifetime.CountDeath(), Is.False);
            Assert.That(lifetime.CountAnvilAttempt(true), Is.False);
            session.Flush();
            Assert.That(lines.Lines(), Is.EqualTo(new[]
            {
                "{\"v\":2,\"seq\":1,\"t\":\"2026-09-15T12:00:00.000Z\",\"st\":0.000,\"session\":\"s1\",\"event\":\"session_start\"," +
                "\"schema\":2,\"launch_ordinal\":null}"
            }), "No first_open.");
            Assert.That((lifetime.LaunchOrdinal, lifetime.RunOrdinal), Is.EqualTo(((long?)null, (long?)null)));

            string[] files = Directory.GetFiles(_root);
            Assert.That(files.Length, Is.EqualTo(before.Count), "No file made or deleted: " + string.Join(", ", files));
            foreach (KeyValuePair<string, string> file in before)
                Assert.That(File.ReadAllText(Path.Combine(_root, file.Key)), Is.EqualTo(file.Value), file.Key + " is unchanged.");
        }

        // Counters missing beside the events an earlier build wrote belong to an install older than them, which has had its
        // first open: they count from this launch on and write no first. A new install's folder has no events, and its first
        // launch is the install's first open.
        [Test]
        public void CountersMissingBesideAnEarlierBuildsEventsWriteNoFirst()
        {
            Directory.CreateDirectory(_root);
            File.WriteAllText(Path.Combine(_root, FileTelemetryStore.FileName), "{\"v\":2}\n");
            LifetimeTelemetry older = LifetimeTelemetry.Open(_root, Release);
            Assert.That(older.Kept, Is.True);
            Assert.That(older.CountLaunch(), Is.False, "No first_open for an install older than its counters.");
            Assert.That(older.CountDeath(), Is.False);
            Assert.That(older.LaunchOrdinal, Is.EqualTo((long?)1), "Counted from this launch on.");
            LifetimeTelemetry next = LifetimeTelemetry.Open(_root, Release);
            Assert.That((next.Counters.Launches, next.Counters.Deaths, next.CountAnvilAttempt(true)), Is.EqualTo((1, 1, false)),
                "Saved, its firsts with it.");

            string fresh = Path.Combine(_root, "fresh");
            LifetimeTelemetry install = LifetimeTelemetry.Open(fresh, Release);
            Assert.That(install.CountLaunch(), Is.True, "The install's first open.");
            Assert.That(File.Exists(Path.Combine(fresh, LifetimeCountersStore.ReleaseFileName)), Is.True, "Written beside the events to come.");
            Assert.That(LifetimeTelemetry.Open(fresh, Release).CountLaunch(), Is.False, "Once an install.");
            Assert.That(LifetimeTelemetry.Open(fresh, Release).LaunchOrdinal, Is.Null, "Not counted until its session starts.");
        }

        // The review of 2026-12-04: a release build installed over the development APK (bundletool on the S23, docs/61)
        // carried on the development build's counters - the owner's launches, the autopilot's runs, every first taken - and
        // never wrote its own first_open, first_death or first_basma. Each kind of build counts its own, in its own file:
        // the release build begins afresh beside the development build's counters and events, writes each first once, and
        // never touches the development build's file.
        [Test]
        public void AReleaseBuildOverTheDevelopmentApkCountsItsOwnAndWritesEachFirstOnce()
        {
            LifetimeTelemetry development = LifetimeTelemetry.Open(_root, Development);
            Assert.That(development.CountLaunch(), Is.True, "The development install's first open.");
            for (int i = 0; i < 5; i++)
                development.CountRun();
            Assert.That(development.CountDeath(), Is.True);
            Assert.That(development.CountAnvilAttempt(true), Is.True);
            File.WriteAllText(Path.Combine(_root, FileTelemetryStore.FileName), "{\"v\":2}\n");
            string path = Path.Combine(_root, LifetimeCountersStore.DevelopmentFileName);
            LifetimeCounters written = LifetimeCountersStore.Read(File.ReadAllText(path));
            Assert.That((written.Build, written.Launches, written.RunsStarted, written.Revision), Is.EqualTo(("development", 1, 5, 8L)));
            string developmentFile = File.ReadAllText(path);

            var store = new LifetimeCountersStore(_root, Release);
            LifetimeCounters fresh = store.Load();
            Assert.That((store.LastLoadWasNew, store.LastLoadFoundAnotherBuild, store.IsReadOnly), Is.EqualTo((true, true, false)));
            Assert.That(store.LastLoadProblems, Is.Empty, "The development build's own file is no copy of this one's.");
            Assert.That((fresh.Build, fresh.Launches, fresh.RunsStarted, fresh.Firsts.Count, fresh.Revision),
                Is.EqualTo(("release", 0, 0, 0, 0L)), "Nothing carried on.");

            LifetimeTelemetry release = LifetimeTelemetry.Open(_root, Release);
            Assert.That(release.Kept, Is.True);
            Assert.That(release.CountLaunch(), Is.True, "The release build's first open, the development build's events beside it.");
            Assert.That(release.LaunchOrdinal, Is.EqualTo((long?)1), "Its own launches.");
            Assert.That(File.ReadAllText(path), Is.EqualTo(developmentFile), "The development build's file as it was.");

            LifetimeTelemetry relaunch = LifetimeTelemetry.Open(_root, Release);
            Assert.That((relaunch.Counters.Build, relaunch.Counters.Launches), Is.EqualTo(("release", 1)),
                "The release build's own file is the one loaded, not the development build's beside it.");
            Assert.That(relaunch.CountLaunch(), Is.False, "first_open once.");
            Assert.That(relaunch.LaunchOrdinal, Is.EqualTo((long?)2));
            relaunch.CountRun();
            Assert.That(relaunch.RunOrdinal, Is.EqualTo((long?)1), "Its own runs: lifetime_run 2 is its second.");
            Assert.That(relaunch.CountDeath(), Is.True, "The release build's first death.");
            Assert.That(relaunch.CountAnvilAttempt(false), Is.True, "Its first basma.");
            LifetimeTelemetry third = LifetimeTelemetry.Open(_root, Release);
            Assert.That((third.CountLaunch(), third.CountDeath(), third.CountAnvilAttempt(true)), Is.EqualTo((false, false, false)),
                "Each first once.");
            Assert.That((third.Counters.Launches, third.Counters.RunsStarted, third.Counters.Deaths, third.Counters.AnvilAttempts),
                Is.EqualTo((3, 1, 2, 2)));

            // A development build installed back over it counts apart from the release build too, and on from its own.
            LifetimeTelemetry developmentAgain = LifetimeTelemetry.Open(_root, Development);
            Assert.That((developmentAgain.Counters.Build, developmentAgain.Counters.Launches), Is.EqualTo(("development", 1)));
        }

        // The follow-up to the review of 2026-12-04: with one lifetime.json for both kinds, release, development, release
        // lost the release build's counters - the development build's first saves pushed them out of the file and then out
        // of its backup - and the release build's next launch began afresh and wrote a second first_open. Each kind's own
        // file now: the release build goes on from its own however often the development build saved, and each kind's newer
        // build rule holds for its own file alone.
        [Test]
        public void ReleaseDevelopmentReleaseKeepsEachKindsCounters()
        {
            LifetimeTelemetry release = LifetimeTelemetry.Open(_root, Release);
            Assert.That(release.CountLaunch(), Is.True, "The release build's first open.");
            release.CountRun();
            File.WriteAllText(Path.Combine(_root, FileTelemetryStore.FileName), "{\"v\":2}\n");

            LifetimeTelemetry development = LifetimeTelemetry.Open(_root, Development);
            Assert.That(development.CountLaunch(), Is.True, "The development build's own first open.");
            for (int i = 0; i < 4; i++)
                development.CountRun();
            Assert.That(development.CountDeath(), Is.True);

            LifetimeTelemetry back = LifetimeTelemetry.Open(_root, Release);
            Assert.That(back.CountLaunch(), Is.False, "No second first_open.");
            Assert.That((back.LaunchOrdinal, back.RunOrdinal), Is.EqualTo(((long?)2, (long?)1)), "Its own launches and runs, on.");
            Assert.That(back.CountDeath(), Is.True, "Its own first death, still to come.");
            LifetimeTelemetry developmentAgain = LifetimeTelemetry.Open(_root, Development);
            Assert.That((developmentAgain.CountLaunch(), developmentAgain.LaunchOrdinal, developmentAgain.Counters.RunsStarted,
                developmentAgain.CountDeath()), Is.EqualTo((false, (long?)2, 4, false)));
            var files = new List<string>();
            foreach (string file in Directory.GetFiles(_root, "lifetime*"))
                files.Add(Path.GetFileName(file));
            files.Sort(StringComparer.Ordinal);
            Assert.That(files, Is.EqualTo(new[]
            {
                "lifetime.development.json", "lifetime.development.json.bak", "lifetime.release.json", "lifetime.release.json.bak"
            }));

            // A newer build's counters in one kind's file make that kind's store read only, not the other kind's.
            File.WriteAllText(Path.Combine(_root, LifetimeCountersStore.ReleaseFileName), "{\"saveVersion\": 2, \"revision\": 99}");
            var releaseStore = new LifetimeCountersStore(_root, Release);
            releaseStore.Load();
            var developmentStore = new LifetimeCountersStore(_root, Development);
            LifetimeCounters developmentCounters = developmentStore.Load();
            Assert.That((releaseStore.IsReadOnly, developmentStore.IsReadOnly, developmentCounters.Launches), Is.EqualTo((true, false, 2)));
        }

        // Tonight's one lifetime.json for both kinds, migrated once: each kind takes the newest readable copy naming it (the
        // release build's in the file, the development build's left in its backup by release, development, release), and
        // its first save writes its own file, read from then on whatever the old file says; the old file is left as it was.
        // A kind no copy names begins afresh, every first still to come; a copy of a newer version is one this build cannot
        // read, which may be this kind's, its firsts written.
        [Test]
        public void TonightsOneFileIsMigratedOnceByItsBuild()
        {
            Directory.CreateDirectory(_root);
            string legacy = Path.Combine(_root, LifetimeCountersStore.LegacyFileName);
            File.WriteAllText(legacy,
                "{\"saveVersion\": 1, \"revision\": 9, \"build\": \"release\", \"launches\": 3, \"runsStarted\": 2, \"firsts\": [\"first_open\"]}");
            File.WriteAllText(legacy + ".bak",
                "{\"saveVersion\": 1, \"revision\": 8, \"build\": \"development\", \"launches\": 5, \"runsStarted\": 7, \"firsts\": [\"first_open\", \"first_death\"]}");
            File.WriteAllText(Path.Combine(_root, FileTelemetryStore.FileName), "{\"v\":2}\n");
            string oldBackup = File.ReadAllText(legacy + ".bak");

            var releaseStore = new LifetimeCountersStore(_root, Release);
            LifetimeCounters migrated = releaseStore.Load();
            Assert.That((releaseStore.LastLoadMigrated, releaseStore.LastLoadWasNew, releaseStore.LastLoadFoundAnotherBuild),
                Is.EqualTo((true, false, false)));
            Assert.That((migrated.Build, migrated.Launches, migrated.RunsStarted, migrated.Firsts.Count), Is.EqualTo(("release", 3, 2, 1)));
            LifetimeTelemetry release = LifetimeTelemetry.Open(_root, Release);
            Assert.That(release.CountLaunch(), Is.False, "Its first_open was written tonight: not again.");
            Assert.That(release.LaunchOrdinal, Is.EqualTo((long?)4));
            Assert.That(LifetimeCountersStore.Read(File.ReadAllText(Path.Combine(_root, LifetimeCountersStore.ReleaseFileName))).Launches,
                Is.EqualTo(4), "Its own file, from the first save.");

            LifetimeTelemetry development = LifetimeTelemetry.Open(_root, Development);
            Assert.That((development.CountLaunch(), development.LaunchOrdinal, development.Counters.RunsStarted, development.CountDeath()),
                Is.EqualTo((false, (long?)6, 7, false)), "The development build's counters, from the old backup.");

            // Once: its own file stands, and the old one is not read again.
            File.WriteAllText(legacy, "{\"saveVersion\": 1, \"revision\": 50, \"build\": \"release\", \"launches\": 40}");
            var again = new LifetimeCountersStore(_root, Release);
            Assert.That((again.Load().Launches, again.LastLoadMigrated), Is.EqualTo((4, false)));
            Assert.That(File.ReadAllText(legacy + ".bak"), Is.EqualTo(oldBackup), "The old file is left as it was.");

            // A kind no copy names: afresh beside another build's events, its firsts still to come.
            string releaseOnly = Path.Combine(_root, "release-only");
            Directory.CreateDirectory(releaseOnly);
            File.WriteAllText(Path.Combine(releaseOnly, LifetimeCountersStore.LegacyFileName), File.ReadAllText(legacy));
            File.WriteAllText(Path.Combine(releaseOnly, FileTelemetryStore.FileName), "{\"v\":2}\n");
            var stranger = new LifetimeCountersStore(releaseOnly, Development);
            LifetimeCounters fresh = stranger.Load();
            Assert.That((stranger.LastLoadMigrated, stranger.LastLoadWasNew, stranger.LastLoadFoundAnotherBuild, fresh.Firsts.Count),
                Is.EqualTo((false, true, true, 0)));
            Assert.That(stranger.LastLoadProblems,
                Is.EqualTo(new[] { "lifetime.json holds a release build's counters: this development build's begin afresh." }));
            Assert.That(LifetimeTelemetry.Open(releaseOnly, Development).CountLaunch(), Is.True, "The development build's first open.");

            // Only a newer version of the old file: no copy this build can read, which may be this kind's.
            string newerOnly = Path.Combine(_root, "newer-only");
            Directory.CreateDirectory(newerOnly);
            File.WriteAllText(Path.Combine(newerOnly, LifetimeCountersStore.LegacyFileName), "{\"saveVersion\": 2, \"revision\": 3}");
            var cautious = new LifetimeCountersStore(newerOnly, Release);
            LifetimeCounters taken = cautious.Load();
            Assert.That((cautious.LastLoadWasNew, cautious.IsReadOnly, taken.Firsts.Count), Is.EqualTo((true, false, 3)));
            cautious.Save(taken);
            Assert.That(File.Exists(Path.Combine(newerOnly, LifetimeCountersStore.ReleaseFileName)), Is.True, "Its own file is written.");
            Assert.That(File.ReadAllText(Path.Combine(newerOnly, LifetimeCountersStore.LegacyFileName)), Is.EqualTo("{\"saveVersion\": 2, \"revision\": 3}"));

            // A kind's own file holding another kind's counters (copied by hand) is no copy of this kind's: one it cannot read.
            string misplaced = Path.Combine(_root, "misplaced");
            Directory.CreateDirectory(misplaced);
            File.WriteAllText(Path.Combine(misplaced, LifetimeCountersStore.ReleaseFileName), File.ReadAllText(legacy + ".bak"));
            var wrongKind = new LifetimeCountersStore(misplaced, Release);
            LifetimeCounters unread = wrongKind.Load();
            Assert.That((wrongKind.LastLoadWasNew, wrongKind.LastLoadMigrated, unread.Build, unread.Launches, unread.Firsts.Count),
                Is.EqualTo((true, false, "release", 0, 3)));
            Assert.That(wrongKind.LastLoadProblems,
                Is.EqualTo(new[] { "lifetime.release.json holds a development build's counters, not this release build's." }));
        }

        // lifetime.json as the builds of 2026-12-04 before the kinds wrote it: counters that name no build are no kind's to
        // carry on, so either kind begins afresh in its own file, every first still to come - unless a copy beside them
        // could not be read, which may be this kind's, its firsts already written.
        [TestCase(Release, false)]
        [TestCase(Development, false)]
        [TestCase(Release, true)]
        public void CountersThatNameNoBuildAreCarriedOnByNone(bool development, bool damagedCopy)
        {
            Directory.CreateDirectory(_root);
            string path = Path.Combine(_root, LifetimeCountersStore.LegacyFileName);
            File.WriteAllText(path,
                "{\"saveVersion\": 1, \"revision\": 7, \"launches\": 9, \"runsStarted\": 30, \"firsts\": [\"first_open\", \"first_death\"]}");
            if (damagedCopy)
                File.WriteAllText(path + ".bak", "{\"saveVersion\": 1, \"launc");
            string kind = LifetimeCounters.BuildKind(development);

            var store = new LifetimeCountersStore(_root, development);
            LifetimeCounters counters = store.Load();
            Assert.That((store.LastLoadWasNew, store.LastLoadFoundAnotherBuild, counters.Build, counters.Launches, counters.Revision),
                Is.EqualTo((true, true, kind, 0, 0L)));
            Assert.That(store.LastLoadProblems,
                Has.Some.EqualTo("lifetime.json holds counters that name no build: this " + kind + " build's begin afresh."));
            Assert.That(counters.Firsts.Count, Is.EqualTo(damagedCopy ? 3 : 0));

            string old = File.ReadAllText(path);
            store.Save(counters);
            LifetimeCounters next = new LifetimeCountersStore(_root, development).Load();
            Assert.That((next.Build, next.Revision, next.Firsts.Count), Is.EqualTo((kind, 1L, damagedCopy ? 3 : 0)),
                "Saved as this kind's, in its own file.");
            Assert.That(File.ReadAllText(path), Is.EqualTo(old), "The old file as it was.");
        }

        [Test]
        public void TheFileIsTheSameBytesWhateverTheThreadsCulture()
        {
            var odd = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            odd.NumberFormat.NegativeSign = "−";
            odd.NumberFormat.NumberGroupSeparator = ".";
            byte[] invariant = SaveUnder(CultureInfo.InvariantCulture, "invariant");
            byte[] turkish = SaveUnder(new CultureInfo("tr-TR"), "turkish");
            byte[] other = SaveUnder(odd, "odd");
            Assert.That(turkish, Is.EqualTo(invariant));
            Assert.That(other, Is.EqualTo(invariant));
            Assert.That(invariant[0], Is.EqualTo((byte)'{'), "No byte-order mark.");

            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR");
                LifetimeCounters back = new LifetimeCountersStore(Path.Combine(_root, "invariant"), Release).Load();
                Assert.That((back.Launches, back.AnvilAttempts, back.HasFirst(LifetimeCounters.FirstBasma)), Is.EqualTo((1234567, 1, true)));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }

        private byte[] SaveUnder(CultureInfo culture, string name)
        {
            string folder = Path.Combine(_root, name);
            CultureInfo before = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = culture;
                var counters = new LifetimeCounters(LifetimeCounters.ReleaseBuild);
                for (int i = 0; i < 1234567; i++)
                    counters.CountLaunch();
                counters.CountAnvilAttempt(true);
                counters.TakeFirst(LifetimeCounters.FirstBasma);
                new LifetimeCountersStore(folder, Release).Save(counters);
                return File.ReadAllBytes(Path.Combine(folder, LifetimeCountersStore.ReleaseFileName));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
