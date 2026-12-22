using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Achievements
{
    // docs/76 (task 28): the achievements' pure engine. Plain events in (docs/44 section 7.1's contract, cut to what the
    // game has); counters fed by them, kept per run, per floor, per group (a cast, a proc chain) or for the profile's
    // lifetime, optionally over a sliding window of game time; conditions as data; each achievement granted once.
    // Repetition never counts twice: an event is known by its run and its sequence number, and one already seen (or older
    // than the run's last, or of a run the engine has left) is dropped, never applied late. No reward here gives fighting
    // power (docs/44 section 4.7); the engine only names what was earned.

    // One gameplay event. Sequence is the event's number within its run (strictly rising as the game makes them).
    public readonly struct AchievementEvent
    {
        public readonly string Kind;
        public readonly string RunId;
        public readonly long Sequence;
        public readonly long GameMs;
        public readonly string HeroId;
        public readonly string FloorId;
        // What the event is about: an archetype, an ability, a weapon, a hazard, a boss.
        public readonly string Subject;
        // An instance: the enemy struck, the object touched.
        public readonly string Target;
        // What binds events: an ability's cast, a proc chain's root, an eruption.
        public readonly string Group;
        public readonly long Value;
        public readonly string[] Tags;
        // The run's beginning was not read (a resumed part alone): its run counters hold less than the run did.
        public readonly bool PartialRun;

        public AchievementEvent(string kind, string runId, long sequence, long gameMs, string heroId = null, string floorId = null,
            string subject = null, string target = null, string group = null, long value = 0, string[] tags = null, bool partialRun = false)
        {
            Kind = kind ?? throw new ArgumentNullException(nameof(kind));
            RunId = runId ?? throw new ArgumentNullException(nameof(runId));
            Sequence = sequence;
            GameMs = gameMs;
            HeroId = heroId;
            FloorId = floorId;
            Subject = subject;
            Target = target;
            Group = group;
            Value = value;
            Tags = tags ?? Array.Empty<string>();
            PartialRun = partialRun;
        }

        public bool HasTag(string tag) => Array.IndexOf(Tags, tag) >= 0;
    }

    public enum CounterScope
    {
        Run = 0,
        Floor = 1,
        Group = 2,
        Lifetime = 3
    }

    public enum Aggregation
    {
        // Events that matched.
        Count = 0,
        // Their values summed.
        Sum = 1,
        // Distinct targets.
        Distinct = 2,
        // The largest value.
        Max = 3
    }

    public enum Comparison
    {
        AtLeast = 0,
        AtMost = 1,
        Exactly = 2
    }

    // Which events a counter or a trigger takes: a kind, optionally a subject, tags all required and tags all excluded.
    public sealed class EventFilter
    {
        public string Kind;
        public string Subject;
        public string[] AllTags = Array.Empty<string>();
        public string[] NoTags = Array.Empty<string>();

        public bool Matches(in AchievementEvent e)
        {
            if (e.Kind != Kind || (Subject != null && e.Subject != Subject))
                return false;
            foreach (string tag in AllTags)
            {
                if (!e.HasTag(tag))
                    return false;
            }
            foreach (string tag in NoTags)
            {
                if (e.HasTag(tag))
                    return false;
            }
            return true;
        }
    }

    public sealed class CounterSpec
    {
        public string Name;
        public EventFilter Filter;
        public CounterScope Scope;
        public Aggregation Aggregation;
        // A sliding window of game time (0: none): only the events of the last WindowMs count. Only on a Count (a window
        // sums what it holds, so a windowed Distinct would count hits and a windowed Max would add values up), and never on
        // a lifetime counter: the engine refuses both.
        public long WindowMs;
    }

    public sealed class Check
    {
        public string Counter;
        public Comparison Comparison;
        public long Threshold;

        public bool Holds(long value) =>
            Comparison == Comparison.AtLeast ? value >= Threshold : Comparison == Comparison.AtMost ? value <= Threshold : value == Threshold;
    }

    // docs/44's difficulty letter (E, M, H, S) of an achievement, for the achievements page. Unset is no tier given.
    public enum AchievementTier
    {
        Unset = 0,
        Easy,
        Medium,
        Hard,
        Secret
    }

    // An achievement as data: when its trigger event comes (for its hero, or any), every check on its counters - read in
    // the trigger's own run, floor and group - must hold; then it is granted, once.
    public sealed class AchievementDefinition
    {
        public string Id;
        // Null: any hero.
        public string HeroId;
        public bool Hidden;
        public AchievementTier Tier;
        public EventFilter Trigger;
        public CounterSpec[] Counters = Array.Empty<CounterSpec>();
        public Check[] Checks = Array.Empty<Check>();
        // Achievements that must be granted first.
        public string[] Prerequisites = Array.Empty<string>();
    }

    public sealed class AchievementEngine
    {
        private sealed class Counter
        {
            public long Value;
            public HashSet<string> Distinct;
            public Queue<(long at, long value)> Window;
        }

        // A definition with what the live feed would otherwise work out again at every event: each counter's key (whole for a
        // run or lifetime counter, its start for a floor or group one) and the counter each check reads.
        private sealed class Entry
        {
            public AchievementDefinition Definition;
            public string[] Keys;
            public int[] CheckCounters;
            // The first at-least check (TryProgress), -1 for none.
            public int Progress = -1;
            // A check that forbids something over the whole run ("no chest"): not judged on a run read from its middle.
            public bool ForbidsInRun;
        }

        private static readonly List<string> NothingNew = new List<string>();

        private readonly Entry[] _entries;
        private readonly Dictionary<string, Entry> _byId = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly HashSet<string> _granted = new HashSet<string>(StringComparer.Ordinal);
        // Granted ids the achievements page has shown; a granted id not here is new.
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);
        // Each id's best in one run (TryProgress), and the number of the run that granted it.
        private readonly Dictionary<string, long> _bests = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> _grantRuns = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, Counter> _counters = new Dictionary<string, Counter>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> _lastSequence = new Dictionary<string, long>(StringComparer.Ordinal);
        // A section the engine could not read (a newer build's): never written over, so Save gives nothing.
        private readonly bool _unreadable;
        private string _run;
        // The last run this engine or the one it was saved from counted: a run resumed after a kill is the same run.
        private string _lastRun;
        // The run counters as they stood at the last run's last gate (KeepRun), for a climb resumed there (docs/75).
        private readonly Dictionary<string, long> _kept = new Dictionary<string, long>(StringComparer.Ordinal);
        // This run was resumed without them: what it did before is not known.
        private bool _fromTheMiddle;

        public AchievementEngine(IEnumerable<AchievementDefinition> definitions, AchievementSave saved = null)
        {
            if (definitions == null)
                throw new ArgumentNullException(nameof(definitions));
            var list = new List<AchievementDefinition>(definitions);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (AchievementDefinition d in list)
            {
                if (string.IsNullOrEmpty(d.Id) || !ids.Add(d.Id))
                    throw new ArgumentException("Each achievement needs an id of its own: " + d.Id, nameof(definitions));
                if (d.Trigger == null)
                    throw new ArgumentException(d.Id + " has no trigger.", nameof(definitions));
                foreach (CounterSpec spec in d.Counters)
                {
                    if (spec.WindowMs > 0 && spec.Aggregation != Aggregation.Count)
                        throw new ArgumentException($"{d.Id}: a window only reads a Count, not {spec.Aggregation} ({spec.Name}).", nameof(definitions));
                    // The save keeps a lifetime counter as one number (docs/76 section 1): a set of targets or a window's
                    // queue would be dropped at the first reload, so neither is taken.
                    if (spec.Scope == CounterScope.Lifetime && (spec.Aggregation == Aggregation.Distinct || spec.WindowMs > 0))
                        throw new ArgumentException($"{d.Id}: a lifetime counter is a count, a sum or a max, with no window ({spec.Name}).", nameof(definitions));
                }
                foreach (Check check in d.Checks)
                {
                    if (Array.Find(d.Counters, c => c.Name == check.Counter) == null)
                        throw new ArgumentException($"{d.Id} checks a counter it does not have: {check.Counter}", nameof(definitions));
                }
            }
            _entries = new Entry[list.Count];
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i] = Compile(list[i]);
                _byId.Add(list[i].Id, _entries[i]);
            }
            if (saved != null)
            {
                _unreadable = !saved.IsReadable;
                saved.Restore(_granted, RestoreLifetime, _seen, _bests, _grantRuns, _kept);
                if (saved.IsReadable)
                {
                    RunNumber = Math.Max(0, saved.runs);
                    _lastRun = string.IsNullOrEmpty(saved.lastRun) ? null : saved.lastRun;
                }
            }
        }

        private static Entry Compile(AchievementDefinition d)
        {
            var entry = new Entry { Definition = d, Keys = new string[d.Counters.Length], CheckCounters = new int[d.Checks.Length] };
            for (int i = 0; i < d.Counters.Length; i++)
                entry.Keys[i] = KeyStart(d, d.Counters[i]);
            for (int i = 0; i < d.Checks.Length; i++)
            {
                string name = d.Checks[i].Counter;
                entry.CheckCounters[i] = Array.FindIndex(d.Counters, c => c.Name == name);
                if (entry.Progress < 0 && d.Checks[i].Comparison == Comparison.AtLeast)
                    entry.Progress = i;
                entry.ForbidsInRun |= d.Checks[i].Comparison != Comparison.AtLeast && d.Counters[entry.CheckCounters[i]].Scope == CounterScope.Run;
            }
            return entry;
        }

        // Runs counted so far, the current one included (0 before the first event).
        public long RunNumber { get; private set; }

        public IReadOnlyCollection<string> Granted => _granted;

        public bool IsGranted(string id) => _granted.Contains(id);

        // The achievements page showed a granted id: it is no longer new. An id not granted is not marked (it would be
        // "seen" before it was earned).
        public void MarkSeen(string id)
        {
            if (id != null && _granted.Contains(id))
                _seen.Add(id);
        }

        // Granted and not yet shown on the achievements page.
        public bool IsNew(string id) => id != null && _granted.Contains(id) && !_seen.Contains(id);

        // The run (1 for the first counted) that granted an id; 0 for one not granted, or granted before runs were counted.
        public long GrantedInRun(string id) => id != null && _grantRuns.TryGetValue(id, out long run) ? run : 0;

        // How far an achievement has come: its first at-least check's threshold, and the best its counter has read in any one
        // run while every check that forbids something still held (twenty sword kills after a cast are not progress to
        // "twenty before any cast"). False for an achievement with no such check, or an id not in the catalogue.
        public bool TryProgress(string id, out long value, out long threshold)
        {
            value = 0;
            threshold = 0;
            if (id == null || !_byId.TryGetValue(id, out Entry entry) || entry.Progress < 0)
                return false;
            threshold = entry.Definition.Checks[entry.Progress].Threshold;
            _bests.TryGetValue(id, out value);
            return true;
        }

        // Whether an achievement this hero can still earn reads events of this kind (its trigger or a counter): a live source
        // asks before it makes the events that come by the hundred.
        public bool Wants(string kind, string heroId)
        {
            foreach (Entry entry in _entries)
            {
                AchievementDefinition d = entry.Definition;
                if (_granted.Contains(d.Id) || (d.HeroId != null && d.HeroId != heroId))
                    continue;
                if (d.Trigger.Kind == kind)
                    return true;
                foreach (CounterSpec spec in d.Counters)
                {
                    if (spec.Filter.Kind == kind)
                        return true;
                }
            }
            return false;
        }

        // Feeds one event; returns the achievements it granted (usually none; that empty list is
        // shared, so the caller reads it and does not keep or change it). A late event is dropped: one whose run already
        // had this sequence number or a later one, or one of a run the engine has left (a new run's first event closes the
        // last run; reopening it would wipe the current run's counters).
        public List<string> Feed(in AchievementEvent e)
        {
            if (_lastSequence.TryGetValue(e.RunId, out long last) && (e.Sequence <= last || e.RunId != _run))
                return NothingNew;
            _lastSequence[e.RunId] = e.Sequence;
            if (_run != e.RunId)
            {
                Begin(e.RunId);
                _kept.Clear();
            }
            if (e.Kind == AchievementEvents.FloorEntered)
                DropFloorCounters();

            foreach (Entry entry in _entries)
            {
                AchievementDefinition d = entry.Definition;
                if (d.HeroId != null && d.HeroId != e.HeroId)
                    continue;
                bool granted = _granted.Contains(d.Id);
                bool counted = false;
                // Part of the run was not seen (its counters only miss events): "at least" holds if it holds here, but "none" or
                // "exactly" over the whole run cannot be told, so it is neither granted nor any progress.
                bool untold = entry.ForbidsInRun && (_fromTheMiddle || e.PartialRun);
                for (int i = 0; i < d.Counters.Length; i++)
                {
                    CounterSpec spec = d.Counters[i];
                    // Nothing reads a granted achievement's counters again; its lifetime ones are kept true for the save.
                    if (granted && spec.Scope != CounterScope.Lifetime)
                        continue;
                    // A group counter counts only events of a group (task 38): with no cast or eruption named, "in one" cannot
                    // be told, and pooling every such event of the run would make "in one cast" mean "in one run".
                    if (spec.Filter.Matches(e) && (spec.Scope != CounterScope.Group || !string.IsNullOrEmpty(e.Group)))
                    {
                        Add(Key(entry, i, e), spec, e);
                        counted = true;
                    }
                }
                if (counted && !granted && !untold)
                    KeepBest(entry, e);
            }
            List<string> newly = null;
            foreach (Entry entry in _entries)
            {
                AchievementDefinition d = entry.Definition;
                if (_granted.Contains(d.Id) || (d.HeroId != null && d.HeroId != e.HeroId) || !d.Trigger.Matches(e))
                    continue;
                bool all = !entry.ForbidsInRun || !(_fromTheMiddle || e.PartialRun);
                foreach (string prerequisite in d.Prerequisites)
                    all &= _granted.Contains(prerequisite);
                for (int i = 0; all && i < d.Checks.Length; i++)
                    all = Holds(entry, i, e);
                if (!all || !_granted.Add(d.Id))
                    continue;
                _grantRuns[d.Id] = RunNumber;
                (newly ??= new List<string>()).Add(d.Id);
            }
            return newly ?? NothingNew;
        }

        // A new run: the last run's run, floor and group counters go (lifetime ones stay).
        private void Begin(string runId)
        {
            DropRunCounters();
            _run = runId;
            _fromTheMiddle = false;
            if (string.Equals(_lastRun, runId, StringComparison.Ordinal))
                return;
            _lastRun = runId;
            RunNumber++;
        }

        // Beside the run counters in _kept: the floor below the gate they were kept at, and that the run was itself joined on its
        // way. No counter's key looks like them (Key starts with its scope).
        private const string KeptFloor = "floor", KeptPart = "part";

        // The run stands at a gate a climb can be resumed from (docs/75), floor the one below it: its run counters are kept as
        // they are now, for the save. A set of targets and a window are more than a number and are not kept; both only ever ask
        // for "at least", so a resumed run counts them again from nothing and grants nothing it should not.
        public void KeepRun(int floor)
        {
            _kept.Clear();
            foreach (KeyValuePair<string, Counter> kv in _counters)
            {
                if (kv.Key.StartsWith("R|", StringComparison.Ordinal) && kv.Value.Distinct == null && kv.Value.Window == null)
                    _kept.Add(kv.Key, kv.Value.Value);
            }
            _kept[KeptFloor] = floor;
            if (_fromTheMiddle)
                _kept[KeptPart] = 1;
        }

        // Before a resumed climb's first event: its run goes on at floor from the counters that gate kept. known false: what the
        // run did before is not all told (the climb began before the achievements were on), so nothing that forbids something
        // over the whole run is granted in it ("no chest opened" cannot be told from its second half). The counters of another
        // gate are none: the checkpoint is a file of its own, and either can be a gate behind the other.
        public void ResumeRun(string runId, int floor, out bool known)
        {
            if (string.IsNullOrEmpty(runId))
                throw new ArgumentException("A resumed run needs its id.", nameof(runId));
            bool here = string.Equals(_lastRun, runId, StringComparison.Ordinal) && _kept.TryGetValue(KeptFloor, out long keptAt) && keptAt == floor;
            known = here && !_kept.ContainsKey(KeptPart);
            Begin(runId);
            _fromTheMiddle = !known;
            if (!here)
                _kept.Clear();
            foreach (KeyValuePair<string, long> kv in _kept)
            {
                if (kv.Key != KeptFloor && kv.Key != KeptPart)
                    _counters[kv.Key] = new Counter { Value = kv.Value };
            }
        }

        private bool Holds(Entry entry, int check, in AchievementEvent e) =>
            entry.Definition.Checks[check].Holds(ReadCheck(entry, check, e));

        private long ReadCheck(Entry entry, int check, in AchievementEvent e)
        {
            int counter = entry.CheckCounters[check];
            return Read(Key(entry, counter, e), entry.Definition.Counters[counter], e);
        }

        private void KeepBest(Entry entry, in AchievementEvent e)
        {
            if (entry.Progress < 0)
                return;
            Check[] checks = entry.Definition.Checks;
            for (int i = 0; i < checks.Length; i++)
            {
                if (checks[i].Comparison != Comparison.AtLeast && !Holds(entry, i, e))
                    return;
            }
            long value = ReadCheck(entry, entry.Progress, e);
            if (value > 0 && (!_bests.TryGetValue(entry.Definition.Id, out long best) || value > best))
                _bests[entry.Definition.Id] = value;
        }

        // What to save: the granted ids and the lifetime counters (run counters die with the run). Null when the engine was
        // given a section it could not read: the profile keeps that section's text as it was (docs/76 section 5).
        public AchievementSave Save()
        {
            if (_unreadable)
                return null;
            var lifetime = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, Counter> kv in _counters)
            {
                if (kv.Key.StartsWith("L|", StringComparison.Ordinal))
                    lifetime.Add(kv.Key, kv.Value.Value);
            }
            var granted = new List<string>(_granted);
            granted.Sort(StringComparer.Ordinal);
            var seen = new List<string>(_seen);
            seen.Sort(StringComparer.Ordinal);
            return new AchievementSave
            {
                version = AchievementSave.CurrentVersion, granted = granted.ToArray(), lifetime = Entries(lifetime), seen = seen.ToArray(),
                bests = Entries(_bests), grantRuns = Entries(_grantRuns), kept = Entries(_kept), runs = RunNumber, lastRun = _lastRun ?? ""
            };
        }

        private static AchievementSave.LifetimeEntry[] Entries(Dictionary<string, long> values)
        {
            var entries = new List<AchievementSave.LifetimeEntry>(values.Count);
            foreach (KeyValuePair<string, long> kv in values)
                entries.Add(new AchievementSave.LifetimeEntry { key = kv.Key, value = kv.Value });
            entries.Sort((a, b) => string.CompareOrdinal(a.key, b.key));
            return entries.ToArray();
        }

        private void RestoreLifetime(string key, long value) => _counters[key] = new Counter { Value = value };

        private static string KeyStart(AchievementDefinition d, CounterSpec spec)
        {
            switch (spec.Scope)
            {
                case CounterScope.Lifetime:
                    return "L|" + d.Id + "|" + spec.Name;
                case CounterScope.Run:
                    return "R|" + d.Id + "|" + spec.Name;
                case CounterScope.Floor:
                    return "F|" + d.Id + "|" + spec.Name + "|";
                default:
                    return "G|" + d.Id + "|" + spec.Name + "|";
            }
        }

        private static string Key(Entry entry, int counter, in AchievementEvent e)
        {
            switch (entry.Definition.Counters[counter].Scope)
            {
                case CounterScope.Floor:
                    return entry.Keys[counter] + e.FloorId;
                case CounterScope.Group:
                    return entry.Keys[counter] + e.Group;
                default:
                    return entry.Keys[counter];
            }
        }

        private void Add(string key, CounterSpec spec, in AchievementEvent e)
        {
            if (!_counters.TryGetValue(key, out Counter c))
            {
                c = new Counter();
                if (spec.Aggregation == Aggregation.Distinct)
                    c.Distinct = new HashSet<string>(StringComparer.Ordinal);
                if (spec.WindowMs > 0)
                    c.Window = new Queue<(long, long)>();
                _counters[key] = c;
            }
            long amount = spec.Aggregation == Aggregation.Count ? 1 : e.Value;
            if (c.Window != null)
            {
                c.Window.Enqueue((e.GameMs, amount));
                return;
            }
            switch (spec.Aggregation)
            {
                case Aggregation.Distinct:
                    if (e.Target != null)
                        c.Distinct.Add(e.Target);
                    c.Value = c.Distinct.Count;
                    break;
                case Aggregation.Max:
                    c.Value = Math.Max(c.Value, e.Value);
                    break;
                default:
                    c.Value += amount;
                    break;
            }
        }

        private long Read(string key, CounterSpec spec, in AchievementEvent e)
        {
            if (!_counters.TryGetValue(key, out Counter c))
                return 0;
            if (c.Window == null)
                return c.Value;
            // Game time, so a paused device does not run a window out (docs/44 section 7.3).
            while (c.Window.Count > 0 && c.Window.Peek().at < e.GameMs - spec.WindowMs)
                c.Window.Dequeue();
            long sum = 0;
            foreach ((long _, long value) in c.Window)
                sum += value;
            return sum;
        }

        private void DropRunCounters()
        {
            var drop = new List<string>();
            foreach (string key in _counters.Keys)
            {
                if (!key.StartsWith("L|", StringComparison.Ordinal))
                    drop.Add(key);
            }
            foreach (string key in drop)
                _counters.Remove(key);
        }

        private void DropFloorCounters()
        {
            var drop = new List<string>();
            foreach (string key in _counters.Keys)
            {
                if (key.StartsWith("F|", StringComparison.Ordinal))
                    drop.Add(key);
            }
            foreach (string key in drop)
                _counters.Remove(key);
        }
    }

    // The engine's event kinds: docs/44 section 7.1's names, kept to what the game can emit (docs/76 section 3).
    public static class AchievementEvents
    {
        public const string RunStarted = "run_started";
        public const string FloorEntered = "floor_entered";
        public const string FloorCompleted = "floor_completed";
        public const string EnemyKilled = "enemy_killed";
        public const string EnemyHit = "enemy_hit";
        public const string AbilityCast = "ability_cast";
        public const string PlayerDamaged = "player_damaged";
        public const string DamageMitigated = "damage_mitigated";
        public const string StatusApplied = "status_applied";
        public const string HazardResolved = "hazard_resolved";
        public const string AltarTaken = "altar_taken";
        public const string ForgeUsed = "forge_used";
        public const string ChestOpened = "chest_opened";
        public const string WeaponEvolved = "weapon_evolved";
        public const string BossKilled = "boss_killed";
        public const string ExtractCompleted = "extract_completed";
        public const string RunEnded = "run_ended";
        public const string Survived = "survived";
    }
}
