using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Achievements
{
    // docs/76 (task 28): the achievements' own versioned section of the profile, in JsonUtility's shapes (public fields,
    // arrays of plain objects, no dictionaries). Proposed, not wired: ProfileSaveData keeps its version; docs/76 section 5
    // shows where the section goes and its migration (an old profile reads as "nothing earned yet").
    [Serializable]
    public sealed class AchievementSave
    {
        public const int CurrentVersion = 1;

        [Serializable]
        public sealed class LifetimeEntry
        {
            public string key = "";
            public long value;
        }

        public int version = CurrentVersion;
        public string[] granted = new string[0];
        public LifetimeEntry[] lifetime = new LifetimeEntry[0];

        // A section from a newer build is not read (its achievements stay where they are; nothing is granted twice when
        // that build comes back); an older one is read as it is.
        public bool IsReadable => version >= 1 && version <= CurrentVersion;

        internal void Restore(HashSet<string> into, Action<string, long> lifetimeCounter)
        {
            if (!IsReadable)
                return;
            foreach (string id in granted ?? new string[0])
            {
                if (!string.IsNullOrEmpty(id))
                    into.Add(id);
            }
            if (lifetimeCounter == null)
                return;
            foreach (LifetimeEntry entry in lifetime ?? new LifetimeEntry[0])
            {
                if (entry != null && !string.IsNullOrEmpty(entry.key) && entry.value >= 0)
                    lifetimeCounter(entry.key, entry.value);
            }
        }
    }
}
