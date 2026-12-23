using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Sound;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // docs/85 in the scene (development/sound.txt): without the file nothing of it is there; with it the game's own events
    // ask for their sounds, the pause freezes the tells alone, and the pause screen's row turns it down and off. Heard by a
    // list in the AudioSources' place, so it runs whether or not the project has the Audio module.
    public sealed class SoundFlowTests
    {
        private sealed class Recorder : ISoundOutput
        {
            public readonly List<SoundPlay> Plays = new List<SoundPlay>();
            public readonly List<int> Stopped = new List<int>();
            public readonly float[] Levels = new float[6];
            public string Ambient;
            public int AmbientsAsked;
            public bool Frozen;
            public int Silenced;

            public float SecondsOf(SoundCue cue, int variant) => cue == SoundCue.TellWarden ? WardenRule.Telegraph
                : cue == SoundCue.TellAsh ? AshTideRule.WarningSeconds : .3f;
            public void Play(SoundPlay play) => Plays.Add(play);
            public void Stop(int voice) => Stopped.Add(voice);
            public void SetAmbient(string resource)
            {
                Ambient = resource;
                AmbientsAsked++;
            }
            public void SetFrozen(bool frozen) => Frozen = frozen;
            public void Silence() => Silenced++;

            public void SetLevels(float crowd, float reward, float hero, float danger, float ui, float ambient)
            {
                Levels[0] = crowd;
                Levels[1] = reward;
                Levels[2] = hero;
                Levels[3] = danger;
                Levels[4] = ui;
                Levels[5] = ambient;
            }

            public int Count(SoundCue cue) => Plays.Count(p => p.Cue == cue);
        }

        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";

        private Recorder _heard;
        private CombatSetup _setup;
        private Language? _language;
        private int _on;
        private int _volume;

        [SetUp]
        public void KeepThePlayersSetting()
        {
            _on = PlayerPrefs.GetInt(SoundRuntime.OnKey, -1);
            _volume = PlayerPrefs.GetInt(SoundRuntime.VolumeKey, -1);
            PlayerPrefs.DeleteKey(SoundRuntime.OnKey);
            PlayerPrefs.DeleteKey(SoundRuntime.VolumeKey);
            _language = Loc.Override;
            Loc.Override = Language.Turkish;
            _heard = null;
            SoundStage.OutputOverride = parent => _heard = new Recorder();
            Time.timeScale = 1f;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            SoundStage.OutputOverride = null;
            Restore(SoundRuntime.OnKey, _on);
            Restore(SoundRuntime.VolumeKey, _volume);
            Loc.Override = _language;
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Sound Cleanup " + Guid.NewGuid().ToString("N")));
            if (scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private static void Restore(string key, int was)
        {
            if (was < 0)
                PlayerPrefs.DeleteKey(key);
            else
                PlayerPrefs.SetInt(key, was);
        }

        private IEnumerator Load(string sound, string startFloor = null, string newFloor = null)
        {
            TestProfile.Begin(new PlayerProfile(20000, null, null, 3));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            if (startFloor != null)
            {
                File.WriteAllText(DevelopmentStart.StartFloorPath, startFloor);
                // A proof floor's rooms have no Turkish names, and the first to ask for one in a session logs it.
                Loc.Override = Language.English;
            }
            if (newFloor != null)
                File.WriteAllText(DevelopmentStart.NewFloorPath, newFloor);
            if (sound != null)
                File.WriteAllText(DevelopmentStart.SoundPath, sound);
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
        }

        private IEnumerator Until(Func<bool> condition, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                for (int i = 0; i < 8 && _setup.Choices.Current != null && _setup.Choices.Current.Kind == ChoiceKind.Upgrade; i++)
                    _setup.Choices.TrySelect(_setup.Choices.Current, 0);
                yield return null;
            }
        }

        private static void Tap(Button button) =>
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);

        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheFileNothingOfItIsThere([Values(null, "off")] string file)
        {
            yield return Load(file);
            Assert.That(_setup.Sound, Is.Null);
            Assert.That(_heard, Is.Null, "No output is even asked for.");
            Assert.That(Object.FindFirstObjectByType<PauseView>().SoundSettings, Is.Null);
            Assert.That(GameObject.Find("Sound"), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TheRunsOwnEventsAskForTheirSounds()
        {
            yield return Load("on");
            Assert.That(_setup.Sound, Is.Not.Null);
            Assert.That(_heard.Ambient, Is.EqualTo("Sound/floor_foundry_1"));
            yield return Until(() => _heard.Count(SoundCue.Kill) > 0, 30f);
            Assert.That(_heard.Count(SoundCue.Kill), Is.GreaterThan(0), "The first pack falls.");
            Assert.That(_heard.Plays.Any(p => SoundBook.Of(p.Cue).Category == SoundCategory.Crowd && p.Cue != SoundCue.Kill), Is.True, "Its strikes.");

            _setup.Run.End(RunOutcome.Defeat);
            Assert.That(_heard.Count(SoundCue.Defeat), Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheWardensMarkIsToldAndTheOthersStandBack()
        {
            yield return Load("on", "floor_gate_boss_proof");
            foreach (AttackController attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            WardenSlamService warden = _setup.Warden;
            yield return Until(() => warden.IsFighting && !_setup.Encounters.IsRevealHeld, 30f);
            Assert.That(_heard.Count(SoundCue.BossReveal), Is.EqualTo(1));
            yield return Until(() => _heard.Count(SoundCue.TellWarden) > 0, WardenRule.SlamEvery + 5f);
            Assert.That(_heard.Count(SoundCue.TellWarden), Is.EqualTo(1));
            yield return null;
            yield return null;
            yield return null;
            Assert.That(_heard.Levels[0], Is.LessThan(_heard.Levels[3] * .5f), "The crowd stands back.");

            // The pause: the tell waits with the mark.
            Assert.That(_setup.Pause.TryPause(), Is.True);
            Assert.That(_heard.Frozen, Is.True);
            yield return new WaitForSecondsRealtime(WardenRule.Telegraph + .5f);
            Assert.That(_setup.Sound.Director.IsRinging(SoundCue.TellWarden, Time.unscaledTimeAsDouble), Is.True);
            Assert.That(_setup.Pause.TryResume(), Is.True);
            Assert.That(_heard.Frozen, Is.False);
            yield return Until(() => _heard.Count(SoundCue.SlamWarden) > 0, WardenRule.Telegraph + 3f);
            Assert.That(_heard.Count(SoundCue.SlamWarden), Is.EqualTo(1));

            // The Warden falls under a mark: its tell is taken back.
            int tells = _heard.Count(SoundCue.TellWarden);
            yield return Until(() => _heard.Count(SoundCue.TellWarden) > tells, WardenRule.SlamEvery + 5f);
            int voice = _heard.Plays.Last(p => p.Cue == SoundCue.TellWarden).Voice;
            warden.Boss.ApplyDamage(new DamageContext(warden.Boss.Maximum * 40f));
            yield return Until(() => _heard.Stopped.Count > 0, 3f);
            Assert.That(_heard.Stopped, Does.Contain(voice));
            Assert.That(_heard.Count(SoundCue.BossFall), Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        // Both stand under Resume (docs/59 section 7): the policy's link goes below the row, on the screen still.
        [UnityTest, Timeout(90000)]
        public IEnumerator ThePolicysLinkStandsUnderTheSoundRow()
        {
            PrivacyPolicy.UrlOverride = "https://example.com/privacy";
            try
            {
                yield return Load("on");
                PauseView pause = Object.FindFirstObjectByType<PauseView>();
                Assert.That(_setup.Pause.TryPause(), Is.True);
                yield return null;
                var corners = new Vector3[4];
                ((RectTransform)pause.SoundSettings.transform).GetWorldCorners(corners);
                float foot = corners[0].y;
                ((RectTransform)pause.PrivacyLink.transform).GetWorldCorners(corners);
                Assert.That(corners[1].y, Is.LessThan(foot));
                Assert.That(corners[0].y, Is.GreaterThan(0f), "On the screen.");
            }
            finally
            {
                PrivacyPolicy.UrlOverride = null;
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator ThePauseScreensRowTurnsItDownAndOff()
        {
            yield return Load("on");
            PauseView pause = Object.FindFirstObjectByType<PauseView>();
            SoundSettingsView row = pause.SoundSettings;
            Assert.That(row, Is.Not.Null);
            Assert.That(_setup.Pause.TryPause(), Is.True);
            yield return null;
            Assert.That(row.SwitchText, Is.EqualTo("Ses: açık"));
            Assert.That(row.VolumeText, Is.EqualTo("Ses düzeyi: %100"));
            Tap(row.Switch);
            Assert.That(SoundRuntime.IsOn, Is.True, "Held as Resume is while the overlay opens.");
            yield return new WaitForSecondsRealtime(.6f);

            // Clear of Resume above it, and on the screen below.
            var corners = new Vector3[4];
            ((RectTransform)row.transform).GetWorldCorners(corners);
            float top = corners[1].y, bottom = corners[0].y;
            RectTransform resume = pause.transform.Find("Pause Panel/Safe Area/Resume Button").GetComponent<RectTransform>();
            resume.GetWorldCorners(corners);
            Assert.That(top, Is.LessThan(corners[0].y));
            Assert.That(bottom, Is.GreaterThan(0f));
            Canvas.ForceUpdateCanvases();
            foreach (Text label in row.GetComponentsInChildren<Text>())
                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(label.rectTransform.rect.width), label.text);

            float full = _heard.Levels[3];
            Tap(row.Volume);
            Assert.That(row.VolumeText, Is.EqualTo("Ses düzeyi: %75"));
            Assert.That(_heard.Levels[3], Is.EqualTo(full * SoundVolume.Gain(75)).Within(1e-3f));
            Tap(row.Switch);
            Assert.That(row.SwitchText, Is.EqualTo("Ses: kapalı"));
            Assert.That(_heard.Silenced, Is.EqualTo(1));
            Assert.That(row.Volume.interactable, Is.False);
            Assert.That(PlayerPrefs.GetInt(SoundRuntime.OnKey), Is.Zero);
            Assert.That(PlayerPrefs.GetInt(SoundRuntime.VolumeKey), Is.EqualTo(75));

            Assert.That(_setup.Pause.TryResume(), Is.True);
            _heard.Plays.Clear();
            yield return new WaitForSeconds(3f);
            Assert.That(_heard.Plays, Is.Empty, "Off is off.");
            LogAssert.NoUnexpectedReceived();
        }

        // What happened while the sound was off is not told when it is on again (docs/80 j4): the boss fell in silence.
        [UnityTest, Timeout(120000)]
        public IEnumerator TurnedOnAgainItTellsNothingThatIsOver()
        {
            yield return Load("on", "floor_gate_boss_proof");
            foreach (AttackController attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            WardenSlamService warden = _setup.Warden;
            yield return Until(() => warden.IsFighting && !_setup.Encounters.IsRevealHeld, 30f);
            yield return null;
            SoundRuntime.SetOn(false);
            warden.Boss.ApplyDamage(new DamageContext(warden.Boss.Maximum * 40f));
            yield return Until(() => warden.Boss == null, 5f);
            yield return null;
            yield return null;
            int asked = _heard.AmbientsAsked;
            SoundRuntime.SetOn(true);
            yield return null;
            yield return null;
            Assert.That(_heard.Count(SoundCue.BossFall), Is.Zero);
            // The proof floor has no loop of its own: that it is asked for is what counts.
            Assert.That(_heard.AmbientsAsked, Is.EqualTo(asked + 1), "The floor's loop is asked for again.");
            LogAssert.NoUnexpectedReceived();
        }

        // The ash's tell goes with the run it warned (docs/80 j5).
        [UnityTest, Timeout(90000)]
        public IEnumerator TheAshsTellEndsWithTheRun()
        {
            yield return Load("on", newFloor: "observatory");
            AshTideService ash = _setup.AshTide;
            yield return Until(() => ash.IsRunning, 10f);
            _setup.Encounters.SkipFloorClock(AshTideRule.FirstTideSeconds - AshTideRule.WarningSeconds + .1f - _setup.Encounters.FloorClockSeconds);
            yield return Until(() => _heard.Count(SoundCue.TellAsh) > 0, 3f);
            Assert.That(_heard.Count(SoundCue.TellAsh), Is.EqualTo(1));
            int voice = _heard.Plays.Last(p => p.Cue == SoundCue.TellAsh).Voice;
            Assert.That(_heard.Stopped, Has.No.Member(voice));
            _setup.Run.End(RunOutcome.Defeat);
            yield return null;
            yield return null;
            Assert.That(_heard.Stopped, Does.Contain(voice));
            LogAssert.NoUnexpectedReceived();
        }

        // The heartbeat waits for the run (docs/80 j6): under the pause, or the offer a restored climb stands under, it warns of
        // nothing, and played there it is not played when the hero is in danger.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheHeartbeatWaitsForTheRun()
        {
            yield return Load("on");
            Health hero = Object.FindFirstObjectByType<HeroMovementInput>().GetComponent<Health>();
            Assert.That(_setup.Pause.TryPause(), Is.True);
            hero.ApplyDamage(new DamageContext(hero.Current - hero.Maximum * .1f));
            yield return null;
            yield return null;
            Assert.That(hero.IsAlive, Is.True);
            Assert.That(_heard.Count(SoundCue.LowHealth), Is.Zero);
            Assert.That(_setup.Pause.TryResume(), Is.True);
            yield return null;
            yield return null;
            Assert.That(_heard.Count(SoundCue.LowHealth), Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator AButtonClicksAndASkillsButtonDoesNot()
        {
            yield return Load("on");
            _heard.Plays.Clear();
            _setup.Sound.Press(GameObject.Find("Pause Button").GetComponent<Button>());
            Assert.That(_heard.Count(SoundCue.Tap), Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(.2f);
            Button skill = Object.FindFirstObjectByType<AbilityButtonView>().Button;
            skill.interactable = true;
            _setup.Sound.Press(skill);
            _setup.Sound.Press(null);
            Assert.That(_heard.Count(SoundCue.Tap), Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

#if CRYPTFORGE_AUDIO
        // The real output, once the project has the Audio module: every clip loads, one listener hears, the tells alone wait
        // for the run.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheAudioSourcesPlayWhatTheDirectorAllows()
        {
            SoundStage.OutputOverride = null;
            yield return Load("on");
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            SoundPlayer player = Object.FindFirstObjectByType<SoundPlayer>();
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
                for (int v = 0; v < SoundBook.Of(cue).Variants; v++)
                    Assert.That(player.SecondsOf(cue, v), Is.GreaterThan(0f), cue + " " + v);
            yield return Until(() => player.Ambient.isPlaying, 5f);
            Assert.That(player.Ambient.isPlaying, Is.True);

            // Off takes the floor's loop too, and on brings it back (docs/80 j1).
            SoundRuntime.SetOn(false);
            yield return Until(() => !player.Ambient.isPlaying, 5f);
            Assert.That(player.Ambient.isPlaying, Is.False);
            SoundRuntime.SetOn(true);
            yield return Until(() => player.Ambient.isPlaying, 5f);
            Assert.That(player.Ambient.isPlaying, Is.True);

            player.Play(new SoundPlay(SoundCue.TellWarden, 0, SoundBook.FirstVoiceOf(SoundCategory.Danger), 1f, 1f));
            player.Play(new SoundPlay(SoundCue.Tap, 0, SoundBook.FirstVoiceOf(SoundCategory.Interface), 1f, 1f));
            Assert.That(player.SourceOf(SoundBook.FirstVoiceOf(SoundCategory.Danger)).ignoreListenerPause, Is.False);
            Assert.That(player.SourceOf(SoundBook.FirstVoiceOf(SoundCategory.Interface)).ignoreListenerPause, Is.True);
            Assert.That(_setup.Pause.TryPause(), Is.True);
            Assert.That(AudioListener.pause, Is.True);
            Assert.That(_setup.Pause.TryResume(), Is.True);
            Assert.That(AudioListener.pause, Is.False);
            LogAssert.NoUnexpectedReceived();
        }
#endif
    }
}
