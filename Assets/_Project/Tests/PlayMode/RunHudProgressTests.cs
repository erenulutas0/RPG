using System.Collections;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Cryptforge.Tests
{
    // The HUD hears of every hit any enemy of the wave takes (EncounterController.ProgressChanged), several a frame in a
    // crowd and twice a second for every burning enemy. A hit that changes nothing the HUD shows - on an enemy that is not
    // the hero's target - formats no label and allocates nothing on its way through the views; a hit on the target keeps
    // its health for the pause screen's readout, writes nothing on that hidden panel, and the readout shows it as the pause
    // opens; the floor and wave lines read as they did.
    //
    // The hero's line is written once a frame however many blows land in it, as string.Format wrote it after the frame's
    // last one, and in Turkish at once when the language changes. The readout's enemy and gold lines are not written while
    // the panel is hidden, read as string.Format and HudText wrote them on every blow and coin when the pause opens, and
    // follow the language while it is open.
    public sealed class RunHudProgressTests
    {
        private Language? _before;

        [UnitySetUp]
        public IEnumerator Load()
        {
            _before = Loc.Override;
            TestProfile.Begin();
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.StartFloorPath));
            File.WriteAllText(DevelopmentStart.StartFloorPath, "floor_density_proof");
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f / 60;
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Loc.Override = _before;
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Run HUD progress cleanup"));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private static Text Label(string name) => GameObject.Find(name).GetComponent<Text>();

        [UnityTest, Timeout(120000)]
        public IEnumerator AHitThatChangesNothingTheHudShowsFormatsNothing()
        {
            var encounters = Object.FindFirstObjectByType<EncounterController>();
            for (int frame = 0; frame < 600 && encounters.AliveEnemyCount < 2; frame++)
                yield return null;
            Assert.That(encounters.AliveEnemyCount, Is.GreaterThanOrEqualTo(2), "The proof floor's wave stands.");
            // Nothing strikes from here on: the only hits are the test's.
            foreach (var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            yield return null;

            Health target = encounters.CurrentEnemy;
            Health other = null;
            for (int i = 0; i < encounters.WaveEnemyCount && other == null; i++)
            {
                Health enemy = encounters.WaveEnemyAt(i);
                if (enemy != null && enemy.IsAlive && enemy != target)
                    other = enemy;
            }
            Assert.That(target, Is.Not.Null);
            Assert.That(other, Is.Not.Null);
            Text floor = Label("Floor Label");
            Text enemyLabel = Label("Enemy Label");
            Text status = Label("Status Label");

            // The first hit makes the enemy's flash overlay; every later one is the steady state.
            other.ApplyDamage(new DamageContext(1f));
            string floorText = floor.text, enemyText = enemyLabel.text, statusText = status.text;
            Assert.That(() => other.ApplyDamage(new DamageContext(1f)), Is.Not.AllocatingGCMemory());
            Assert.That(encounters.CurrentEnemy, Is.SameAs(target), "The hit left the hero's target as it was.");
            Assert.That(floor.text, Is.EqualTo(floorText));
            Assert.That(enemyLabel.text, Is.EqualTo(enemyText));
            Assert.That(status.text, Is.EqualTo(statusText));
            Assert.That(floor.text, Does.StartWith("Floor "));
            Assert.That(status.text, Does.StartWith("Wave "));

            // The target's health (a tenth of it, so the whole number shown changes) is kept for the readout, which is hidden:
            // nothing is written on the blow, and the pause shows it the moment it opens.
            var hud = Object.FindFirstObjectByType<RunHud>();
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            int writes = hud.DetailWrites;
            target.ApplyDamage(new DamageContext(target.Maximum * .1f));
            Assert.That(enemyLabel.text, Is.EqualTo(enemyText), "Nothing is written on the hidden readout.");
            Assert.That(hud.DetailWrites, Is.EqualTo(writes));
            Assert.That(setup.Pause.TryPause(), Is.True);
            Assert.That(enemyLabel.text, Is.Not.EqualTo(enemyText));
            Assert.That(enemyLabel.text, Does.Contain(target.Current.ToString("0") + " / " + target.Maximum.ToString("0") + " HP"));
            Assert.That(setup.Pause.TryResume(), Is.True);
            yield return null;
        }

        // Blows of every size, several a frame: the hero's line is written once a frame (RunHud.HeroWrites), the text
        // string.Format wrote after the frame's last blow - its whole numbers as the custom format "0" rounds a float, 2.5
        // and 2.4999998 alike - and not at all in a frame without one; in Turkish the moment the language changes, and
        // after its own blows. Time stands still and nothing strikes, so the only blows are the test's. The proof floor's
        // rooms have no Turkish row on purpose (docs/60), so the fallback's warning may be logged: no log check here.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheHerosLineIsWrittenOnceAFrameAsStringFormatWroteIt()
        {
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            var hud = Object.FindFirstObjectByType<RunHud>();
            Health hero = Object.FindFirstObjectByType<HeroMovementInput>().GetComponent<Health>();
            Assert.That(setup.Hero, Is.Not.Null, "The run's hero.");
            foreach (var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            Time.timeScale = 0;
            yield return null;
            Text line = Label("Hero Label");
            Assert.That(line.text, Is.EqualTo(HeroLine(setup, hero)), "The line as it stands.");

            float[] blows = { .37f, 2.4999998f, .5f, 1.2345f, 3.6f * 1.288f * 1.2f, .0001f, 2.5f };
            for (int frame = 0; frame < 4; frame++)
            {
                int writes = hud.HeroWrites;
                float before = hero.Current;
                foreach (float blow in blows)
                    hero.ApplyDamage(new DamageContext(blow * (frame + 1) * .25f));
                Assert.That(hero.Current, Is.LessThan(before), "The blows land.");
                Assert.That(hud.HeroWrites, Is.EqualTo(writes), "Nothing is written as the blows land.");
                yield return null;
                Assert.That(hud.HeroWrites, Is.EqualTo(writes + 1), "One line for the frame's " + blows.Length + " blows.");
                Assert.That(line.text, Is.EqualTo(HeroLine(setup, hero)), "As string.Format wrote it after the last blow.");
            }
            int quiet = hud.HeroWrites;
            yield return null;
            yield return null;
            Assert.That(hud.HeroWrites, Is.EqualTo(quiet), "No blow, no line.");

            // The pause overlay's toggle: the line in Turkish at once, then as each blow leaves it.
            Loc.Override = Language.Turkish;
            Assert.That(line.text, Is.EqualTo(HeroLine(setup, hero)), "In Turkish at once.");
            Assert.That(line.text, Does.EndWith(" Can"), "Turkish's own health line.");
            hero.ApplyDamage(new DamageContext(1.75f));
            hero.ApplyDamage(new DamageContext(.125f));
            yield return null;
            Assert.That(line.text, Is.EqualTo(HeroLine(setup, hero)));
            Loc.Override = Language.English;
            Assert.That(line.text, Is.EqualTo(HeroLine(setup, hero)));
            Assert.That(line.text, Does.EndWith(" HP"));
        }

        // Blows on the target and coins picked up behind the hidden readout write nothing on it (RunHud.DetailWrites);
        // the pause opens on the lines every one of them would have written - the target's health and the others standing,
        // the gold and what a death would take, no relic - and, open, follows the language at once. Opened again with
        // nothing changed, nothing is written again. Time stands still and nothing strikes, so nothing else changes them.
        // The proof floor's rooms have no Turkish row on purpose (docs/60): no log check here.
        [UnityTest, Timeout(120000)]
        public IEnumerator ThePauseReadoutIsWrittenAsThePauseOpens()
        {
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            var encounters = setup.Encounters;
            var hud = Object.FindFirstObjectByType<RunHud>();
            for (int frame = 0; frame < 600 && encounters.AliveEnemyCount < 2; frame++)
                yield return null;
            Assert.That(encounters.AliveEnemyCount, Is.GreaterThanOrEqualTo(2), "The proof floor's wave stands.");
            foreach (var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            Time.timeScale = 0;
            yield return null;
            CanvasGroup details = GameObject.Find("Run Details").GetComponent<CanvasGroup>();
            Assert.That(details.alpha, Is.Zero, "The readout is hidden.");
            Text enemyLabel = Label("Enemy Label"), gold = Label("Gold Label"), relic = Label("Relic Label");

            Health target = encounters.CurrentEnemy;
            Assert.That(target, Is.Not.Null);
            string enemyBefore = enemyLabel.text, goldBefore = gold.text;
            int writes = hud.DetailWrites;
            for (int blow = 0; blow < 5; blow++)
            {
                target.ApplyDamage(new DamageContext(target.Maximum * .0437f));
                setup.Run.AddGold(7);
            }
            Assert.That(hud.ShownEnemy, Is.SameAs(target), "The blows fell on the target.");
            Assert.That(hud.DetailWrites, Is.EqualTo(writes), "Nothing is written behind the hidden panel.");
            Assert.That(enemyLabel.text, Is.EqualTo(enemyBefore));
            Assert.That(gold.text, Is.EqualTo(goldBefore));

            Assert.That(setup.Pause.TryPause(), Is.True);
            Assert.That(details.alpha, Is.EqualTo(1f));
            Assert.That(hud.DetailWrites, Is.EqualTo(writes + 1), "Written once, as the pause opens.");
            Assert.That(enemyLabel.text, Is.EqualTo(EnemyLine(setup, hud)));
            Assert.That(gold.text, Is.EqualTo(GoldLine(setup)));
            Assert.That(gold.text, Does.StartWith("Gold "));
            Assert.That(relic.text, Is.Empty, "No relic on this run.");

            // The overlay's toggle while it is open: the readout in Turkish at once, and back.
            Loc.Override = Language.Turkish;
            Assert.That(enemyLabel.text, Is.EqualTo(EnemyLine(setup, hud)), "The enemy line in Turkish at once.");
            Assert.That(enemyLabel.text, Does.Contain(" Can"));
            Assert.That(gold.text, Is.EqualTo(GoldLine(setup)), "The gold line in Turkish at once.");
            Assert.That(gold.text, Does.StartWith("Altın "));
            Loc.Override = Language.English;
            Assert.That(enemyLabel.text, Is.EqualTo(EnemyLine(setup, hud)));
            Assert.That(gold.text, Is.EqualTo(GoldLine(setup)));
            Assert.That(setup.Pause.TryResume(), Is.True);
            Assert.That(details.alpha, Is.Zero);

            int open = hud.DetailWrites;
            Assert.That(setup.Pause.TryPause(), Is.True);
            Assert.That(hud.DetailWrites, Is.EqualTo(open), "Nothing changed: nothing is written again.");
            Assert.That(enemyLabel.text, Is.EqualTo(EnemyLine(setup, hud)));
            Assert.That(setup.Pause.TryResume(), Is.True);
            yield return null;
        }

        // The hero's line as RunHud wrote it on every change of the hero's health.
        private static string HeroLine(CombatSetup setup, Health hero) =>
            string.Format(Loc.Numbers, setup.Text.HealthFormat, HeroText.Name(setup.Hero), hero.Current, hero.Maximum);

        // The readout's enemy line as RunHud wrote it on every blow: the gate boss's or the target's health, and how many
        // others of the pack stand.
        private static string EnemyLine(CombatSetup setup, RunHud hud)
        {
            EncounterController encounters = setup.Encounters;
            EnemyDefinition definition = encounters.GateBoss != null ? encounters.GateBossDefinition : encounters.CurrentDefinition;
            Health enemy = hud.ShownEnemy;
            int others = encounters.AliveEnemyCount - (enemy.IsAlive ? 1 : 0);
            return others > 0
                ? string.Format(Loc.Numbers, setup.Text.PackHealthFormat, definition.DisplayName, enemy.Current, enemy.Maximum, others)
                : string.Format(Loc.Numbers, setup.Text.HealthFormat, definition.DisplayName, enemy.Current, enemy.Maximum);
        }

        // The readout's gold line as RunHud wrote it on every coin (HudText reads as string.Format reads it).
        private static string GoldLine(CombatSetup setup) =>
            string.Format(setup.Text.GoldFormat, setup.Run.Gold, setup.Run.UnsecuredGold);
    }
}
