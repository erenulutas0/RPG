using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Cryptforge.Monetisation;
using Cryptforge.Progression.Trials;

namespace Cryptforge.Save
{
    // trials.json beside the profile (docs/89): the trial of the day's stamps and the gold one still owes, in a file of their
    // own as the achievements are (AchievementStore), so the profile's version stays as it is. Written as the other small
    // saves (SmallSaveFile: a temp file, a backup, the copy with the highest revision loaded; sealed by SaveCheck).
    //
    // Load never throws. Where copies stood and none could be read, the main one is set aside (UnreadableFileName) and the
    // stamps begin again. A newer build's file is never read or written over (IsReadOnly): the trial is not offered then,
    // since what it has stamped is not known. A save that could not land is held in memory for its folder until one does,
    // because every run loads the scene, and the stamps, anew.
    public sealed class TrialStore
    {
        public const string FileName = "trials.json";
        public const string UnreadableFileName = "trials.unreadable.json";
        public const int CurrentVersion = 1;

        private static string _unsavedDirectory;
        private static string _unsavedText;

        private readonly SmallSaveFile _file;
        private readonly List<string> _problems = new List<string>();
        private long _revision;

        public string Directory => _file.Directory;
        // Why copies were skipped during the last load, for the caller to log.
        public IReadOnlyList<string> Problems => _problems;
        public bool IsReadOnly { get; private set; }

        public static bool HoldsUnsaved(string directory) =>
            _unsavedText != null && string.Equals(_unsavedDirectory, directory, StringComparison.Ordinal);

        public TrialStore(string directory)
        {
            _file = new SmallSaveFile(directory, FileName);
        }

        // The newest readable stamps, none when there is no file; the session's unsaved ones come before either.
        public TrialStamps Load()
        {
            _problems.Clear();
            IsReadOnly = false;
            _revision = 0;
            TrialStamps best = null;
            bool damaged = false;
            foreach (KeyValuePair<string, string> copy in _file.ReadCopies(_problems))
            {
                long revision = 0;
                int version = 0;
                TrialStamps read = SaveCheck.Holds(copy.Value) ? Read(copy.Value, out version, out revision) : null;
                if (read == null)
                {
                    damaged = true;
                    _problems.Add(copy.Key + " is damaged or was changed on the disk, and is not read.");
                    continue;
                }
                if (version > CurrentVersion)
                {
                    IsReadOnly = true;
                    _problems.Add(copy.Key + " was written by a newer build (version " + version.ToString(CultureInfo.InvariantCulture) +
                                  "): it is kept as it is, and no trial is offered this session.");
                    continue;
                }
                if (best == null || revision > _revision)
                {
                    best = read;
                    _revision = revision;
                }
            }
            if (IsReadOnly)
                return new TrialStamps();
            if (best == null && damaged)
                SetAside();
            if (HoldsUnsaved(Directory))
            {
                TrialStamps unsaved = Read(_unsavedText, out _, out long revision);
                if (unsaved != null)
                {
                    best = unsaved;
                    _revision = Math.Max(_revision, revision);
                }
            }
            return best ?? new TrialStamps();
        }

        // Writes the stamps under the next revision; whether they are on the disk. A write that fails holds them in memory
        // and says so in the problems.
        public bool Save(TrialStamps stamps)
        {
            if (stamps == null)
                throw new ArgumentNullException(nameof(stamps));
            if (_file.IsErased || IsReadOnly)
                return false;
            _revision++;
            string text = SaveCheck.Seal(Write(stamps, _revision));
            try
            {
                _file.Write(text);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _unsavedDirectory = Directory;
                _unsavedText = text;
                _problems.Add(FileName + " could not be written: " + exception.Message);
                return false;
            }
            if (HoldsUnsaved(Directory))
                ForgetUnsaved();
            return true;
        }

        // Drops the unsaved stamps whatever their folder (a new launch, a test's new profile folder, an erased game).
        public static void ForgetUnsaved()
        {
            _unsavedDirectory = null;
            _unsavedText = null;
        }

        private void SetAside()
        {
            try
            {
                string path = Path.Combine(Directory, FileName);
                if (File.Exists(path))
                    File.Copy(path, Path.Combine(Directory, UnreadableFileName), true);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _problems.Add(FileName + " could not be kept as " + UnreadableFileName + ": " + exception.Message);
            }
        }

        // A stamp is written as its kind and its day.
        internal static string Write(TrialStamps stamps, long revision)
        {
            var pairs = new List<KeyValuePair<string, long>>(stamps.Count);
            foreach (TrialStamp stamp in stamps.All)
                pairs.Add(new KeyValuePair<string, long>(stamp.KindId, stamp.Day));
            return new FlatJson.Writer()
                .Field("version", CurrentVersion)
                .Field("revision", revision)
                .Field("stamps", pairs)
                .Field("owed", stamps.Owed)
                .Field("owedAtRevision", stamps.OwedAtRevision)
                .Finish();
        }

        // Null for a text that is not one JSON object with a version of 1 or more.
        internal static TrialStamps Read(string json, out int version, out long revision)
        {
            revision = 0;
            version = 0;
            Dictionary<string, object> o = FlatJson.Read(json);
            if (o == null || (version = FlatJson.Int(o, "version", 0)) < 1)
                return null;
            revision = FlatJson.Long(o, "revision", 0);
            var stamps = new List<TrialStamp>();
            if (o.TryGetValue("stamps", out object value) && value is List<object> list)
            {
                foreach (object item in list)
                {
                    if (item is Dictionary<string, object> pair && FlatJson.String(pair, "key") is string kind &&
                        FlatJson.Long(pair, "value", long.MaxValue) is long day && day >= int.MinValue && day <= int.MaxValue)
                        stamps.Add(new TrialStamp((int)day, kind));
                }
            }
            return TrialStamps.From(stamps, FlatJson.Int(o, "owed", 0), FlatJson.Int(o, "owedAtRevision", 0));
        }
    }
}
