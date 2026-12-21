using System;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Core;
using Cryptforge.Monetisation;

namespace Cryptforge.Save
{
    // FirstRunRecord's own small sealed file beside the profile, written as the install's other small files are
    // (SmallSaveFile: a temp file, a backup, the highest revision wins; SaveCheck's seal), so the hints a player has seen need
    // no new profile version. Every mark is saved as it is made: a force-stop after a hint never brings it back.
    // Who is new: no file and a profile that had never been written (ProfileLoadStatus.New). No file beside a profile that was
    // there, or a file that cannot be read, is a returning player - better no hint than one to somebody who knows the game -
    // and nothing is written for them.
    public sealed class FirstRunStore
    {
        public const string FileName = "first-run.json";

        private readonly SmallSaveFile _file;
        private readonly List<string> _problems = new List<string>();
        private bool _readOnly;

        public FirstRunRecord Record { get; private set; }
        // Why a copy was skipped or a save did not land, for the caller to log.
        public IReadOnlyList<string> Problems => _problems;

        // replay: DevelopmentStart.FirstRunReplay's text. One this record was not begun for begins it afresh as a new player's.
        public FirstRunStore(string directory, bool profileIsNew, string replay = null)
        {
            _file = new SmallSaveFile(directory, FileName);
            Record = Load(profileIsNew);
            if (!_readOnly && replay != null && !string.Equals(replay, Record.Replay, StringComparison.Ordinal))
                Record = new FirstRunRecord(true, replay) { Revision = Record.Revision };
            Record.Marked += OnMarked;
        }

        // A run of the player's own begins (a climb resumed from its checkpoint is the same run). False when the save did not
        // land; the session goes on with the record in memory.
        public bool BeginRun()
        {
            Record.BeginRun();
            return Save();
        }

        private void OnMarked(FirstRunMark mark) => Save();

        private bool Save()
        {
            if (_readOnly || !Record.NewPlayer)
                return true;
            Record.Revision++;
            try
            {
                _file.Write(SaveCheck.Seal(Write(Record)));
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                _problems.Add(FileName + " could not be written: " + exception.Message);
                return false;
            }
        }

        private FirstRunRecord Load(bool profileIsNew)
        {
            FirstRunRecord best = null;
            List<KeyValuePair<string, string>> copies = _file.ReadCopies(_problems);
            foreach (KeyValuePair<string, string> copy in copies)
            {
                FirstRunRecord read = SaveCheck.Holds(copy.Value) ? Read(copy.Value, out _readOnly) : null;
                // A newer build's record is not this build's to replace.
                if (_readOnly)
                {
                    _problems.Add(copy.Key + " was written by a newer build and is kept as it is.");
                    return new FirstRunRecord(false);
                }
                if (read == null)
                    _problems.Add(copy.Key + " is damaged and is not read.");
                else if (best == null || read.Revision > best.Revision)
                    best = read;
            }
            // Any problem here means a file stood there: not a first launch.
            return best ?? new FirstRunRecord(profileIsNew && _problems.Count == 0);
        }

        internal static string Write(FirstRunRecord record) => new FlatJson.Writer()
            .Field("saveVersion", FirstRunRecord.CurrentVersion)
            .Field("revision", record.Revision)
            .Field("newPlayer", record.NewPlayer)
            .Field("replay", record.Replay)
            .Field("runsBegun", record.RunsBegun)
            .Field("shown", record.Shown)
            .Field("learned", record.Learned)
            .Finish();

        // Null for text that is no record of a version this build knows.
        internal static FirstRunRecord Read(string json, out bool newer)
        {
            Dictionary<string, object> o = FlatJson.Read(json);
            int version = o != null ? FlatJson.Int(o, "saveVersion", 0) : 0;
            newer = version > FirstRunRecord.CurrentVersion;
            if (version < 1 || newer)
                return null;
            return FirstRunRecord.Restore(FlatJson.Bool(o, "newPlayer", false), FlatJson.String(o, "replay"),
                FlatJson.Long(o, "revision", 0), FlatJson.Int(o, "runsBegun", 0), FlatJson.Strings(o, "shown"),
                FlatJson.Strings(o, "learned"));
        }
    }
}
