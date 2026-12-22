using System;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Monetisation;

namespace Cryptforge.Save
{
    // docs/75 (task 27): the climb's checkpoint on disk, beside the profile and never inside it - so a damaged or foreign
    // checkpoint is dropped without touching what the profile holds (the gate has already banked into the profile what it
    // banks; the checkpoint only says where the climb stood). One file, written as the other small saves are (SmallSaveFile:
    // a temporary copy flushed to disk, the last good one kept as a backup), so a kill during the write leaves a copy to
    // read.
    public sealed class RunCheckpointStore
    {
        public const string FileName = "climb-checkpoint.txt";

        // The checkpoints whose restore failed in this session (Refuse), by folder and text. Dropping one may fail - the file
        // held or read only - and the scene loads again for a fresh run, which would read it, fail and load again for ever
        // (docs/75 section 16). Held for the session alone: another launch may try again.
        private static readonly HashSet<string> Refused = new HashSet<string>(StringComparer.Ordinal);

        private readonly SmallSaveFile _file;
        private readonly string _path;

        public RunCheckpointStore(string directory)
        {
            _file = new SmallSaveFile(directory, FileName);
            _path = Path.Combine(directory, FileName);
        }

        // At a gate: the climb's new checkpoint replaces the last.
        public void Save(RunCheckpoint checkpoint) => _file.Write(RunCheckpointText.Write(checkpoint));

        // At the app's start. Of the good copies for this build (the file, the temporary, the backup) of the newest copy's
        // run, the one furthest down: a kill between writing the new gate's temporary copy and moving it into place leaves the last gate's file
        // beside it, and going back a gate would play again a floor whose gate has already banked into the profile. When
        // there is none, the reason, and every copy is removed so a bad one is not read again. Never throws for what is
        // on disk.
        public CheckpointRead Load(string gameVersion, out RunCheckpoint checkpoint, List<string> problems = null)
        {
            checkpoint = null;
            if (!_file.AnyCopyExists())
                return CheckpointRead.None;
            CheckpointRead worst = CheckpointRead.Damaged;
            var opened = new List<string>();
            var good = new Dictionary<string, RunCheckpoint>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> copy in _file.ReadCopies(opened))
            {
                CheckpointRead read = RunCheckpointText.TryRead(copy.Value, gameVersion, out RunCheckpoint found);
                if (read == CheckpointRead.Resumed && Refused.Contains(KeyOf(found)))
                    read = CheckpointRead.Refused;
                if (read == CheckpointRead.Resumed)
                {
                    good[copy.Key] = found;
                    continue;
                }
                problems?.Add($"{copy.Key}: {read}");
                // Another build or a newer format says more than "damaged": report the most telling reason.
                if (read != CheckpointRead.Damaged)
                    worst = read;
            }
            problems?.AddRange(opened);
            // The run is the newest good copy's - the temporary, then the file, then the backup (task 38: an older run's
            // checkpoint further down in the backup is not this run's) - and of that run's copies the one furthest down.
            RunCheckpoint newest = null;
            foreach (string name in new[] { FileName + ".tmp", FileName, FileName + ".bak" })
            {
                if (newest == null && good.TryGetValue(name, out RunCheckpoint found))
                    newest = found;
            }
            if (newest != null)
            {
                foreach (RunCheckpoint found in good.Values)
                {
                    if (found.Seed == newest.Seed && (checkpoint == null || found.Floor > checkpoint.Floor))
                        checkpoint = found;
                }
                if (good.TryGetValue(FileName + ".tmp", out RunCheckpoint temporary) && ReferenceEquals(checkpoint, temporary))
                    _file.FinishWrite();
                return CheckpointRead.Resumed;
            }
            // A copy that could not be opened this time may be the good one: nothing is removed (task 38). Nor a refused one:
            // whoever refused it dropped it, or keeps it for a later launch (ClimbCheckpoints.Refuse).
            if (opened.Count == 0 && worst != CheckpointRead.Refused)
                Clear();
            return worst;
        }

        // A checkpoint this build or profile could not take back: never read again this session, though its files stay. The
        // caller drops them (Clear) where they are no longer needed.
        public void Refuse(RunCheckpoint checkpoint) =>
            Refused.Add(KeyOf(checkpoint ?? throw new ArgumentNullException(nameof(checkpoint))));

        // A new launch in the same process (the Editor without a domain reload; tests).
        public static void ForgetRefused() => Refused.Clear();

        private string KeyOf(RunCheckpoint checkpoint) => _path + "\n" + RunCheckpointText.Write(checkpoint);

        // The run's end - a death, the finale's walk-out, an extract at a gate - or a checkpoint that could not be read.
        public void Clear()
        {
            foreach (string path in new[] { _path, _path + ".tmp", _path + ".bak" })
            {
                try
                {
                    if (File.Exists(path))
                        File.Delete(path);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
