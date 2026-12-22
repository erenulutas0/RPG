using System;
using System.Collections.Generic;
using System.Globalization;
using Cryptforge.Monetisation;
using Cryptforge.Progression.Achievements;

namespace Cryptforge.Save
{
    // achievements.json beside the profile: the achievements' section (AchievementSave) in a file of its own while they
    // stand behind development/achievements.txt, so the profile's version stays as it is (docs/76 section 5). It is written
    // as the other small saves are (SmallSaveFile: a temp file, a backup, the copy with the highest revision loaded; sealed
    // by SaveCheck). Neither the profile nor its store knows it: without the file, or with one that cannot be read, nothing
    // has been earned yet.
    // A copy written by a newer build is never read or written over (IsReadOnly): what is earned meanwhile lives for the
    // session. A save that could not land is held in memory for its folder until one does (as ArenaSaveStore's), because
    // every run loads the scene, and the section, anew.
    public sealed class AchievementStore
    {
        public const string FileName = "achievements.json";

        private static string _unsavedDirectory;
        private static string _unsavedText;

        private readonly SmallSaveFile _file;
        private readonly List<string> _problems = new List<string>();
        private long _revision;
        private bool _readOnlyNoted;

        public string Directory => _file.Directory;
        // Why copies were skipped during the last load, and that a save wrote nothing while the store is read only, for the
        // caller to log.
        public IReadOnlyList<string> Problems => _problems;
        // A newer build's section stands among the copies: Save writes nothing this session.
        public bool IsReadOnly { get; private set; }

        public static bool HoldsUnsaved(string directory) =>
            _unsavedText != null && string.Equals(_unsavedDirectory, directory, StringComparison.Ordinal);

        public AchievementStore(string directory)
        {
            _file = new SmallSaveFile(directory, FileName);
        }

        // The newest readable section, an empty one when there is none; the session's unsaved one comes before either.
        public AchievementSave Load()
        {
            _problems.Clear();
            IsReadOnly = false;
            _revision = 0;
            AchievementSave best = null;
            foreach (KeyValuePair<string, string> copy in _file.ReadCopies(_problems))
            {
                if (!SaveCheck.Holds(copy.Value))
                {
                    _problems.Add(copy.Key + " fails its check (changed on the disk) and is not read.");
                    continue;
                }
                AchievementSave save = Read(copy.Value, out long revision);
                if (save == null)
                {
                    _problems.Add(copy.Key + " is not a readable achievements file.");
                    continue;
                }
                if (save.version > AchievementSave.CurrentVersion)
                {
                    IsReadOnly = true;
                    _problems.Add(copy.Key + " was written by a newer build (version " + save.version.ToString(CultureInfo.InvariantCulture) +
                                  "; this build reads up to " + AchievementSave.CurrentVersion.ToString(CultureInfo.InvariantCulture) +
                                  "): it is kept as it is, and nothing is written this session.");
                    continue;
                }
                if (best == null || revision > _revision)
                {
                    best = save;
                    _revision = revision;
                }
            }
            if (IsReadOnly)
                best = null;
            if (HoldsUnsaved(Directory))
            {
                AchievementSave unsaved = Read(_unsavedText, out long revision);
                if (unsaved != null)
                {
                    best = unsaved;
                    _revision = Math.Max(_revision, revision);
                }
            }
            return best ?? new AchievementSave();
        }

        // Writes the section under the next revision. While the store is read only nothing is written: the section is held
        // in memory and the problems say so once. A write that fails holds it too, then throws IOException or
        // UnauthorizedAccessException.
        public void Save(AchievementSave save)
        {
            if (save == null)
                throw new ArgumentNullException(nameof(save));
            // Neither written nor held: the next scene's Load would hand a held one back.
            if (_file.IsErased)
                return;
            _revision++;
            string text = SaveCheck.Seal(Write(save, _revision));
            if (IsReadOnly)
            {
                Hold(text);
                if (!_readOnlyNoted)
                {
                    _readOnlyNoted = true;
                    _problems.Add("Nothing was written to " + FileName + ": a newer build's achievements stand in " + Directory +
                                  ", and this session's are kept in memory only.");
                }
                return;
            }
            try
            {
                _file.Write(text);
            }
            catch (Exception exception) when (exception is System.IO.IOException || exception is UnauthorizedAccessException)
            {
                Hold(text);
                throw;
            }
            if (HoldsUnsaved(Directory))
                ForgetUnsaved();
        }

        // Drops the unsaved section whatever its folder (a new launch, a test's new profile folder).
        public static void ForgetUnsaved()
        {
            _unsavedDirectory = null;
            _unsavedText = null;
        }

        // The section's fields under the names AchievementSave gives them, so JsonUtility would read the same text when the
        // section moves into the profile; revision is the file's own.
        internal static string Write(AchievementSave save, long revision) =>
            new FlatJson.Writer()
                .Field("version", save.version)
                .Field("revision", revision)
                .Field("granted", save.granted)
                .Field("lifetime", Pairs(save.lifetime))
                .Field("seen", save.seen)
                .Field("bests", Pairs(save.bests))
                .Field("grantRuns", Pairs(save.grantRuns))
                .Field("kept", Pairs(save.kept))
                .Field("runs", save.runs)
                .Field("lastRun", save.lastRun ?? "")
                .Finish();

        // Null for a text that is not one JSON object with a version of 1 or more. A newer version comes back with its
        // version, for the store to tell.
        internal static AchievementSave Read(string json, out long revision)
        {
            revision = 0;
            Dictionary<string, object> o = FlatJson.Read(json);
            int version = o == null ? 0 : FlatJson.Int(o, "version", 0);
            if (version < 1)
                return null;
            revision = FlatJson.Long(o, "revision", 0);
            return new AchievementSave
            {
                version = version,
                granted = FlatJson.Strings(o, "granted").ToArray(),
                lifetime = Entries(o, "lifetime"),
                seen = FlatJson.Strings(o, "seen").ToArray(),
                bests = Entries(o, "bests"),
                grantRuns = Entries(o, "grantRuns"),
                kept = Entries(o, "kept"),
                runs = FlatJson.Long(o, "runs", 0),
                lastRun = FlatJson.String(o, "lastRun") ?? ""
            };
        }

        private void Hold(string text)
        {
            _unsavedDirectory = Directory;
            _unsavedText = text;
        }

        private static List<KeyValuePair<string, long>> Pairs(AchievementSave.LifetimeEntry[] entries)
        {
            var pairs = new List<KeyValuePair<string, long>>();
            foreach (AchievementSave.LifetimeEntry entry in entries ?? new AchievementSave.LifetimeEntry[0])
            {
                if (entry != null && !string.IsNullOrEmpty(entry.key))
                    pairs.Add(new KeyValuePair<string, long>(entry.key, entry.value));
            }
            return pairs;
        }

        private static AchievementSave.LifetimeEntry[] Entries(Dictionary<string, object> o, string key)
        {
            var entries = new List<AchievementSave.LifetimeEntry>();
            if (o.TryGetValue(key, out object value) && value is List<object> list)
            {
                foreach (object item in list)
                {
                    if (item is Dictionary<string, object> pair && FlatJson.String(pair, "key") is string name && name.Length > 0)
                        entries.Add(new AchievementSave.LifetimeEntry { key = name, value = FlatJson.Long(pair, "value", 0) });
                }
            }
            return entries.ToArray();
        }
    }
}
