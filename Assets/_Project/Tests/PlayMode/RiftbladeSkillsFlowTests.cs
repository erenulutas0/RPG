using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/46's skills 2 and 3 of the Riftblade in the scene (built 2026-12-09, docs/46 section 9): behind development/nix.txt
    // and development/skills.txt (2 or 3) as docs/57's skills are - or forged at the Forge - and then each slot does what the
    // simulation's run does through the same bodies: Quicksilver Flurry's seconds prime every strike of the Daggers
    // (MomentumState.Flurry, read in WeaponRuntime.TryAttack), so each crits and bleeds; Mirror Riposte's seconds turn every
    // hit away at the walk step (HeroMovementInput.Riposte, RiftbladeSkillRule.Guarded) and its striker takes a wound of 60 %
    // of the hit (CombatSetup.RiposteStruck). The fight is placed by hand (dummies on the hero's targets, the encounter and
    // every attack off), as RiftbladeFlowTests and NewHeroSkillsFlowTests place theirs. Written without Unity (the agent's
    // worktree): the lead runs them.
    public sealed class RiftbladeSkillsFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const float Frame = 1f / 60f;

        private CombatSetup _setup;
        private Health _hero;
        private AbilityController _ability;
        private HeroMovementInput _movement;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Riftblade skills cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        // nix.txt on, hero.txt naming Nix, and skills.txt's line (null: no file).
        private IEnumerator Load(string skills)
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "hall");
            File.WriteAllText(DevelopmentStart.RiftbladePath, "on");
            File.WriteAllText(DevelopmentStart.HeroPath, RiftbladeSkillRule.HeroId);
            if (skills != null)
            {
                File.WriteAllText(DevelopmentStart.SkillsPath, skills);
                // CombatSetup names the slots a run carries with the switch on.
                if (skills == "2" || skills == "3")
                    LogAssert.Expect(LogType.Log, new Regex(@"^\[Skills\] the run carries skill 1"));
            }
            Time.timeScale = 1;
            Time.captureDeltaTime = Frame;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
            _hero = GameObject.Find("Vanguard").GetComponent<Health>();
            _ability = _hero.GetComponent<AbilityController>();
            _movement = _hero.GetComponent<HeroMovementInput>();
        }

        // Dummies at floor offsets to the hero's right, the hero's targets alone; the encounter and every attack off.
        private Health[] Dummies(float health, params float[] offsets)
        {
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (AttackController attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            var dummies = new Health[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                dummies[i] = new GameObject("Riftblade skill dummy " + i).AddComponent<Health>();
                dummies[i].Initialize(health);
                dummies[i].transform.position = _hero.transform.position + Vector3.right * offsets[i];
            }
            _hero.GetComponent<Targeting>().SetCandidates(dummies);
            return dummies;
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheSkillsFileNixCarriesSkillOneAlone()
        {
            yield return Load(null);
            Assert.That(_setup.Hero.Id, Is.EqualTo(RiftbladeSkillRule.HeroId));
            Assert.That((_ability.SkillAt(2), _ability.SkillAt(3)), Is.EqualTo(((AbilityRuntime)null, (AbilityRuntime)null)));
            Assert.That(_ability.TryUse(2), Is.False);
            Assert.That((_setup.Momentum.Flurry, _setup.Riposte, _movement.Riposte),
                Is.EqualTo(((AbilityRuntime)null, (AbilityRuntime)null, (AbilityRuntime)null)), "nothing wired");
            Assert.That(_setup.Hero.SkillAt(2).Kind, Is.EqualTo(AbilityKind.QuicksilverFlurry), "the asset carries it; the run does not");
            Assert.That(_setup.Hero.SkillAt(3).Kind, Is.EqualTo(AbilityKind.MirrorRiposte));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator SkillsThreeWiresTheFlurryToTheStrideAndTheRiposteToTheWalkStep()
        {
            yield return Load("3");
            AbilityRuntime flurry = _ability.SkillAt(2), riposte = _ability.SkillAt(3);
            Assert.That((flurry.Kind, riposte.Kind), Is.EqualTo((AbilityKind.QuicksilverFlurry, AbilityKind.MirrorRiposte)));
            Assert.That((flurry.Duration, flurry.Cooldown), Is.EqualTo((RiftbladeSkillRule.FlurrySeconds, RiftbladeSkillRule.FlurryCooldown)));
            Assert.That((riposte.Duration, riposte.Cooldown, riposte.Amount),
                Is.EqualTo((RiftbladeSkillRule.RiposteSeconds, RiftbladeSkillRule.RiposteCooldown, RiftbladeSkillRule.RiposteWoundShare)));
            Assert.That(_setup.Momentum.Flurry, Is.SameAs(flurry), "the stride reads the flurry's seconds");
            Assert.That((_setup.Riposte, _movement.Riposte), Is.EqualTo((riposte, riposte)), "the walk step reads the riposte's");
            Assert.That(_ability.Dash, Is.Not.Null, "Phase Dash stays skill 1");
            Assert.That((_ability.SkillOf(AbilityKind.QuicksilverFlurry), _ability.SkillOf(AbilityKind.MirrorRiposte)),
                Is.EqualTo((flurry, riposte)));
            LogAssert.NoUnexpectedReceived();
        }

        // Quicksilver Flurry: the hero standing (nothing walked), every Daggers strike inside its 3 s crits - the primed crit
        // unless the rhythm's came first - and opens a wound; after the window a standing hero's strikes take no primed crit.
        [UnityTest, Timeout(90000)]
        public IEnumerator QuicksilverFlurryPrimesEveryDaggersStrikeForItsSeconds()
        {
            yield return Load("2");
            AbilityRuntime flurry = _ability.SkillAt(2);
            Assert.That(flurry.Kind, Is.EqualTo(AbilityKind.QuicksilverFlurry));
            Assert.That(_ability.SkillAt(3), Is.Null, "skills.txt 2: skill 2 alone");
            Health[] dummies = Dummies(1000000f, .3f);
            var attack = _hero.GetComponent<AttackController>();
            WeaponRuntime daggers = _setup.Weapon;
            // Each strike of the Daggers inside the window (crit, primed) and after it (primed); read after the frames.
            var inside = new List<(bool Critical, bool Primed)>();
            var after = new List<bool>();
            int wounds = 0;
            System.Action<Health, float> onWound = (enemy, worth) => wounds++;
            System.Action<Health, WeaponRuntime> onStrike = (target, weapon) =>
            {
                if (!ReferenceEquals(weapon, daggers))
                    return;
                if (flurry.IsActive)
                    inside.Add((weapon.LastStrikeCritical, weapon.LastStrikePrimed));
                else
                    after.Add(weapon.LastStrikePrimed);
            };
            BleedStatus.Wounded += onWound;
            attack.StruckWith += onStrike;
            try
            {
                Assert.That(_ability.TryUse(2), Is.True);
                attack.enabled = true;
                for (int i = 0; i < 300; i++)
                    yield return null;
            }
            finally
            {
                attack.StruckWith -= onStrike;
                BleedStatus.Wounded -= onWound;
                attack.enabled = false;
            }
            Assert.That(inside.Count, Is.GreaterThanOrEqualTo(6), "the Daggers struck through the 3 s");
            Assert.That(inside.TrueForAll(strike => strike.Critical), Is.True, "every strike inside the window crits");
            Assert.That(inside.FindAll(strike => strike.Primed).Count, Is.GreaterThanOrEqualTo(inside.Count / 2),
                "the primed crit on every strike but the rhythm's");
            Assert.That(wounds, Is.GreaterThanOrEqualTo(inside.Count), "every crit inside opened a wound");
            Assert.That(after.Count, Is.GreaterThan(0));
            Assert.That(after.FindAll(primed => primed).Count, Is.LessThanOrEqualTo(1),
                "standing after the window: no primed crit but the one a last rhythm crit kept");
            Assert.That(dummies[0].GetComponent<BleedStatus>(), Is.Not.Null);
            LogAssert.NoUnexpectedReceived();
        }

        // Mirror Riposte: from the next walk step every hit is turned away for 1.2 s - no health lost - and its striker bleeds
        // 60 % of it; the window over, a hit lands.
        [UnityTest, Timeout(90000)]
        public IEnumerator MirrorRiposteTurnsAHitAndWoundsItsStriker()
        {
            yield return Load("3");
            AbilityRuntime riposte = _ability.SkillAt(3);
            Health striker = Dummies(1000f, 1f)[0];
            float full = _hero.Current;
            Assert.That(_ability.TryUse(3), Is.True);
            yield return null;
            Assert.That(_hero.State.Guarded, Is.True, "the walk step reads the riposte's seconds into the guard");
            _hero.ApplyDamage(new DamageContext(20f, striker));
            Assert.That(_hero.Current, Is.EqualTo(full), "turned away: no health lost");
            Assert.That(_setup.RiposteTurned, Is.EqualTo(1));
            var bleed = striker.GetComponent<BleedStatus>();
            Assert.That(bleed, Is.Not.Null, "the striker bleeds");
            Assert.That(bleed.State.Pool, Is.EqualTo(BleedRule.WoundOf(20f, RiftbladeSkillRule.RiposteWoundShare)).Within(1e-4f),
                "60 % of the blow");
            for (int i = 0; i < 80 && riposte.IsActive; i++)
                yield return null;
            yield return null;
            Assert.That((riposte.IsActive, _hero.State.Guarded), Is.EqualTo((false, false)), "1.2 s and no longer");
            _hero.ApplyDamage(new DamageContext(20f, striker));
            Assert.That(_hero.Current, Is.LessThan(full), "the window over, the blow lands");
            Assert.That(_setup.RiposteTurned, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
