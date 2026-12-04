using System;
using System.IO;

namespace Cryptforge.Analytics
{
    // The install's lifetime counters as the telemetry writes them (docs/59 3.3), held by the launch's TelemetrySession
    // (TelemetryRuntime builds both for the telemetry folder): session_start's launch_ordinal and first_open (the session,
    // Start), run_start's lifetime_run - lifetime_run 2 is "the second run" - and first_death and first_basma (RunTelemetry).
    // Each count is saved as it is made (a small write, like the reward ledger's); a save that fails keeps the counts in
    // memory for the launch (LastPersistError), so the next launch may count this one again, and may write again a first
    // whose save failed: a first can be written twice that way, never lost. A first saved as taken is written to the
    // telemetry's store in the same call, not left in its buffer (TelemetrySession.Start, RunTelemetry's first_death and
    // first_basma): its line reaches the disk with its counter, not up to the log's ten seconds after it.
    //
    // Kept false (a newer build's counters stand: LifetimeCountersStore.IsReadOnly) counts in memory only: every number
    // is written as null - unknown, not the newer build's - and no first is written. Counters that began after the install
    // (an install older than them, or counters that could not be read) write no first either (Counters' firsts are taken),
    // while their numbers count from that launch on.
    public sealed class LifetimeTelemetry
    {
        public const string FirstOpenEvent = LifetimeCounters.FirstOpen;
        public const string FirstDeathEvent = LifetimeCounters.FirstDeath;
        public const string FirstBasmaEvent = LifetimeCounters.FirstBasma;
        // session_start's place of this launch among the install's, and run_start's of the run among every run it began.
        public const string LaunchOrdinalKey = "launch_ordinal";
        public const string LifetimeRunKey = "lifetime_run";

        private readonly Action<LifetimeCounters> _save;
        // The launch this counted (CountLaunch); 0 before.
        private int _launch;

        public LifetimeCounters Counters { get; }
        public bool Kept { get; }
        // The type and message of the last write that failed; null after a success.
        public string LastPersistError { get; private set; }

        // save null keeps the counters in memory (a test).
        public LifetimeTelemetry(LifetimeCounters counters, Action<LifetimeCounters> save = null, bool kept = true)
        {
            Counters = counters ?? throw new ArgumentNullException(nameof(counters));
            _save = save;
            Kept = kept;
        }

        // The folder's counters for this kind of build (lifetime.development.json or lifetime.release.json, tonight's
        // lifetime.json migrated once), loaded: call before anything writes the folder's events. development: whether this
        // is the Editor or a development build, as session_start says - each kind counts its own, in its own file
        // (LifetimeCountersStore). Counters found missing beside events an earlier build wrote (FileTelemetryStore.
        // HoldsEvents) belong to an install older than them, which has had its first open: they write no first. Beside
        // another kind of build's counters, the events are that build's: this kind's firsts are still to come.
        public static LifetimeTelemetry Open(string directory, bool development)
        {
            var store = new LifetimeCountersStore(directory, development);
            LifetimeCounters counters = store.Load();
            if (store.LastLoadWasNew && !store.IsReadOnly && !store.LastLoadFoundAnotherBuild &&
                FileTelemetryStore.HoldsEvents(directory))
                counters.TakeEveryFirst();
            return new LifetimeTelemetry(counters, store.Save, !store.IsReadOnly);
        }

        // This launch's ordinal over the install (session_start's launch_ordinal); null before CountLaunch, or when not kept.
        public long? LaunchOrdinal => Kept && _launch > 0 ? _launch : (long?)null;
        // The runs the install has begun, the last one's ordinal (run_start's lifetime_run); null before any, or when not
        // kept.
        public long? RunOrdinal => Kept && Counters.RunsStarted > 0 ? Counters.RunsStarted : (long?)null;

        // A launch, counted and saved. True when it is the install's first: first_open is written, once.
        public bool CountLaunch()
        {
            Counters.CountLaunch();
            _launch = Counters.Launches;
            return Count(LifetimeCounters.FirstOpen);
        }

        // A run begun, counted and saved: RunOrdinal is now its lifetime_run.
        public void CountRun()
        {
            Counters.CountRun();
            Save();
        }

        // A run ended in defeat, counted and saved. True when it is the install's first: first_death is written, once.
        public bool CountDeath()
        {
            Counters.CountDeath();
            return Count(LifetimeCounters.FirstDeath);
        }

        // A strike at the Anvil, counted and saved. True when it is the install's first: first_basma is written, once.
        public bool CountAnvilAttempt(bool success)
        {
            Counters.CountAnvilAttempt(success);
            return Count(LifetimeCounters.FirstBasma);
        }

        // key: the count, or null for an unknown one (the column stays, as a relic_id with no relic).
        public static TelemetryFields AddCount(TelemetryFields fields, string key, long? value)
        {
            if (fields == null)
                throw new ArgumentNullException(nameof(fields));
            return value.HasValue ? fields.Add(key, value.Value) : fields.Add(key, (string)null);
        }

        private bool Count(string first)
        {
            bool due = Kept && Counters.TakeFirst(first);
            Save();
            return due;
        }

        private void Save()
        {
            if (_save == null)
                return;
            try
            {
                _save(Counters);
                LastPersistError = null;
            }
            catch (IOException exception)
            {
                LastPersistError = exception.GetType().Name + ": " + exception.Message;
            }
            catch (UnauthorizedAccessException exception)
            {
                LastPersistError = exception.GetType().Name + ": " + exception.Message;
            }
        }
    }
}
