using System;
using System.Collections.Generic;

namespace Cryptforge.Analytics
{
    // What the install has done over every launch (docs/59 3.3's minimum events: first open, run start, first death, first
    // basma, the second run), which no single session can know: TelemetrySession's run ordinal restarts at every launch.
    // The launches, the runs begun, the deaths (runs ended in defeat), the Anvil's strikes and those that held, and the
    // one-shot events already written (first_open, first_death, first_basma), each written once an install. Pure, with
    // nothing to load or save: LifetimeCountersStore moves it to and from its kind's file, LifetimeTelemetry counts on it.
    // Each kind of build counts its own (Build), its firsts among them, in a file of its own: a release build installed over
    // the development APK neither carries on the development launches and autopilot runs nor finds its own firsts already
    // taken, and the development APK installed back over it finds its own.
    public sealed class LifetimeCounters
    {
        public const int CurrentVersion = 1;

        // The one-shot events, by the names their lines carry.
        public const string FirstOpen = "first_open";
        public const string FirstDeath = "first_death";
        public const string FirstBasma = "first_basma";

        // The kinds of build whose counters these are (Build), as session_start's development flag tells them apart: the
        // Editor and a development build, whose launches are the owner's sessions and the autopilot's, and a release build.
        public const string DevelopmentBuild = "development";
        public const string ReleaseBuild = "release";

        private static readonly string[] EveryFirst = { FirstOpen, FirstDeath, FirstBasma };

        private readonly List<string> _firsts = new List<string>();

        // build: the kind of build counting (BuildKind); null names none.
        public LifetimeCounters(string build = null)
        {
            Build = build;
        }

        public static string BuildKind(bool development) => development ? DevelopmentBuild : ReleaseBuild;

        // The kind of build these count for, kept in the file; null for counters that name none (a lifetime.json written
        // before the kinds on 2026-12-04, or a test's), which no build carries on (LifetimeCountersStore.Load).
        public string Build { get; }
        // Bumped by every save (LifetimeCountersStore); the copy with the highest revision is the one loaded.
        public long Revision { get; internal set; }
        public int Launches { get; private set; }
        public int RunsStarted { get; private set; }
        public int Deaths { get; private set; }
        // Basma: every strike at the Anvil (anvil_attempt), and those that held.
        public int AnvilAttempts { get; private set; }
        public int AnvilSuccesses { get; private set; }
        // The one-shot events written for this install, in the order they were; a name this build does not know (a later
        // build's, of the same file version) is kept as it was read.
        public IReadOnlyList<string> Firsts => _firsts;

        public bool HasFirst(string name) => !string.IsNullOrEmpty(name) && _firsts.Contains(name);

        public void CountLaunch()
        {
            if (Launches < int.MaxValue)
                Launches++;
        }

        public void CountRun()
        {
            if (RunsStarted < int.MaxValue)
                RunsStarted++;
        }

        public void CountDeath()
        {
            if (Deaths < int.MaxValue)
                Deaths++;
        }

        public void CountAnvilAttempt(bool success)
        {
            if (AnvilAttempts < int.MaxValue)
                AnvilAttempts++;
            if (success && AnvilSuccesses < int.MaxValue)
                AnvilSuccesses++;
        }

        // The one-shot event is written now: true the first time for this install, false (and nothing changed) after.
        public bool TakeFirst(string name)
        {
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("A first's name is required.", nameof(name));
            if (_firsts.Contains(name))
                return false;
            _firsts.Add(name);
            return true;
        }

        // Counters that begin after the install (an install older than the counters, or counters that could not be read)
        // write no first: the install has had its first open, and maybe its first death and basma, already.
        public void TakeEveryFirst()
        {
            foreach (string name in EveryFirst)
                TakeFirst(name);
        }

        // Counters as a file held them; LifetimeCountersStore's reader is the one caller.
        internal static LifetimeCounters Restore(string build, long revision, int launches, int runsStarted, int deaths,
            int anvilAttempts, int anvilSuccesses, IEnumerable<string> firsts)
        {
            var counters = new LifetimeCounters(string.IsNullOrEmpty(build) ? null : build)
            {
                Revision = Math.Max(0, revision),
                Launches = Math.Max(0, launches),
                RunsStarted = Math.Max(0, runsStarted),
                Deaths = Math.Max(0, deaths),
                AnvilAttempts = Math.Max(0, anvilAttempts),
                AnvilSuccesses = Math.Max(0, anvilSuccesses)
            };
            if (firsts != null)
            {
                foreach (string name in firsts)
                {
                    if (!string.IsNullOrEmpty(name) && !counters._firsts.Contains(name))
                        counters._firsts.Add(name);
                }
            }
            return counters;
        }
    }
}
