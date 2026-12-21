using System;
using System.Collections.Generic;

namespace Cryptforge.Core
{
    // What a new player's guidance has shown and what the player has learned (development/first-run.txt; FirstRunStore keeps
    // it beside the profile, so the profile's own version stays as it is). A key is written once: a hint shown is never shown
    // again, and one learned before it was ever needed is never shown at all.
    public sealed class FirstRunRecord
    {
        public const int CurrentVersion = 1;
        // The hints' keys: how to walk, the stamina bar, skill 1 (one key for each hero's, SkillKey) and the first result's
        // pointer.
        public const string Move = "move";
        public const string Stamina = "stamina";
        public const string AfterRun = "after_run";
        private const string SkillPrefix = "skill:";

        private readonly List<string> _shown = new List<string>();
        private readonly List<string> _learned = new List<string>();

        // Only a player whose profile began under the guidance is guided; a profile older than it (or a record that could not
        // be read) is a returning player's, who is told nothing.
        public bool NewPlayer { get; }
        // The development file's text this record was begun for (DevelopmentStart.FirstRunReplay); null for a real player's.
        public string Replay { get; }
        public long Revision { get; internal set; }
        public int RunsBegun { get; private set; }
        public IReadOnlyList<string> Shown => _shown;
        public IReadOnlyList<string> Learned => _learned;

        // A hint shown or learned for the first time, for the store and the telemetry.
        public event Action<FirstRunMark> Marked;

        public FirstRunRecord(bool newPlayer, string replay = null)
        {
            NewPlayer = newPlayer;
            Replay = replay;
        }

        public static FirstRunRecord Restore(bool newPlayer, string replay, long revision, int runsBegun,
            IReadOnlyList<string> shown, IReadOnlyList<string> learned)
        {
            var record = new FirstRunRecord(newPlayer, replay)
            {
                Revision = Math.Max(0, revision),
                RunsBegun = Math.Max(0, runsBegun)
            };
            AddEach(record._shown, shown);
            AddEach(record._learned, learned);
            return record;
        }

        public static string SkillKey(string abilityId) => SkillPrefix + abilityId;

        // The ability a skill hint's key names; null for every other hint.
        public static string AbilityOf(string key) =>
            key != null && key.StartsWith(SkillPrefix, StringComparison.Ordinal) ? key.Substring(SkillPrefix.Length) : null;

        // The very first launch has one map and one hero open, so its choice has nothing to choose: the run starts at once.
        // Every later run opens on the choice again.
        public bool SkipsMapChoice => NewPlayer && RunsBegun == 0;

        public void BeginRun() => RunsBegun++;

        public bool IsShown(string key) => _shown.Contains(key);
        public bool IsLearned(string key) => _learned.Contains(key);
        // Whether the hint may still be shown to this player.
        public bool IsOwed(string key) => NewPlayer && !IsShown(key) && !IsLearned(key);

        // step: which step the first result's pointer named (FirstRunStep's id); null for the run's own hints.
        public void MarkShown(string key, string step = null) => Mark(_shown, key, false, step);
        public void MarkLearned(string key, string step = null) => Mark(_learned, key, true, step);

        private void Mark(List<string> list, string key, bool learned, string step)
        {
            if (string.IsNullOrEmpty(key))
                throw new ArgumentException("A hint's key is required.", nameof(key));
            if (!NewPlayer || list.Contains(key))
                return;
            list.Add(key);
            Marked?.Invoke(new FirstRunMark(key, learned, IsShown(key), step));
        }

        private static void AddEach(List<string> to, IReadOnlyList<string> keys)
        {
            for (int i = 0; keys != null && i < keys.Count; i++)
                if (!string.IsNullOrEmpty(keys[i]) && !to.Contains(keys[i]))
                    to.Add(keys[i]);
        }
    }

    // One line of the record as it is written.
    public readonly struct FirstRunMark
    {
        public readonly string Key;
        public readonly bool Learned;
        // On a hint learned: whether it had been shown, or the player found it alone.
        public readonly bool WasShown;
        public readonly string Step;

        public FirstRunMark(string key, bool learned, bool wasShown, string step)
        {
            Key = key;
            Learned = learned;
            WasShown = wasShown;
            Step = step;
        }
    }
}
