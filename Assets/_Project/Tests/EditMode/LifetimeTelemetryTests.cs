using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Cryptforge.Analytics;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/59 3.3's lifetime counters (the review of 2026-12-04) and their file, lifetime.json in the telemetry folder, in
    // the reward ledger's shape: a temp file flushed to the disk, a backup, the newest readable copy loaded; a newer build's
    // file never read nor written over; each first once an install, and none for counters that began after it; each kind
    // of build counting its own; the same bytes whatever the phone's culture.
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
            string path = Path.Combine(_root, LifetimeCountersStore.FileName);
            Assert.That(File.Exists(path) && File.Exists(path + ".bak") && !File.Exists(path + ".tmp"), Is.True,
                "Written through a temp file; the copy before it kept as the backup.");
            Assert.That(new LifetimeCountersStore(_root, Release).Load().Launches, Is.EqualTo(2));

            // A crash after the backup moved and before the temp file moved in: the temp copy is the newest.
            LifetimeCounters loaded = new LifetimeCountersStore(_root, Release).Load();
            loaded.CountLaunch();
            string elsewhere = Path.Combine(_root, "elsewhere");
            new LifetimeCountersStore(elsewhere, Release).Save(loaded);
            Assert.That(loaded.Revision, Is.EqualTo(3L));
            File.Copy(Path.Combine(elsewhere, LifetimeCountersStore.FileName), path + ".tmp");
            File.Delete(path);
            Assert.That(new LifetimeCountersStore(_root, Release).Load().Launches, Is.EqualTo(3));

            // A torn main file: the backup stands, and the problem is reported.
            File.WriteAllText(path, "{\"saveVersion\": 1, \"launc");
            File.Delete(path + ".tmp");
            var torn = new LifetimeCountersStore(_root, Release);
            LifetimeCounters fromBackup = torn.Load();
            Assert.That((fromBackup.Launches, torn.LastLoadWasNew, fromBackup.Firsts.Count), Is.EqualTo((1, false, 0)));
            Assert.That(torn.LastLoadProblems, Is.EqualTo(new[] { "lifetime.json is not readable lifetime counters of version 1 or older." }));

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

        // An older APK installed over a newer one: the newer build's counters, whichever copy holds them (the backup beside a
        // damaged main too), are never read, written over or deleted; the store is read only, and the session writes their
        // numbers as unknown and no first - whichever kind of build wrote the copies beside them (anotherBuild: a
        // development build's, under a release build's store).
        [TestCase(LifetimeCountersStore.FileName, false, false)]
        [TestCase(LifetimeCountersStore.FileName + ".tmp", false, false)]
        [TestCase(LifetimeCountersStore.FileName + ".bak", false, false)]
        [TestCase(LifetimeCountersStore.FileName + ".bak", true, false)]
        [TestCase(LifetimeCountersStore.FileName, false, true)]
        [TestCase(LifetimeCountersStore.FileName + ".bak", true, true)]
        public void ANewerBuildsCountersAreNeverWrittenOver(string newerFile, bool corruptMain, bool anotherBuild)
        {
            Directory.CreateDirectory(_root);
            const string newer = "{\"saveVersion\": 2, \"revision\": 9, \"launches\": 40, \"futureKey\": [\"x\"]}";
            var older = new LifetimeCounters(LifetimeCounters.BuildKind(anotherBuild ? Development : Release));
            older.CountLaunch();
            string current = LifetimeCountersStore.Write(older);
            Assert.That(LifetimeCountersStore.IsNewerVersion(newer), Is.True);
            Assert.That(LifetimeCountersStore.IsNewerVersion(current), Is.False);
            Assert.That(LifetimeCountersStore.IsNewerVersion("{\"saveVersion\": 1, \"launc"), Is.False, "Damaged, not newer.");
            Assert.That(LifetimeCountersStore.IsNewerVersion(null), Is.False);
            string main = Path.Combine(_root, LifetimeCountersStore.FileName);
            foreach (string file in new[] { main, main + ".tmp", main + ".bak" })
            {
                string name = Path.GetFileName(file);
                File.WriteAllText(file, name == newerFile ? newer : corruptMain && file == main ? "{\"saveVersion\": 1, \"launc" : current);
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
            Assert.That(File.Exists(Path.Combine(fresh, LifetimeCountersStore.FileName)), Is.True, "Written beside the events to come.");
            Assert.That(LifetimeTelemetry.Open(fresh, Release).CountLaunch(), Is.False, "Once an install.");
            Assert.That(LifetimeTelemetry.Open(fresh, Release).LaunchOrdinal, Is.Null, "Not counted until its session starts.");
        }

        // The review of 2026-12-04: a release build installed over the development APK (bundletool on the S23, docs/61)
        // carried on the development build's counters - the owner's launches, the autopilot's runs, every first taken - and
        // never wrote its own first_open, first_death or first_basma. Each kind of build counts its own: the release build
        // begins afresh beside the development build's counters and events, writes each first once, and its first save
        // outranks the development copy the backup still holds.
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
            string path = Path.Combine(_root, LifetimeCountersStore.FileName);
            LifetimeCounters written = LifetimeCountersStore.Read(File.ReadAllText(path));
            Assert.That((written.Build, written.Launches, written.RunsStarted, written.Revision), Is.EqualTo(("development", 1, 5, 8L)));

            var store = new LifetimeCountersStore(_root, Release);
            LifetimeCounters fresh = store.Load();
            Assert.That((store.LastLoadWasNew, store.LastLoadFoundAnotherBuild, store.IsReadOnly), Is.EqualTo((true, true, false)));
            Assert.That(store.LastLoadProblems,
                Is.EqualTo(new[] { "lifetime.json holds a development build's counters: this release build's begin afresh." }));
            Assert.That((fresh.Build, fresh.Launches, fresh.RunsStarted, fresh.Firsts.Count, fresh.Revision),
                Is.EqualTo(("release", 0, 0, 0, 8L)), "Nothing carried on but the revision.");

            LifetimeTelemetry release = LifetimeTelemetry.Open(_root, Release);
            Assert.That(release.Kept, Is.True);
            Assert.That(release.CountLaunch(), Is.True, "The release build's first open, the development build's events beside it.");
            Assert.That(release.LaunchOrdinal, Is.EqualTo((long?)1), "Its own launches.");
            LifetimeCounters backup = LifetimeCountersStore.Read(File.ReadAllText(path + ".bak"));
            Assert.That((backup.Build, backup.Revision), Is.EqualTo(("development", 8L)), "The development copy, one save behind.");

            LifetimeTelemetry relaunch = LifetimeTelemetry.Open(_root, Release);
            Assert.That((relaunch.Counters.Build, relaunch.Counters.Launches), Is.EqualTo(("release", 1)),
                "The release build's first save is the one loaded, not the development copy beside it.");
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

            // A development build installed back over it counts apart from the release build too.
            LifetimeTelemetry developmentAgain = LifetimeTelemetry.Open(_root, Development);
            Assert.That((developmentAgain.Counters.Build, developmentAgain.Counters.Launches), Is.EqualTo(("development", 0)));
        }

        // lifetime.json as the builds of 2026-12-04 before the kinds wrote it: counters that name no build are no kind's to
        // carry on, so either kind begins afresh, every first still to come - unless a copy beside them could not be read,
        // which may be this kind's, its firsts already written.
        [TestCase(Release, false)]
        [TestCase(Development, false)]
        [TestCase(Release, true)]
        public void CountersThatNameNoBuildAreCarriedOnByNone(bool development, bool damagedCopy)
        {
            Directory.CreateDirectory(_root);
            string path = Path.Combine(_root, LifetimeCountersStore.FileName);
            File.WriteAllText(path,
                "{\"saveVersion\": 1, \"revision\": 7, \"launches\": 9, \"runsStarted\": 30, \"firsts\": [\"first_open\", \"first_death\"]}");
            if (damagedCopy)
                File.WriteAllText(path + ".bak", "{\"saveVersion\": 1, \"launc");
            string kind = LifetimeCounters.BuildKind(development);

            var store = new LifetimeCountersStore(_root, development);
            LifetimeCounters counters = store.Load();
            Assert.That((store.LastLoadWasNew, store.LastLoadFoundAnotherBuild, counters.Build, counters.Launches, counters.Revision),
                Is.EqualTo((true, true, kind, 0, 7L)));
            Assert.That(store.LastLoadProblems,
                Has.Some.EqualTo("lifetime.json holds counters that name no build: this " + kind + " build's begin afresh."));
            Assert.That(counters.Firsts.Count, Is.EqualTo(damagedCopy ? 3 : 0));

            store.Save(counters);
            LifetimeCounters next = new LifetimeCountersStore(_root, development).Load();
            Assert.That((next.Build, next.Revision, next.Firsts.Count), Is.EqualTo((kind, 8L, damagedCopy ? 3 : 0)),
                "Saved as this kind's, above the old copy.");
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
                return File.ReadAllBytes(Path.Combine(folder, LifetimeCountersStore.FileName));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = before;
            }
        }
    }
}
