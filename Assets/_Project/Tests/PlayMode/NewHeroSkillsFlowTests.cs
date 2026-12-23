using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/69's skills 2 and 3 of the Bastion and the Beaconkeeper in the scene (built 2026-12-08, docs/69 section 12):
    // behind the hero's own switch (development/bastion.txt, beaconkeeper.txt) and development/skills.txt (2 or 3) as
    // docs/57's skills are - or forged at the Forge - and then each slot does what the simulation's run does through the
    // same bodies (DescentSimulation.NewHeroes.cs: Slam, Scatter, Throw): Groundbreak cashes the halo's bank into its slam
    // and dazes the crowd but the gate boss; Halo Cast and Piercing Volley strike one line at the heaviest elite or gate
    // boss; Scatter Shot strikes and slows the ring round the hero, the gate boss half. The fight is placed by hand (dummies
    // on the hero's targets, the encounter and every attack off), as HeroSkillsFlowTests and NewHeroesFlowTests place theirs.
    // Written without Unity (the agent's worktree): the lead runs them.
    public sealed class NewHeroSkillsFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const float Frame = 1f / 60f;

        public static readonly string[] HeroIds = { BastionRule.HeroId, BeaconkeeperRule.HeroId };

        private CombatSetup _setup;
        private Health _hero;
        private AbilityController _ability;
        private Targeting _targeting;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("New hero skills cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        // The hero's switch on, hero.txt naming it, and skills.txt's line (null: no file).
        private IEnumerator Load(string heroId, string skills)
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "hall");
            File.WriteAllText(heroId == BastionRule.HeroId ? DevelopmentStart.BastionPath : DevelopmentStart.BeaconkeeperPath, "on");
            File.WriteAllText(DevelopmentStart.HeroPath, heroId);
            if (skills != null)
            {
                File.WriteAllText(DevelopmentStart.SkillsPath, skills);
                // CombatSetup names the slots a run carries with the switch on.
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
            _targeting = _hero.GetComponent<Targeting>();
        }

        // Dummies at floor offsets from the hero, the hero's targets alone; the encounter and every attack off.
        private Health[] Dummies(float health, params Vector2[] offsets)
        {
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (AttackController attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            var dummies = new Health[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                dummies[i] = new GameObject("Skill dummy " + i).AddComponent<Health>();
                dummies[i].Initialize(health);
                dummies[i].transform.position = _hero.transform.position + new Vector3(offsets[i].x, ArenaFloor.WorldY(offsets[i].y), 0f);
            }
            _targeting.SetCandidates(dummies);
            return dummies;
        }

        // A skill's damage at the press, scaled by the first weapon's build as the run has it.
        private float Scaled(float damage) => SkillRule.Scaled(damage, _setup.Weapon.Damage, _setup.Weapon.BaseDamage);

        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheSkillsFileTheNewHeroesCarrySkillOneAlone([ValueSource(nameof(HeroIds))] string heroId)
        {
            yield return Load(heroId, null);
            Assert.That(_setup.Hero.Id, Is.EqualTo(heroId));
            Assert.That((_ability.SkillAt(2), _ability.SkillAt(3)), Is.EqualTo(((AbilityRuntime)null, (AbilityRuntime)null)));
            Assert.That(_ability.TryUse(2), Is.False);
            Assert.That(_setup.Hero.SkillAt(2), Is.Not.Null, "the asset carries it; the run does not");
            Assert.That(_setup.Hero.SkillAt(3), Is.Not.Null);
            LogAssert.NoUnexpectedReceived();
        }

        // Groundbreak: the halo's bank cashed into the slam - every enemy within 2.5 takes 15 (scaled) and the bank x 8, no
        // flare counted - each dazed 1 s but the gate boss; one outside untouched; the ember burst shown.
        [UnityTest, Timeout(90000)]
        public IEnumerator GroundbreakCashesTheHaloAndDazesTheCrowdButTheGateBoss()
        {
            yield return Load(BastionRule.HeroId, "2");
            Assert.That(_ability.SkillAt(2).Kind, Is.EqualTo(AbilityKind.Groundbreak));
            Assert.That(_ability.SkillAt(3), Is.Null, "skills.txt 2: skill 2 alone");
            var kit = (BastionKit)_setup.Kit;
            Health[] dummies = Dummies(1000f, new Vector2(1f, 0f), new Vector2(0f, 2f), new Vector2(-1.5f, -1f), new Vector2(3f, 0f));
            Health boss = dummies[2];
            _ability.IsGateBoss = enemy => ReferenceEquals(enemy, boss);
            kit.Kept(3f);
            Assert.That(kit.Retort.Bank, Is.EqualTo(3f));
            float strike = BastionRule.GroundbreakStrike(Scaled(BastionRule.GroundbreakDamage), 3f, BastionRule.RetortShare);

            Assert.That(_ability.TryUse(2), Is.True);
            for (int i = 0; i < 3; i++)
                Assert.That(1000f - dummies[i].Current, Is.EqualTo(strike).Within(1e-3f), "within 2.5: " + dummies[i].name);
            Assert.That(dummies[3].Current, Is.EqualTo(1000f), "3 is outside");
            Assert.That((kit.Retort.Bank, kit.Flares), Is.EqualTo((0f, 0)), "the bank cashed, no flare counted");
            Assert.That(_ability.RetortCashed, Is.EqualTo(3f));
            Assert.That(dummies[0].GetComponent<SlowStatus>().IsDazed, Is.True);
            Assert.That(dummies[1].GetComponent<SlowStatus>().IsDazed, Is.True);
            SlowStatus bossSlow = boss.GetComponent<SlowStatus>();
            Assert.That(bossSlow == null || !bossSlow.IsDazed, Is.True, "a gate boss is never dazed");
            yield return null;
            Assert.That(_setup.KitView.BurstShown, Is.True, "the slam's ember ring");
            for (int i = 0; i < Mathf.CeilToInt(BastionRule.GroundbreakDaze / Frame) + 5; i++)
                yield return null;
            Assert.That(dummies[0].GetComponent<SlowStatus>().IsDazed, Is.False, "the daze lasts 1 s");
            Assert.That(_ability.TryUse(2), Is.False, "cooling down for 16 s");
            LogAssert.NoUnexpectedReceived();
        }

        // Halo Cast: thrown at the heaviest elite or gate boss beyond the halo's own circle - not at a heavier one inside it -
        // striking every enemy within 0.9 of its 5-unit line, sparing one off it; the ember line shown.
        [UnityTest, Timeout(90000)]
        public IEnumerator HaloCastThrowsAtTheHeaviestBeyondTheHaloAndStrikesItsLine()
        {
            yield return Load(BastionRule.HeroId, "3");
            Assert.That((_ability.SkillAt(2).Kind, _ability.SkillAt(3).Kind), Is.EqualTo((AbilityKind.Groundbreak, AbilityKind.HaloCast)));
            float reach = _setup.Weapon.TargetReach;
            Assert.That(reach + 1.5f, Is.LessThan(BastionRule.HaloCastLength), "the far elite stands within the throw");
            Health[] dummies = Dummies(1000f, new Vector2(reach + 1.5f, 0f), new Vector2(-reach * .5f, 0f), new Vector2(reach * .5f, .5f),
                new Vector2(reach * .5f, 2f));
            Health far = dummies[0], near = dummies[1], onLine = dummies[2], offLine = dummies[3];
            far.State.SetMaximum(3000f);
            near.State.SetMaximum(5000f);
            _ability.IsHeavy = enemy => ReferenceEquals(enemy, far) || ReferenceEquals(enemy, near);
            float farBefore = far.Current, nearBefore = near.Current;

            Assert.That(_ability.TryUse(3), Is.True, "pressed with no heading: it aims itself");
            float damage = Scaled(BastionRule.HaloCastDamage);
            Assert.That(farBefore - far.Current, Is.EqualTo(damage).Within(1e-3f), "the heaviest beyond the halo's circle");
            Assert.That(1000f - onLine.Current, Is.EqualTo(damage).Within(1e-3f), "on its line");
            Assert.That(near.Current, Is.EqualTo(nearBefore), "the heavier one inside the halo is the Saw's, not the throw's");
            Assert.That(offLine.Current, Is.EqualTo(1000f), "2 off the line");
            yield return null;
            Assert.That(_setup.KitView.ThrowShown, Is.True, "the halo's line drawn");
            LogAssert.NoUnexpectedReceived();
        }

        // Piercing Volley: through the whole line at the heaviest elite or gate boss within 7 - every enemy within 0.6 of it
        // struck for 62.5 (scaled); one off the line spared. Then, on a fresh scene, along the autopilot's own heading.
        [UnityTest, Timeout(90000)]
        public IEnumerator PiercingVolleyStrikesThroughTheLineAtTheHeaviest()
        {
            yield return Load(BeaconkeeperRule.HeroId, "2");
            Assert.That(_ability.SkillAt(2).Kind, Is.EqualTo(AbilityKind.PiercingVolley));
            Health[] dummies = Dummies(1000f, new Vector2(0f, 6f), new Vector2(.3f, 2.5f), new Vector2(2f, 2.5f), new Vector2(4f, 0f));
            Health elite = dummies[0];
            elite.State.SetMaximum(3000f);
            _ability.IsHeavy = enemy => ReferenceEquals(enemy, elite);
            float eliteBefore = elite.Current;
            Assert.That(_ability.TryUse(2), Is.True);
            float damage = Scaled(BeaconkeeperRule.VolleyDamage);
            Assert.That(eliteBefore - elite.Current, Is.EqualTo(damage).Within(1e-3f), "the elite 6 up the floor");
            Assert.That(1000f - dummies[1].Current, Is.EqualTo(damage).Within(1e-3f), "the arrow passes through the one before it");
            Assert.That(dummies[2].Current, Is.EqualTo(1000f), "2 off the line");
            Assert.That(dummies[3].Current, Is.EqualTo(1000f), "the nearest, but not the line's");
            Assert.That(_ability.KitSkillDealt, Is.EqualTo(2f * damage).Within(1e-2f));
            yield return null;
            Assert.That(_setup.KitView.ThrowShown, Is.True, "the arrow's line drawn");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator PiercingVolleyTakesTheAutopilotsHeading()
        {
            yield return Load(BeaconkeeperRule.HeroId, "2");
            Health[] dummies = Dummies(1000f, new Vector2(0f, 6f), new Vector2(4f, .2f));
            _ability.IsHeavy = enemy => ReferenceEquals(enemy, dummies[0]);
            Assert.That(_ability.TryUse(2, new Vector2(2f, 0f)), Is.True, "along +x, as the simulation's pilot picked it");
            Assert.That(dummies[0].Current, Is.EqualTo(1000f), "the heading given, not the elite's");
            Assert.That(1000f - dummies[1].Current, Is.EqualTo(Scaled(BeaconkeeperRule.VolleyDamage)).Within(1e-3f));
            LogAssert.NoUnexpectedReceived();
        }

        // Scatter Shot: every enemy within 3 struck for 25 (scaled; the gate boss its share, SkillsBossShare) and slowed 50 % for
        // 2 s - the gate boss 25 % - one outside untouched; the ochre ring shown.
        [UnityTest, Timeout(90000)]
        public IEnumerator ScatterShotStrikesAndSlowsTheRingTheGateBossHalf()
        {
            yield return Load(BeaconkeeperRule.HeroId, "3");
            Assert.That((_ability.SkillAt(2).Kind, _ability.SkillAt(3).Kind), Is.EqualTo((AbilityKind.PiercingVolley, AbilityKind.ScatterShot)));
            Health[] dummies = Dummies(1000f, new Vector2(1f, 0f), new Vector2(-2.5f, 1f), new Vector2(0f, -2f), new Vector2(3.5f, 0f));
            Health boss = dummies[2];
            _ability.IsGateBoss = enemy => ReferenceEquals(enemy, boss);
            Assert.That(_ability.TryUse(3), Is.True);
            float damage = Scaled(BeaconkeeperRule.ScatterDamage);
            for (int i = 0; i < 3; i++)
                Assert.That(1000f - dummies[i].Current, Is.EqualTo(i == 2 ? damage * BeaconkeeperRule.SkillsBossShare : damage).Within(1e-3f),
                    "within 3: " + dummies[i].name);
            Assert.That(dummies[3].Current, Is.EqualTo(1000f), "3.5 is outside");
            Assert.That(dummies[0].GetComponent<SlowStatus>().Current, Is.EqualTo(BeaconkeeperRule.ScatterSlow));
            Assert.That(dummies[1].GetComponent<SlowStatus>().Current, Is.EqualTo(BeaconkeeperRule.ScatterSlow));
            Assert.That(boss.GetComponent<SlowStatus>().Current, Is.EqualTo(SkillRule.SlowOn(BeaconkeeperRule.ScatterSlow, true)),
                "the gate boss half");
            Assert.That(dummies[3].GetComponent<SlowStatus>(), Is.Null);
            yield return null;
            Assert.That(_setup.KitView.BurstShown, Is.True, "the ochre ring");
            for (int i = 0; i < Mathf.CeilToInt(BeaconkeeperRule.ScatterSeconds / Frame) + 5; i++)
                yield return null;
            Assert.That(dummies[0].GetComponent<SlowStatus>().Current, Is.EqualTo(0f), "the slow lasts 2 s");
            LogAssert.NoUnexpectedReceived();
        }

        // Pressed with nothing in reach, a skill is spent and wasted (docs/57 5.3's ability_wasted), as the Rush and the Burst.
        [UnityTest, Timeout(90000)]
        public IEnumerator ASkillWithNothingInReachIsWasted([ValueSource(nameof(HeroIds))] string heroId)
        {
            yield return Load(heroId, "3");
            Dummies(1000f, new Vector2(9f, 0f));
            int wasted = 0;
            _ability.Wasted += (slot, skill) => wasted++;
            Assert.That(_ability.TryUse(heroId == BastionRule.HeroId ? 2 : 3), Is.True, "the circle skill");
            Assert.That(wasted, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
