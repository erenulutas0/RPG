using System;
using System.Collections.Generic;
using System.Globalization;
using Cryptforge.Monetisation;

namespace Cryptforge.Analytics
{
    // lifetime.json in the telemetry folder (beside events.jsonl: TelemetryRuntime passes TelemetryLocation.Resolve()), in
    // the reward ledger's shape (RewardLedgerStore, SmallSaveFile): a temp file flushed to the disk, a backup, the copy with
    // the highest revision loaded; UTF-8 without a byte-order mark, every number through the invariant culture
    // (FlatJson). The profile never reads it, and it never touches the profile.
    // Copies that could not be read start the counters afresh with every first already taken (LifetimeCounters.
    // TakeEveryFirst): the install has had them, and a second first_open would put an old player in a new cohort.
    // A copy written by a newer build (IsNewerVersion) is not damaged: it is never read, and while one stands the store is
    // read only - Save writes, moves and deletes nothing (IsReadOnly) - so the newer build finds its counters whole; this
    // session's count in memory (LifetimeTelemetry writes their numbers as null and no first).
    // The store counts for one kind of build (Build: the Editor and a development build, or a release build). Counters
    // another kind wrote, or that name none (written before 2026-12-04), are not this build's to carry on: new ones begin
    // for it, every first still to come unless a copy could not be read, and their first save takes the other kind's
    // place (LastLoadFoundAnotherBuild). A newer build's copy outranks all that: the store is read only whatever kind wrote
    // the rest.
    public sealed class LifetimeCountersStore
    {
        public const string FileName = "lifetime.json";

        private readonly SmallSaveFile _file;
        private readonly List<string> _problems = new List<string>();
        private bool _readOnlyNoted;

        public string Directory => _file.Directory;
        // The kind of build this store counts for (LifetimeCounters.BuildKind), stamped on the counters it makes.
        public string Build { get; }
        // Why copies were skipped during the last load, and that a save wrote nothing while the store is read only, for the
        // caller to log or a test to read.
        public IReadOnlyList<string> LastLoadProblems => _problems;
        // True when the last load found no readable counters of this build's kind and made new ones.
        public bool LastLoadWasNew { get; private set; }
        // True when the newest readable copy of the last load was another kind of build's, or named none: the new counters
        // begin for this kind, and whatever events stand beside them are the other kind's (LifetimeTelemetry.Open).
        public bool LastLoadFoundAnotherBuild { get; private set; }
        // A newer build's counters stand among the copies: Save writes nothing this session.
        public bool IsReadOnly { get; private set; }

        // development: whether this is the Editor or a development build, as session_start says.
        public LifetimeCountersStore(string directory, bool development)
        {
            _file = new SmallSaveFile(directory, FileName);
            Build = LifetimeCounters.BuildKind(development);
        }

        public LifetimeCounters Load()
        {
            _problems.Clear();
            IsReadOnly = false;
            LastLoadFoundAnotherBuild = false;
            LifetimeCounters best = null;
            string bestCopy = null;
            bool unreadable = false;
            List<KeyValuePair<string, string>> copies = _file.ReadCopies(_problems);
            // A copy that exists but could not be opened (ReadCopies' problems) is a copy all the same.
            unreadable |= _problems.Count > 0;
            foreach (KeyValuePair<string, string> copy in copies)
            {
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
                    _problems.Add(copy.Key + " is not readable lifetime counters of version " +
                                  LifetimeCounters.CurrentVersion.ToString(CultureInfo.InvariantCulture) + " or older.");
                    continue;
                }
                if (best == null || counters.Revision > best.Revision)
                {
                    best = counters;
                    bestCopy = copy.Key;
                }
            }
            // A newer build's counters are not this build's to read or to replace: none of the copies is read.
            if (IsReadOnly)
                best = null;
            // Another kind of build's counters are not carried on. The new ones take the revision on from them, so their
            // first save outranks every copy the other kind left - the backup among them - and is the one loaded next.
            long revision = 0;
            if (best != null && !string.Equals(best.Build, Build, StringComparison.Ordinal))
            {
                LastLoadFoundAnotherBuild = true;
                _problems.Add(bestCopy + " holds " + (best.Build == null ? "counters that name no build" : "a " + best.Build +
                              " build's counters") + ": this " + Build + " build's begin afresh.");
                revision = best.Revision;
                best = null;
            }
            LastLoadWasNew = best == null;
            if (best != null)
                return best;
            // A copy that could not be read takes every first here too, another kind's counters beside it or not: the
            // damaged one may be this kind's, its firsts already written.
            var fresh = new LifetimeCounters(Build) { Revision = revision };
            if (IsReadOnly || unreadable)
                fresh.TakeEveryFirst();
            return fresh;
        }

        // Bumps the counters' revision and writes them. May throw IOException or UnauthorizedAccessException. While the store
        // is read only nothing is written, and the problems say so once.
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
            _file.Write(Write(counters));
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
    }
}
