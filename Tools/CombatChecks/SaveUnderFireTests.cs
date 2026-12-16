using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Cryptforge.Analytics;
using Cryptforge.Arena;
using Cryptforge.Monetisation;
using Cryptforge.Save;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 33: the save under fire. Each store that Tools/CombatChecks compiles - the arena's, the reward ledger,
    // the lifetime counters - written twice (the file holds state 2, its backup state 1), then its file cut at every byte,
    // each byte changed, its version raised past this build's, the disk full at the next write, and the process killed at
    // each step of a write (the temp file part-written, whole, or alone after the file moved to the backup). No load may
    // throw, lose the good older copy, or come back as anything but a state that was written - so nothing is granted or
    // taken twice.
    public sealed class SaveUnderFireTests
    {
        public sealed class Subject
        {
            public string Name;
            public string FileName;
            // Writes state n through a fresh store (it loads first, as the game does).
            public Action<string, int> Save;
            // The state a fresh store loads: n, 0 for a new (empty) one, -1 for anything that was never written.
            public Func<string, int> Load;
            public override string ToString() => Name;
        }

        public static IEnumerable<Subject> Subjects()
        {
            yield return new Subject
            {
                Name = "reward ledger", FileName = RewardLedgerStore.FileName,
                Save = (folder, n) =>
                {
                    var store = new RewardLedgerStore(folder);
                    RewardLedger ledger = store.Load();
                    for (int i = 1; i <= n; i++)
                        ledger.TryCredit("run-" + i, 10);
                    store.Save(ledger);
                },
                Load = folder =>
                {
                    RewardLedger ledger = new RewardLedgerStore(folder).Load();
                    int n = ledger.CreditedRunIds.Count;
                    bool exact = ledger.CreditedRunIds.SequenceEqual(Enumerable.Range(1, n).Select(i => "run-" + i)) &&
                                 ledger.BonusesCredited == n && ledger.BonusGoldCredited == 10L * n;
                    return exact ? n : -1;
                }
            };
            yield return new Subject
            {
                Name = "lifetime counters", FileName = LifetimeCountersStore.FileNameFor(false),
                Save = (folder, n) =>
                {
                    var store = new LifetimeCountersStore(folder, false);
                    LifetimeCounters counters = store.Load();
                    while (counters.Launches < n)
                        counters.CountLaunch();
                    store.Save(counters);
                },
                Load = folder => new LifetimeCountersStore(folder, false).Load().Launches
            };
            yield return new Subject
            {
                Name = "arena", FileName = ArenaSaveStore.FileName,
                Save = (folder, n) =>
                {
                    var store = new ArenaSaveStore(folder);
                    ArenaSaveData save = store.Load(7);
                    save.fights = n;
                    store.Save(save);
                },
                Load = folder =>
                {
                    ArenaSaveData save = new ArenaSaveStore(folder).Load(7);
                    // A new save takes the seed it is given (7): a state written keeps it.
                    return save.seed == 7 ? save.fights : -1;
                }
            };
        }

        private string _root;

        [SetUp]
        public void Make() => _root = Path.Combine(Path.GetTempPath(), "cryptforge-33-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void Remove()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }

        // A folder whose file holds state 2 and whose backup holds state 1.
        private string Written(Subject s, string name)
        {
            string folder = Path.Combine(_root, name);
            s.Save(folder, 1);
            s.Save(folder, 2);
            Assert.That(s.Load(folder), Is.EqualTo(2), s.Name + " reads what it wrote");
            return folder;
        }

        // Every byte of a small file; of a large one (the arena's) every byte of its first and last 512 and every seventh
        // between, so the default run stays minutes - EveryByteOfTheArena walks them all, by name.
        internal static bool Every;

        private static IEnumerable<int> Positions(int length)
        {
            for (int i = 0; i < length; i++)
            {
                if (Every || length <= 4096 || i < 512 || i >= length - 512 || i % 7 == 0)
                    yield return i;
            }
        }

        private static int SafeLoad(Subject s, string folder, string what)
        {
            try
            {
                return s.Load(folder);
            }
            catch (Exception e)
            {
                Assert.Fail($"{s.Name}, {what}: the load threw {e.GetType().Name}: {e.Message}");
                return -2;
            }
        }

        [TestCaseSource(nameof(Subjects))]
        public void CutAtEveryByte(Subject s)
        {
            string folder = Written(s, "cut");
            string file = Path.Combine(folder, s.FileName);
            byte[] whole = File.ReadAllBytes(file);
            var wrong = new List<string>();
            foreach (int length in Positions(whole.Length))
            {
                File.WriteAllBytes(file, whole.Take(length).ToArray());
                int state = SafeLoad(s, folder, $"cut at {length}");
                if (state != 1 && state != 2)
                    wrong.Add($"cut at {length}: {state}");
            }
            Assert.That(wrong, Is.Empty, s.Name + ": a cut file loses the backup or reads a state never written\n" + string.Join("\n", wrong.Take(10)));
        }

        [TestCaseSource(nameof(Subjects))]
        public void EachByteChanged(Subject s)
        {
            string folder = Written(s, "flip");
            string file = Path.Combine(folder, s.FileName);
            byte[] whole = File.ReadAllBytes(file);
            var wrong = new List<string>();
            foreach (int i in Positions(whole.Length))
            {
                foreach (byte mask in new byte[] { 0x01 })
                {
                    byte[] changed = (byte[])whole.Clone();
                    changed[i] ^= mask;
                    File.WriteAllBytes(file, changed);
                    int state = SafeLoad(s, folder, $"byte {i} ^ {mask:X2}");
                    if (state != 1 && state != 2)
                        wrong.Add($"byte {i} ('{(char)whole[i]}') ^ {mask:X2}: {state}");
                }
            }
            Assert.That(wrong, Is.Empty, s.Name + ": one byte changed reads a state never written\n" + string.Join("\n", wrong.Take(10)));
        }

        // The arena's file, every byte cut and changed (about a quarter of an hour).
        [Test, Explicit("docs/73 task 33: the arena's every byte; run it by name.")]
        public void EveryByteOfTheArena()
        {
            Subject arena = Subjects().First(x => x.FileName == ArenaSaveStore.FileName);
            Every = true;
            try
            {
                CutAtEveryByte(arena);
                Remove();
                Make();
                EachByteChanged(arena);
            }
            finally
            {
                Every = false;
            }
        }

        [TestCaseSource(nameof(Subjects))]
        public void AVersionFromTheFutureIsKeptWhole(Subject s)
        {
            string folder = Written(s, "future");
            string file = Path.Combine(folder, s.FileName);
            string text = File.ReadAllText(file, Encoding.UTF8);
            int at = text.IndexOf("\"saveVersion\":", StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), s.Name + " writes saveVersion");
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
            File.WriteAllText(file, future, new UTF8Encoding(false));
            SafeLoad(s, folder, "a newer build's file");
            s.Save(folder, 3);
            Assert.That(File.ReadAllText(file, Encoding.UTF8), Is.EqualTo(future), s.Name + ": a newer build's file is never overwritten");
        }

        // Task 38: the only copy changed on the disk (the first session: no backup yet) - the counters start again, but every
        // first stays taken, so no second first_open puts an old install in a new cohort.
        [Test]
        public void TheOnlyLifetimeCopyChangedWritesNoFirstAgain()
        {
            string folder = Path.Combine(_root, "only-copy");
            var store = new LifetimeCountersStore(folder, false);
            LifetimeCounters counters = store.Load();
            counters.CountLaunch();
            Assert.That(counters.TakeFirst(LifetimeCounters.FirstOpen), Is.True);
            store.Save(counters);
            string file = Path.Combine(folder, LifetimeCountersStore.FileNameFor(false));
            byte[] bytes = File.ReadAllBytes(file);
            bytes[bytes.Length / 2] ^= 0x01;
            File.WriteAllBytes(file, bytes);
            LifetimeCounters again = new LifetimeCountersStore(folder, false).Load();
            Assert.That(again.TakeFirst(LifetimeCounters.FirstOpen), Is.False, "first_open was written once already");
        }

        [TestCaseSource(nameof(Subjects))]
        public void AFullDiskLosesNothing(Subject s)
        {
            string folder = Written(s, "full");
            // The temp file cannot be made: the write fails as on a full disk.
            Directory.CreateDirectory(Path.Combine(folder, s.FileName + ".tmp"));
            try
            {
                s.Save(folder, 3);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            Directory.Delete(Path.Combine(folder, s.FileName + ".tmp"));
            // The arena holds a write that failed in memory for the session and hands it back (ArenaSaveStore.HoldsUnsaved):
            // state 3 is then the session's own, not a loss.
            int loaded = SafeLoad(s, folder, "after a failed write");
            if (s.FileName == ArenaSaveStore.FileName && ArenaSaveStore.HoldsUnsaved(folder))
                Assert.That(loaded, Is.EqualTo(3), s.Name + ": the session's unsaved state comes back");
            else
                Assert.That(loaded, Is.EqualTo(2), s.Name + ": a failed write keeps what was there");
        }

        [TestCaseSource(nameof(Subjects))]
        public void KilledAtEachStepOfAWrite(Subject s)
        {
            // The bytes of state 3, as a write of it would leave them.
            string scratch = Written(s, "three");
            s.Save(scratch, 3);
            byte[] three = File.ReadAllBytes(Path.Combine(scratch, s.FileName));
            byte[] two = File.ReadAllBytes(Path.Combine(scratch, s.FileName + ".bak"));

            // 1. Killed while the temp file was written: part of it.
            string a = Written(s, "killed-temp-part");
            File.WriteAllBytes(Path.Combine(a, s.FileName + ".tmp"), three.Take(three.Length / 2).ToArray());
            Assert.That(SafeLoad(s, a, "a half temp"), Is.EqualTo(2), s.Name + ": killed writing the temp");
            // 2. Killed after the temp was flushed, before the moves.
            string b = Written(s, "killed-temp-whole");
            File.WriteAllBytes(Path.Combine(b, s.FileName + ".tmp"), three);
            Assert.That(SafeLoad(s, b, "a whole temp"), Is.AnyOf(2, 3), s.Name + ": killed before the moves");
            // 3. Killed after the file moved to the backup, before the temp moved into place.
            string c = Written(s, "killed-between-moves");
            File.Delete(Path.Combine(c, s.FileName));
            File.WriteAllBytes(Path.Combine(c, s.FileName + ".bak"), two);
            File.WriteAllBytes(Path.Combine(c, s.FileName + ".tmp"), three);
            Assert.That(SafeLoad(s, c, "between the moves"), Is.EqualTo(3), s.Name + ": killed between the moves");
        }
    }
}
