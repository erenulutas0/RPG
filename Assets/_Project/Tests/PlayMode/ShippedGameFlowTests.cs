using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Monetisation;
using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // The game as a player's phone has it (docs/95): no development file, and the build told it is a release one
    // (DevelopmentStart.DevelopmentBuildOverride, MonetisationRuntime's twin), so heroes are locked and the store sells nothing. A
    // new player's first launch, first result and second launch; and a player who has cleared floor 3, on the map choice with six
    // heroes and five floors, who starts on floor 4. Each feature's own tests hold what it does alone.
    public sealed class ShippedGameFlowTests
    {
        private const string VanguardId = "hero_vanguard";
        private const string IlyaId = "hero_cinder_arcanist";
        private const string ChoirId = "floor_choir_of_gears";
        private static readonly string[] Roster =
        {
            VanguardId, IlyaId, RiftbladeSkillRule.HeroId, BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId
        };
        // The shortest and the tallest portrait safe areas (TurkishTierScreensTests).
        private static readonly float[] SafeHeights = { 1760f, 2232f };
        private static readonly Vector3[] Corners = new Vector3[4];

        private Language? _language;
        private CombatSetup _setup;

        [UnitySetUp]
        public IEnumerator Begin()
        {
            _language = Loc.Override;
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Loc.Override = _language;
            Time.timeScale = 1f;
            yield return KillTheApp();
            DevelopmentStart.DevelopmentBuildOverride = null;
            MonetisationRuntime.DevelopmentBuildOverride = null;
            TestProfile.End();
        }

        // A fresh install (null) or a phone with this profile, in this language, launched.
        private IEnumerator Install(PlayerProfile profile, Language language)
        {
            Loc.Override = language;
            TestProfile.Begin(profile);
            TestProfile.AsShipped();
            DevelopmentStart.DevelopmentBuildOverride = false;
            MonetisationRuntime.DevelopmentBuildOverride = false;
            yield return Launch();
        }

        private IEnumerator Launch()
        {
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            yield return null;
            _setup = FoundryRunDriver.Setup;
            Assert.That(_setup, Is.Not.Null);
        }

        // The scene goes without the run ending, and what only the process held with it (ResumeOfferFlowTests.KillTheApp).
        private static IEnumerator KillTheApp()
        {
            Scene gameplay = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Shipped Game Killed " + Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(gameplay);
            RunStartRequest.Clear();
            UnsavedProfile.Clear();
            ArenaSaveStore.ForgetUnsaved();
            AchievementStore.ForgetUnsaved();
            RunCheckpointStore.ForgetRefused();
            FoundryMap.OutworksChannelOpen = false;
        }

        private static IEnumerator Until(Func<bool> condition, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ANewPlayerStartsAtOnceIsToldOneThingAtATimeAndChoosesFromTheSecondLaunchOn(
            [Values(Language.English, Language.Turkish)] Language language)
        {
            yield return Install(null, language);
            Assert.That((_setup.IsChoosingMap, _setup.IsOfferingResume), Is.EqualTo((false, false)), "Nothing to choose, nothing to go back to.");
            Assert.That(Object.FindFirstObjectByType<MapChoiceView>(), Is.Null);
            Assert.That(_setup.Encounters.IsFirstEncounterPending, Is.False, "The first wave is in.");
            Assert.That((_setup.FirstRun != null, _setup.Achievements != null, _setup.Climb != null), Is.EqualTo((true, true, true)));
            Assert.That((_setup.Trials != null, _setup.Sound != null), Is.EqualTo((false, false)), "What is still on trial stays off.");
            Assert.That(_setup.FirstRun.Record.RunsBegun, Is.EqualTo(1));
            AssertRoster(VanguardId);

            yield return OneThingAtATime();
            yield return AssertThePause();

            AchievementFlowTests.OnAPhone("Result Panel", HudLayout.PanelHeight);
            _setup.Run.End(RunOutcome.Defeat);
            yield return new WaitForSecondsRealtime(.8f);
            AssertTheFirstResult();

            // The app closed on the result and opened again: the choice, with every hero and every floor the climb has.
            yield return KillTheApp();
            yield return Launch();
            Assert.That((_setup.IsChoosingMap, _setup.IsOfferingResume), Is.EqualTo((true, false)), "The ended run is not offered again.");
            var view = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That(view != null && view.IsOpen, Is.True);
            Assert.That(Object.FindFirstObjectByType<ResumeOfferView>() == null || !Object.FindFirstObjectByType<ResumeOfferView>().IsOpen, Is.True);
            AssertTheChoice(view, 1, VanguardId);
            yield return AfterTheInputDelay();
            Assert.That(GuideSpeaks() || NoticeSpeaks(), Is.False, "Nothing is told over or under the choice.");
            AssertALockedHeroStaysLocked(view);

            view.CardButton(0).onClick.Invoke();
            yield return null;
            Assert.That((_setup.IsChoosingMap, view.IsOpen), Is.EqualTo((false, false)), "The Foundry begins in this scene.");
            Assert.That((_setup.Hero.Id, _setup.FirstRun.Record.RunsBegun), Is.EqualTo((VanguardId, 2)));
            LogAssert.NoUnexpectedReceived();
        }

        // One run from the Foundry that opens all five heroes and both skills: the result names them all, whole.
        [UnityTest, Timeout(240000)]
        public IEnumerator TheMostOneRunCanOpenStandsWholeOnTheResult([Values(Language.English, Language.Turkish)] Language language)
        {
            yield return Install(null, language);
            for (int floor = 1; floor <= 3; floor++)
                _setup.Profile.RecordFloorCleared(floor);
            foreach (HeroDefinition hero in _setup.Heroes)
                if (!hero.UnlockedFromStart)
                    Assert.That(_setup.Profile.UnlockHero(hero.Id), Is.True, hero.Id);
            AchievementFlowTests.OnAPhone("Result Panel", HudLayout.PanelHeight);
            _setup.Run.End(RunOutcome.Extracted);
            yield return new WaitForSecondsRealtime(.8f);
            var result = Object.FindFirstObjectByType<RunResultView>();
            Assert.That(result.IsOpen, Is.True);
            foreach (HeroDefinition hero in _setup.Heroes)
                Assert.That(result.HeroLine.Contains(HeroText.Name(hero)), Is.EqualTo(!hero.UnlockedFromStart), hero.Id);
            string words = GameObject.Find("Forge Hint Label").GetComponent<Text>().text;
            Assert.That(words, Does.Contain(result.HeroLine).And.Contain(result.SkillLine));
            Assert.That(result.SkillLine, Is.Not.Empty);
            AssertFits(GameObject.Find("Result Panel").transform, "The result");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator APlayerPastFloorThreeChoosesAmongSixHeroesAndStartsOnFloorFour(
            [Values(Language.English, Language.Turkish)] Language language)
        {
            yield return Install(new PlayerProfile(500, null, null, 3, unlockedHeroIds: new[] { IlyaId }), language);
            Assert.That(_setup.IsChoosingMap, Is.True);
            var view = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That(view != null && view.IsOpen, Is.True);
            AssertRoster(VanguardId, IlyaId);
            AssertTheChoice(view, 4, VanguardId, IlyaId);
            AssertTheAnvilNamesEveryWeapon();
            yield return AfterTheInputDelay();
            Assert.That(GuideSpeaks(), Is.False, "Not a new player.");
            AssertALockedHeroStaysLocked(view);
            Assert.That(view.CardButton(4).interactable, Is.False, "Floor 5 waits for floor 4.");

            CombatSetup before = _setup;
            Assert.That(view.FloorAt(3), Is.EqualTo(4));
            view.CardButton(3).onClick.Invoke();
            yield return Until(() => before == null && FoundryRunDriver.Setup != null && FoundryRunDriver.Setup.Run != null, 30f);
            _setup = FoundryRunDriver.Setup;
            Assert.That(before == null && _setup != null, Is.True, "The scene loaded again for the run.");
            yield return null;
            Assert.That((_setup.IsChoosingMap, RunStartRequest.IsPending), Is.EqualTo((false, false)));
            Assert.That((_setup.StartFloor, _setup.Encounters.FloorNumber, _setup.Encounters.Floor.Id), Is.EqualTo((4, 4, ChoirId)));
            Assert.That((_setup.Encounters.IsOnNewFloor, _setup.Bell != null), Is.EqualTo((true, true)), "On its own map, under its bell.");
            Assert.That(_setup.Run.Level, Is.EqualTo(DescentStart.CatchUpLevel(4, true)));

            FoundryRunDriver.HoldHero();
            Health hero = FoundryRunDriver.Hero;
            EncounterController encounters = _setup.Encounters;
            yield return FoundryRunDriver.Until(_setup, hero, () => !encounters.IsDescending && encounters.AliveEnemyCount > 0, 60f);
            Assert.That(encounters.AliveEnemyCount, Is.GreaterThan(0), "The Choir's first wave.");
            Assert.That(_setup.Run.HasEnded, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        // The six of the roster in their order, and only these may be played.
        private void AssertRoster(params string[] playable)
        {
            var ids = new List<string>();
            var open = new List<string>();
            foreach (HeroDefinition hero in _setup.Heroes)
            {
                ids.Add(hero.Id);
                if (_setup.IsHeroPlayable(hero))
                    open.Add(hero.Id);
            }
            Assert.That(ids, Is.EqualTo(Roster));
            Assert.That(open, Is.EqualTo(playable));
        }

        // The walking hint, then what the run's first moments earned: never both, and the hint first.
        private IEnumerator OneThingAtATime()
        {
            _setup.HeroStats.AddModifier(UpgradeStat.MaxHealth, new StatModifier(ModifierOperation.Flat, 1000000f));
            Health hero = FoundryRunDriver.Hero;
            hero.Heal(1000000f);
            // No kill, so no level-up stands in the way.
            hero.GetComponent<AttackController>().enabled = false;
            var movement = hero.GetComponent<HeroMovementInput>();
            bool together = false, noticeFirst = false;
            yield return Until(() =>
            {
                noticeFirst |= NoticeSpeaks();
                return GuideSpeaks();
            }, 6f);
            Assert.That(GuideSpeaks(), Is.True, "How to walk.");
            Assert.That(noticeFirst, Is.False);
            movement.Hold(Vector2.right);
            yield return Until(() =>
            {
                together |= GuideSpeaks() && NoticeSpeaks();
                return !GuideSpeaks();
            }, 6f);
            movement.Release();
            Assert.That(_setup.FirstRun.Record.IsLearned(FirstRunRecord.Move), Is.True);
            bool told = false;
            yield return Until(() =>
            {
                together |= GuideSpeaks() && NoticeSpeaks();
                told |= NoticeSpeaks();
                return told && !NoticeSpeaks();
            }, 30f);
            Assert.That((told, together), Is.EqualTo((true, false)), "The first achievement's notice, by itself.");
        }

        private static bool GuideSpeaks()
        {
            var guide = Object.FindFirstObjectByType<FirstRunGuideView>();
            return guide != null && guide.IsShowing;
        }

        private static bool NoticeSpeaks()
        {
            var notice = Object.FindFirstObjectByType<AchievementToastView>();
            return notice != null && notice.IsShowing;
        }

        private IEnumerator AssertThePause()
        {
            yield return Until(() => _setup.Pause.CanPause, 5f);
            Assert.That(_setup.Pause.TryPause(), Is.True);
            yield return null;
            var pause = Object.FindFirstObjectByType<PauseView>();
            Assert.That(pause.SettingsButton, Is.Not.Null);
            Assert.That(pause.SkipVideos, Is.Null, "Nothing to buy (docs/61).");
            AssertFits(pause.transform, "The pause");
            _setup.Pause.TryResume();
            yield return null;
        }

        private void AssertTheFirstResult()
        {
            var result = Object.FindFirstObjectByType<RunResultView>();
            Assert.That((result.IsOpen, result.ShowsPointer), Is.EqualTo((true, true)), "The first result points on.");
            Assert.That((result.OfferRowShown, result.GoalsShown), Is.EqualTo((false, 0)), "No video to watch, no goals yet.");
            Assert.That(GuideSpeaks() || NoticeSpeaks(), Is.False);
            AssertFits(GameObject.Find("Result Panel").transform, "The result");
            Assert.That(File.Exists(Path.Combine(TestProfile.Folder, RunCheckpointStore.FileName)), Is.False);
        }

        // Six heroes and five floors: who is locked and how it opens, which floors are open, every word whole and every card
        // clear of the others on the shortest and the tallest phone.
        private void AssertTheChoice(MapChoiceView view, int openFloors, params string[] playable)
        {
            Assert.That((view.HeroCardCount, view.CardCount), Is.EqualTo((6, 5)));
            Assert.That(view.SettingsButton, Is.Not.Null);
            Assert.That(view.SelectedHero.Id, Is.EqualTo(VanguardId));
            for (int i = 0; i < Roster.Length; i++)
            {
                HeroDefinition hero = view.HeroAt(i);
                Assert.That(hero.Id, Is.EqualTo(Roster[i]));
                Assert.That(view.HeroPortraitAt(i), Is.Not.Null, hero.Id);
                if (Array.IndexOf(playable, hero.Id) >= 0)
                    Assert.That(view.HeroStateAt(i), Is.EqualTo(hero == view.SelectedHero ? MapChoiceView.SelectedText : MapChoiceView.ChooseText), hero.Id);
                else
                    Assert.That(view.HeroStateAt(i), Does.StartWith(MapChoiceView.LockedWord).And.EndsWith(_setup.UnlockHint(hero)), hero.Id);
            }
            for (int i = 0; i < view.CardCount; i++)
                Assert.That((view.FloorAt(i), view.IsMapOpenAt(i), view.MapStateAt(i).Length == 0), Is.EqualTo((i + 1, i < openFloors, i < openFloors)),
                    "Floor " + (i + 1));

            var safe = (RectTransform)view.Panel.transform.Find("Map Choice Safe Area");
            if (safe.TryGetComponent(out SafeAreaFitter fitter))
                fitter.enabled = false;
            safe.anchorMin = safe.anchorMax = new Vector2(.5f, .5f);
            foreach (float height in SafeHeights)
            {
                safe.sizeDelta = new Vector2(1080f, height);
                Canvas.ForceUpdateCanvases();
                view.FitNow();
                AssertFits(view.Panel.transform, "The choice at " + height);
                var cards = new List<RectTransform>();
                for (int i = 0; i < view.HeroCardCount; i++)
                    cards.Add((RectTransform)view.HeroCardButton(i).transform);
                for (int i = 0; i < view.CardCount; i++)
                    cards.Add((RectTransform)view.CardButton(i).transform);
                Rect screen = Box(safe);
                for (int a = 0; a < cards.Count; a++)
                {
                    Rect box = Box(cards[a]);
                    Assert.That(screen.xMin <= box.xMin && box.xMax <= screen.xMax && screen.yMin <= box.yMin && box.yMax <= screen.yMax,
                        Is.True, cards[a].name + " on the screen at " + height);
                    for (int b = a + 1; b < cards.Count; b++)
                        Assert.That(box.Overlaps(Box(cards[b])), Is.False, $"{cards[a].name} over {cards[b].name} at {height}");
                }
            }
        }

        private static void AssertALockedHeroStaysLocked(MapChoiceView view)
        {
            Assert.That(view.HeroCardButton(5).interactable, Is.False);
            view.ChooseHero(5);
            Assert.That(view.SelectedHero.Id, Is.EqualTo(VanguardId));
        }

        // Every hero's weapon by its name: the Anvil's row said "weapon_forge_bow" for Sable.
        private void AssertTheAnvilNamesEveryWeapon()
        {
            foreach (HeroDefinition hero in _setup.Heroes)
            {
                WeaponDefinition weapon = _setup.WeaponFor(hero);
                Assert.That(weapon, Is.Not.Null, hero.Id);
                Assert.That(_setup.ItemDisplayName(weapon.Id), Is.EqualTo(weapon.DisplayName).And.Not.EqualTo(weapon.Id), hero.Id);
            }
        }

        private static void AssertFits(Transform root, string where)
        {
            var problems = new List<string>();
            TurkishScreensTests.Check(root, where, problems);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            TurkishScreensTests.AssertNoKeyShows();
        }

        private static IEnumerator AfterTheInputDelay()
        {
            float ready = Time.realtimeSinceStartup + MapChoiceView.InputDelay + .2f;
            while (Time.realtimeSinceStartup < ready)
                yield return null;
        }

        private static Rect Box(RectTransform rect)
        {
            rect.GetWorldCorners(Corners);
            return Rect.MinMaxRect(Corners[0].x, Corners[0].y, Corners[2].x, Corners[2].y);
        }
    }
}
