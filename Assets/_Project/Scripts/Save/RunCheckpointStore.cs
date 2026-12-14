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

        private readonly SmallSaveFile _file;
        private readonly string _path;

        public RunCheckpointStore(string directory)
        {
            _file = new SmallSaveFile(directory, FileName);
            _path = Path.Combine(directory, FileName);
        }

        // At a gate: the climb's new checkpoint replaces the last.
        public void Save(RunCheckpoint checkpoint) => _file.Write(RunCheckpointText.Write(checkpoint));

        // At the app's start. Of the good copies for this build (the file, the temporary, the backup), the one furthest
        // down: a kill between writing the new gate's temporary copy and moving it into place leaves the last gate's file
        // beside it, and going back a gate would play again a floor whose gate has already banked into the profile. When
        // there is none, the reason, and every copy is removed so a bad one is not read again. Never throws for what is
        // on disk.
        public CheckpointRead Load(string gameVersion, out RunCheckpoint checkpoint, List<string> problems = null)
        {
            checkpoint = null;
            if (!_file.AnyCopyExists())
                return CheckpointRead.None;
            CheckpointRead worst = CheckpointRead.Damaged;
            foreach (KeyValuePair<string, string> copy in _file.ReadCopies(problems))
            {
                CheckpointRead read = RunCheckpointText.TryRead(copy.Value, gameVersion, out RunCheckpoint found);
                if (read == CheckpointRead.Resumed)
                {
                    if (checkpoint == null || found.Floor > checkpoint.Floor)
                        checkpoint = found;
                    continue;
                }
                problems?.Add($"{copy.Key}: {read}");
                // Another build or a newer format says more than "damaged": report the most telling reason.
                if (read != CheckpointRead.Damaged)
                    worst = read;
            }
            if (checkpoint != null)
                return CheckpointRead.Resumed;
            Clear();
            return worst;
        }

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
