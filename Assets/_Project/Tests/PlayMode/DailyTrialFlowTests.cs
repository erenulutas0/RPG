using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Progression.Trials;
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
    // docs/89's trial of the day in the game, behind development/daily.txt: nothing of it without the switch; the card on the
    // map choice and the run it starts, with the hero, the weapon and the curse it lends; the goal met once, stamped and paid
    // once a date; a run over midnight; a climb killed and resumed; and the words in both languages. DailyTrialTests hold the
    // rules without a scene. Written 2026-12-22 without a Unity to run it in: compiled only.
    public sealed class DailyTrialFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";

        private CombatSetup _setup;
        private Language? _language;
        private DateTime _now;

        [SetUp]
        public void Begin()
        {
            _language = Loc.Override;
            Loc.Override = Language.English;
            TestProfile.Begin();
            Time.timeScale = 1f;
            _now = new DateTime(2026, 12, 22, 21, 0, 0);
            TrialService.Clock = () => _now;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            yield return Leave();
            TrialService.Clock = null;
            RunStartRequest.Clear();
            FoundryMap.OutworksChannelOpen = false;
            TestProfile.End();
            Loc.Override = _language;
        }

        private static IEnumerator Leave()
        {
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Trial cleanup " + Guid.NewGuid().ToString("N")));
            if (scene.IsValid() && scene.isLoaded && scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
        }

        private IEnumerator Load(bool on = true)
        {
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.Delete(DevelopmentStart.MapChoicePath);
            if (on)
                File.WriteAllText(DevelopmentStart.DailyPath, "on");
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
        }

        private static MapChoiceView Panel => Object.FindFirstObjectByType<MapChoiceView>();

        // The card tapped once its input delay is over, and the run it loads.
        private IEnumerator StartTrial()
        {
            MapChoiceView panel = Panel;
            yield return new WaitForSecondsRealtime(MapChoiceView.InputDelay + .2f);
            Assert.That(panel.TrialCard.interactable, Is.True);
            panel.TrialCard.onClick.Invoke();
            CombatSetup before = _setup;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < deadline && (_setup == before || _setup == null))
            {
                yield return null;
                _setup = Object.FindFirstObjectByType<CombatSetup>();
            }
            yield return null;
            yield return null;
        }

        // The clock on the first day from `from` on that has this kind (and goal, where one is named).
        private void DayOf(string kindId, TrialGoal? goal = null)
        {
            for (int day = TrialCalendar.DayOf(new DateTime(2026, 12, 22)); ; day++)
            {
                DailyTrial trial = TrialCalendar.For(day);
                if (trial.Kind.Id != kindId || (goal.HasValue && trial.Objective.Goal != goal))
                    continue;
                TrialCalendar.TryDate(day, out DateTime date);
                _now = date.AddHours(21);
                return;
            }
        }

        private static void Meet(TrialProgress progress)
        {
            int target = progress.Objective.Target;
            for (int i = 0; i < target && !progress.IsMet; i++)
            {
                progress.FoeFelled(true, true);
                progress.PitTook(1);
                progress.ChestOpened();
            }
            progress.GoldIs(target);
            progress.LevelIs(target);
            progress.FloorCleared(1, 1f, 1f);
            Assert.That(progress.IsMet, Is.True);
        }

        private static IEnumerator EndRun()
        {
            GameObject.Find("Vanguard").GetComponent<Health>().ApplyDamage(new DamageContext(100000f));
            yield return null;
            yield return new WaitForSecondsRealtime(.7f);
        }

        private static string FilePath => Path.Combine(TestProfile.Folder, TrialStore.FileName);

        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutTheSwitchThereIsNothingOfIt()
        {
            yield return Load(false);
            Assert.That((_setup.Trials, _setup.Trial), Is.EqualTo(((TrialService)null, (DailyTrial)null)));
            Assert.That(Panel.TrialCard, Is.Null);
            Assert.That(GameObject.Find(MapChoiceView.TrialCardName), Is.Null);
            _setup.StartOnMap(1);
            yield return null;
            Assert.That(Object.FindFirstObjectByType<TrialHudView>(), Is.Null);
            yield return EndRun();
            Assert.That(Object.FindFirstObjectByType<RunResultView>().TrialLine, Is.Empty);
            Assert.That(File.Exists(FilePath), Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EachKindLendsWhatItSaysAndTheProfileKeepsItsOwn([ValueSource(nameof(Kinds))] string kindId)
        {
            DayOf(kindId);
            yield return Load();
            DailyTrial shown = Panel.TrialShown;
            Assert.That(shown.Kind.Id, Is.EqualTo(kindId));
            string chosen = _setup.Profile.SelectedHeroId;
            yield return StartTrial();

            Assert.That(_setup.Trial, Is.SameAs(shown));
            Assert.That((_setup.IsChoosingMap, _setup.Encounters.FloorNumber, _setup.Tier, _setup.Run.Seed),
                Is.EqualTo((false, 1, DifficultyTier.Forged, shown.Seed)));
            Assert.That(_setup.Hero.Id, Is.EqualTo(shown.Kind.HeroId));
            Assert.That(_setup.HeroWeapon.Id, Is.EqualTo(shown.Kind.WeaponId ?? _setup.Hero.StartingWeapon.Id));
            Assert.That(_setup.Encounters.ModifierInPlay != null ? _setup.Encounters.ModifierInPlay.Id : null,
                Is.EqualTo(shown.Kind.CursesFirstFloor ? TrialCatalogue.CursedGold : null));
            Assert.That(_setup.Profile.SelectedHeroId, Is.EqualTo(chosen), "The player's own choice stands.");
            Assert.That(Object.FindFirstObjectByType<TrialHudView>().ShownText, Is.EqualTo(TrialWords.Hud(_setup.Trials.Progress)));
            LogAssert.NoUnexpectedReceived();
        }

        // The numbers and the longest of the trial's lines, whole, between the cause and the gold.
        private static void AssertResultLinesFit(RunResultView result)
        {
            Text[] texts = result.GetComponentsInChildren<Text>(true);
            Text numbers = texts.Single(text => text.text.Contains(result.TrialLine));
            RectTransform own = numbers.rectTransform;
            string longest = numbers.text.Replace(result.TrialLine,
                Loc.Format("daily.result_milestone", "Trial of the Day met: +{0} gold with stamp {1}'s gift", 560, 100));
            TextGenerationSettings settings = numbers.GetGenerationSettings(new Vector2(own.rect.width, 0f));
            settings.resizeTextForBestFit = false;
            settings.fontSize = 26;
            float tall = new TextGenerator().GetPreferredHeight(longest, settings) / numbers.pixelsPerUnit;
            Assert.That(tall, Is.LessThanOrEqualTo(own.rect.height), "Nothing cut off, at 26.");
            foreach (Text other in texts)
            {
                RectTransform rect = other.rectTransform;
                if (other == numbers || rect.parent != own.parent || !other.isActiveAndEnabled || other.text.Length == 0)
                    continue;
                float apart = Mathf.Abs(rect.localPosition.y + rect.rect.center.y - own.localPosition.y - own.rect.center.y);
                Assert.That(apart, Is.GreaterThanOrEqualTo((rect.rect.height + own.rect.height) / 2f - .5f), other.name);
            }
        }

        private static IEnumerable<string> Kinds => TrialCatalogue.All.Select(kind => kind.Id);

        // Met, it is stamped and paid at once and once; the same day's second run says so and pays nothing.
        [UnityTest, Timeout(180000)]
        public IEnumerator TheDayIsPaidOnceHoweverOftenItIsPlayed()
        {
            yield return Load();
            Assert.That(Panel.TrialIsStamped, Is.False);
            yield return StartTrial();
            int gold = _setup.Profile.Gold;
            Meet(_setup.Trials.Progress);
            Assert.That(_setup.Profile.Gold, Is.EqualTo(gold + TrialReward.Daily));
            Assert.That(TestProfile.ReadSaved().Gold, Is.EqualTo(gold + TrialReward.Daily), "On the disk at once.");
            Assert.That(new TrialStore(TestProfile.Folder).Load().Owed, Is.Zero);
            yield return EndRun();
            var result = Object.FindFirstObjectByType<RunResultView>();
            Assert.That(result.TrialLine, Is.EqualTo(TrialWords.Result(_setup.Trials.Progress, TrialReward.Daily, 1)));
            AssertResultLinesFit(result);

            gold = TestProfile.ReadSaved().Gold;
            yield return Leave();
            yield return Load();
            Assert.That(Panel.TrialIsStamped, Is.True);
            yield return StartTrial();
            Meet(_setup.Trials.Progress);
            Assert.That((_setup.Profile.Gold, _setup.Trials.Stamps.Count, _setup.Trials.Earned), Is.EqualTo((gold, 1, 0)));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ARunOverMidnightKeepsItsTrialAndTheNextDayHasItsOwn()
        {
            _now = new DateTime(2026, 12, 22, 23, 58, 0);
            yield return Load();
            yield return StartTrial();
            DailyTrial begun = _setup.Trial;
            _now = _now.AddMinutes(10);
            Assert.That(_setup.Trials.Today.Day, Is.EqualTo(begun.Day + 1));
            Meet(_setup.Trials.Progress);
            Assert.That((_setup.Trials.Stamps.Has(begun.Day), _setup.Trials.Stamps.Has(begun.Day + 1)), Is.EqualTo((true, false)));
            yield return Leave();
            yield return Load();
            Assert.That((Panel.TrialShown.Day, Panel.TrialIsStamped), Is.EqualTo((begun.Day + 1, false)));
        }

        // docs/75: killed below its first gate, the climb goes on as the trial it began as, days later too.
        [UnityTest, Timeout(180000)]
        public IEnumerator AKilledTrialGoesOnAsTheTrialItWas()
        {
            File.WriteAllText(DevelopmentStart.ResumePath, "on");
            DayOf(TrialCatalogue.BorrowedBlades, TrialGoal.FellFoes);
            yield return Load();
            yield return StartTrial();
            DailyTrial begun = _setup.Trial;
            yield return ClearTheFloor();
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            int value = _setup.Trials.Progress.Value;
            Assert.That(value, Is.GreaterThan(0));

            yield return Leave();
            RunStartRequest.Clear();
            RunCheckpointStore.ForgetRefused();
            UnsavedProfile.Clear();
            TrialStore.ForgetUnsaved();
            FoundryMap.OutworksChannelOpen = false;
            _now = _now.AddDays(3);
            yield return SceneManager.LoadSceneAsync(ScenePath);
            _setup = Object.FindFirstObjectByType<CombatSetup>();

            Assert.That(_setup.IsResumedClimb, Is.True);
            Assert.That((_setup.Trial.Day, _setup.Trial.Kind, _setup.Trial.Objective, _setup.Trial.Seed),
                Is.EqualTo((begun.Day, begun.Kind, begun.Objective, begun.Seed)));
            Assert.That(_setup.HeroWeapon.Id, Is.EqualTo(TrialCatalogue.Daggers));
            Assert.That(_setup.Trials.Progress.Value, Is.EqualTo(value));
        }

        private IEnumerator ClearTheFloor()
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < deadline)
            {
                ChoicePrompt prompt = _setup.Choices.Current;
                if (prompt != null && prompt.Kind == ChoiceKind.Checkpoint)
                    yield break;
                if (prompt != null)
                    _setup.Choices.TrySelect(prompt, 0);
                else if (!_setup.Encounters.IsInNonCombatRoom && PackTestUtility.AnyAlive(_setup.Encounters))
                    PackTestUtility.KillWave(_setup.Encounters);
                yield return null;
            }
            Assert.Fail($"Floor 1's gate was not reached; stopped in room {_setup.Encounters.RoomNumber}.");
        }

        // A trial's run is a run: its achievements are earned and its cleared floors unlock, the lent hero hers.
        [UnityTest, Timeout(180000)]
        public IEnumerator ATrialsRunCountsForWhatEveryRunCountsFor()
        {
            File.WriteAllText(DevelopmentStart.AchievementsPath, "on");
            DayOf(TrialCatalogue.EmberGuest);
            yield return Load();
            Assert.That(_setup.Profile.HasUnlockedHero(TrialCatalogue.Ilya), Is.False);
            yield return StartTrial();
            yield return ClearTheFloor();
            Assert.That(_setup.Achievements.Engine.IsGranted("ach_first_footstep"), Is.True);
            Assert.That(_setup.Profile.DeepestFloorCleared, Is.EqualTo(1));
            Assert.That(_setup.Profile.HasUnlockedHero(TrialCatalogue.Ilya), Is.True, "She carried her Staff through The Foundry.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheCardAndTheStampsFitInBothLanguages()
        {
            var problems = new List<string>();
            foreach (Language language in new[] { Language.English, Language.Turkish })
            {
                Loc.Override = language;
                foreach (string kindId in Kinds)
                {
                    DayOf(kindId);
                    yield return Leave();
                    yield return Load();
                    TurkishScreensTests.Check(Panel.TrialCard.transform, $"{language} {kindId}", problems);
                }
                var store = new TrialStore(TestProfile.Folder);
                TrialStamps stamps = store.Load();
                for (int day = 0; day < 40; day++)
                    stamps.Stamp(TrialCalendar.For(day), 0);
                stamps.Paid();
                store.Save(stamps);
                yield return Leave();
                yield return Load();
                yield return new WaitForSecondsRealtime(MapChoiceView.InputDelay + .2f);
                MapChoiceView panel = Panel;
                panel.TrialStampsButton.onClick.Invoke();
                Assert.That(panel.TrialStamps.IsOpen, Is.True);
                Assert.That(panel.TrialStamps.CountText, Is.EqualTo(TrialWords.Count(40)));
                yield return null;
                TurkishScreensTests.Check(GameObject.Find(TrialStampsView.CanvasName).transform, $"{language} stamps", problems);
                yield return new WaitForSecondsRealtime(.4f);
                panel.TrialStamps.BackButton.onClick.Invoke();
                Assert.That(panel.TrialStamps.IsOpen, Is.False);
            }
            Assert.That(problems, Is.Empty);
        }
    }
}
