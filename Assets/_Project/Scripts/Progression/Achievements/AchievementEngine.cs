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

        public AchievementEvent(string kind, string runId, long sequence, long gameMs, string heroId = null, string floorId = null,
            string subject = null, string target = null, string group = null, long value = 0, string[] tags = null)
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

        private readonly AchievementDefinition[] _definitions;
        private readonly HashSet<string> _granted = new HashSet<string>(StringComparer.Ordinal);
        // Granted ids the achievements page has shown; a granted id not here is new.
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, Counter> _counters = new Dictionary<string, Counter>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> _lastSequence = new Dictionary<string, long>(StringComparer.Ordinal);
        // A section the engine could not read (a newer build's): never written over, so Save gives nothing.
        private readonly bool _unreadable;
        private string _run;
        // The current run was joined on its way (AchievementEvents.RunResumed): what it did before is not known, so a check that
        // forbids something over the whole run cannot be judged in it.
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
            _definitions = list.ToArray();
            if (saved != null)
            {
                _unreadable = !saved.IsReadable;
                saved.Restore(_granted, RestoreLifetime, _seen);
            }
        }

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

        // Feeds one event; returns the achievements it granted (usually none). A late event is dropped: one whose run already
        // had this sequence number or a later one, or one of a run the engine has left (a new run's first event closes the
        // last run; reopening it would wipe the current run's counters).
        public List<string> Feed(in AchievementEvent e)
        {
            var newly = new List<string>();
            if (_lastSequence.TryGetValue(e.RunId, out long last) && (e.Sequence <= last || e.RunId != _run))
                return newly;
            _lastSequence[e.RunId] = e.Sequence;
            if (_run != e.RunId)
            {
                // A new run: the last run's run, floor and group counters go (lifetime ones stay).
                DropRunCounters();
                _run = e.RunId;
                _fromTheMiddle = e.Kind == AchievementEvents.RunResumed;
            }
            if (e.Kind == AchievementEvents.FloorEntered)
                DropScope(CounterScope.Floor);

            foreach (AchievementDefinition d in _definitions)
            {
                if (d.HeroId != null && d.HeroId != e.HeroId)
                    continue;
                foreach (CounterSpec spec in d.Counters)
                {
                    // A group counter counts only events of a group (task 38): with no cast or eruption named, "in one" cannot
                    // be told, and pooling every such event of the run would make "in one cast" mean "in one run".
                    if (spec.Filter.Matches(e) && (spec.Scope != CounterScope.Group || !string.IsNullOrEmpty(e.Group)))
                        Add(Key(d, spec, e), spec, e);
                }
            }
            foreach (AchievementDefinition d in _definitions)
            {
                if (_granted.Contains(d.Id) || (d.HeroId != null && d.HeroId != e.HeroId) || !d.Trigger.Matches(e))
                    continue;
                if (Array.Exists(d.Prerequisites, p => !_granted.Contains(p)))
                    continue;
                bool all = true;
                foreach (Check check in d.Checks)
                {
                    CounterSpec spec = Array.Find(d.Counters, c => c.Name == check.Counter);
                    bool forbidsInRun = check.Comparison != Comparison.AtLeast && spec.Scope == CounterScope.Run;
                    if ((_fromTheMiddle && forbidsInRun) || !check.Holds(Read(Key(d, spec, e), spec, e)))
                    {
                        all = false;
                        break;
                    }
                }
                if (all && _granted.Add(d.Id))
                    newly.Add(d.Id);
            }
            return newly;
        }

        // What to save: the granted ids and the lifetime counters (run counters die with the run). Null when the engine was
        // given a section it could not read: the profile keeps that section's text as it was (docs/76 section 5).
        public AchievementSave Save()
        {
            if (_unreadable)
                return null;
            var lifetime = new List<AchievementSave.LifetimeEntry>();
            foreach (KeyValuePair<string, Counter> kv in _counters)
            {
                if (kv.Key.StartsWith("L|", StringComparison.Ordinal))
                    lifetime.Add(new AchievementSave.LifetimeEntry { key = kv.Key, value = kv.Value.Value });
            }
            lifetime.Sort((a, b) => string.CompareOrdinal(a.key, b.key));
            var granted = new List<string>(_granted);
            granted.Sort(StringComparer.Ordinal);
            var seen = new List<string>(_seen);
            seen.Sort(StringComparer.Ordinal);
            return new AchievementSave
            {
                version = AchievementSave.CurrentVersion, granted = granted.ToArray(), lifetime = lifetime.ToArray(), seen = seen.ToArray()
            };
        }

        private void RestoreLifetime(string key, long value) => _counters[key] = new Counter { Value = value };

        private static string Key(AchievementDefinition d, CounterSpec spec, in AchievementEvent e)
        {
            switch (spec.Scope)
            {
                case CounterScope.Lifetime:
                    return "L|" + d.Id + "|" + spec.Name;
                case CounterScope.Run:
                    return "R|" + d.Id + "|" + spec.Name;
                case CounterScope.Floor:
                    return "F|" + d.Id + "|" + spec.Name + "|" + e.FloorId;
                default:
                    return "G|" + d.Id + "|" + spec.Name + "|" + e.Group;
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

        private void DropScope(CounterScope scope)
        {
            string prefix = scope == CounterScope.Floor ? "F|" : "G|";
            var drop = new List<string>();
            foreach (string key in _counters.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal))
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
        // A run joined on its way: what it did before is not in what was read (AchievementTelemetry.Reader).
        public const string RunResumed = "run_resumed";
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
