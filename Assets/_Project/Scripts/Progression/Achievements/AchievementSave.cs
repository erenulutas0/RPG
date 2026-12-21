using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Achievements
{
    // docs/76 (task 28): the achievements' own versioned section of the profile, in JsonUtility's shapes (public fields,
    // arrays of plain objects, no dictionaries). ProfileSaveData keeps its version until the owner says otherwise; behind
    // development/achievements.txt the section stands in a file of its own (Save/AchievementStore). docs/76 section 5 shows
    // where it goes in the profile and its migration (an old profile reads as "nothing earned yet").
    [Serializable]
    public sealed class AchievementSave
    {
        // 2: seen, the granted ids the achievements page has shown. A version 1 section has none, and reads as everything
        // granted already seen (nothing it earned shows as new again).
        // 3: bests, grantRuns, kept, runs and lastRun. An older section reads with none of them: nothing it granted is lost, its
        // grants carry no run number and its bests start at nothing.
        public const int CurrentVersion = 3;
        public const int SeenVersion = 2;
        public const int BestsVersion = 3;

        [Serializable]
        public sealed class LifetimeEntry
        {
            public string key = "";
            public long value;
        }

        public int version = CurrentVersion;
        public string[] granted = new string[0];
        public LifetimeEntry[] lifetime = new LifetimeEntry[0];
        public string[] seen = new string[0];
        // Per id: the best its first at-least check read in one run, and the number of the run that granted it.
        public LifetimeEntry[] bests = new LifetimeEntry[0];
        public LifetimeEntry[] grantRuns = new LifetimeEntry[0];
        // The last run's counters at its last gate, for a climb resumed there (AchievementEngine.KeepRun).
        public LifetimeEntry[] kept = new LifetimeEntry[0];
        // The runs counted, and the last one's id (a run resumed after a kill is not counted again).
        public long runs;
        public string lastRun = "";

        // A section from a newer build is not read (its achievements stay where they are; nothing is granted twice when
        // that build comes back); an older one is read as it is.
        public bool IsReadable => version >= 1 && version <= CurrentVersion;

        internal void Restore(HashSet<string> into, Action<string, long> lifetimeCounter, HashSet<string> seenInto = null,
            Dictionary<string, long> bestsInto = null, Dictionary<string, long> grantRunsInto = null,
            Dictionary<string, long> keptInto = null)
        {
            if (!IsReadable)
                return;
            foreach (string id in granted ?? new string[0])
            {
                if (!string.IsNullOrEmpty(id))
                    into.Add(id);
            }
            if (seenInto != null)
            {
                if (version < SeenVersion)
                {
                    seenInto.UnionWith(into);
                }
                else
                {
                    // Only a granted id can be seen.
                    foreach (string id in seen ?? new string[0])
                    {
                        if (!string.IsNullOrEmpty(id) && into.Contains(id))
                            seenInto.Add(id);
                    }
                }
            }
            if (version >= BestsVersion)
            {
                Read(bests, bestsInto, null);
                Read(grantRuns, grantRunsInto, into);
                Read(kept, keptInto, null);
            }
            if (lifetimeCounter == null)
                return;
            foreach (LifetimeEntry entry in lifetime ?? new LifetimeEntry[0])
            {
                if (entry != null && !string.IsNullOrEmpty(entry.key) && entry.value >= 0)
                    lifetimeCounter(entry.key, entry.value);
            }
        }

        // Whole, positive entries only; of an id written twice the larger. known: only the ids in it.
        private static void Read(LifetimeEntry[] entries, Dictionary<string, long> into, HashSet<string> known)
        {
            if (into == null)
                return;
            foreach (LifetimeEntry entry in entries ?? new LifetimeEntry[0])
            {
                if (entry == null || string.IsNullOrEmpty(entry.key) || entry.value <= 0 || (known != null && !known.Contains(entry.key)))
                    continue;
                if (!into.TryGetValue(entry.key, out long standing) || entry.value > standing)
                    into[entry.key] = entry.value;
            }
        }
    }
}
