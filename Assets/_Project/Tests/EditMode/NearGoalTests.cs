using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Progression.Achievements;
using Cryptforge.UI;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/88, the result screen's near goals (development/goals.txt): what is listed, which three are shown, their words and
    // where they stand. Pure, so Tools/CombatChecks runs it too; NearGoalFlowTests (PlayMode) plays it in the scene.
    public sealed class NearGoalTests
    {
        private const string Vanguard = "hero_vanguard", Ilya = "hero_cinder_arcanist", Bastion = "hero_bastion";
        private const string SecondWind = "relic_second_wind", Counterweight = "relic_counterweight";
        private const string Sword = "weapon_sword";

        private static readonly RelicOption[] Relics =
        {
            new RelicOption(Counterweight, "Counterweight", "", RelicEffect.CounterStrike, .5f, 0f, 150),
            new RelicOption(SecondWind, "Second Wind", "", RelicEffect.SecondWind, .3f, .3f, 80)
        };

        private static readonly GoalHero[] Shipped =
        {
            new GoalHero(Vanguard, true, 1, HeroUnlockFeat.None), new GoalHero(Ilya, false, 1, HeroUnlockFeat.None)
        };

        private static readonly GoalHero[] Six =
        {
            Shipped[0], Shipped[1], new GoalHero("hero_riftblade", false, 2, HeroUnlockFeat.None),
            new GoalHero(Bastion, false, 1, HeroUnlockFeat.WardenSlamTaken),
            new GoalHero("hero_voltwright", false, 2, HeroUnlockFeat.ThreeKillStrikes),
            new GoalHero("hero_beaconkeeper", false, 3, HeroUnlockFeat.SwiftElites)
        };

        private Language? _language;
        private LocTable _table;

        [SetUp]
        public void Remember()
        {
            _language = Loc.Override;
            _table = Loc.Table;
            Loc.UseTable(LocalisationChecks.LoadTable(LocalisationChecks.Root()));
            Loc.Override = Language.English;
        }

        [TearDown]
        public void Restore()
        {
            Loc.UseTable(_table);
            Loc.Override = _language;
        }

        private static GoalCatalogue Catalogue(GoalHero[] heroes = null, bool placed = false) => new GoalCatalogue
        {
            Heroes = heroes ?? Shipped, Relics = Relics, HeroId = Vanguard, HeroHasSkill = slot => slot <= 3, WeaponId = Sword, FloorsPlaced = placed
        };

        private static GoalRun Died(int floor, int rooms, int of = 6, DifficultyTier tier = DifficultyTier.Forged) =>
            new GoalRun { Floor = floor, RoomsCleared = rooms, Rooms = of, Tier = tier };

        private static string Line(NearGoal goal, bool small = false) =>
            GoalWords.Title(goal, goal.Id ?? "it") + " | " + GoalWords.Left(goal, goal.Tier.ToString(), small);

        private static string Kinds(IEnumerable<NearGoal> goals) => string.Join(" ", goals.Select(g => g.Kind));

        // Everything the shipped game sells or opens.
        private static PlayerProfile Complete()
        {
            var profile = new PlayerProfile();
            for (int tier = 0; tier < DifficultyTiers.Count; tier++)
            {
                for (int floor = 1; floor <= DescentStart.FinaleFloor; floor++)
                    profile.RecordFloorCleared(floor, (DifficultyTier)tier);
                profile.RecordDescentCompleted((DifficultyTier)tier);
            }
            foreach (GoalHero hero in Six)
                profile.UnlockHero(hero.Id);
            profile.Deposit(100000);
            foreach (RelicOption relic in Relics)
                Assert.That(profile.TryForgeRelic(relic.Id, relic.Price), Is.True);
            for (int slot = 2; slot <= 3; slot++)
                Assert.That(profile.TryForgeSkill(Vanguard, slot), Is.True);
            profile.Gear.AddWeaponGear(Sword, null).Level = AnvilTable.MaxLevel;
            return profile;
        }

        // ---- What is shown ----

        [Test]
        public void TheVeryFirstDeathShowsThreeDifferentThings()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            GoalMoment before = GoalMoment.Of(profile, catalogue);
            profile.Deposit(45);
            IReadOnlyList<NearGoal> goals = NearGoals.For(catalogue, before, profile, Died(1, 3));
            Assert.That(goals.Select(g => Line(g)), Is.EqualTo(new[]
            {
                "Upgrade: weapon_sword +1 | 5 gold to go", "New relic: relic_second_wind | 35 gold to go",
                "New hero: hero_cinder_arcanist | Clear floor 1 (this run: 3 / 6 rooms)"
            }));
            Assert.That(goals.Select(g => (g.Before, g.After)), Is.EqualTo(new[] { (0, 900), (0, 562), (0, 500) }));
        }

        [Test]
        public void ARunThatWonNothingAtAllStillHasItsThree()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            IReadOnlyList<NearGoal> goals = NearGoals.For(catalogue, GoalMoment.Of(profile, catalogue), profile, Died(1, 0));
            Assert.That(Kinds(goals), Is.EqualTo("Hero Relic Strike"));
            Assert.That(goals.All(g => g.After == 0 && !g.Completed), Is.True);
        }

        [Test]
        public void WhoHasEverythingIsShownNothing()
        {
            foreach (GoalHero[] heroes in new[] { Shipped, Six })
            {
                PlayerProfile profile = Complete();
                GoalCatalogue catalogue = Catalogue(heroes);
                GoalMoment before = GoalMoment.Of(profile, catalogue);
                profile.Deposit(500);
                Assert.That(NearGoals.All(catalogue, before, profile, Died(4, 1)), Is.Empty);
            }
            Assert.That(NearGoals.Best(null), Is.Empty);
        }

        [Test]
        public void WhatTheRunWonComesFirstAndOnlyOnce()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            profile.Deposit(30);
            GoalMoment before = GoalMoment.Of(profile, catalogue);
            profile.RecordFloorCleared(1);
            profile.UnlockHero(Ilya);
            profile.Deposit(20);
            IReadOnlyList<NearGoal> goals = NearGoals.For(catalogue, before, profile, Died(2, 2));
            Assert.That(goals.Take(2).Select(g => (g.Kind, g.Completed, g.After)), Is.EqualTo(new[]
                { (GoalKind.Hero, true, NearGoal.Whole), (GoalKind.Map, true, NearGoal.Whole) }));
            Assert.That(GoalWords.Left(goals[0], "Forged", false), Is.EqualTo("Opened!"));
            Assert.That(goals[1].Step, Is.EqualTo(2));

            // The next run: none of it again.
            IReadOnlyList<NearGoal> next = NearGoals.For(catalogue, GoalMoment.Of(profile, catalogue), profile, Died(1, 1));
            Assert.That(next.Any(g => g.Kind == GoalKind.Hero || (g.Kind == GoalKind.Map && g.Step == 2) || g.Completed), Is.False);
        }

        [Test]
        public void GoldThatNowSufficesIsCompletedOnceAndReadyAfter()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            profile.Deposit(60);
            GoalMoment before = GoalMoment.Of(profile, catalogue);
            profile.Deposit(30);
            NearGoal relic = NearGoals.All(catalogue, before, profile, Died(1, 1)).Single(g => g.Kind == GoalKind.Relic);
            Assert.That((relic.Completed, relic.Ready, relic.Before, relic.After), Is.EqualTo((true, true, 750, 1000)));
            Assert.That(GoalWords.Left(relic, "", true), Is.EqualTo("Ready at the Relic Forge"));
            relic = NearGoals.All(catalogue, GoalMoment.Of(profile, catalogue), profile, Died(1, 1)).Single(g => g.Kind == GoalKind.Relic);
            Assert.That((relic.Completed, relic.Ready), Is.EqualTo((false, true)));
        }

        // One purse: with gold for everything, a row stays for what is to be played for.
        [Test]
        public void AFullPurseDoesNotFillTheCard()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            profile.Deposit(5000);
            IReadOnlyList<NearGoal> goals = NearGoals.For(catalogue, GoalMoment.Of(profile, catalogue), profile, Died(1, 3));
            Assert.That(Kinds(goals), Is.EqualTo("Relic Strike Hero"));
            Assert.That(goals.Count(g => g.Ready), Is.LessThanOrEqualTo(2));
        }

        [Test]
        public void AFloorIsAskedOnceWhileOtherThingsAreOpen()
        {
            // Floor 2 opens skill 2, map 3 and the Riftblade at once.
            GoalCatalogue catalogue = Catalogue(Six);
            var profile = new PlayerProfile();
            profile.RecordFloorCleared(1);
            profile.UnlockHero(Ilya);
            profile.UnlockHero(Bastion);
            profile.Deposit(10);
            IReadOnlyList<NearGoal> goals = NearGoals.For(catalogue, GoalMoment.Of(profile, catalogue), profile, Died(2, 5));
            Assert.That(goals.Count(g => g.Floor == 2), Is.EqualTo(1));
            Assert.That(Kinds(goals), Is.EqualTo("Hero Strike Relic"));
        }

        // ---- What the player can act on ----

        [Test]
        public void ASkillIsNamedWhenItsFloorIsNextThenAtItsPriceAndTheThirdAfterTheSecond()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            Assert.That(Skill(profile), Is.Null, "Two floors away.");
            profile.RecordFloorCleared(1);
            Assert.That(Line(Skill(profile)), Is.EqualTo("New skill: it | Clear floor 2 (this run: 1 / 6 rooms)"));
            GoalMoment before = GoalMoment.Of(profile, catalogue);
            profile.RecordFloorCleared(2);
            NearGoal opened = NearGoals.All(catalogue, before, profile, Died(3, 0)).Single(g => g.Kind == GoalKind.Skill);
            Assert.That(Line(opened), Is.EqualTo("New skill: it | Opened! Forge it for 300 gold"));
            Assert.That(opened.Completed, Is.True);
            profile.RecordFloorCleared(3);
            profile.Deposit(120);
            Assert.That(Line(Skill(profile)), Is.EqualTo("New skill: it | 180 gold to go"));
            Assert.That(Skill(profile).Step, Is.EqualTo(2), "The second first, though the third is open.");
            profile.Deposit(180);
            Assert.That(profile.TryForgeSkill(Vanguard, 2), Is.True);
            Assert.That((Skill(profile).Step, Skill(profile).GoldLeft), Is.EqualTo((3, 500)));

            NearGoal Skill(PlayerProfile p) =>
                NearGoals.All(catalogue, GoalMoment.Of(p, catalogue), p, Died(2, 1)).SingleOrDefault(g => g.Kind == GoalKind.Skill);
        }

        [Test]
        public void ATierIsNamedOnceEveryMapBelowItIsOpen()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            profile.RecordFloorCleared(1);
            Assert.That(Tier(profile), Is.Null);
            profile.RecordFloorCleared(2);
            NearGoal tier = Tier(profile);
            Assert.That(((DifficultyTier)tier.Step, tier.Need, tier.Tier, tier.Floor),
                Is.EqualTo((DifficultyTier.Tempered, GoalNeed.Ascent, DifficultyTier.Forged, 4)));
            Assert.That(GoalWords.Left(tier, "Forged", false), Is.EqualTo("Complete the Ascent on Forged"));
            GoalMoment before = GoalMoment.Of(profile, catalogue);
            profile.RecordFloorCleared(3);
            profile.RecordFloorCleared(4);
            profile.RecordDescentCompleted(DifficultyTier.Forged);
            tier = NearGoals.For(catalogue, before, profile, Died(4, 6))[0];
            Assert.That((tier.Kind, tier.Completed, (DifficultyTier)tier.Step), Is.EqualTo((GoalKind.Tier, true, DifficultyTier.Tempered)));
            Assert.That(Tier(profile), Is.Null, "Inferno waits for Tempered's maps.");

            NearGoal Tier(PlayerProfile p) =>
                NearGoals.All(catalogue, GoalMoment.Of(p, catalogue), p, Died(1, 1)).SingleOrDefault(g => g.Kind == GoalKind.Tier);
        }

        [Test]
        public void AMapIsTheChosenTiersAndItsRunOnAnotherTierDoesNotMoveIt()
        {
            GoalCatalogue catalogue = Catalogue();
            PlayerProfile profile = Complete();
            var tempered = new PlayerProfile();
            for (int floor = 1; floor <= 4; floor++)
                tempered.RecordFloorCleared(floor);
            tempered.RecordDescentCompleted(DifficultyTier.Forged);
            tempered.SelectTier(DifficultyTier.Tempered);
            NearGoal map = Map(tempered, Died(1, 3, 6, DifficultyTier.Tempered));
            Assert.That((map.Step, map.Tier, map.After), Is.EqualTo((2, DifficultyTier.Tempered, 500)));
            Assert.That(GoalWords.Left(map, "Tempered", false), Is.EqualTo("Clear floor 1 on Tempered"));
            Assert.That(Map(tempered, Died(1, 3)).After, Is.Zero);
            Assert.That(Map(profile, Died(1, 3)), Is.Null);

            NearGoal Map(PlayerProfile p, GoalRun run) =>
                NearGoals.All(catalogue, GoalMoment.Of(p, catalogue), p, run).SingleOrDefault(g => g.Kind == GoalKind.Map);
        }

        // The floor and the feat are one run's: nothing is kept for the next, and the bar says how near this one came.
        [Test]
        public void AFeatIsThisRunsAlone()
        {
            GoalCatalogue catalogue = Catalogue(Six);
            var profile = new PlayerProfile();
            profile.RecordFloorCleared(1);
            GoalRun run = Died(2, 3);
            run.FeatCount = feat => feat == HeroUnlockFeat.ThreeKillStrikes ? 4 : 0;
            NearGoal volt = Of("hero_voltwright");
            Assert.That((volt.Before, volt.After, volt.Count, volt.CountNeeded), Is.EqualTo((0, 775, 4, 5)));
            Assert.That(GoalWords.Left(volt, "", false), Is.EqualTo("Clear floor 2, 5 strikes felling three each (this run: 4)"));
            Assert.That(Of(Bastion).After, Is.EqualTo(499), "Floor 1 cleared, no slam taken.");
            Assert.That(Of("hero_beaconkeeper"), Is.Null, "Floor 3 is two away.");
            run.StartFloor = 2;
            Assert.That(Of(Bastion).After, Is.Zero, "Floor 1 was not played.");
            run.FeatCount = _ => 99;
            run.RoomsCleared = 6;
            Assert.That(Of("hero_voltwright").After, Is.LessThan(NearGoal.Whole), "Never whole while locked.");

            NearGoal Of(string id) => NearGoals.All(catalogue, GoalMoment.Of(profile, catalogue), profile, run).SingleOrDefault(g => g.Id == id);
        }

        [Test]
        public void AStrikeIsAsNearAsWhatItLacksMost()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            profile.Gear.AddWeaponGear(Sword, null).Level = 3;
            profile.Deposit(170);
            NearGoal strike = Strike();
            Assert.That((strike.Step, strike.After, strike.GoldLeft, strike.MaterialLeft), Is.EqualTo((4, 0, 10, 2)));
            Assert.That(Line(strike), Is.EqualTo("Upgrade: weapon_sword +4 | 10 gold and 2 " + GearText.MaterialName(strike.Material) + " to go"));
            profile.Deposit(10);
            Assert.That(GoalWords.Left(Strike(), "", false), Is.EqualTo("2 " + GearText.MaterialName(strike.Material) + " to go"));
            profile.AddMaterial(strike.Material, 2);
            Assert.That(Strike().Ready, Is.True);
            Assert.That(GoalWords.Left(Strike(), "", false), Is.EqualTo("Ready at the Anvil: 90% to hold"));
            profile.Gear.SetPending(profile.Gear.WeaponGear(Sword), Array.Empty<EfsunLine>());
            Assert.That(Strike(), Is.Null, "A reroll holds the Anvil.");

            NearGoal Strike() => NearGoals.All(catalogue, GoalMoment.Of(profile, catalogue), profile, Died(1, 1))
                .SingleOrDefault(g => g.Kind == GoalKind.Strike);
        }

        [Test]
        public void AchievementsCountOnlyWithTheirSwitchAndNeverAHiddenOrAnothersOne()
        {
            var profile = new PlayerProfile();
            GoalCatalogue catalogue = Catalogue();
            catalogue.Achievements = new AchievementEngine(AchievementLive.All());
            GoalMoment before = GoalMoment.Of(profile, catalogue);
            var feed = new AchievementRunFeed("r1", Vanguard, false, e => catalogue.Achievements.Feed(e));
            feed.Started(0);
            feed.EnteredFloor(1, AchievementCatalogue.Foundry, 0);
            for (int i = 0; i < 15; i++)
                feed.Killed("enemy_grunt", AchievementFacts.BySword, null, 1000 + i);
            List<NearGoal> goals = NearGoals.All(catalogue, before, profile, Died(1, 1)).FindAll(g => g.Kind == GoalKind.Achievement);
            Assert.That(goals, Is.Not.Empty);
            foreach (NearGoal goal in goals)
            {
                AchievementDefinition d = AchievementLive.All().Single(a => a.Id == goal.Id);
                Assert.That(d.Hidden || (d.HeroId != null && d.HeroId != Vanguard) || catalogue.Achievements.IsGranted(d.Id), Is.False, d.Id);
                Assert.That((goal.Before, goal.After > 0, goal.Count < goal.CountNeeded), Is.EqualTo((0, true, true)), d.Id);
            }
            catalogue.Achievements = null;
            Assert.That(NearGoals.All(catalogue, before, profile, Died(1, 1)).Any(g => g.Kind == GoalKind.Achievement), Is.False);
        }

        // A climb gone on with: its profile already holds floor 1's clear and hero, and the result still tells of them.
        [Test]
        public void AResumedClimbTellsOfItsWholeWay()
        {
            GoalCatalogue catalogue = Catalogue();
            var profile = new PlayerProfile();
            profile.RecordFloorCleared(1);
            profile.UnlockHero(Ilya);
            GoalMoment before = GoalMoment.Of(profile, catalogue);
            before.RewindTo(0, Shipped);
            Assert.That(Kinds(NearGoals.For(catalogue, before, profile, Died(2, 1)).Where(g => g.Completed)), Is.EqualTo("Hero Map"));
        }

        // ---- Any profile ----

        [Test]
        public void AnyProfileHasAtMostThreeOpenThingsAndAlwaysTheSame()
        {
            var random = new Random(20261222);
            int shown = 0;
            for (int n = 0; n < 6000; n++)
            {
                bool placed = random.Next(3) == 0;
                GoalCatalogue catalogue = Catalogue(random.Next(2) == 0 ? Shipped : Six, placed);
                catalogue.HeroId = random.Next(2) == 0 ? Vanguard : Ilya;
                var profile = new PlayerProfile();
                Play(random, profile, placed);
                Shop(random, profile, catalogue);
                GoalMoment before = GoalMoment.Of(profile, catalogue);
                Play(random, profile, placed);
                int feats = random.Next(8);
                var run = new GoalRun
                {
                    Tier = (DifficultyTier)random.Next(DifficultyTiers.Count), StartFloor = 1 + random.Next(3), Floor = 1 + random.Next(6),
                    RoomsCleared = random.Next(9), Rooms = random.Next(8), FeatCount = _ => feats
                };
                List<NearGoal> all = NearGoals.All(catalogue, before, profile, run);
                IReadOnlyList<NearGoal> best = NearGoals.For(catalogue, before, profile, run);
                string at = "profile " + n + ": " + string.Join(" / ", best.Select(g => Line(g)));
                shown += best.Count;

                Assert.That(best.Count, Is.EqualTo(Math.Min(NearGoals.Most, all.Select(g => g.Kind).Distinct().Count())), at);
                Assert.That(best.Select(g => g.Kind).Distinct().Count(), Is.EqualTo(best.Count), at);
                Assert.That(best.Select(g => Line(g)), Is.EqualTo(NearGoals.For(catalogue, before, profile, run).Select(g => Line(g))), at);
                foreach (NearGoal goal in all)
                {
                    Assert.That(goal.Before, Is.InRange(0, goal.After), at);
                    Assert.That(goal.After == NearGoal.Whole, Is.EqualTo(goal.Completed || goal.Ready), at + " " + goal.Kind);
                    AssertNotDoneBefore(goal, before, profile, at);
                    foreach (Language language in new[] { Language.English, Language.Turkish })
                    {
                        Loc.Override = language;
                        foreach (bool small in new[] { false, true })
                            Assert.That(Line(goal, small), Does.Not.Contain("{").And.Not.Contain("goals."), at);
                    }
                    Loc.Override = Language.English;
                }
            }
            Assert.That(shown, Is.GreaterThan(6000), "The sweep met open goals.");
        }

        private static void AssertNotDoneBefore(NearGoal goal, GoalMoment before, PlayerProfile profile, string at)
        {
            switch (goal.Kind)
            {
                case GoalKind.Tier:
                    Assert.That(before.TierCompleted[goal.Step - 1], Is.False, at);
                    break;
                case GoalKind.Hero:
                    Assert.That(before.Heroes.Contains(goal.Id), Is.False, at);
                    Assert.That(profile.HasUnlockedHero(goal.Id), Is.EqualTo(goal.Completed), at);
                    break;
                case GoalKind.Skill:
                    Assert.That(goal.Step == 2 || goal.Step == 3, Is.True, at);
                    break;
                case GoalKind.Map:
                    Assert.That(before.TierDeepest[(int)goal.Tier], Is.LessThan(goal.Step - 1), at);
                    break;
                case GoalKind.Relic:
                    Assert.That(profile.Owns(goal.Id), Is.False, at);
                    break;
                case GoalKind.Strike:
                    Assert.That(goal.Step, Is.InRange(1, AnvilTable.MaxLevel), at);
                    break;
            }
        }

        private static void Play(Random random, PlayerProfile profile, bool placed)
        {
            int finale = DescentStart.FinaleFloorOf(placed);
            for (int runs = random.Next(4); runs > 0; runs--)
            {
                var tier = (DifficultyTier)random.Next(DifficultyTiers.Count);
                if (!profile.Tiers.IsOpen(tier))
                    tier = DifficultyTier.Forged;
                int reach = random.Next(finale + 1);
                for (int floor = 1; floor <= reach; floor++)
                {
                    profile.RecordFloorCleared(floor, tier, placed);
                    foreach (GoalHero hero in Six)
                        if (hero.UnlockFloor == floor && !hero.OpenFromStart && (hero.Feat == HeroUnlockFeat.None || random.Next(3) == 0))
                            profile.UnlockHero(hero.Id);
                }
                if (reach == finale)
                    profile.RecordDescentCompleted(tier, placed);
                profile.Deposit(random.Next(random.Next(2) == 0 ? 90 : 900));
                profile.AddMaterial((MaterialKind)random.Next(GearCurrency.MaterialCount), random.Next(5));
                profile.SelectTier((DifficultyTier)random.Next(DifficultyTiers.Count));
            }
        }

        private static void Shop(Random random, PlayerProfile profile, GoalCatalogue catalogue)
        {
            foreach (RelicOption relic in Relics)
                if (random.Next(2) == 0 && profile.Gold >= relic.Price)
                    profile.TryForgeRelic(relic.Id, relic.Price);
            for (int slot = 2; slot <= 3; slot++)
                if (random.Next(2) == 0)
                    profile.TryForgeSkill(catalogue.HeroId, slot);
            if (random.Next(2) == 0)
                profile.Gear.AddWeaponGear(Sword, null).Level = random.Next(AnvilTable.MaxLevel + 1);
            for (GearSlot slot = GearSlot.Armour; slot <= GearSlot.Ring; slot++)
            {
                if (random.Next(2) == 0)
                    continue;
                ItemInstance item = profile.Gear.AddItem("item_" + slot, slot, UpgradeRarity.Common, null);
                item.Level = random.Next(AnvilTable.MaxLevel + 1);
                profile.Gear.Equip(item);
            }
        }

        // ---- The card ----

        // The surface's numbers in Gameplay.unity: 1370 tall between two margins of 24; the hint's place 167 between its gaps.
        private const float Surface = 1370f + 2f * 24f, Slot = 201f - GoalLayout.GapAbove - GoalLayout.GapBelow;
        private const float Offer = 180f, AchievementsLine = 106f;

        [TestCase(1760f, 0f, 3, GoalCardShape.Full, 3)]
        [TestCase(1760f, AchievementsLine, 3, GoalCardShape.Full, 3)]
        [TestCase(1760f, Offer, 3, GoalCardShape.Small, 3)]
        [TestCase(1760f, Offer + AchievementsLine, 3, GoalCardShape.Bare, 3)]
        [TestCase(1760f, Offer + AchievementsLine, 1, GoalCardShape.Full, 1)]
        [TestCase(2232f, Offer + AchievementsLine, 3, GoalCardShape.Full, 3)]
        [TestCase(1600f, 0f, 3, GoalCardShape.Small, 3)]
        // No room at all beside what stands: the hint's own place still holds two.
        [TestCase(1400f, 0f, 3, GoalCardShape.Bare, 2)]
        public void TheCardTakesTheLargestShapeThatFits(float height, float others, int goals, GoalCardShape shape, int rows)
        {
            float free = height - Surface - others;
            Assert.That(GoalLayout.Choose(Slot, free, goals, out int shown, out float grow), Is.EqualTo(shape));
            Assert.That(shown, Is.EqualTo(rows));
            Assert.That(grow, Is.LessThanOrEqualTo(Math.Max(0f, free)));
            Assert.That(GoalLayout.Height(shape, shown), Is.LessThanOrEqualTo(Slot + grow + .01f));
        }

        [Test]
        public void ARowsPartsStandInsideItOneUnderAnother()
        {
            Assert.That(GoalLayout.Choose(Slot, 500f, 0, out int none, out float grow), Is.EqualTo(GoalCardShape.None));
            Assert.That((none, grow), Is.EqualTo((0, 0f)));
            Assert.That(GoalLayout.FullTitleTop + GoalLayout.FullTitleHeight, Is.LessThanOrEqualTo(GoalLayout.FullLeftTop + 1f));
            Assert.That(GoalLayout.FullLeftTop + GoalLayout.FullLeftHeight, Is.LessThan(GoalLayout.FullBarTop));
            Assert.That(GoalLayout.FullBarTop + GoalLayout.FullBarHeight, Is.LessThan(GoalLayout.FullRow - 6f));
            Assert.That(GoalLayout.FullIcon, Is.LessThan(GoalLayout.FullRow));
            Assert.That(GoalLayout.SmallLineTop + GoalLayout.SmallLineHeight, Is.LessThan(GoalLayout.SmallBarTop));
            Assert.That(GoalLayout.SmallBarTop + GoalLayout.SmallBarHeight, Is.LessThan(GoalLayout.SmallRow - 6f));
            Assert.That(GoalLayout.SmallIcon, Is.LessThan(GoalLayout.SmallRow));
            for (GoalCardShape shape = GoalCardShape.Full; shape <= GoalCardShape.Bare; shape++)
                Assert.That(GoalLayout.RowTop(shape, 1) - GoalLayout.RowTop(shape, 0), Is.EqualTo(GoalLayout.RowHeight(shape) + GoalLayout.RowGap));
        }
    }
}
