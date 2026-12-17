using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Cryptforge.Core;
using Cryptforge.Save;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 53: the profile under fire, as task 33 put the other small saves (Tools/CombatChecks SaveUnderFireTests).
    // ProfileStore uses Unity's JsonUtility, so this runs in the Editor. The profile written twice (the file holds state 2,
    // its backup state 1), then its file cut at every byte, each byte changed, its version raised past this build's, the
    // disk full at the next write, and the process killed at each step of a write. No load may throw, lose the good older
    // copy, or come back as a state that was never written: a changed digit of the gold or the revision would hand the
    // player gold they never earned, or prefer a damaged copy to the good one.
    public sealed class ProfileUnderFireTests
    {
        private string _root;

        [SetUp]
        public void Make()
        {
            _root = Path.Combine(Path.GetTempPath(), "cryptforge-53-" + Guid.NewGuid().ToString("N"));
            UnsavedProfile.Clear();
        }

        [TearDown]
        public void Remove()
        {
            UnsavedProfile.Clear();
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        // State n: the profile with 10 n gold, written through a fresh store that loads first,
        // as the game does.
        private static void Save(string folder, int n)
        {
            var store = new ProfileStore(folder);
            PlayerProfile profile = store.Load();
            if (profile.Gold < 10 * n)
                profile.Deposit(10 * n - profile.Gold);
            store.Save(profile);
        }

        // The state a fresh store loads: n, 0 for a new one, -1 for anything never written.
        private static int Load(string folder)
        {
            int gold = new ProfileStore(folder).Load().Gold;
            return gold % 10 == 0 ? gold / 10 : -1;
        }

        private static int SafeLoad(string folder, string what)
        {
            try
            {
                return Load(folder);
            }
            catch (Exception e)
            {
                Assert.Fail($"{what}: the load threw {e.GetType().Name}: {e.Message}");
                return -2;
            }
        }

        private string Written(string name)
        {
            string folder = Path.Combine(_root, name);
            Save(folder, 1);
            Save(folder, 2);
            Assert.That(Load(folder), Is.EqualTo(2), "The profile reads what it wrote.");
            return folder;
        }

        private static string FileIn(string folder) => Path.Combine(folder, ProfileStore.FileName);

        [Test]
        public void CutAtEveryByte()
        {
            string folder = Written("cut");
            byte[] whole = File.ReadAllBytes(FileIn(folder));
            var wrong = new List<string>();
            for (int length = 0; length < whole.Length; length++)
            {
                File.WriteAllBytes(FileIn(folder), whole.Take(length).ToArray());
                int state = SafeLoad(folder, $"cut at {length}");
                if (state != 1 && state != 2)
                    wrong.Add($"cut at {length}: {state}");
            }
            Assert.That(wrong, Is.Empty,
                "A cut profile loses the backup or reads a state never written\n" + string.Join("\n", wrong.Take(10)));
        }

        [Test]
        public void EachByteChanged()
        {
            string folder = Written("flip");
            byte[] whole = File.ReadAllBytes(FileIn(folder));
            var wrong = new List<string>();
            for (int i = 0; i < whole.Length; i++)
            {
                byte[] changed = (byte[])whole.Clone();
                changed[i] ^= 0x01;
                File.WriteAllBytes(FileIn(folder), changed);
                int state = SafeLoad(folder, $"byte {i} ^ 01");
                if (state != 1 && state != 2)
                    wrong.Add($"byte {i} ('{(char)whole[i]}') ^ 01: {state}");
            }
            Assert.That(wrong, Is.Empty,
                $"One byte changed reads a state never written ({wrong.Count} of {whole.Length})\n" +
                string.Join("\n", wrong.Take(10)));
        }

        [Test]
        public void AVersionFromTheFutureIsKeptWhole()
        {
            string folder = Written("future");
            string text = File.ReadAllText(FileIn(folder), Encoding.UTF8);
            int at = text.IndexOf("\"saveVersion\":", StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "The profile writes saveVersion.");
            int start = at + "\"saveVersion\":".Length;
            while (start < text.Length && char.IsWhiteSpace(text[start]))
                start++;
            int end = start;
            while (end < text.Length && char.IsDigit(text[end]))
                end++;
            string bumped = text.Substring(0, start) + (int.Parse(text.Substring(start, end - start)) + 1) + text.Substring(end);
            // A newer build seals its own file: take this one's check off, raise the version, seal it again.
            int check = bumped.LastIndexOf(",\"check\":\"", StringComparison.Ordinal);
            string future = check < 0 ? bumped : SaveCheck.Seal(bumped.Substring(0, check) + "}");
            File.WriteAllText(FileIn(folder), future, new UTF8Encoding(false));
            SafeLoad(folder, "a newer build's file");
            Save(folder, 3);
            Assert.That(File.ReadAllText(FileIn(folder), Encoding.UTF8), Is.EqualTo(future),
                "A newer build's file is never overwritten.");
        }

        [Test]
        public void AFullDiskLosesNothing()
        {
            string folder = Written("full");
            // The temporary file cannot be made: the write fails as on a full disk.
            Directory.CreateDirectory(Path.Combine(folder, ProfileStore.TempFileName));
            try
            {
                Save(folder, 3);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            Directory.Delete(Path.Combine(folder, ProfileStore.TempFileName));
            // The disk's profile is what was there; the session's unsaved one (UnsavedProfile) is LoadSession's, not Load's.
            Assert.That(SafeLoad(folder, "after a failed write"), Is.EqualTo(2), "A failed write keeps what was there.");
            Assert.That(UnsavedProfile.IsHeldFor(folder), Is.True, "The session holds what it could not write.");
        }

        [Test]
        public void KilledAtEachStepOfAWrite()
        {
            // The bytes of state 3, as a write of it would leave them.
            string scratch = Written("three");
            Save(scratch, 3);
            byte[] three = File.ReadAllBytes(FileIn(scratch));
            byte[] two = File.ReadAllBytes(Path.Combine(scratch, ProfileStore.BackupFileName));

            // 1. Killed while the temporary file was written: part of it.
            string a = Written("killed-temp-part");
            File.WriteAllBytes(Path.Combine(a, ProfileStore.TempFileName), three.Take(three.Length / 2).ToArray());
            Assert.That(SafeLoad(a, "a half temporary"), Is.EqualTo(2), "Killed writing the temporary.");
            // 2. Killed after the temporary was flushed, before the moves.
            string b = Written("killed-temp-whole");
            File.WriteAllBytes(Path.Combine(b, ProfileStore.TempFileName), three);
            Assert.That(SafeLoad(b, "a whole temporary"), Is.InRange(2, 3), "Killed before the moves.");
            // 3. Killed after the file moved to the backup, before the temporary moved into place.
            string c = Written("killed-between-moves");
            File.Delete(FileIn(c));
            File.WriteAllBytes(Path.Combine(c, ProfileStore.BackupFileName), two);
            File.WriteAllBytes(Path.Combine(c, ProfileStore.TempFileName), three);
            Assert.That(SafeLoad(c, "between the moves"), Is.EqualTo(3), "Killed between the moves.");
        }
    }
}
