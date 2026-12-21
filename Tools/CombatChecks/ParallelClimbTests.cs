using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 56, docs/82 section 4: the reads play their climbs on several threads that share the hero, the levers and
    // everything the static fields reach. These hold that sharing safe: a climb writes none of it, and nine threads end every
    // climb bit for bit as one thread does, in time.
    public sealed class ParallelClimbTests
    {
        private static readonly string[] Cohorts = { "careful", "clumsy" };

        // docs/77's climb, the reads' own: six stages with everything built switched on.
        private static DescentSimulation.FoundryLevers Levers(string cohort, string lever) =>
            WholeClimbResearch.Levers(AutopilotCohort.Cohorts.First(c => c.Name == cohort), PilotRealism.Named("typical"), lever);

        private static string Climb(DescentSimulation.FoundryHero hero, int seed, DescentSimulation.FoundryLevers levers) =>
            ClimbCheckpointTests.Floors(DescentSimulation.RunFoundry(hero, seed, levers));

        [Test]
        public void NineThreadsPlayTheClimbsOneThreadPlays()
        {
            DescentSimulation.FoundryHero[] heroes = WholeClimbResearch.Heroes();
            var plays = (from cohort in Cohorts
                         let levers = Levers(cohort, "none")
                         from hero in heroes
                         from seed in new[] { 1, 2 }
                         select (name: $"{hero.Id} {cohort} seed {seed}", hero, seed, levers)).ToArray();
            var watch = Stopwatch.StartNew();
            double start = CpuSeconds();
            string[] alone = plays.Select(p => Climb(p.hero, p.seed, p.levers)).ToArray();
            double aloneWall = watch.Elapsed.TotalSeconds, aloneCpu = CpuSeconds() - start;

            var together = new string[plays.Length];
            watch.Restart();
            start = CpuSeconds();
            Task batch = Task.Run(() => Parallel.For(0, plays.Length, new ParallelOptions { MaxDegreeOfParallelism = 9 },
                i => together[i] = Climb(plays[i].hero, plays[i].seed, plays[i].levers)));
            // Threads that spin or fight over something burn processor time, whatever else runs, so that is the bound; it is
            // wide because a crowded machine makes the same work cost up to four times as much. The wall clock catches a deadlock
            // only: beside other jobs it says how much of the machine the threads were given.
            double cpu;
            bool ended;
            do
            {
                ended = batch.Wait(TimeSpan.FromSeconds(1));
                cpu = CpuSeconds() - start;
            }
            while (!ended && cpu < 10 * aloneCpu && watch.Elapsed < TimeSpan.FromMinutes(30));
            string took = $"{plays.Length} climbs: one thread {aloneWall:0.0} s ({aloneCpu:0.0} s of processor), nine {watch.Elapsed.TotalSeconds:0.0} s ({cpu:0.0} s)";
            TestContext.Progress.WriteLine(took);
            Assert.That(ended, Is.True, took);
            Assert.That(cpu, Is.LessThan(10 * aloneCpu), took);
            Assert.That(plays.Where((p, i) => together[i] != alone[i]).Select(p => p.name), Is.Empty);
        }

        private static double CpuSeconds()
        {
            using (Process me = Process.GetCurrentProcess())
                return me.TotalProcessorTime.TotalSeconds;
        }

        // The cause a race needs, found without waiting for one: every object the static fields, the hero and the levers reach,
        // read before and after climbs on one thread. A scratch buffer, a cache or a counter in a static shows here.
        [Test]
        public void AClimbWritesNothingItsThreadsShare()
        {
            DescentSimulation.FoundryHero[] six = WholeClimbResearch.Heroes();
            var shippedTwo = new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() };
            DescentSimulation.FoundryLevers shipped = FoundryCohorts.Levers(AutopilotCohort.Careful, 4, PilotRealism.Named("typical"));
            foreach (string cohort in Cohorts)
                AssertNothingShared(six, Levers(cohort, "none"), 3);
            // docs/82's g3h plays its own chain; then the default batch, P0a's Outworks and the open map.
            DescentSimulation.FoundryLevers g3h = Levers("careful", "g3h");
            AssertNothingShared(shippedTwo, g3h, 4, DescentSimulation.GloamChain(g3h));
            AssertNothingShared(shippedTwo, shipped, 5);
            AssertNothingShared(shippedTwo, DescentSimulation.OutworksLevers(shipped), 6);
            AssertNothingShared(shippedTwo, DescentSimulation.OpenFloorLevers(shipped), 7);
        }

        private static void AssertNothingShared(DescentSimulation.FoundryHero[] heroes, DescentSimulation.FoundryLevers levers, int seed,
            DescentSimulation.FoundryFloor chain = null)
        {
            Dictionary<string, ulong> before = Shared(heroes, levers, chain);
            foreach (DescentSimulation.FoundryHero hero in heroes)
                DescentSimulation.RunFoundry(hero, seed, levers, chain);
            Dictionary<string, ulong> after = Shared(heroes, levers, chain);
            Assert.That(after.Count, Is.GreaterThan(100), "the statics are read");
            Assert.That(after.Where(a => a.Value != before[a.Key]).Select(a => a.Key), Is.Empty,
                levers.Name + ": written by a climb and shared by its threads");
        }

        // The defect behind docs/82's "stalled" read: nothing said how far it was until every cell had ended.
        [Test]
        public void AReadSaysHowFarItIs()
        {
            string folder = Path.Combine(Path.GetTempPath(), "cryptforge-read-" + Guid.NewGuid().ToString("N"));
            var settings = new Dictionary<string, string>
            {
                ["FOUNDRY_OUT"] = folder, ["FOUNDRY_PARALLEL"] = "2", ["FOUNDRY_REALISM"] = "typical", ["WHOLE_FIRST"] = "1", ["WHOLE_SEEDS"] = "4",
                ["WHOLE_CONFIRM"] = null, ["WHOLE_HEROES"] = "hero_vanguard", ["WHOLE_COHORTS"] = "clumsy", ["WHOLE_LEVER"] = null, ["WHOLE_TAG"] = "t-"
            };
            Dictionary<string, string> were = settings.Keys.ToDictionary(k => k, Environment.GetEnvironmentVariable);
            CultureInfo culture = CultureInfo.CurrentCulture;
            try
            {
                foreach (KeyValuePair<string, string> s in settings)
                    Environment.SetEnvironmentVariable(s.Key, s.Value);
                new WholeClimbResearch().TheWholeClimb();
                string[] lines = File.ReadAllLines(Path.Combine(folder, "t-progress.txt"));
                Assert.That(lines[0], Is.EqualTo("seeds 1-4, 2 threads"));
                Assert.That(lines.Skip(1).Select(l => l.Split(',')[0]), Is.EqualTo(new[]
                {
                    "Vanguard clumsy: 1 of 4 climbs", "Vanguard clumsy: 2 of 4 climbs", "Vanguard clumsy: 3 of 4 climbs", "Vanguard clumsy: 4 of 4 climbs"
                }));
            }
            finally
            {
                foreach (KeyValuePair<string, string> s in were)
                    Environment.SetEnvironmentVariable(s.Key, s.Value);
                CultureInfo.CurrentCulture = culture;
                if (Directory.Exists(folder))
                    Directory.Delete(folder, true);
            }
        }

        [Test]
        public void AReadGoesOnWhileItsProgressIsHeldOpen()
        {
            string file = Path.Combine(Path.GetTempPath(), "cryptforge-progress-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                using (new FileStream(file, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
                    Assert.DoesNotThrow(() => WholeClimbResearch.Say(file, "lost\n"));
                WholeClimbResearch.Say(file, "said\n");
                Assert.That(File.ReadAllText(file), Is.EqualTo("said\n"));
            }
            finally
            {
                File.Delete(file);
            }
        }

        private static Dictionary<string, ulong> Shared(DescentSimulation.FoundryHero[] heroes, DescentSimulation.FoundryLevers levers,
            DescentSimulation.FoundryFloor chain)
        {
            var digests = new Dictionary<string, ulong>();
            foreach (Type type in typeof(ParallelClimbTests).Assembly.GetTypes())
            {
                // The compiler's own cache of lambdas that capture nothing: one of two equal delegates wins.
                if (type.ContainsGenericParameters || type.IsDefined(typeof(CompilerGeneratedAttribute), false) ||
                    type.Namespace == null || !type.Namespace.StartsWith("Cryptforge", StringComparison.Ordinal))
                    continue;
                foreach (FieldInfo f in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!f.IsLiteral)
                        digests.Add(type.FullName + "." + f.Name, Digest(f.GetValue(null)));
            }
            digests.Add("the levers", Digest(levers));
            digests.Add("the floors", Digest(chain));
            for (int i = 0; i < heroes.Length; i++)
                digests.Add("the hero " + heroes[i].Id, Digest(heroes[i]));
            return digests;
        }

        // Everything `root` reaches, in the order first reached: the game's own objects field by field, arrays, collections and
        // delegates' targets. The runtime's other objects (a culture, a regex) are named only: they keep caches of their own,
        // made for sharing.
        private static ulong Digest(object root)
        {
            var ids = new Dictionary<object, int>(ReferenceEqualityComparer.Instance);
            var order = new List<object>();
            ulong hash = 14695981039346656037UL;

            void Add(string text)
            {
                foreach (char c in text)
                    hash = (hash ^ c) * 1099511628211UL;
                hash = (hash ^ 0xffff) * 1099511628211UL;
            }

            void Value(object value)
            {
                switch (value)
                {
                    case null: Add("null"); return;
                    case string s: Add(s); return;
                    case float f: Add(BitConverter.SingleToInt32Bits(f).ToString(CultureInfo.InvariantCulture)); return;
                    case double d: Add(BitConverter.DoubleToInt64Bits(d).ToString(CultureInfo.InvariantCulture)); return;
                    case MemberInfo m: Add(m.ToString()); return;
                }
                Type type = value.GetType();
                if (type.IsPrimitive || type.IsEnum || type == typeof(decimal))
                {
                    Add(Convert.ToString(value, CultureInfo.InvariantCulture));
                    return;
                }
                if (type.IsValueType)
                {
                    Members(value, type);
                    return;
                }
                if (!ids.TryGetValue(value, out int id))
                {
                    id = order.Count;
                    ids.Add(value, id);
                    order.Add(value);
                }
                Add("#" + id.ToString(CultureInfo.InvariantCulture));
            }

            void Members(object owner, Type type)
            {
                for (Type t = type; t != null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType)
                    foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        Value(f.GetValue(owner));
            }

            Value(root);
            for (int i = 0; i < order.Count; i++)
            {
                object o = order[i];
                Type type = o.GetType();
                Add(type.FullName ?? type.Name);
                if (o is Delegate call)
                    foreach (Delegate one in call.GetInvocationList())
                    {
                        Value(one.Method);
                        Value(one.Target);
                    }
                else if (o is IEnumerable items && (type.IsArray || type.Namespace == null || type.Namespace.StartsWith("System.Collections", StringComparison.Ordinal)))
                    foreach (object item in items)
                        Value(item);
                else if (type.Namespace == null || type.Namespace.StartsWith("Cryptforge", StringComparison.Ordinal) || type == typeof(Random) ||
                         type.IsGenericType)
                    Members(o, type);
            }
            return hash;
        }
    }
}
