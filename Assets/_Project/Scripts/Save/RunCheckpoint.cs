using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Cryptforge.Save
{
    // docs/75 (task 27): a climb left at a gate. Written when the player goes down a gate and kept until the next gate
    // replaces it or the run ends, so an app killed inside a floor starts that floor again from its beginning with the same
    // seed and everything the run carried down the gate. What a run carries is the scene's to fill (State, docs/75 section
    // 2); this file is the envelope: who wrote it, for which build, and a checksum, so a damaged copy or another build's is
    // dropped with a reason and never read as a run.
    public sealed class RunCheckpoint
    {
        // The envelope's own format; a reader refuses a newer one.
        public const int FormatVersion = 1;

        // The build that wrote it (Application.version in the game). Another build's checkpoint is dropped: a rules change
        // between builds would play the rest of the climb under other rules.
        public string GameVersion = "";
        public int Seed;
        public string HeroId = "";
        public string TierId = "";
        // The floor the climb goes on from (the one below the gate), 2 to 6.
        public int Floor;
        // The run's state at the gate as the scene writes it (docs/75 section 2); opaque here.
        public byte[] State = new byte[0];

        public RunCheckpoint Copy() => new RunCheckpoint
        {
            GameVersion = GameVersion, Seed = Seed, HeroId = HeroId, TierId = TierId, Floor = Floor,
            State = (byte[])State.Clone()
        };
    }

    // Why a stored checkpoint was or was not read: the panel's line ("Your climb was kept: floor 3" or why it was not).
    public enum CheckpointRead
    {
        // No checkpoint: a fresh run.
        None = 0,
        Resumed = 1,
        // Written by another build of the game: dropped, the profile untouched.
        AnotherBuild = 2,
        // Written in a newer envelope than this build reads: dropped.
        NewerFormat = 3,
        // Cut, changed or not a checkpoint at all: dropped.
        Damaged = 4,
        // Its restore failed earlier in this session (RunCheckpointStore.Refuse): not tried again.
        Refused = 5
    }

    // The checkpoint as text: one field a line, the state in base64, and a SHA-256 of everything before it last.
    public static class RunCheckpointText
    {
        private const string Magic = "cryptforge-run-checkpoint";

        public static string Write(RunCheckpoint checkpoint)
        {
            if (checkpoint == null)
                throw new ArgumentNullException(nameof(checkpoint));
            var body = new StringBuilder();
            body.Append(Magic).Append(' ').Append(RunCheckpoint.FormatVersion.ToString(CultureInfo.InvariantCulture)).Append('\n');
            body.Append("game ").Append(Escape(checkpoint.GameVersion)).Append('\n');
            body.Append("seed ").Append(checkpoint.Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            body.Append("hero ").Append(Escape(checkpoint.HeroId)).Append('\n');
            body.Append("tier ").Append(Escape(checkpoint.TierId)).Append('\n');
            body.Append("floor ").Append(checkpoint.Floor.ToString(CultureInfo.InvariantCulture)).Append('\n');
            body.Append("state ").Append(Convert.ToBase64String(checkpoint.State ?? new byte[0])).Append('\n');
            string text = body.ToString();
            return text + "sha256 " + Hash(text) + "\n";
        }

        // Never throws: any input is a checkpoint, or a reason it is not one.
        public static CheckpointRead TryRead(string text, string gameVersion, out RunCheckpoint checkpoint)
        {
            checkpoint = null;
            if (string.IsNullOrEmpty(text))
                return CheckpointRead.Damaged;
            int last = text.LastIndexOf("sha256 ", StringComparison.Ordinal);
            if (last <= 0 || !text.EndsWith("\n", StringComparison.Ordinal))
                return CheckpointRead.Damaged;
            string body = text.Substring(0, last);
            string hash = text.Substring(last + 7).TrimEnd('\n');
            if (!string.Equals(hash, Hash(body), StringComparison.Ordinal))
                return CheckpointRead.Damaged;
            string[] lines = body.Split('\n');
            if (lines.Length != 8 || lines[7].Length != 0)
                return CheckpointRead.Damaged;
            var fields = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] head = lines[0].Split(' ');
            if (head.Length != 2 || head[0] != Magic ||
                !int.TryParse(head[1], NumberStyles.None, CultureInfo.InvariantCulture, out int format))
                return CheckpointRead.Damaged;
            if (format > RunCheckpoint.FormatVersion)
                return CheckpointRead.NewerFormat;
            if (format < 1)
                return CheckpointRead.Damaged;
            for (int i = 1; i < 7; i++)
            {
                int space = lines[i].IndexOf(' ');
                if (space <= 0)
                    return CheckpointRead.Damaged;
                fields[lines[i].Substring(0, space)] = lines[i].Substring(space + 1);
            }
            foreach (string key in new[] { "game", "seed", "hero", "tier", "floor", "state" })
            {
                if (!fields.ContainsKey(key))
                    return CheckpointRead.Damaged;
            }
            var read = new RunCheckpoint { GameVersion = Unescape(fields["game"]), HeroId = Unescape(fields["hero"]), TierId = Unescape(fields["tier"]) };
            if (!int.TryParse(fields["seed"], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out read.Seed) ||
                !int.TryParse(fields["floor"], NumberStyles.None, CultureInfo.InvariantCulture, out read.Floor) || read.Floor < 1)
                return CheckpointRead.Damaged;
            try
            {
                read.State = Convert.FromBase64String(fields["state"]);
            }
            catch (FormatException)
            {
                return CheckpointRead.Damaged;
            }
            if (!string.Equals(read.GameVersion, gameVersion ?? "", StringComparison.Ordinal))
                return CheckpointRead.AnotherBuild;
            checkpoint = read;
            return CheckpointRead.Resumed;
        }

        private static string Hash(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var hex = new StringBuilder(digest.Length * 2);
                foreach (byte b in digest)
                    hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return hex.ToString();
            }
        }

        // A field's value on one line: backslash, newline and carriage return escaped.
        private static string Escape(string value) =>
            (value ?? "").Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\r", "\\r");

        private static string Unescape(string value)
        {
            var text = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\' && i + 1 < value.Length)
                {
                    char next = value[++i];
                    text.Append(next == 'n' ? '\n' : next == 'r' ? '\r' : next);
                }
                else
                    text.Append(c);
            }
            return text.ToString();
        }
    }
}
