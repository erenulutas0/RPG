using System.Collections.Generic;
using System.Linq;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression.Achievements;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/76 section 3.2: the live scene's moments and small rules, and what the player sees of them - the notices' queue
    // and the achievements page - without Unity.
    public sealed class AchievementLiveTests
    {
        private const string Vanguard = AchievementCatalogue.Vanguard, Ilya = AchievementCatalogue.Ilya;
        private static readonly string[] Shipped = { Vanguard, Ilya };

        private AchievementEngine _engine;
        private List<string> _granted;

        private AchievementRunFeed Feed(string hero = Vanguard, string run = "r1", bool relic = false)
        {
            _engine ??= new AchievementEngine(AchievementCatalogue.All());
            _granted = new List<string>();
            var feed = new AchievementRunFeed(run, hero, relic, e => _granted.AddRange(_engine.Feed(e)));
            feed.Started(0);
            feed.EnteredFloor(1, AchievementCatalogue.Foundry, 0);
            return feed;
        }

        [SetUp]
        public void SetUp() => _engine = null;

        // ---- What is shown is what can be earned ----

        [Test]
        public void TheReleasesThirtyFourAreAllTold()
        {
            List<AchievementDefinition> release = AchievementLive.For(Shipped);
            Assert.That(release, Has.Count.EqualTo(34));
            Assert.That(release.Count(d => d.HeroId == Vanguard), Is.EqualTo(9));
            Assert.That(release.Count(d => d.HeroId == Ilya), Is.EqualTo(9));
            HashSet<string> all = AchievementCatalogue.All().Select(d => d.Id).ToHashSet();
            Assert.That(AchievementLive.UntoldIds.Where(id => !all.Contains(id)), Is.Empty);
            Assert.That(AchievementCatalogue.All().Where(d => AchievementLive.UntoldIds.Contains(d.Id)).Select(d => d.HeroId).Distinct(),
                Is.EquivalentTo(new[] { AchievementCatalogue.Nix, AchievementCatalogue.Orr, AchievementCatalogue.Tess }));
        }

        [Test]
        public void EveryToldAchievementHasItsWords()
        {
            foreach (AchievementDefinition d in AchievementCatalogue.All())
            {
                Assert.That(AchievementWords.Has(d.Id), Is.EqualTo(AchievementLive.IsTold(d.Id)), d.Id);
                if (AchievementLive.IsTold(d.Id))
                    Assert.That(AchievementWords.Name(d.Id).Length, Is.InRange(3, 26), d.Id);
            }
            Assert.That(AchievementWords.Name("ach_not_there"), Is.EqualTo("ach_not_there"));
            Assert.That(AchievementWords.Description(null), Is.Empty);
        }

        // Every one of the 34 is granted by the feed's own moments, as the service sends them.
        [Test]
        public void TheVanguardsNineAreEarnedByTheirMoments()
        {
            AchievementRunFeed feed = Feed();
            feed.Survived(60, 60000);
            for (int i = 0; i < 20; i++)
                feed.Killed("enemy_grunt", AchievementFacts.BySword, null, 61000);
            feed.Struck("ability_forge_burst", 5, AchievementFacts.None, "cast1", 62000);
            feed.Picked("upgrade_armor", 5, 63000);
            feed.Crowded(12, 75000);
            for (int i = 0; i < 4; i++)
                feed.Mitigated("ability_iron_resolve", "cast2", 10, 76000);
            feed.RelicTriggered("relic_second_wind", 77000);
            feed.Killed("enemy_captain", AchievementFacts.Elite | AchievementFacts.BySword, null, 78000);
            feed.FelledBoss(AchievementCatalogue.Warden, AchievementFacts.HarmRead, 79000);
            feed.ClearedFloor(80000);
            Assert.That(_granted.Where(id => id.StartsWith("ach_vanguard_")).ToList(), Has.Count.EqualTo(9));
        }

        [Test]
        public void IlyasNineAreEarnedByTheirMoments()
        {
            AchievementRunFeed feed = Feed(Ilya);
            for (int i = 0; i < 10; i++)
                feed.Lit("foe" + i, 1000);
            feed.DodgedPit(1500);
            for (int i = 0; i < 3; i++)
                feed.Killed("enemy_grunt", AchievementFacts.ByBurn, null, 2000);
            feed.Struck("ability_crucible_vent", 5, AchievementFacts.Burning, "cast1", 3000);
            for (int i = 0; i < 4; i++)
                feed.Caught("foe" + i, "fall1", 3500);
            feed.Killed("enemy_captain", AchievementFacts.Elite | AchievementFacts.DuringSigil, null, 4000);
            for (int i = 0; i < 10; i++)
                feed.Killed("enemy_grunt", AchievementFacts.ByVent, "cast2", 5000);
            feed.Erupted(5, false, 6000);
            feed.FelledBoss(AchievementCatalogue.Warden, AchievementFacts.HarmRead | AchievementFacts.ByBurn, 7000);
            feed.ClearedFloor(8000);
            Assert.That(_granted.Where(id => id.StartsWith("ach_ilya_")).ToList(), Has.Count.EqualTo(9));
        }

        [Test]
        public void TheGeneralSixteenAreEarnedByTheirMoments()
        {
            AchievementRunFeed feed = Feed(relic: true);
            feed.UsedForge(1000);
            feed.Erupted(5, true, 1500);
            feed.DodgedSlam(AchievementCatalogue.Warden, true, 2000);
            feed.FelledBoss(AchievementCatalogue.Warden, AchievementFacts.None, 3000);
            feed.ClearedFloor(3500);
            feed.EnteredFloor(2, AchievementCatalogue.Vaults, 4000);
            feed.Evolved(4500);
            feed.ClearedFloor(5000);
            feed.Extracted(false, 6000);
            feed.Ended(false, 6000);
            feed = Feed(run: "r2");
            for (int i = 0; i < 3; i++)
                feed.TookAltar(1000);
            feed.Extracted(false, 2000);
            feed = Feed(run: "r3");
            feed.WalkedOut(45, 1000);
            feed.Ended(true, 2000);
            feed.OpenedAnvil(2000);
            Assert.That(_engine.Granted.Where(id => AchievementCatalogue.All().First(d => d.Id == id).HeroId == null).ToList(), Has.Count.EqualTo(16));
        }

        // A kill's facts are read as the same tags however they are combined, and nothing is granted by the wrong ones.
        [Test]
        public void FactsAreReadApart()
        {
            AchievementRunFeed feed = Feed(Ilya);
            feed.Killed("enemy_captain", AchievementFacts.Elite, null, 1000);
            feed.Killed("enemy_grunt", AchievementFacts.DuringSigil, null, 1000);
            Assert.That(_engine.IsGranted("ach_ilya_too_hot_to_hold"), Is.False);
            feed.DodgedSlam(AchievementCatalogue.Warden, false, 2000);
            Assert.That(_engine.IsGranted("ach_dont_blink"), Is.False);
            feed.Struck("ability_crucible_vent", 4, AchievementFacts.Burning, "cast1", 3000);
            feed.Struck("ability_crucible_vent", 4, AchievementFacts.Burning, "cast2", 4000);
            Assert.That(_engine.IsGranted("ach_ilya_a_little_venting"), Is.False);
        }

        // ---- The small rules ----

        [Test]
        public void TheCrowdsSecondsAreInARow()
        {
            var watch = new AchievementCrowdWatch();
            var told = new List<long>();
            void Hold(int quarters, int foes)
            {
                for (int i = 0; i < quarters; i++)
                {
                    long whole = watch.Step(AchievementCrowdWatch.Period, foes);
                    if (whole > 0)
                        told.Add(whole);
                }
            }
            Hold(44, 8);
            Assert.That(told, Is.EqualTo(Enumerable.Range(1, 11).Select(i => (long)i)), "once a second");
            Hold(1, 7);
            Hold(44, 12);
            Assert.That(told.Max(), Is.EqualTo(11), "a second with seven starts it over");
            Hold(4, 8);
            Assert.That(told.Last(), Is.EqualTo(12));
        }

        [Test]
        public void ThePitIsDodgedOnlyFromInsideItsBand()
        {
            var dodge = new AchievementPitDodge();
            dodge.Step(false, true);
            Assert.That(dodge.Spill(false), Is.False, "in the band before it glowed");
            dodge.Step(true, false);
            Assert.That(dodge.Spill(false), Is.False, "never in it");
            dodge.Step(true, true);
            dodge.Step(true, false);
            Assert.That(dodge.Spill(false), Is.True);
            Assert.That(dodge.Spill(false), Is.False, "once a spill");
            dodge.Step(true, true);
            Assert.That(dodge.Spill(true), Is.False, "burnt");
            dodge.Step(true, true);
            dodge.Step(false, false);
            dodge.Step(true, false);
            Assert.That(dodge.Spill(false), Is.False, "the glow went and came again");
        }

        [Test]
        public void ASlamIsDodgedAtTheLastMomentOrNot()
        {
            var dodge = new AchievementSlamDodge();
            dodge.Marked();
            Assert.That(dodge.Missed(), Is.False, "never inside");
            dodge.Marked();
            dodge.Step(.7f, true);
            dodge.Step(.2f, false);
            dodge.Step(.05f, false);
            Assert.That(dodge.Missed(), Is.True);
            dodge.Marked();
            dodge.Step(.5f, true);
            dodge.Step(.4f, false);
            Assert.That(dodge.Missed(), Is.False, "out in good time");
        }

        [Test]
        public void KeptHealthAddsUpInWholePoints()
        {
            var kept = new AchievementKeptPoints();
            long total = 0;
            for (int i = 0; i < 9; i++)
                total += kept.Add("cast1", .5f);
            Assert.That(total, Is.EqualTo(4));
            Assert.That(kept.Add("cast2", .5f), Is.Zero, "the last cast's half does not carry over");
            Assert.That(kept.Add("cast2", 40.5f), Is.EqualTo(41));
            Assert.That(kept.Add("cast2", float.NaN) + kept.Add("cast2", -3f), Is.Zero);
        }

        // ---- The notices' queue ----

        private static List<(float At, string Id, int More)> Play(AchievementToastQueue queue, float seconds, System.Func<float, bool> blocked = null)
        {
            const float step = 1f / 30f;
            var began = new List<(float, string, int)>();
            for (float t = 0f; t < seconds; t += step)
            {
                if (queue.Step(step, blocked != null && blocked(t)))
                    began.Add((t, queue.Id, queue.More));
            }
            return began;
        }

        [Test]
        public void TwoNoticesComeFiveSecondsApart()
        {
            var queue = new AchievementToastQueue();
            queue.Add("a");
            queue.Add("b");
            queue.Add(null);
            List<(float At, string Id, int More)> began = Play(queue, 12f);
            Assert.That(began.Select(b => (b.Id, b.More)), Is.EqualTo(new[] { ("a", 0), ("b", 0) }));
            Assert.That(began[0].At, Is.LessThan(.05f), "the first at once");
            Assert.That(began[1].At - began[0].At, Is.EqualTo(AchievementToastQueue.Spacing).Within(.05f));
            Assert.That((queue.Id, queue.Shown), Is.EqualTo(((string)null, 0f)));
        }

        [Test]
        public void ThreeWaitingGoAsOne()
        {
            var queue = new AchievementToastQueue();
            queue.Add("a");
            queue.Step(.01f, false);
            Assert.That((queue.Id, queue.More), Is.EqualTo(("a", 0)));
            foreach (string id in new[] { "b", "c", "d", "e" })
                queue.Add(id);
            List<(float At, string Id, int More)> began = Play(queue, 20f);
            Assert.That(began.Select(b => (b.Id, b.More)), Is.EqualTo(new[] { ("b", 3) }));
            Assert.That(queue.Waiting, Is.Zero);
        }

        [Test]
        public void ANoticeFadesInHoldsAndFadesOut()
        {
            var queue = new AchievementToastQueue();
            queue.Add("a");
            queue.Step(.02f, false);
            Assert.That(queue.Shown, Is.Zero.Within(.001f));
            queue.Step(.125f, false);
            Assert.That(queue.Shown, Is.EqualTo(.5f).Within(.01f));
            queue.Step(2.6f, false);
            Assert.That(queue.Shown, Is.EqualTo(1f));
            queue.Step(.225f, false);
            Assert.That(queue.Shown, Is.EqualTo(.5f).Within(.01f));
            queue.Step(.25f, false);
            Assert.That(queue.Id, Is.Null);
        }

        // Held back while the boss walks out, and nothing moves while the run's time stands (a pause, an open choice).
        [Test]
        public void ANoticeWaitsForTheRevealAndTheRunsTime()
        {
            var queue = new AchievementToastQueue();
            queue.Add("a");
            Assert.That(Play(queue, 6f, t => t < 3f)[0].At, Is.EqualTo(3f).Within(.05f));
            queue.Clear();
            queue.Add("b");
            for (int i = 0; i < 100; i++)
                Assert.That(queue.Step(0f, false), Is.False);
            Assert.That(queue.Waiting, Is.EqualTo(1));
            queue.Clear();
            Assert.That(Play(queue, 10f), Is.Empty, "the run's end drops them");
        }

        // The run's first grant comes in its first frame, and the walking hint .8 s later: the notice comes after the hint,
        // and the next hint after the notice. Nothing is lost, and a hint that never ended would hold it MaxWait at the most.
        [Test]
        public void ANoticeGivesWayToANewPlayersHint()
        {
            const float step = 1f / 30f;
            foreach (float walksFrom in new[] { .3f, 3f, 1000f })
            {
                var queue = new AchievementToastQueue();
                var guide = new FirstRunGuide(new FirstRunRecord(true), "ability_forge_burst");
                queue.Add("a");
                float noticeAt = -1f, skillAt = -1f;
                bool sawMove = false;
                for (float t = 0f; t < 30f; t += step)
                {
                    if (queue.Step(step, false, guide.Speaks))
                        noticeAt = t;
                    guide.Step(new FirstRunMoment { Delta = step, Blocked = queue.Id != null, Walked = t < walksFrom ? 0f : 5f,
                        StaminaFraction = 1f, SkillReady = true, EnemyInReach = true });
                    Assert.That(guide.Current != null && queue.Id != null, Is.False, $"both at {t:0.00} s");
                    sawMove |= guide.Current == FirstRunRecord.Move;
                    if (skillAt < 0f && guide.Current != null && guide.Current != FirstRunRecord.Move)
                        skillAt = t;
                }
                Assert.That(sawMove, Is.EqualTo(walksFrom > FirstRunGuide.MoveFrom), "walked before it was asked to");
                Assert.That(noticeAt, Is.InRange(walksFrom > 1f ? FirstRunGuide.MoveFrom : 0f, FirstRunGuide.MoveFrom + FirstRunGuide.MoveSeconds + .1f));
                Assert.That(skillAt, Is.GreaterThan(noticeAt));
            }
            Assert.That(AchievementToastQueue.MaxWait, Is.GreaterThan(FirstRunGuide.MoveFrom + FirstRunGuide.MoveSeconds));
            var held = new AchievementToastQueue();
            held.Add("b");
            float waited = 0f;
            while (!held.Step(step, false, true) && waited < 60f)
                waited += step;
            Assert.That(waited, Is.EqualTo(AchievementToastQueue.MaxWait).Within(.1f));
            Assert.That(held.Id, Is.EqualTo("b"));
        }

        // ---- The page ----

        private static AchievementSave Saved(long runs, IEnumerable<string> granted, IEnumerable<string> seen = null,
            IEnumerable<(string Id, long Value)> bests = null, IEnumerable<(string Id, long Run)> grantRuns = null) => new AchievementSave
        {
            granted = granted.ToArray(), seen = (seen ?? new string[0]).ToArray(), runs = runs, lastRun = "r" + runs,
            bests = (bests ?? new (string, long)[0]).Select(b => new AchievementSave.LifetimeEntry { key = b.Item1, value = b.Item2 }).ToArray(),
            grantRuns = (grantRuns ?? new (string, long)[0]).Select(b => new AchievementSave.LifetimeEntry { key = b.Item1, value = b.Item2 }).ToArray()
        };

        private static AchievementEngine Engine(AchievementSave save = null) => new AchievementEngine(AchievementCatalogue.All(), save);

        [Test]
        public void ThePageCountsOnlyTheHeroesThatCanBePlayed()
        {
            AchievementEngine engine = Engine(Saved(2, new[] { "ach_vanguard_first_shift", "ach_first_footstep", "ach_nix_never_there" },
                grantRuns: new[] { ("ach_vanguard_first_shift", 1L), ("ach_first_footstep", 2L), ("ach_nix_never_there", 2L) }));
            var page = new AchievementPage(engine, Shipped);
            Assert.That((page.Earned, page.Total, page.ThisRun), Is.EqualTo((2, 34, 1)));
            Assert.That(page.Chips.Select(c => (c.HeroId, c.Earned, c.Total)), Is.EqualTo(new[] { (Vanguard, 1, 9), (Ilya, 0, 9), (null, 1, 16) }));
            var alone = new AchievementPage(engine, new[] { Vanguard });
            Assert.That(alone.Total, Is.EqualTo(25));
            var withBeacon = new AchievementPage(engine, new[] { Vanguard, "hero_beaconkeeper" });
            Assert.That(withBeacon.Chips, Has.Count.EqualTo(2), "no achievements, no filter");
            Assert.That(new AchievementPage(engine, null).Total, Is.EqualTo(16));
        }

        [Test]
        public void TheRowsStandInTheirOrder()
        {
            AchievementEngine engine = Engine(Saved(9,
                new[] { "ach_vanguard_first_shift", "ach_vanguard_hammer_time", "ach_vanguard_no_easy_debt" },
                new[] { "ach_vanguard_first_shift", "ach_vanguard_hammer_time" },
                new[] { ("ach_vanguard_proper_form", 5L), ("ach_vanguard_iron_resolve", 26L), ("ach_vanguard_hard_as_iron", 0L) },
                new[] { ("ach_vanguard_first_shift", 1L), ("ach_vanguard_hammer_time", 4L), ("ach_vanguard_no_easy_debt", 9L) }));
            var page = new AchievementPage(engine, Shipped);
            IReadOnlyList<AchievementRow> rows = page.Rows(Vanguard);
            Assert.That(rows.Select(r => r.Id), Is.EqualTo(new[]
            {
                "ach_vanguard_no_easy_debt", "ach_vanguard_iron_resolve", "ach_vanguard_proper_form",
                "ach_vanguard_hard_as_iron", "ach_vanguard_hold_the_door", "ach_vanguard_a_second_door", "ach_vanguard_the_unbroken_watch",
                "ach_vanguard_hammer_time", "ach_vanguard_first_shift"
            }));
            Assert.That((rows[0].State, rows[0].ThisRun, rows[0].HasBar), Is.EqualTo((AchievementRowState.New, true, false)));
            Assert.That((rows[1].Value, rows[1].Threshold), Is.EqualTo((26L, 40L)));
            Assert.That(rows[1].Fill, Is.EqualTo(.65f).Within(.001f));
            Assert.That(rows[3].State, Is.EqualTo(AchievementRowState.Locked));
            Assert.That((rows[7].State, rows[7].Run, rows[7].ThisRun), Is.EqualTo((AchievementRowState.Earned, 4L, false)));
        }

        // New for this opening, however often its list is shown again; plain earned at the next.
        [Test]
        public void ANewRowIsNewOnce()
        {
            AchievementEngine engine = Engine(Saved(1, new[] { "ach_first_footstep", "ach_ilya_ash_to_ash" }));
            Assert.That(AchievementPage.Unseen(engine, Shipped), Is.EqualTo(2));
            Assert.That(AchievementPage.Unseen(engine, new[] { Vanguard }), Is.EqualTo(1), "Ilya cannot be played yet");
            var page = new AchievementPage(engine, Shipped);
            Assert.That(page.StartChip(Vanguard), Is.EqualTo(1), "the Vanguard has nothing new, Ilya has");
            Assert.That(page.StartChip(Ilya), Is.EqualTo(1));
            Assert.That(page.Rows(null)[0].State, Is.EqualTo(AchievementRowState.New));
            Assert.That(page.Rows(null)[0].State, Is.EqualTo(AchievementRowState.New));
            Assert.That(AchievementPage.Unseen(engine, Shipped), Is.EqualTo(1), "Ilya's list was not opened");
            var again = new AchievementPage(engine, Shipped);
            Assert.That(again.Rows(null).Last().State, Is.EqualTo(AchievementRowState.Earned));
            Assert.That(again.StartChip("hero_not_there"), Is.EqualTo(1));
            again.Rows(Ilya);
            Assert.That(new AchievementPage(engine, Shipped).StartChip(Vanguard), Is.Zero, "nothing new anywhere: the forge's hero");
        }

        // The pit's five on a floor, and the hero burnt on it: the count is there, the achievement is not.
        [Test]
        public void ABarNeverSaysMoreThanItTakes()
        {
            AchievementEngine engine = Engine(Saved(1, new string[0], bests: new[] { ("ach_ilya_no_fuel_wasted", 9L), ("ach_what_could_go_wrong", 1L) }));
            AchievementRow row = new AchievementPage(engine, Shipped).Rows(Ilya)[0];
            Assert.That((row.Id, row.Value, row.Threshold, row.Fill), Is.EqualTo(("ach_ilya_no_fuel_wasted", 5L, 5L, 1f)));
            AchievementRow altar = new AchievementPage(engine, Shipped).Rows(null).First(r => r.Id == "ach_what_could_go_wrong");
            Assert.That(altar.State, Is.EqualTo(AchievementRowState.Locked), "one of two is no bar");
        }

        // Every badge has the game's own icon but the eight about a place or a choice (their emblems are a later art task).
        [Test]
        public void TheBadgesIconsAreTheirOwn()
        {
            string[] without = AchievementLive.All().Select(d => d.Id).Where(id => AchievementIcons.IconOf(id) == null).ToArray();
            Assert.That(without, Is.EquivalentTo(new[]
            {
                "ach_first_footstep", "ach_the_furnace_remembers", "ach_a_better_bargain", "ach_what_could_go_wrong", "ach_no_more_waiting",
                "ach_upward_bound", "ach_a_quiet_bell", "ach_the_unpaid_debt"
            }));
            Assert.That(AchievementLive.All(), Has.Count.EqualTo(45));
            Assert.That(AchievementIcons.IconOf(null), Is.Null);
        }
    }
}
