using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Progression.Trials;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using Box = Cryptforge.UI.ResumeOfferLayout.Box;

namespace Cryptforge.Tests
{
    // docs/89, the trial of the day: the calendar, what a trial does to a run, its goals, the stamps with every trick of the
    // clock, their file, and where the parts stand. Pure, so Tools/CombatChecks runs it too; DailyTrialSimulationTests there
    // play the kinds and DailyTrialFlowTests (PlayMode) the scene.
    public sealed class DailyTrialTests
    {
        private const int Year = 400;
        private string _folder;

        [SetUp]
        public void Begin()
        {
            _folder = Path.Combine(Path.GetTempPath(), "cryptforge-trial-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            TrialStore.ForgetUnsaved();
        }

        [TearDown]
        public void End()
        {
            Loc.Reset();
            TrialStore.ForgetUnsaved();
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        private static int Day(int year, int month, int day) => TrialCalendar.DayOf(new DateTime(year, month, day, 13, 5, 0));

        // ---- The calendar. ----

        [Test]
        public void FourHundredDaysInARowEachHaveAWholeTrial()
        {
            int first = Day(2026, 12, 22);
            var seeds = new HashSet<int>();
            for (int day = first; day < first + Year; day++)
            {
                DailyTrial trial = TrialCalendar.For(day);
                Assert.That(trial.Day, Is.EqualTo(day));
                Assert.That(TrialCatalogue.Find(trial.Kind.Id), Is.SameAs(trial.Kind));
                Assert.That(trial.Kind.Objectives, Does.Contain(trial.Objective));
                Assert.That(seeds.Add(trial.Seed) && trial.Seed != 0, Is.True, "Every day its own seed.");
                Assert.That(TrialCalendar.For(day - 1).Kind, Is.Not.SameAs(trial.Kind), $"Day {day} repeats the day before it.");
                DailyTrial again = TrialCalendar.For(day);
                Assert.That((again.Kind, again.Objective, again.Seed), Is.EqualTo((trial.Kind, trial.Objective, trial.Seed)));
            }
        }

        // Before the epoch too: a phone whose clock fell back to 1970 still has a trial.
        [Test]
        public void EveryKindComesOnceABlockAndItsGoalsTakeTurns([Values(-20468, -8, 0, 352)] int start)
        {
            int count = TrialCatalogue.All.Count;
            start = (int)Math.Floor(start / (double)count) * count;
            for (int block = 0; block < 50; block++)
            {
                List<DailyTrial> days = Enumerable.Range(start + block * count, count).Select(TrialCalendar.For).ToList();
                CollectionAssert.AreEquivalent(TrialCatalogue.All, days.Select(trial => trial.Kind));
                foreach (DailyTrial trial in days)
                {
                    DailyTrial next = Enumerable.Range(start + (block + 1) * count, count).Select(TrialCalendar.For).Single(other => other.Kind == trial.Kind);
                    Assert.That(next.Objective, Is.Not.EqualTo(trial.Objective), trial.Kind.Id);
                }
            }
        }

        // A build that gives a date another trial must say so (TrialCalendar.Version): two phones on one version agree.
        [Test]
        public void TheseDatesHaveTheseTrials()
        {
            string Of(int year, int month, int day)
            {
                DailyTrial trial = TrialCalendar.For(Day(year, month, day));
                return trial.Kind.Id + " " + trial.Objective.Goal + " " + trial.Objective.Target + " " + trial.Seed;
            }
            Assert.That(TrialCalendar.Version, Is.EqualTo(1));
            Assert.That(string.Join("\n", Of(2026, 12, 22), Of(2026, 12, 23), Of(2027, 2, 28)), Is.EqualTo(
                "trial_iron_shell ClearHealthy 50 -1801334305\n" +
                "trial_ember_guest FellFoes 600 -1784556686\n" +
                "trial_lucky_day ReachLevel 28 543465215"));
        }

        [Test]
        public void TheLocalDateAloneDecidesAndNotTheHour()
        {
            var midnight = new DateTime(2026, 12, 22);
            Assert.That(TrialCalendar.DayOf(midnight), Is.EqualTo(TrialCalendar.DayOf(midnight.AddHours(23.99))));
            Assert.That(TrialCalendar.DayOf(midnight.AddDays(1)), Is.EqualTo(TrialCalendar.DayOf(midnight) + 1));
            Assert.That(TrialCalendar.DayOf(new DateTime(2025, 12, 31, 23, 0, 0)), Is.EqualTo(-1));
            Assert.That(TrialCalendar.TryDate(TrialCalendar.DayOf(midnight), out DateTime date) && date == midnight, Is.True);
            Assert.That(TrialCalendar.TryDate(int.MaxValue, out _) || TrialCalendar.TryDate(int.MinValue, out _), Is.False);
        }

        // ---- The kinds. ----

        [Test]
        public void EveryKindIsWholeAndNoneSpeaksOfWhatItDoesNotHave()
        {
            Assert.That(TrialCatalogue.All.Select(kind => kind.Id), Is.Unique);
            Assert.That(TrialCatalogue.All.Count, Is.InRange(6, 10));
            foreach (TrialKind kind in TrialCatalogue.All)
            {
                Assert.That(kind.HeroId == TrialCatalogue.Vanguard || kind.HeroId == TrialCatalogue.Ilya, Is.True, "A hero every build has.");
                Assert.That(kind.Objectives.Count, Is.EqualTo(2));
                Assert.That(kind.Objectives[0], Is.Not.EqualTo(kind.Objectives[1]));
                Assert.That(kind.Lines.Count > 0 || kind.CursesFirstFloor || kind.WeaponId != null, Is.True, "Something is different.");
                Assert.That(TrialWords.Name(kind.Id), Is.Not.Empty);
                Assert.That(TrialWords.Icon(kind.Id), Is.Not.Null);
                string twist = TrialWords.Twist(kind);
                Assert.That(twist, Does.Not.Contain("{").And.Not.Contain("}"));
                foreach (TrialLine line in kind.Lines)
                {
                    float amount = Math.Abs(line.Modifier.Amount);
                    string number = Math.Round(amount < 1f ? amount * 100f : amount).ToString(Loc.Numbers);
                    Assert.That(twist, Does.Contain(number), $"{kind.Id}'s line says its {line.Stat}.");
                }
            }
        }

        private static HeroStats Sheet() => new HeroStats(100f, 2.5f, 100f);

        [Test]
        public void TheTwistGoesOnceOnTheSheetAndOnEveryWeaponHeldOrPickedUpLater()
        {
            TrialKind hammer = TrialCatalogue.Find(TrialCatalogue.GlassHammer);
            HeroStats hero = Sheet();
            var loadout = new WeaponLoadout(7);
            var first = new WeaponRuntime(10f, 1f, 2f);
            var later = new WeaponRuntime(20f, 1f, 2f);
            loadout.TryAdd("weapon_sword", first);
            Assert.That(TrialTwist.Apply(hammer, hero, loadout, first), Is.EqualTo(hammer.Lines.Count));
            loadout.TryAdd("weapon_staff", later);
            Assert.That((first.Damage, later.Damage), Is.EqualTo((15f, 30f)));
            Assert.That(hero.MaxHealth, Is.EqualTo(70f).Within(.001f));
        }

        [Test]
        public void NoTrialTouchesNothing()
        {
            HeroStats hero = Sheet();
            var weapon = new WeaponRuntime(10f, 1f, 2f);
            Assert.That(TrialTwist.Apply(null, null, null), Is.Zero);
            Assert.That(TrialTwist.Apply(null, hero, null, weapon), Is.Zero);
            Assert.That((hero.MaxHealth, hero.MoveSpeed, weapon.Damage), Is.EqualTo((100f, 2.5f, 10f)));
        }

        // ---- The goals. ----

        private static TrialProgress Progress(TrialGoal goal, int target = 1) => new TrialProgress(new TrialObjective(goal, target));

        [Test]
        public void EachGoalCountsItsOwnMomentsAlone()
        {
            foreach (TrialGoal goal in Enum.GetValues(typeof(TrialGoal)))
            {
                TrialProgress progress = Progress(goal, 50);
                var moments = new List<(TrialGoal[] Counts, Action Tell)>
                {
                    (new[] { TrialGoal.FellFoes }, () => progress.FoeFelled(false, false)),
                    (new[] { TrialGoal.FellFoes, TrialGoal.SkillFoes }, () => progress.FoeFelled(true, false)),
                    (new[] { TrialGoal.FellFoes, TrialGoal.FellCaptains }, () => progress.FoeFelled(false, true)),
                    (new[] { TrialGoal.PitFoes }, () => progress.PitTook(3)),
                    (new[] { TrialGoal.OpenChests }, () => progress.ChestOpened()),
                    (new[] { TrialGoal.GatherGold }, () => progress.GoldIs(progress.Value + 10)),
                    (new[] { TrialGoal.ReachLevel }, () => progress.LevelIs(progress.Value + 1)),
                    (new[] { TrialGoal.ClearFoundry, TrialGoal.ClearHealthy }, () => progress.FloorCleared(1, 50f, 100f))
                };
                foreach ((TrialGoal[] counts, Action tell) in moments)
                {
                    int before = progress.Value;
                    tell();
                    Assert.That(progress.Value > before, Is.EqualTo(counts.Contains(goal)), goal.ToString());
                }
            }
        }

        [Test]
        public void AGoalIsMetOnceAndStaysMet()
        {
            TrialProgress gold = Progress(TrialGoal.GatherGold, 200);
            int met = 0;
            gold.Met += () => met++;
            gold.GoldIs(199);
            Assert.That((gold.Value, gold.IsMet, met), Is.EqualTo((199, false, 0)));
            gold.GoldIs(20);
            Assert.That(gold.Value, Is.EqualTo(199), "What was gathered was gathered.");
            gold.GoldIs(260);
            Assert.That((gold.Value, gold.IsMet, met), Is.EqualTo((200, true, 1)));
            gold.GoldIs(0);
            gold.GoldIs(900);
            Assert.That((gold.Value, gold.IsMet, met), Is.EqualTo((200, true, 1)));
        }

        [Test]
        public void TheFoundryIsClearedOnItsOwnFloorWithTheHealthAsked()
        {
            TrialProgress healthy = Progress(TrialGoal.ClearHealthy, 50);
            healthy.FloorCleared(1, 49f, 100f);
            Assert.That(healthy.IsMet, Is.False);
            healthy.FloorCleared(2, 100f, 100f);
            Assert.That(healthy.IsMet, Is.False, "Another floor.");
            healthy.FloorCleared(1, 70f, 140f);
            Assert.That(healthy.IsMet, Is.True);
        }

        [Test]
        public void AKeptClimbsProgressIsSetBackWithoutBeingMetAgain()
        {
            TrialProgress progress = Progress(TrialGoal.FellFoes, 3);
            progress.Met += () => Assert.Fail("Met before the kill.");
            progress.Restore(3, true);
            progress.FoeFelled(false, false);
            Assert.That((progress.Value, progress.IsMet), Is.EqualTo((3, true)));
            Assert.Throws<ArgumentOutOfRangeException>(() => progress.Restore(4, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => progress.Restore(3, false));
        }

        // ---- The stamps and the clock. ----

        private static int Stamp(TrialStamps stamps, int day, int revision = 5)
        {
            int gold = stamps.Stamp(TrialCalendar.For(day), revision);
            stamps.Paid();
            return gold;
        }

        [Test]
        public void ADayIsPaidOnceHoweverOftenItIsMet()
        {
            var stamps = new TrialStamps();
            Assert.That(Stamp(stamps, 10), Is.EqualTo(TrialReward.Daily));
            for (int again = 0; again < 5; again++)
                Assert.That(Stamp(stamps, 10), Is.Zero);
            Assert.That(stamps.Count, Is.EqualTo(1));
        }

        [Test]
        public void SettingTheClockBackPaysNoDayTwice()
        {
            var stamps = new TrialStamps();
            foreach (int day in new[] { 100, 101, 102 })
                Assert.That(Stamp(stamps, day), Is.GreaterThan(0));
            foreach (int day in new[] { 100, 101, 102 })
                Assert.That(Stamp(stamps, day), Is.Zero, "Back on a day already stamped.");
        }

        // A clock set forward and put right again: the days between are still the player's, and the one stamped early is not
        // paid again when it comes.
        [Test]
        public void SettingTheClockForwardLocksNoDayOutAndPaysNoneTwice()
        {
            var stamps = new TrialStamps();
            int today = Day(2026, 12, 22), far = Day(2031, 1, 1);
            Assert.That(Stamp(stamps, far), Is.GreaterThan(0));
            for (int day = today; day < today + 40; day++)
                Assert.That(Stamp(stamps, day), Is.GreaterThan(0), "An honest day after the clock was put right.");
            Assert.That(Stamp(stamps, far), Is.Zero);
        }

        // The phone's battery died and it woke in 1970; it is played on, then finds the date again.
        [Test]
        public void AClockThatFellBackToItsBeginningCostsNothing()
        {
            var stamps = new TrialStamps();
            Assert.That(Stamp(stamps, Day(1970, 1, 1)), Is.EqualTo(TrialReward.Daily));
            Assert.That(Stamp(stamps, Day(2026, 12, 22)), Is.EqualTo(TrialReward.Daily));
        }

        // Westward over midnight the same date comes twice, eastward a date is skipped.
        [Test]
        public void AFlightAcrossTimeZonesRepeatsADateWithoutPayingItAgain()
        {
            var stamps = new TrialStamps();
            var atHome = new DateTime(2026, 12, 23, 0, 30, 0);
            Assert.That(Stamp(stamps, TrialCalendar.DayOf(atHome.AddDays(-1))), Is.GreaterThan(0));
            Assert.That(Stamp(stamps, TrialCalendar.DayOf(atHome)), Is.GreaterThan(0));
            Assert.That(Stamp(stamps, TrialCalendar.DayOf(atHome.AddHours(-8))), Is.Zero);
            Assert.That(Stamp(stamps, TrialCalendar.DayOf(atHome.AddHours(30))), Is.GreaterThan(0));
        }

        // The run keeps the trial it began with (RunStartRequest, CombatSetup.Trial): met after midnight, it is yesterday's
        // stamp, and today's is still to be earned.
        [Test]
        public void ARunOverMidnightStampsTheDayItBeganOn()
        {
            var stamps = new TrialStamps();
            DailyTrial begun = TrialCalendar.For(Day(2026, 12, 22));
            RunStartRequest.SetTrial(begun);
            RunStartRequest.Take(out string hero, out DifficultyTier? tier, out DailyTrial taken);
            Assert.That((taken, hero, tier), Is.EqualTo((begun, begun.Kind.HeroId, (DifficultyTier?)DifficultyTier.Forged)));
            Assert.That(stamps.Stamp(taken, 1), Is.GreaterThan(0));
            Assert.That((stamps.Has(begun.Day), stamps.Has(begun.Day + 1)), Is.EqualTo((true, false)));
        }

        [Test]
        public void ARequestedTrialIsTakenOnceAndAMapChosenAfterItDropsIt()
        {
            RunStartRequest.SetTrial(TrialCalendar.For(3));
            Assert.That(RunStartRequest.IsPending && RunStartRequest.PendingTrial != null, Is.True);
            RunStartRequest.Take(out _, out _, out DailyTrial trial);
            Assert.That(trial, Is.Not.Null);
            Assert.That(RunStartRequest.PendingTrial, Is.Null);
            RunStartRequest.SetTrial(TrialCalendar.For(3));
            RunStartRequest.Set(2, "hero_vanguard");
            Assert.That(RunStartRequest.PendingTrial, Is.Null);
            RunStartRequest.Clear();
        }

        // ---- What they pay. ----

        [Test]
        public void TheGiftsComeAtTheirCountsAndStaySmall()
        {
            // docs/79: a careful run's 513 gold, a clumsy one's 329.
            Assert.That(TrialReward.Daily, Is.LessThan(329 / 4));
            var stamps = new TrialStamps();
            int paid = 0;
            for (int day = 0; day < 120; day++)
            {
                int gold = Stamp(stamps, day * 2);
                int gift = TrialReward.Milestones.Where(step => step.Stamps == day + 1).Sum(step => step.Gold);
                Assert.That(gold, Is.EqualTo(TrialReward.Daily + gift), "Days missed between cost nothing.");
                Assert.That(gift, Is.LessThan(513), "Never a run's worth.");
                paid += gold;
            }
            Assert.That(paid, Is.EqualTo(120 * TrialReward.Daily + TrialReward.Milestones.Sum(step => step.Gold)));
            Assert.That(TrialReward.Milestones.Select(step => step.Stamps).Take(4), Is.EqualTo(new[] { 3, 7, 15, 30 }));
            Assert.That(new[] { 0, 2, 3, 29, 30, 500 }.Select(TrialReward.Reached), Is.EqualTo(new[] { 0, 0, 1, 3, 4, 6 }));
        }

        // The stamp is on the disk with what it owes before the profile is paid; wherever a kill falls the gold comes once.
        [Test]
        public void AKillBetweenTheTwoFilesPaysOnceAndOnlyOnce()
        {
            var store = new TrialStore(_folder);
            TrialStamps stamps = store.Load();
            const int before = 41;
            int gold = stamps.Stamp(TrialCalendar.For(9), before);
            Assert.That(store.Save(stamps), Is.True);

            TrialStamps unpaid = new TrialStore(_folder).Load();
            Assert.That(unpaid.Settle(before), Is.EqualTo(gold), "Killed before the profile's save: still owed.");
            TrialStamps paid = new TrialStore(_folder).Load();
            Assert.That((paid.Settle(before + 1), paid.Owed), Is.EqualTo((0, 0)), "Killed after it: the gold is in the profile.");
            Assert.That(paid.Has(9), Is.True);
            Assert.That(paid.Stamp(TrialCalendar.For(9), before + 1), Is.Zero);
        }

        // ---- The file. ----

        private TrialStore Written(params int[] days)
        {
            var store = new TrialStore(_folder);
            TrialStamps stamps = store.Load();
            foreach (int day in days)
            {
                Stamp(stamps, day);
                Assert.That(store.Save(stamps), Is.True);
            }
            return store;
        }

        private string FilePath(string suffix = "") => Path.Combine(_folder, TrialStore.FileName + suffix);

        [Test]
        public void TheStampsComeBackAsTheyWereEarned()
        {
            Written(300, -4, 12);
            var store = new TrialStore(_folder);
            TrialStamps read = store.Load();
            Assert.That(read.All.Select(stamp => stamp.Day), Is.EqualTo(new[] { 300, -4, 12 }));
            Assert.That(read.All.Select(stamp => stamp.KindId), Is.EqualTo(new[] { 300, -4, 12 }.Select(day => TrialCalendar.For(day).Kind.Id)));
            Assert.That(store.Problems, Is.Empty);
        }

        [Test]
        public void NoFileIsNoStampAndNothingIsWrittenByLooking()
        {
            Assert.That(new TrialStore(Path.Combine(_folder, "nowhere")).Load().Count, Is.Zero);
            Assert.That(new TrialStore(_folder).Load().Count, Is.Zero);
            Assert.That(Directory.GetFileSystemEntries(_folder), Is.Empty);
        }

        [Test]
        public void ADamagedFileGivesWayToItsBackup()
        {
            Written(1, 2);
            string whole = File.ReadAllText(FilePath()), edited = whole.Replace("\"value\": 2", "\"value\": 3");
            Assert.That(edited, Is.Not.EqualTo(whole));
            File.WriteAllText(FilePath(), edited);
            var store = new TrialStore(_folder);
            Assert.That(store.Load().All.Select(stamp => stamp.Day), Is.EqualTo(new[] { 1 }), "The copy before it.");
            Assert.That(store.Problems, Is.Not.Empty);
            Assert.That(File.Exists(Path.Combine(_folder, TrialStore.UnreadableFileName)), Is.False);
        }

        [Test]
        public void WhereNothingCanBeReadTheFileIsSetAsideAndTheStampsBeginAgain()
        {
            foreach (string rubbish in new[] { "", "{", "null", "[1,2]", "{\"version\":0}", "\0\0\0" })
            {
                File.WriteAllText(FilePath(), rubbish);
                var store = new TrialStore(_folder);
                TrialStamps stamps = store.Load();
                Assert.That(stamps.Count, Is.Zero);
                Assert.That(File.ReadAllText(Path.Combine(_folder, TrialStore.UnreadableFileName)), Is.EqualTo(rubbish));
                Stamp(stamps, 5);
                Assert.That(store.Save(stamps), Is.True);
                Assert.That(new TrialStore(_folder).Load().Has(5), Is.True);
                File.Delete(FilePath());
                File.Delete(FilePath(".bak"));
            }
        }

        [Test]
        public void ANewerBuildsStampsAreNeitherReadNorWrittenOver()
        {
            string newer = SaveCheck.Seal("{\"version\":2,\"revision\":9,\"stamps\":[]}");
            File.WriteAllText(FilePath(), newer);
            var store = new TrialStore(_folder);
            TrialStamps stamps = store.Load();
            Assert.That((store.IsReadOnly, stamps.Count), Is.EqualTo((true, 0)));
            Stamp(stamps, 5);
            Assert.That(store.Save(stamps), Is.False);
            Assert.That(File.ReadAllText(FilePath()), Is.EqualTo(newer));
        }

        // The disk is full (a folder stands where the temporary file goes): the stamp lives in memory over the scene's load,
        // and lands with the next save that can.
        [Test]
        public void AStampThatCouldNotBeWrittenIsNotForgottenByTheNextRun()
        {
            Directory.CreateDirectory(FilePath(".tmp"));
            var store = new TrialStore(_folder);
            TrialStamps stamps = store.Load();
            Stamp(stamps, 7);
            Assert.That(store.Save(stamps), Is.False);
            Assert.That(store.Problems, Is.Not.Empty);

            var next = new TrialStore(_folder);
            TrialStamps held = next.Load();
            Assert.That(held.Has(7), Is.True);
            Directory.Delete(FilePath(".tmp"));
            Assert.That(next.Save(held), Is.True);
            Assert.That(TrialStore.HoldsUnsaved(_folder), Is.False);
            Assert.That(new TrialStore(_folder).Load().Has(7), Is.True);
        }

        [Test]
        public void DeletingTheDataTakesTheStampsAndNoOldStoreWritesThemBack()
        {
            TrialStore store = Written(1, 2, 3);
            File.WriteAllText(Path.Combine(_folder, TrialStore.UnreadableFileName), "old");
            TrialStamps stamps = store.Load();
            Assert.That(SavedData.Erase(_folder), Is.Empty);
            Assert.That(Directory.GetFiles(_folder, "trials*"), Is.Empty);
            Assert.That(store.Save(stamps), Is.False);
            Assert.That(Directory.GetFiles(_folder, "trials*"), Is.Empty);
            Assert.That(new TrialStore(_folder).Load().Count, Is.Zero);
        }

        // ---- Where the parts stand. ----

        private static bool Apart(Box a, Box b) => a.Right <= b.X || b.Right <= a.X || a.Bottom <= b.Y || b.Bottom <= a.Y;

        [Test]
        public void TheCardStandsClearInTheMapChoicesPanel()
        {
            Assert.That(TrialLayout.CardTop, Is.GreaterThanOrEqualTo(136f + HudLayout.TitleBandRoom.Bottom), "Clear of the band's touch.");
            Assert.That(TrialLayout.CardTop + TrialLayout.CardHeight + 24f, Is.LessThanOrEqualTo(180f + TrialLayout.CardShift), "And of the heroes.");
            // 1900 units before it (MapChoiceView), on the reference phone's 2340 less its cutouts: not one part drawn smaller.
            Assert.That(1900f + TrialLayout.CardShift, Is.LessThanOrEqualTo(2340f - 102f - 80f - 32f));
            var card = new Box(0f, 0f, TrialLayout.CardWidth, TrialLayout.CardHeight);
            Box[] parts = { TrialLayout.Badge, TrialLayout.StampsButton, TrialLayout.Title, TrialLayout.Twist, TrialLayout.Goal };
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.That(parts[i].X >= 0f && parts[i].Y >= 0f && parts[i].Right <= card.Width && parts[i].Bottom <= card.Height, Is.True);
                for (int j = i + 1; j < parts.Length; j++)
                    Assert.That(Apart(parts[i], parts[j]), Is.True, $"{i} over {j}");
                Assert.That(i == 0 || Apart(parts[i], TrialLayout.Ribbon), Is.True, "The stamp stands over the badge alone.");
            }
            // On a 16:9 phone the panel is drawn at nine tenths, and the button is still a finger's.
            float scale = (1920f - 32f) / (1900f + TrialLayout.CardShift);
            Assert.That(Math.Min(TrialLayout.StampsButton.Width, TrialLayout.StampsButton.Height) * scale, Is.GreaterThanOrEqualTo(HudLayout.TouchFloor));
        }

        [Test]
        public void TheHudsLineStandsBesideTheClockAndUnderNothing()
        {
            // The clock is 420 wide about the middle, from 262 or 338; the achievements' notice begins at 350 and 426.
            Assert.That(TrialLayout.HudLeft + TrialLayout.HudWidth, Is.LessThanOrEqualTo(540f - 210f));
            Assert.That(TrialLayout.HudPad * 2f, Is.LessThan(TrialLayout.HudWidth / 4f));
            Assert.That(TrialLayout.HudTop, Is.GreaterThanOrEqualTo(252f));
            Assert.That(TrialLayout.HudTop + TrialLayout.HudHeight, Is.LessThanOrEqualTo(350f));
            Assert.That(TrialLayout.HudTopUnderBoss, Is.GreaterThanOrEqualTo(327f));
            Assert.That(TrialLayout.HudTopUnderBoss + TrialLayout.HudHeight, Is.LessThanOrEqualTo(426f));
        }

        [Test]
        public void TheStampPageHoldsEveryPlaceAndBuildsOnlyWhatShows()
        {
            int gifts = TrialReward.Milestones.Count;
            var boxes = new List<Box> { TrialLayout.Count, TrialLayout.Next, TrialLayout.Bar };
            for (int i = 0; i < gifts; i++)
            {
                Box gift = TrialLayout.Gift(i, gifts);
                boxes.Add(new Box(gift.X - 20f, gift.Y, gift.Width + 40f, gift.Height + 4f + TrialLayout.GiftWordHeight));
            }
            for (int a = 0; a < boxes.Count; a++)
            {
                Assert.That(boxes[a].X >= PageLayout.Inset - .5f && boxes[a].Right <= TrialLayout.SurfaceWidth - PageLayout.Inset + .5f &&
                            boxes[a].Bottom <= TrialLayout.ListTop && boxes[a].Y >= PageLayout.TitleTop + PageLayout.TitleHeight, Is.True, a.ToString());
                for (int b = a + 1; b < boxes.Count; b++)
                    Assert.That(Apart(boxes[a], boxes[b]), Is.True, $"{a} over {b}");
            }
            Assert.That(TrialLayout.StampSize, Is.LessThan(TrialLayout.CellWidth));
            Assert.That(TrialLayout.StampSize + 6f + TrialLayout.StampWordHeight, Is.LessThanOrEqualTo(TrialLayout.CellHeight));

            const float view = 1400f;
            int built = TrialLayout.RowsBuilt(view);
            foreach (int cells in new[] { 1, 5, 6, 60, 1000 })
            {
                int rows = TrialLayout.Rows(cells);
                float most = Math.Max(0f, rows * TrialLayout.CellHeight - view);
                for (float at = -50f; at <= most + 50f; at += 37f)
                {
                    int first = TrialLayout.FirstRow(at, rows, built);
                    float top = Math.Min(Math.Max(0f, at), most);
                    Assert.That(first, Is.GreaterThanOrEqualTo(0));
                    Assert.That(first * TrialLayout.CellHeight, Is.LessThanOrEqualTo(top + .5f));
                    Assert.That(Math.Min(rows, first + built) * TrialLayout.CellHeight, Is.GreaterThanOrEqualTo(Math.Min(rows * TrialLayout.CellHeight, top + view) - .5f));
                }
            }
        }

        // ---- The words. ----

        [Test]
        public void TheWordsSayWhereTheRunStands()
        {
            TrialProgress foes = Progress(TrialGoal.FellFoes, 250);
            foes.FoeFelled(false, false);
            Assert.That((TrialWords.Hud(foes), TrialWords.Result(foes, 0, 4)), Is.EqualTo(("Trial 1/250", "Trial of the Day not met: 1/250")));
            foes.Restore(250, true);
            Assert.That(TrialWords.Hud(foes), Is.EqualTo("Trial met"));
            Assert.That(TrialWords.Result(foes, 60, 4), Is.EqualTo("Trial of the Day met: +60 gold"));
            Assert.That(TrialWords.Result(foes, 210, 7), Is.EqualTo("Trial of the Day met: +210 gold with stamp 7's gift"));
            Assert.That(TrialWords.Result(foes, 0, 7), Is.EqualTo("Trial of the Day met again"));
            Assert.That(TrialWords.Result(Progress(TrialGoal.ClearFoundry), 0, 7), Is.EqualTo("Trial of the Day not met"));
            Assert.That((TrialWords.Date(Day(2026, 12, 22)), TrialWords.Date(int.MaxValue)), Is.EqualTo(("22 Dec", "")));
            Assert.That(TrialWords.Name("trial_of_another_build"), Is.Empty, "A newer build's stamp shows its date alone.");
        }
    }
}
