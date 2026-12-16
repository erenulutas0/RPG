using System;
using System.Collections.Generic;
using System.Globalization;
using Cryptforge.Monetisation;

namespace Cryptforge.Analytics
{
    // The install's lifetime counters in the telemetry folder (beside events.jsonl: TelemetryRuntime passes
    // TelemetryLocation.Resolve()), one file for each kind of build (Build): lifetime.development.json for the Editor and a
    // development build, lifetime.release.json for a release build (FileNameFor). Each is in the reward ledger's shape
    // (RewardLedgerStore, SmallSaveFile): a temp file flushed to the disk, a backup, the copy with the highest revision
    // loaded; UTF-8 without a byte-order mark, every number through the invariant culture (FlatJson). The profile never
    // reads them, and they never touch the profile.
    // A store reads and writes its own kind's file alone, so the kinds never write over each other: a release build
    // installed over the development APK and the development APK back over it each find their own counters every time. (One
    // lifetime.json for both, 2026-12-04, let a development build's saves push the release build's counters out of the
    // file and its backup, and the release build's next launch began afresh and wrote a second first_open.)
    // Copies that could not be read start the counters afresh with every first already taken (LifetimeCounters.
    // TakeEveryFirst): the install has had them, and a second first_open would put an old player in a new cohort. A copy
    // of this kind's file that names another kind is not this kind's counters, and counts as one that could not be read.
    // A copy written by a newer build (IsNewerVersion) is not damaged: it is never read, and while one stands in this kind's
    // file the store is read only - Save writes, moves and deletes nothing (IsReadOnly) - so the newer build finds its
    // counters whole; this session's count in memory (LifetimeTelemetry writes their numbers as null and no first). The
    // other kind's file is that kind's to judge: a newer copy there leaves this store as it is.
    // lifetime.json (LegacyFileName), the one file the builds of 2026-12-04 wrote for both kinds, is migrated once: while
    // this kind's own file has no copy at all, the newest readable copy of it that names this kind ("build") is this kind's
    // counters (LastLoadMigrated), and their first save writes this kind's file, which is read from then on. The old file is
    // left as it is. A copy that names another kind or none (written before the kinds) is not this kind's to carry on, and
    // neither is the other kind's file: beside them new counters begin, every first still to come unless a copy could not
    // be read, and the events beside them are that build's (LastLoadFoundAnotherBuild).
    public sealed class LifetimeCountersStore
    {
        public const string DevelopmentFileName = "lifetime.development.json";
        public const string ReleaseFileName = "lifetime.release.json";
        // The builds of 2026-12-04's one file for both kinds, read only to migrate it.
        public const string LegacyFileName = "lifetime.json";

        private readonly SmallSaveFile _file;
        private readonly SmallSaveFile _legacy;
        private readonly SmallSaveFile _otherKind;
        private readonly List<string> _problems = new List<string>();
        private bool _readOnlyNoted;

        public string Directory => _file.Directory;
        // The kind of build this store counts for (LifetimeCounters.BuildKind), stamped on the counters it makes.
        public string Build { get; }
        // This kind's file (FileNameFor), the only one Save writes.
        public string FileName { get; }
        // Why copies were skipped during the last load, and that a save wrote nothing while the store is read only, for the
        // caller to log or a test to read.
        public IReadOnlyList<string> LastLoadProblems => _problems;
        // True when the last load found no readable counters of this build's kind and made new ones.
        public bool LastLoadWasNew { get; private set; }
        // True when the last load found no copy of this kind's own file and took its counters from lifetime.json's newest
        // copy naming this kind: the first save writes them to this kind's file.
        public bool LastLoadMigrated { get; private set; }
        // True when the last load began this kind's counters beside another kind's: lifetime.json's newest copy naming
        // another kind or none, or the other kind's own file. Whatever events stand beside them are that build's
        // (LifetimeTelemetry.Open).
        public bool LastLoadFoundAnotherBuild { get; private set; }
        // A newer build's counters stand among this kind's copies: Save writes nothing this session.
        public bool IsReadOnly { get; private set; }

        // development: whether this is the Editor or a development build, as session_start says.
        public LifetimeCountersStore(string directory, bool development)
        {
            Build = LifetimeCounters.BuildKind(development);
            FileName = FileNameFor(development);
            _file = new SmallSaveFile(directory, FileName);
            _legacy = new SmallSaveFile(directory, LegacyFileName);
            _otherKind = new SmallSaveFile(directory, FileNameFor(!development));
        }

        // The file a kind of build counts in: development, the Editor and a development build.
        public static string FileNameFor(bool development) => development ? DevelopmentFileName : ReleaseFileName;

        public LifetimeCounters Load()
        {
            _problems.Clear();
            IsReadOnly = false;
            LastLoadMigrated = false;
            LastLoadFoundAnotherBuild = false;
            LifetimeCounters best = null;
            List<KeyValuePair<string, string>> copies = _file.ReadCopies(_problems);
            // A copy that exists but could not be opened (ReadCopies' problems) is a copy all the same.
            bool unreadable = _problems.Count > 0;
            bool ownFileWritten = copies.Count > 0 || unreadable;
            foreach (KeyValuePair<string, string> copy in copies)
            {
                // A copy whose own check fails was changed on the disk: never read (task 33).
                if (!Cryptforge.Save.SaveCheck.Holds(copy.Value))
                {
                    // An unreadable copy all the same (task 38): its firsts may have been written, so if nothing better
                    // stands they are all taken, never written again.
                    unreadable = true;
                    _problems.Add(copy.Key + " fails its check (changed on the disk) and is not read.");
                    continue;
                }
                LifetimeCounters counters = Read(copy.Value);
                if (counters == null)
                {
                    if (IsNewerVersion(copy.Value))
                    {
                        IsReadOnly = true;
                        _problems.Add(copy.Key + " was written by a newer build (this build reads up to version " +
                                      LifetimeCounters.CurrentVersion.ToString(CultureInfo.InvariantCulture) +
                                      "): it is kept as it is, and nothing is written this session.");
                        continue;
                    }
                    unreadable = true;
                    _problems.Add(copy.Key + NotReadable);
                    continue;
                }
                if (!string.Equals(counters.Build, Build, StringComparison.Ordinal))
                {
                    unreadable = true;
                    _problems.Add(copy.Key + " holds " + Whose(counters.Build) + ", not this " + Build + " build's.");
                    continue;
                }
                if (best == null || counters.Revision > best.Revision)
                    best = counters;
            }
            // A newer build's counters are not this build's to read or to replace: none of the copies is read.
            if (IsReadOnly)
                best = null;
            // Migrated once: only while this kind's own file has never been written here.
            if (best == null && !ownFileWritten)
                best = Migrate(ref unreadable);
            LastLoadWasNew = best == null;
            if (best != null)
                return best;
            // A copy that could not be read takes every first here too, another kind's counters beside it or not: the
            // damaged one may be this kind's, its firsts already written.
            var fresh = new LifetimeCounters(Build);
            if (IsReadOnly || unreadable)
                fresh.TakeEveryFirst();
            return fresh;
        }

        // Bumps the counters' revision and writes them to this kind's file. May throw IOException or
        // UnauthorizedAccessException. While the store is read only nothing is written, and the problems say so once.
        public void Save(LifetimeCounters counters)
        {
            if (counters == null)
                throw new ArgumentNullException(nameof(counters));
            if (IsReadOnly)
            {
                if (!_readOnlyNoted)
                {
                    _readOnlyNoted = true;
                    _problems.Add("Nothing was written to " + FileName + ": a newer build's counters stand in " + Directory +
                                  ", and this session's are kept in memory only.");
                }
                return;
            }
            counters.Revision++;
            _file.Write(Cryptforge.Save.SaveCheck.Seal(Write(counters)));
        }

        // The file's text: a fixed key order, invariant numbers (FlatJson). "build" is the counters' kind of build, null for
        // none; a file without it (version 1 before 2026-12-04) reads as counters that name no build.
        public static string Write(LifetimeCounters counters)
        {
            if (counters == null)
                throw new ArgumentNullException(nameof(counters));
            return new FlatJson.Writer()
                .Field("saveVersion", LifetimeCounters.CurrentVersion)
                .Field("revision", counters.Revision)
                .Field("build", counters.Build)
                .Field("launches", counters.Launches)
                .Field("runsStarted", counters.RunsStarted)
                .Field("deaths", counters.Deaths)
                .Field("anvilAttempts", counters.AnvilAttempts)
                .Field("anvilSuccesses", counters.AnvilSuccesses)
                .Field("firsts", counters.Firsts)
                .Finish();
        }

        // The counters the text holds; null for text that is not a JSON object, or counters of a version this build does
        // not know (never guessed at).
        public static LifetimeCounters Read(string json)
        {
            Dictionary<string, object> o = FlatJson.Read(json);
            if (o == null)
                return null;
            int version = FlatJson.Int(o, "saveVersion", 0);
            if (version < 1 || version > LifetimeCounters.CurrentVersion)
                return null;
            return LifetimeCounters.Restore(
                FlatJson.String(o, "build"),
                FlatJson.Long(o, "revision", 0),
                FlatJson.Int(o, "launches", 0),
                FlatJson.Int(o, "runsStarted", 0),
                FlatJson.Int(o, "deaths", 0),
                FlatJson.Int(o, "anvilAttempts", 0),
                FlatJson.Int(o, "anvilSuccesses", 0),
                FlatJson.Strings(o, "firsts"));
        }

        // Whether the text is whole counters of a version above this build's (an older APK installed over a newer one),
        // which Read refuses as it refuses damaged ones but which must never be written over.
        public static bool IsNewerVersion(string json)
        {
            Dictionary<string, object> o = FlatJson.Read(json);
            return o != null && FlatJson.Int(o, "saveVersion", 0) > LifetimeCounters.CurrentVersion;
        }

        private static string NotReadable =>
            " is not readable lifetime counters of version " + LifetimeCounters.CurrentVersion.ToString(CultureInfo.InvariantCulture) +
            " or older.";

        private static string Whose(string build) => build == null ? "counters that name no build" : "a " + build + " build's counters";

        // lifetime.json, while this kind's own file has no copy: its newest readable copy naming this kind, or null. This
        // build never writes it, so a copy of a newer version there is only one it cannot read (it may be this kind's, its
        // firsts written). Without a copy of this kind, a copy naming another kind or none, or the other kind's own file,
        // means the events beside are another build's.
        private LifetimeCounters Migrate(ref bool unreadable)
        {
            int problems = _problems.Count;
            List<KeyValuePair<string, string>> copies = _legacy.ReadCopies(_problems);
            unreadable |= _problems.Count > problems;
            LifetimeCounters mine = null, other = null;
            string otherCopy = null;
            foreach (KeyValuePair<string, string> copy in copies)
            {
                LifetimeCounters counters = Read(copy.Value);
                if (counters == null)
                {
                    unreadable = true;
                    _problems.Add(copy.Key + (IsNewerVersion(copy.Value)
                        ? " was written by a newer build (this build reads up to version " +
                          LifetimeCounters.CurrentVersion.ToString(CultureInfo.InvariantCulture) + "): it is not carried on."
                        : NotReadable));
                    continue;
                }
                if (string.Equals(counters.Build, Build, StringComparison.Ordinal))
                {
                    if (mine == null || counters.Revision > mine.Revision)
                        mine = counters;
                }
                else if (other == null || counters.Revision > other.Revision)
                {
                    other = counters;
                    otherCopy = copy.Key;
                }
            }
            if (mine != null)
            {
                LastLoadMigrated = true;
                return mine;
            }
            if (other != null)
            {
                LastLoadFoundAnotherBuild = true;
                _problems.Add(otherCopy + " holds " + Whose(other.Build) + ": this " + Build + " build's begin afresh.");
            }
            if (_otherKind.AnyCopyExists())
                LastLoadFoundAnotherBuild = true;
            return null;
        }
    }
}
