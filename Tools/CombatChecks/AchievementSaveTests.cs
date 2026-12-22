using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Progression.Achievements;
using Cryptforge.Save;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/76 sections 1 and 5: the progress an achievement shows, the run that granted it, and achievements.json.
    public sealed class AchievementSaveTests
    {
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "cryptforge-achievements", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            AchievementStore.ForgetUnsaved();
        }

        [TearDown]
        public void TearDown()
        {
            AchievementStore.ForgetUnsaved();
            Directory.Delete(_folder, true);
        }

        private string PathOf(string extension = "") => Path.Combine(_folder, AchievementStore.FileName + extension);

        private static AchievementEngine Engine(AchievementSave save = null) => new AchievementEngine(AchievementCatalogue.All(), save);

        private static AchievementEvent E(string kind, long seq, string run = "r1", string hero = AchievementCatalogue.Vanguard, long ms = 0,
            string subject = null, string target = null, string group = null, long value = 0, params string[] tags) =>
            new AchievementEvent(kind, run, seq, ms, hero, AchievementCatalogue.Foundry, subject, target, group, value, tags);

        private static long Best(AchievementEngine engine, string id)
        {
            Assert.That(engine.TryProgress(id, out long value, out _), Is.True, id);
            return value;
        }

        // Counts and thresholds: a check of one, of many, and none at all.
        [Test]
        public void ProgressReadsTheFirstAtLeastCheck()
        {
            AchievementEngine engine = Engine();
            Assert.That(engine.TryProgress("ach_vanguard_proper_form", out long value, out long threshold), Is.True);
            Assert.That((value, threshold), Is.EqualTo((0L, 20L)));
            Assert.That(engine.TryProgress("ach_the_unpaid_debt", out _, out threshold), Is.True, "the second check is the at-least one");
            Assert.That(threshold, Is.EqualTo(2));
            Assert.That(engine.TryProgress("ach_a_better_bargain", out _, out threshold), Is.False, "an event, no count");
            Assert.That(threshold, Is.Zero);
            Assert.That(engine.TryProgress("ach_a_quiet_bell", out _, out _), Is.False, "only a none-of check");
            Assert.That(engine.TryProgress("ach_not_there", out _, out _), Is.False);
            Assert.That(engine.TryProgress(null, out _, out _), Is.False);
        }

        // The best of any one run: a shorter run after it does not lower it, a longer one raises it, and runs do not add up.
        [Test]
        public void ABestIsOneRunsAndNeverFalls()
        {
            AchievementEngine engine = Engine();
            for (int i = 1; i <= 7; i++)
                engine.Feed(E(AchievementEvents.EnemyKilled, i, "r1", tags: "by_sword"));
            Assert.That(Best(engine, "ach_vanguard_proper_form"), Is.EqualTo(7));
            for (int i = 1; i <= 3; i++)
                engine.Feed(E(AchievementEvents.EnemyKilled, i, "r2", tags: "by_sword"));
            Assert.That(Best(engine, "ach_vanguard_proper_form"), Is.EqualTo(7));
            for (int i = 1; i <= 9; i++)
                engine.Feed(E(AchievementEvents.EnemyKilled, i, "r3", tags: "by_sword"));
            Assert.That(Best(engine, "ach_vanguard_proper_form"), Is.EqualTo(9));
            Assert.That(engine.IsGranted("ach_vanguard_proper_form"), Is.False);
        }

        // Kills after a cast are not progress to "twenty before any cast": the bar would stand full on a locked row.
        [Test]
        public void ABestCountsOnlyWhileNothingForbiddenHappened()
        {
            AchievementEngine engine = Engine();
            for (int i = 1; i <= 4; i++)
                engine.Feed(E(AchievementEvents.EnemyKilled, i, tags: "by_sword"));
            engine.Feed(E(AchievementEvents.AbilityCast, 5, subject: "ability_forge_burst"));
            for (int i = 6; i <= 40; i++)
                engine.Feed(E(AchievementEvents.EnemyKilled, i, tags: "by_sword"));
            Assert.That(Best(engine, "ach_vanguard_proper_form"), Is.EqualTo(4));
            Assert.That(engine.IsGranted("ach_vanguard_proper_form"), Is.False);
        }

        // A windowed count's best is the most it held at once.
        [Test]
        public void AWindowsBestIsWhatItHeldAtOnce()
        {
            AchievementEngine engine = Engine();
            foreach ((int seq, long ms) in new[] { (1, 0L), (2, 1000L), (3, 9000L) })
                engine.Feed(E(AchievementEvents.EnemyKilled, seq, hero: AchievementCatalogue.Ilya, ms: ms, tags: "by_burn"));
            Assert.That(Best(engine, "ach_ilya_ash_to_ash"), Is.EqualTo(2));
        }

        // The run at each grant, across a reload; the same run read again after a kill (docs/75) is the same number.
        [Test]
        public void TheRunOfAGrantIsKept()
        {
            AchievementEngine engine = Engine();
            engine.Feed(E(AchievementEvents.RunStarted, 1, "r1"));
            engine.Feed(E(AchievementEvents.AltarTaken, 1, "r2"));
            Assert.That(engine.GrantedInRun("ach_a_better_bargain"), Is.EqualTo(2));
            Assert.That(engine.GrantedInRun("ach_open_for_business"), Is.Zero);
            Assert.That(engine.GrantedInRun(null), Is.Zero);
            AchievementEngine resumed = Engine(engine.Save());
            resumed.Feed(E(AchievementEvents.ForgeUsed, 1, "r2"));
            Assert.That(resumed.GrantedInRun("ach_open_for_business"), Is.EqualTo(2), "the same run, resumed");
            resumed.Feed(E(AchievementEvents.ChestOpened, 1, "r3"));
            Assert.That(resumed.RunNumber, Is.EqualTo(3));
            Assert.That(resumed.GrantedInRun("ach_a_better_bargain"), Is.EqualTo(2));
        }

        // docs/73 8.8: "no chest opened" was granted falsely on a climb resumed after a kill, its second half read alone.
        [Test]
        public void AResumedRunRemembersWhatItForbids()
        {
            AchievementEngine engine = Engine();
            engine.Feed(E(AchievementEvents.ChestOpened, 1));
            engine.Feed(E(AchievementEvents.AltarTaken, 2));
            engine.Feed(E(AchievementEvents.FloorCompleted, 3, subject: AchievementCatalogue.Foundry));
            engine.KeepRun(2);
            new AchievementStore(_folder).Save(engine.Save());
            // Lost with the kill: the resumed floor is played again from its start, so it must not count twice.
            engine.Feed(E(AchievementEvents.AltarTaken, 4));

            AchievementEngine resumed = Engine(new AchievementStore(_folder).Load());
            resumed.ResumeRun("r1", 2, out bool known);
            Assert.That(known, Is.True);
            resumed.Feed(E(AchievementEvents.AltarTaken, 1));
            resumed.Feed(E(AchievementEvents.FloorCompleted, 2, subject: AchievementCatalogue.Vaults));
            resumed.Feed(E(AchievementEvents.BossKilled, 3, subject: AchievementCatalogue.Warden));
            resumed.Feed(E(AchievementEvents.ExtractCompleted, 4, subject: "gate"));
            Assert.That(resumed.IsGranted("ach_found_not_bought"), Is.False, "a chest before the gate");
            Assert.That(resumed.IsGranted("ach_the_unpaid_debt"), Is.False, "an altar before the gate");
            Assert.That(resumed.IsGranted("ach_double_or_nothing"), Is.False, "two altars, not three");
            Assert.That(resumed.RunNumber, Is.EqualTo(1));
            Assert.That(resumed.IsGranted("ach_no_more_waiting"), Is.True, "the rest is judged as ever");
        }

        // The same climb with nothing kept (it began before the achievements were on): the two are not judged at all, and the
        // next run is.
        [Test]
        public void ARunReadFromItsMiddleForbidsNothing()
        {
            AchievementEngine engine = Engine();
            engine.ResumeRun("r9", 2, out bool known);
            Assert.That(known, Is.False);
            engine.Feed(E(AchievementEvents.BossKilled, 1, "r9", subject: AchievementCatalogue.Warden));
            Assert.That(engine.IsGranted("ach_found_not_bought"), Is.False);
            Assert.That(engine.IsGranted("ach_no_more_waiting"), Is.True);
            // Nor is it any progress: a bar would show a run that may have broken the rule before.
            engine.Feed(E(AchievementEvents.FloorCompleted, 2, "r9", subject: AchievementCatalogue.Vaults));
            Assert.That(engine.TryProgress("ach_the_unpaid_debt", out long value, out _), Is.True);
            Assert.That(value, Is.Zero);
            engine.Feed(new AchievementEvent(AchievementEvents.FloorCompleted, "r9b", 1, 0, AchievementCatalogue.Vanguard, null,
                AchievementCatalogue.Vaults, partialRun: true));
            engine.TryProgress("ach_the_unpaid_debt", out value, out _);
            Assert.That(value, Is.Zero, "a feed that says its run is partial");
            engine.Feed(E(AchievementEvents.FloorCompleted, 1, "r9c", subject: AchievementCatalogue.Vaults));
            engine.TryProgress("ach_the_unpaid_debt", out value, out _);
            Assert.That(value, Is.EqualTo(1), "a whole run's");
            engine.Feed(E(AchievementEvents.BossKilled, 1, "r10", subject: AchievementCatalogue.Warden));
            Assert.That(engine.IsGranted("ach_found_not_bought"), Is.True);
        }

        // Seen from its middle once is seen from its middle for good: the gate after the resume keeps its counters, and a
        // second kill took them for the whole run's (docs/80 g1).
        [Test]
        public void ARunJoinedOnItsWayStaysSoOverTheNextGate()
        {
            AchievementEngine engine = Engine();
            engine.ResumeRun("r1", 2, out bool known);
            Assert.That(known, Is.False, "the switch came on mid-climb: the chest before it was never told");
            engine.Feed(E(AchievementEvents.AltarTaken, 1));
            engine.Feed(E(AchievementEvents.AltarTaken, 2));
            engine.Feed(E(AchievementEvents.FloorCompleted, 3, subject: AchievementCatalogue.Vaults));
            engine.KeepRun(3);

            AchievementEngine resumed = Engine(engine.Save());
            resumed.ResumeRun("r1", 3, out known);
            Assert.That(known, Is.False);
            resumed.Feed(E(AchievementEvents.BossKilled, 1, subject: AchievementCatalogue.Warden));
            Assert.That(resumed.IsGranted("ach_found_not_bought"), Is.False);
            resumed.Feed(E(AchievementEvents.AltarTaken, 2));
            resumed.Feed(E(AchievementEvents.ExtractCompleted, 3, subject: "gate"));
            Assert.That(resumed.IsGranted("ach_double_or_nothing"), Is.True, "what it did count still adds up");
        }

        // A player with everything else earned, who opened nothing: no counter stands at the gate, and the run was still seen
        // whole (docs/80 g2).
        [Test]
        public void AGateWithNothingCountedIsStillKnown()
        {
            var save = new AchievementSave { granted = AchievementCatalogue.All().Select(d => d.Id).Where(id => id != "ach_found_not_bought").ToArray() };
            AchievementEngine engine = Engine(save);
            engine.Feed(E(AchievementEvents.FloorCompleted, 1, subject: AchievementCatalogue.Foundry));
            engine.KeepRun(2);
            new AchievementStore(_folder).Save(engine.Save());

            AchievementEngine resumed = Engine(new AchievementStore(_folder).Load());
            resumed.ResumeRun("r1", 2, out bool known);
            Assert.That(known, Is.True);
            resumed.Feed(E(AchievementEvents.BossKilled, 1, subject: AchievementCatalogue.Warden));
            Assert.That(resumed.IsGranted("ach_found_not_bought"), Is.True);
        }

        // The two files are written one after the other and either can be a gate behind (a kill between them, a damaged
        // checkpoint's backup, a write that failed): the counters of another gate are not this one's (docs/80 g3).
        [TestCase(3, 2, TestName = "TheCountersOfALaterGateAreNotTaken")]
        [TestCase(2, 3, TestName = "TheCountersOfAnEarlierGateAreNotTaken")]
        public void TheCountersOfAnotherGateAreNotTaken(int kept, int resumedAt)
        {
            AchievementEngine engine = Engine();
            engine.Feed(E(AchievementEvents.AltarTaken, 1));
            engine.Feed(E(AchievementEvents.AltarTaken, 2));
            engine.KeepRun(kept);

            AchievementEngine resumed = Engine(engine.Save());
            resumed.ResumeRun("r1", resumedAt, out bool known);
            Assert.That(known, Is.False);
            resumed.Feed(E(AchievementEvents.AltarTaken, 1));
            resumed.Feed(E(AchievementEvents.BossKilled, 2, subject: AchievementCatalogue.Warden));
            resumed.Feed(E(AchievementEvents.ExtractCompleted, 3, subject: "gate"));
            Assert.That(resumed.IsGranted("ach_double_or_nothing"), Is.False, "the floor's altar was counted before, and is taken again");
            Assert.That(resumed.IsGranted("ach_found_not_bought"), Is.False);
            Assert.That(resumed.RunNumber, Is.EqualTo(1), "the same run still");
        }

        [Test]
        public void WantsAsksOnlyForWhatCanStillBeEarned()
        {
            AchievementEngine engine = Engine();
            Assert.That(engine.Wants(AchievementEvents.EnemyHit, AchievementCatalogue.Vanguard), Is.True, "Hammer Time");
            Assert.That(engine.Wants(AchievementCatalogue.SlamTurned, AchievementCatalogue.Vanguard), Is.False, "Nix's");
            for (int i = 0; i < 5; i++)
                engine.Feed(E(AchievementEvents.EnemyHit, i + 1, subject: "ability_forge_burst", target: "foe" + i, group: "cast1"));
            Assert.That(engine.IsGranted("ach_vanguard_hammer_time"), Is.True);
            Assert.That(engine.Wants(AchievementEvents.EnemyHit, AchievementCatalogue.Vanguard), Is.False);
            Assert.That(engine.Wants(AchievementEvents.AbilityCast, AchievementCatalogue.Vanguard), Is.True, "Proper Form's counter");
        }

        // Versions 1 and 2 read with nothing lost: what they granted stays, with no run number.
        [TestCase(1)]
        [TestCase(2)]
        public void AnOlderSectionLosesNothing(int version)
        {
            var old = new AchievementSave
            {
                version = version, granted = new[] { "ach_a_better_bargain", "ach_first_footstep" },
                lifetime = new[] { new AchievementSave.LifetimeEntry { key = "L|ach_the_furnace_remembers|deaths", value = 3 } },
                seen = version == 1 ? null : new[] { "ach_first_footstep" }, bests = null, grantRuns = null, lastRun = null
            };
            AchievementEngine engine = Engine(old);
            Assert.That(engine.Granted, Is.EquivalentTo(old.granted));
            Assert.That(engine.GrantedInRun("ach_first_footstep"), Is.Zero, "not known");
            Assert.That(engine.IsNew("ach_a_better_bargain"), Is.EqualTo(version == 2));
            Assert.That(Best(engine, "ach_vanguard_proper_form"), Is.Zero);
            AchievementSave saved = engine.Save();
            Assert.That(saved.version, Is.EqualTo(AchievementSave.CurrentVersion));
            Assert.That(saved.granted, Is.EquivalentTo(old.granted));
            Assert.That(saved.lifetime[0].value, Is.EqualTo(3));
            engine.Feed(E(AchievementCatalogue.AnvilOpened, 1));
            Assert.That(engine.IsGranted("ach_the_furnace_remembers"), Is.True, "the deaths before it");
        }

        // A damaged list never throws and never invents: no key, nothing or less, a run for an id not granted.
        [Test]
        public void OddEntriesAreDropped()
        {
            var odd = new AchievementSave
            {
                granted = new[] { "ach_a_better_bargain" },
                bests = new[]
                {
                    null, new AchievementSave.LifetimeEntry { key = "", value = 5 },
                    new AchievementSave.LifetimeEntry { key = "ach_vanguard_proper_form", value = -3 },
                    new AchievementSave.LifetimeEntry { key = "ach_hot_potato", value = 2 },
                    new AchievementSave.LifetimeEntry { key = "ach_hot_potato", value = 1 }
                },
                grantRuns = new[] { new AchievementSave.LifetimeEntry { key = "ach_first_footstep", value = 4 } }, runs = -8
            };
            AchievementEngine engine = Engine(odd);
            Assert.That(Best(engine, "ach_vanguard_proper_form"), Is.Zero);
            Assert.That(Best(engine, "ach_hot_potato"), Is.EqualTo(2));
            Assert.That(engine.GrantedInRun("ach_first_footstep"), Is.Zero);
            Assert.That(engine.RunNumber, Is.Zero);
        }

        private static AchievementSave Earned()
        {
            AchievementEngine engine = Engine();
            engine.Feed(E(AchievementEvents.AltarTaken, 1));
            for (int i = 2; i < 9; i++)
                engine.Feed(E(AchievementEvents.EnemyKilled, i, tags: "by_sword"));
            engine.MarkSeen("ach_a_better_bargain");
            engine.Feed(E(AchievementEvents.ForgeUsed, 9));
            engine.Feed(E(AchievementEvents.RunEnded, 10, subject: "death"));
            return engine.Save();
        }

        [Test]
        public void TheFileGivesBackEveryField()
        {
            AchievementSave save = Earned();
            new AchievementStore(_folder).Save(save);
            string text = File.ReadAllText(PathOf());
            Assert.That(SaveCheck.Holds(text), Is.True);
            Assert.That(text, Does.Contain("\"check\":\""));
            AchievementSave back = new AchievementStore(_folder).Load();
            Assert.That(AchievementStore.Write(back, 1), Is.EqualTo(AchievementStore.Write(save, 1)));
            Assert.That(back.granted, Is.EqualTo(new[] { "ach_a_better_bargain", "ach_open_for_business" }));
            Assert.That((back.runs, back.lastRun), Is.EqualTo((1L, "r1")));
            Assert.That(Engine(back).IsNew("ach_open_for_business"), Is.True);
        }

        [Test]
        public void NoFileIsNothingEarnedYet()
        {
            var store = new AchievementStore(_folder);
            AchievementSave save = store.Load();
            Assert.That(save.granted, Is.Empty);
            Assert.That(store.Problems, Is.Empty);
            Assert.That(File.Exists(PathOf()), Is.False, "reading writes nothing");
        }

        // One byte changed anywhere: the copy is skipped and the backup, the save before it, is read.
        [Test]
        public void AChangedFileFallsBackToTheBackup()
        {
            var store = new AchievementStore(_folder);
            AchievementSave first = Earned();
            store.Save(first);
            AchievementEngine engine = Engine(first);
            engine.Feed(E(AchievementEvents.ChestOpened, 11));
            engine.Feed(E(AchievementEvents.FloorEntered, 12, subject: AchievementCatalogue.Foundry));
            store.Save(engine.Save());
            string good = File.ReadAllText(PathOf());
            // The seal's own key is left alone: a text without one reads as an older build's (SaveCheck).
            for (int i = 0; i < good.LastIndexOf(",\"check\"", StringComparison.Ordinal); i += 7)
            {
                char[] bad = good.ToCharArray();
                bad[i] = bad[i] == 'x' ? 'y' : 'x';
                File.WriteAllText(PathOf(), new string(bad));
                AchievementSave back = new AchievementStore(_folder).Load();
                Assert.That(back.granted, Is.EqualTo(first.granted), "byte " + i);
            }
            File.WriteAllText(PathOf(), good);
            Assert.That(new AchievementStore(_folder).Load().granted, Has.Length.EqualTo(3));
        }

        // A newer build's file is neither read nor touched; what is earned meanwhile stands for the session.
        [Test]
        public void ANewerFileIsKeptAsItIs()
        {
            string newer = SaveCheck.Seal("{\"version\": 4, \"revision\": 9, \"granted\": [\"ach_from_tomorrow\"], \"shape\": {\"new\": 1}}");
            File.WriteAllText(PathOf(), newer);
            var store = new AchievementStore(_folder);
            AchievementSave save = store.Load();
            Assert.That(store.IsReadOnly, Is.True);
            Assert.That(save.granted, Is.Empty);
            store.Save(Earned());
            store.Save(Earned());
            Assert.That(File.ReadAllText(PathOf()), Is.EqualTo(newer));
            Assert.That(File.Exists(PathOf(".tmp")) || File.Exists(PathOf(".bak")), Is.False);
            Assert.That(store.Problems, Has.Count.EqualTo(2), "why, and once that nothing is written");
            var nextScene = new AchievementStore(_folder);
            Assert.That(nextScene.Load().granted, Has.Length.EqualTo(2), "held for the session");
            Assert.That(nextScene.IsReadOnly, Is.True);
            AchievementStore.ForgetUnsaved();
            Assert.That(new AchievementStore(_folder).Load().granted, Is.Empty);
        }

        // A write that fails is held, given back to the next scene and written by the next save that can.
        [Test]
        public void AFailedWriteIsHeldUntilOneLands()
        {
            var store = new AchievementStore(_folder);
            store.Save(new AchievementSave());
            Directory.CreateDirectory(PathOf(".tmp"));
            Assert.That(() => store.Save(Earned()), Throws.InstanceOf<Exception>());
            Assert.That(AchievementStore.HoldsUnsaved(_folder), Is.True);
            var next = new AchievementStore(_folder);
            AchievementSave held = next.Load();
            Assert.That(held.granted, Has.Length.EqualTo(2));
            Directory.Delete(PathOf(".tmp"));
            next.Save(held);
            Assert.That(AchievementStore.HoldsUnsaved(_folder), Is.False);
            Assert.That(new AchievementStore(_folder).Load().granted, Has.Length.EqualTo(2));
        }

        [TestCase("")]
        [TestCase("[]")]
        [TestCase("{}")]
        [TestCase("{\"version\": 0}")]
        [TestCase("{\"version\": \"3\"}")]
        [TestCase("{\"version\": 3, \"granted\": [")]
        public void AnUnreadableFileIsNothingEarned(string text)
        {
            File.WriteAllText(PathOf(), text);
            var store = new AchievementStore(_folder);
            Assert.That(store.Load().granted, Is.Empty);
            Assert.That(store.Problems, Has.Count.EqualTo(1));
            store.Save(Earned());
            Assert.That(new AchievementStore(_folder).Load().granted, Has.Length.EqualTo(2));
        }
    }
}
