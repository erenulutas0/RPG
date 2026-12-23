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
    // docs/82 section 9.7: what a gate boss takes of the Beaconkeeper in the scene - BeaconkeeperRule.SignatureBossShare of her
    // Bow and SkillsBossShare of Signal Flare, its splash, Piercing Volley and Scatter Shot - where a common enemy takes all of
    // each. The simulation reads the same two numbers through the same bodies (SableGateFightTests, BossBandTests). The fight is
    // placed by hand, as NewHeroSkillsFlowTests places its own. Written without Unity (the agent's worktree): the lead runs them.
    public sealed class SableGateShareFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const float Full = 1000f;

        private CombatSetup _setup;
        private Health _hero;
        private AbilityController _ability;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Sable gate share cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private IEnumerator Load(string skills)
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "hall");
            File.WriteAllText(DevelopmentStart.BeaconkeeperPath, "on");
            File.WriteAllText(DevelopmentStart.HeroPath, BeaconkeeperRule.HeroId);
            if (skills != null)
            {
                File.WriteAllText(DevelopmentStart.SkillsPath, skills);
                LogAssert.Expect(LogType.Log, new Regex(@"^\[Skills\] the run carries skill 1"));
            }
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f / 60f;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
            _hero = GameObject.Find("Vanguard").GetComponent<Health>();
            _ability = _hero.GetComponent<AbilityController>();
            Assert.That(_setup.Hero.Id, Is.EqualTo(BeaconkeeperRule.HeroId));
        }

        // Two bodies at floor offsets from the hero, its targets alone, the first the gate boss; every attack off. The run's own
        // reading of the gate boss must be there before the test puts its own in its place.
        private (Health boss, Health common) Place(Vector2 bossAt, Vector2 commonAt)
        {
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (AttackController attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            Health Body(string name, Vector2 at)
            {
                var body = new GameObject(name).AddComponent<Health>();
                body.Initialize(Full);
                body.transform.position = _hero.transform.position + new Vector3(at.x, ArenaFloor.WorldY(at.y), 0f);
                return body;
            }
            Health boss = Body("Gate boss", bossAt), common = Body("Common", commonAt);
            _hero.GetComponent<Targeting>().SetCandidates(new[] { boss, common });
            Assert.That(_ability.IsGateBoss, Is.Not.Null, "the run hands the skills its gate boss, with skills 2 and 3 or without");
            _ability.IsGateBoss = enemy => ReferenceEquals(enemy, boss);
            return (boss, common);
        }

        private float Scaled(float damage) => SkillRule.Scaled(damage, _setup.Weapon.Damage, _setup.Weapon.BaseDamage);

        private static void AssertShare(float onBoss, float onCommon, float damage, string what)
        {
            Assert.That(onCommon, Is.EqualTo(damage).Within(1e-3f), what + ": a common enemy takes all of it");
            Assert.That(onBoss, Is.EqualTo(BeaconkeeperRule.OnGateBoss(damage, true, BeaconkeeperRule.SkillsBossShare)).Within(1e-3f),
                what + ": the gate boss its share");
            Assert.That(onBoss, Is.LessThan(onCommon), what);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TheBowsShareIsHandedToTheRunsOwnBow()
        {
            yield return Load(null);
            (Health boss, Health common) = Place(new Vector2(2f, 0f), new Vector2(-2f, 0f));
            WeaponRuntime bow = _setup.Weapon;
            Assert.That(_setup.Kit.Signature, Is.SameAs(bow));
            Assert.That(bow.GateBossShare, Is.EqualTo(BeaconkeeperRule.SignatureBossShare), "no gear in the test's profile");
            bow.Tick(100f);
            Assert.That(bow.TryAttack(common, _hero, gateBoss: boss), Is.True);
            float whole = bow.LastLanding;
            Assert.That(Full - common.Current, Is.EqualTo(whole).Within(1e-3f));
            bow.Tick(100f);
            Assert.That(bow.TryAttack(boss, _hero, gateBoss: boss), Is.True);
            Assert.That(Full - boss.Current, Is.EqualTo(whole * BeaconkeeperRule.SignatureBossShare).Within(1e-3f));
            LogAssert.NoUnexpectedReceived();
        }

        // Skill 1 on a run that carries it alone and on one with all three: the gate boss as the flare's target, then in its splash.
        [UnityTest, Timeout(120000)]
        public IEnumerator SignalFlareAndItsSplash([Values(null, "3")] string skills, [Values(true, false)] bool bossIsTheTarget)
        {
            yield return Load(skills);
            (Health boss, Health common) = Place(new Vector2(3f, 0f), new Vector2(3f + BeaconkeeperRule.FlareSplash * .5f, 0f));
            (bossIsTheTarget ? boss : common).State.SetMaximum(5000f);
            float bossWas = boss.Current, commonWas = common.Current;
            Assert.That(_ability.TryUse(1), Is.True);
            float strike = Scaled(BeaconkeeperRule.FlareDamage);
            float splash = BeaconkeeperRule.Splash(BeaconkeeperRule.FlareSplashDamage,
                Scaled(1f));
            float onBoss = bossWas - boss.Current, onCommon = commonWas - common.Current;
            Assert.That(onBoss, Is.EqualTo((bossIsTheTarget ? strike : splash) * BeaconkeeperRule.SkillsBossShare).Within(1e-3f), "the gate boss its share");
            Assert.That(onCommon, Is.EqualTo(bossIsTheTarget ? splash : strike).Within(1e-3f), "a common enemy all of it");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator PiercingVolley()
        {
            yield return Load("2");
            (Health boss, Health common) = Place(new Vector2(5f, 0f), new Vector2(2.5f, 0f));
            Assert.That(_ability.TryUse(2, new Vector2(1f, 0f)), Is.True);
            AssertShare(Full - boss.Current, Full - common.Current, Scaled(BeaconkeeperRule.VolleyDamage), "Piercing Volley");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator ScatterShot()
        {
            yield return Load("3");
            (Health boss, Health common) = Place(new Vector2(2f, 0f), new Vector2(-2f, 0f));
            Assert.That(_ability.TryUse(3), Is.True);
            AssertShare(Full - boss.Current, Full - common.Current, Scaled(BeaconkeeperRule.ScatterDamage), "Scatter Shot");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
