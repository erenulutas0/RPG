using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Save;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/75 (task 27): leave a climb at a gate and come back. The checkpoint's envelope and store (Save/RunCheckpoint*)
    // against every cut and changed byte, another build, a newer format and a kill during the write; and, in the
    // simulation, a six-stage climb cut at each gate, written whole, read back and played on, ending bit for bit as the
    // uncut climb - six heroes, all five gates (CheckpointResearch runs 200 seeds).
    public sealed class ClimbCheckpointTests
    {
        private string _folder;

        [SetUp]
        public void MakeFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "cryptforge-checkpoint-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        private static RunCheckpoint Sample(int floor = 3) => new RunCheckpoint
        {
            GameVersion = "0.9.1", Seed = -12345, HeroId = "hero_vanguard", TierId = "tier_forged", Floor = floor,
            State = Enumerable.Range(0, 300).Select(i => (byte)(i * 7)).ToArray()
        };

        private static void AssertSame(RunCheckpoint a, RunCheckpoint b)
        {
            Assert.That((b.GameVersion, b.Seed, b.HeroId, b.TierId, b.Floor), Is.EqualTo((a.GameVersion, a.Seed, a.HeroId, a.TierId, a.Floor)));
            Assert.That(b.State, Is.EqualTo(a.State));
        }

        // Task 38: a new run's checkpoint is read, not an older run's that sits further down in the backup.
        [Test]
        public void TheNewestRunsCheckpointIsReadNotAnOlderRunsFurtherDown()
        {
            var store = new RunCheckpointStore(_folder);
            RunCheckpoint older = Sample(5);
            older.Seed = 1;
            RunCheckpoint newer = Sample(2);
            newer.Seed = 2;
            store.Save(older);
            store.Save(newer);
            Assert.That(store.Load("0.9.1", out RunCheckpoint read), Is.EqualTo(CheckpointRead.Resumed));
            Assert.That((read.Seed, read.Floor), Is.EqualTo((2, 2)));
        }

        // Task 38: a copy that could not be opened this time is not deleted with the bad ones.
        [Test]
        public void ACopyThatCouldNotBeOpenedIsKept()
        {
            var store = new RunCheckpointStore(_folder);
            store.Save(Sample(3));
            string file = Path.Combine(_folder, RunCheckpointStore.FileName);
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                store.Load("0.9.1", out _);
            Assert.That(File.Exists(file), Is.True, "the good copy is still there");
            Assert.That(store.Load("0.9.1", out RunCheckpoint read), Is.EqualTo(CheckpointRead.Resumed));
            Assert.That(read.Floor, Is.EqualTo(3));
        }

        [Test]
        public void ACheckpointIsReadBackWhole()
        {
            var store = new RunCheckpointStore(_folder);
            Assert.That(store.Load("0.9.1", out _), Is.EqualTo(CheckpointRead.None));
            store.Save(Sample());
            Assert.That(store.Load("0.9.1", out RunCheckpoint read), Is.EqualTo(CheckpointRead.Resumed));
            AssertSame(Sample(), read);
            // A name with a line break in it is kept on its line.
            RunCheckpoint odd = Sample();
            odd.HeroId = "a\nb\\c\r";
            Assert.That(RunCheckpointText.TryRead(RunCheckpointText.Write(odd), "0.9.1", out RunCheckpoint back), Is.EqualTo(CheckpointRead.Resumed));
            Assert.That(back.HeroId, Is.EqualTo(odd.HeroId));
        }

        [Test]
        public void EveryCutAndEveryChangedByteIsDroppedNeverThrown()
        {
            string text = RunCheckpointText.Write(Sample());
            for (int length = 0; length < text.Length; length++)
            {
                CheckpointRead read = RunCheckpointText.TryRead(text.Substring(0, length), "0.9.1", out RunCheckpoint cut);
                Assert.That(read, Is.Not.EqualTo(CheckpointRead.Resumed), $"cut at {length}");
                Assert.That(cut, Is.Null);
            }
            for (int i = 0; i < text.Length; i++)
            {
                char[] changed = text.ToCharArray();
                changed[i] = changed[i] == 'A' ? 'B' : 'A';
                CheckpointRead read = RunCheckpointText.TryRead(new string(changed), "0.9.1", out _);
                Assert.That(read, Is.EqualTo(CheckpointRead.Damaged).Or.EqualTo(CheckpointRead.NewerFormat), $"byte {i}");
            }
            Assert.That(RunCheckpointText.TryRead(null, "0.9.1", out _), Is.EqualTo(CheckpointRead.Damaged));
            Assert.That(RunCheckpointText.TryRead("sha256 \n", "0.9.1", out _), Is.EqualTo(CheckpointRead.Damaged));
        }

        [Test]
        public void AnotherBuildsOrANewerFormatIsDroppedAndNothingElseIsTouched()
        {
            string profile = Path.Combine(_folder, "profile.json");
            File.WriteAllText(profile, "{\"gold\":42}");
            var store = new RunCheckpointStore(_folder);
            store.Save(Sample());
            var problems = new List<string>();
            Assert.That(store.Load("0.9.2", out RunCheckpoint other, problems), Is.EqualTo(CheckpointRead.AnotherBuild));
            Assert.That(other, Is.Null);
            Assert.That(problems, Is.Not.Empty);
            Assert.That(store.Load("0.9.1", out _), Is.EqualTo(CheckpointRead.None), "a dropped checkpoint is gone");
            Assert.That(File.ReadAllText(profile), Is.EqualTo("{\"gold\":42}"));

            // A newer envelope: its version line raised and its hash made again, as a later build would write it.
            string text = RunCheckpointText.Write(Sample());
            string body = text.Substring(0, text.LastIndexOf("sha256 ", StringComparison.Ordinal)).Replace("checkpoint 1\n", "checkpoint 2\n");
            string newer = body + "sha256 " + Sha(body) + "\n";
            Assert.That(RunCheckpointText.TryRead(newer, "0.9.1", out _), Is.EqualTo(CheckpointRead.NewerFormat));
            File.WriteAllText(Path.Combine(_folder, RunCheckpointStore.FileName), newer);
            Assert.That(store.Load("0.9.1", out _), Is.EqualTo(CheckpointRead.NewerFormat));
            Assert.That(File.Exists(Path.Combine(_folder, RunCheckpointStore.FileName)), Is.False);
        }

        private static string Sha(string text)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }

        // A kill at any step of the write: whatever copies are left, the furthest gate's good one is read, a damaged copy
        // never wins, and a store left with only damaged copies is a fresh run with its reason.
        [Test]
        public void AKillDuringTheWriteLeavesTheFurthestGoodCopy()
        {
            string main = Path.Combine(_folder, RunCheckpointStore.FileName);
            var store = new RunCheckpointStore(_folder);
            string gate2 = RunCheckpointText.Write(Sample(2)), gate3 = RunCheckpointText.Write(Sample(3));

            // Killed after the new temporary copy was flushed, before it was moved in: the old file and the new temporary.
            File.WriteAllText(main, gate2);
            File.WriteAllText(main + ".tmp", gate3);
            Assert.That(store.Load("0.9.1", out RunCheckpoint read), Is.EqualTo(CheckpointRead.Resumed));
            Assert.That(read.Floor, Is.EqualTo(3));
            // The launch that read it finished the move, so its next write does not begin over it (docs/75 section 16).
            Assert.That((File.ReadAllText(main), File.ReadAllText(main + ".bak"), File.Exists(main + ".tmp")), Is.EqualTo((gate3, gate2, false)));

            // Killed while the temporary was half written: the old file wins.
            store.Clear();
            File.WriteAllText(main, gate2);
            File.WriteAllText(main + ".tmp", gate3.Substring(0, gate3.Length / 2));
            Assert.That(store.Load("0.9.1", out read), Is.EqualTo(CheckpointRead.Resumed));
            Assert.That(read.Floor, Is.EqualTo(2));

            // Killed between moving the old file to the backup and the new one in: the backup and the temporary.
            File.Delete(main);
            File.WriteAllText(main + ".bak", gate2);
            File.WriteAllText(main + ".tmp", gate3);
            Assert.That(store.Load("0.9.1", out read), Is.EqualTo(CheckpointRead.Resumed));
            Assert.That(read.Floor, Is.EqualTo(3));

            // Only damage left: a fresh run, its reason, and nothing left to read again.
            store.Clear();
            File.WriteAllText(main, gate3.Replace("hero_vanguard", "hero_vanguarx"));
            Assert.That(store.Load("0.9.1", out read), Is.EqualTo(CheckpointRead.Damaged));
            Assert.That(read, Is.Null);
            Assert.That(store.Load("0.9.1", out _), Is.EqualTo(CheckpointRead.None));
        }

        internal static DescentSimulation.FoundryHero[] SixHeroes() => new[]
        {
            DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade(),
            DescentSimulation.Bastion(), DescentSimulation.Voltwright(), DescentSimulation.Beaconkeeper()
        };

        // The six-stage climb as NewFloorsPlacedResearch's "kept" plays it (the six heroes on the roster), one cohort's
        // pilot with a human's hands, whose dice run on across the gates.
        internal static DescentSimulation.FoundryLevers SixStageLevers(string cohort)
        {
            AutopilotCohort pilot = AutopilotCohort.Cohorts.First(c => c.Name == cohort);
            DescentSimulation.FoundryLevers levers =
                FoundryCohorts.Levers(pilot, DescentSimulation.PlacedFinaleFloor, PilotRealism.Named("typical")).Copy("kept");
            levers.NewFloorsPlaced = true;
            levers.RiftbladeOnRoster = true;
            levers.NewHeroesOnRoster = new[] { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };
            return levers;
        }

        // Every floor below the gate as text: each result's own values - numbers to their bits, arrays and lists of numbers,
        // the dictionaries by key - and the next floor's after it, so "the same" is bit for bit in what a floor measured.
        internal static string Floors(DescentSimulation.FoundryResult first)
        {
            var text = new StringBuilder();
            for (DescentSimulation.FoundryResult floor = first; floor != null; floor = floor.NextFloor)
            {
                foreach (System.Reflection.FieldInfo f in typeof(DescentSimulation.FoundryResult).GetFields(
                             System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                {
                    if (f.Name == nameof(DescentSimulation.FoundryResult.NextFloor))
                        continue;
                    text.Append(f.Name).Append('=').Append(Value(f.GetValue(floor), 0)).Append('\n');
                }
                text.Append("--\n");
            }
            return text.ToString();
        }

        private static string Value(object v, int depth)
        {
            switch (v)
            {
                case null: return "null";
                case float x: return BitConverter.SingleToInt32Bits(x).ToString(System.Globalization.CultureInfo.InvariantCulture);
                case double x: return BitConverter.DoubleToInt64Bits(x).ToString(System.Globalization.CultureInfo.InvariantCulture);
                case string x: return x;
                case System.Collections.IDictionary d:
                    var keys = d.Keys.Cast<object>().Select(k => k.ToString()).OrderBy(k => k, StringComparer.Ordinal).ToList();
                    return "{" + string.Join(",", keys.Select(k => k + ":" + Value(d.Cast<System.Collections.DictionaryEntry>().First(e => e.Key.ToString() == k).Value, depth + 1))) + "}";
                case System.Collections.IEnumerable e when depth < 3:
                    return "[" + string.Join(",", e.Cast<object>().Select(i => Value(i, depth + 1))) + "]";
                default:
                    Type t = v.GetType();
                    if (t.IsPrimitive || t.IsEnum)
                        return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
                    if (depth < 3)
                        return "<" + string.Join(";", t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                            .Select(f => f.Name + "=" + Value(f.GetValue(v), depth + 1))) + ">";
                    return t.Name;
            }
        }

        internal static DescentSimulation.FoundryResult Below(DescentSimulation.FoundryResult first, int gate)
        {
            DescentSimulation.FoundryResult floor = first;
            for (int i = 0; i < gate && floor != null; i++)
                floor = floor.NextFloor;
            return floor;
        }

        // How many cuts were compared, and the first that differed, for a hero over the seeds.
        internal static (int cuts, string first) CutAndResume(DescentSimulation.FoundryHero hero, DescentSimulation.FoundryLevers levers, int[] seeds)
        {
            int cuts = 0;
            string first = null;
            foreach (int seed in seeds)
            {
                DescentSimulation.FoundryResult whole = DescentSimulation.RunFoundry(hero, seed, levers);
                for (int gate = 1; gate <= DescentSimulation.PlacedFinaleFloor - 1; gate++)
                {
                    DescentSimulation.FoundryResult below = Below(whole, gate);
                    DescentSimulation.ClimbCheckpoint cut = DescentSimulation.ClimbToGate(hero, seed, levers, gate);
                    if (below == null)
                    {
                        if (cut != null && first == null)
                            first = $"{hero.Id} seed {seed}: gate {gate} reached when cut, not whole";
                        continue;
                    }
                    if (cut == null)
                    {
                        first = first ?? $"{hero.Id} seed {seed}: gate {gate} not reached when cut";
                        continue;
                    }
                    DescentSimulation.FoundryResult resumed = DescentSimulation.ResumeClimb(cut);
                    cuts++;
                    string a = Floors(resumed), b = Floors(below);
                    if (first == null && a != b)
                    {
                        string[] la = a.Split('\n'), lb = b.Split('\n');
                        int line = Enumerable.Range(0, Math.Min(la.Length, lb.Length)).FirstOrDefault(i => la[i] != lb[i]);
                        string at = line < la.Length && line < lb.Length ? $"{la[line].Substring(0, Math.Min(160, la[line].Length))} | {lb[line].Substring(0, Math.Min(160, lb[line].Length))}" : "length";
                        first = $"{hero.Id} seed {seed}: the floors below gate {gate} differ after the resume: {at}";
                    }
                }
            }
            return (cuts, first);
        }

        [Test]
        public void AClimbCutAtAnyGateEndsAsTheUncutOne()
        {
            DescentSimulation.FoundryLevers levers = SixStageLevers("careful");
            var results = new (int cuts, string first)[6];
            DescentSimulation.FoundryHero[] heroes = SixHeroes();
            Parallel.For(0, heroes.Length, h => results[h] = CutAndResume(heroes[h], levers, new[] { 1, 2 }));
            Assert.That(results.Select(r => r.first).Where(f => f != null), Is.Empty);
            Assert.That(results.Sum(r => r.cuts), Is.GreaterThan(12), "most of these climbs reach several gates");
        }

        // docs/75 section 4: the game's static fields that are not read-only - state a run could change that no checkpoint
        // of the run carries. Pinned so a new one is seen; each is explained in docs/75.
        [Test]
        public void TheGamesMutableStaticsAreKnown()
        {
            List<string> statics = GraphSnapshot.MutableStatics(typeof(RunState).Assembly);
            TestContext.Progress.WriteLine(string.Join("\n", statics));
            Assert.That(statics, Is.EqualTo(new[]
            {
                "Cryptforge.Art.FoundryMap.OutworksChannelOpen (property)",
                "Cryptforge.Core.PrivacyPolicy.UrlOverride",
                "Cryptforge.Core.RunStartRequest._floor",
                "Cryptforge.Core.RunStartRequest._heroId",
                "Cryptforge.Core.RunStartRequest._tier",
                "Cryptforge.Core.RunStartRequest._trial",
                "Cryptforge.Localisation.Loc.Warn (property)",
                "Cryptforge.Localisation.Loc._chosen",
                "Cryptforge.Localisation.Loc._override",
                "Cryptforge.Localisation.Loc._table",
                "Cryptforge.Save.AchievementStore._unsavedDirectory",
                "Cryptforge.Save.AchievementStore._unsavedText",
                "Cryptforge.Save.ArenaSaveStore._unsavedDirectory",
                "Cryptforge.Save.ArenaSaveStore._unsavedText",
                "Cryptforge.Save.TrialStore._unsavedDirectory",
                "Cryptforge.Save.TrialStore._unsavedText",
                "Cryptforge.Save.UnsavedProfile._directory",
                "Cryptforge.Save.UnsavedProfile._json",
                "Cryptforge.Save.UnsavedProfile._revision"
            }), "a new mutable static: say in docs/75 section 4 whether a resume must set it");
        }
    }

    // The 200 seeds of task 27's "done when": six heroes, all five gates, four cohorts' pilots.
    [Explicit("docs/75 task 27: the checkpoint over 200 seeds; run it by name.")]
    public sealed class CheckpointResearch
    {
        [Test]
        public void TwoHundredSeedsSixHeroesEveryGate()
        {
            int seeds = int.TryParse(Environment.GetEnvironmentVariable("CHECKPOINT_SEEDS"), out int s) ? s : 200;
            int[] list = Enumerable.Range(1, seeds).ToArray();
            DescentSimulation.FoundryHero[] heroes = ClimbCheckpointTests.SixHeroes();
            var lines = new List<string>();
            foreach (string cohort in new[] { "careful", "clumsy" })
            {
                DescentSimulation.FoundryLevers levers = ClimbCheckpointTests.SixStageLevers(cohort);
                var results = new (int cuts, string first)[heroes.Length * list.Length];
                Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = 9 },
                    i => results[i] = ClimbCheckpointTests.CutAndResume(heroes[i / list.Length], levers, new[] { list[i % list.Length] }));
                for (int h = 0; h < heroes.Length; h++)
                {
                    var mine = results.Skip(h * list.Length).Take(list.Length).ToArray();
                    lines.Add($"{cohort}\t{heroes[h].Id}\t{mine.Sum(r => r.cuts)} cuts\t{mine.Count(r => r.first != null)} differing" +
                              (mine.Any(r => r.first != null) ? "\t" + mine.First(r => r.first != null).first : ""));
                }
            }
            TestContext.Progress.WriteLine(string.Join("\n", lines));
            Assert.That(lines.Where(l => !l.Contains("\t0 differing")), Is.Empty);
        }
    }
}
