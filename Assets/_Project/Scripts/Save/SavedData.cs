using System;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Analytics;
using Cryptforge.Localisation;
using Cryptforge.Monetisation;
using Cryptforge.Sound;

namespace Cryptforge.Save
{
    // Everything the game keeps on the phone, in one list, and its deletion ("Delete my data", docs/59 section 9). The names
    // are the stores' own; SavedDataTests reads the sources and fails when a script writes a file or a PlayerPrefs key that is
    // not here. Deleted by name, never by a wildcard or a folder: the development switches and any file the game did not write
    // stay.
    public static class SavedData
    {
        // Under the profile folder, in the order they go. The profile is last, its own file the very last: an app killed on the
        // way finds a whole profile, and the player can ask again.
        public static readonly IReadOnlyList<string> Files = FileList();

        public static readonly IReadOnlyList<string> PreferenceKeys = new[]
        {
            LanguageCodes.PreferenceKey, SoundVolume.OnPreferenceKey, SoundVolume.VolumePreferenceKey
        };

        private static string[] FileList()
        {
            var files = new List<string>();
            Add(files, RunCheckpointStore.FileName);
            Add(files, AchievementStore.FileName);
            files.Add(TrialStore.UnreadableFileName);
            Add(files, TrialStore.FileName);
            Add(files, FirstRunStore.FileName);
            Add(files, ArenaSaveStore.FileName);
            Add(files, RewardLedgerStore.FileName);
            Add(files, EntitlementCache.FileName);
            for (int i = 0; i < FileTelemetryStore.DefaultMaxFiles; i++)
                files.Add(InTelemetry(FileTelemetryStore.FileNameAt(i)));
            Add(files, InTelemetry(LifetimeCountersStore.DevelopmentFileName));
            Add(files, InTelemetry(LifetimeCountersStore.ReleaseFileName));
            Add(files, InTelemetry(LifetimeCountersStore.LegacyFileName));
            files.Add(ProfileFiles.Unreadable);
            Add(files, ProfileFiles.Main);
            return files.ToArray();
        }

        private static void Add(List<string> files, string name)
        {
            files.Add(name + SmallSaveFile.TempSuffix);
            files.Add(name + SmallSaveFile.BackupSuffix);
            files.Add(name);
        }

        private static string InTelemetry(string name) => FileTelemetryStore.FolderName + "/" + name;

        // Deletes the files under directory; the names of those that are still there. The stores made before it write nothing
        // from here on (SaveFence), and the saves they held in memory for want of a disk are dropped, so nothing of the old
        // game comes back. The preferences are the caller's: they need Unity (DataEraser).
        public static List<string> Erase(string directory)
        {
            if (string.IsNullOrEmpty(directory))
                throw new ArgumentException("A directory is required.", nameof(directory));
            // Before the first file goes: a save between two deletions would write its file back.
            SaveFence.Raise(directory);
            SaveFence.Raise(Path.Combine(directory, FileTelemetryStore.FolderName));
            ArenaSaveStore.ForgetUnsaved();
            AchievementStore.ForgetUnsaved();
            TrialStore.ForgetUnsaved();

            var left = new List<string>();
            foreach (string name in Files)
            {
                string path = Path.Combine(directory, name);
                try
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch (IOException)
                {
                    left.Add(name);
                }
                catch (UnauthorizedAccessException)
                {
                    left.Add(name);
                }
            }
            return left;
        }
    }
}
