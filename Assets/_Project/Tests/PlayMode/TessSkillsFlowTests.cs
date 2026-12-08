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
    // docs/69's skills 2 and 3 of the Voltwright in the scene (built 2026-12-09, docs/69 section 14): behind
    // development/voltwright.txt and development/skills.txt (2 or 3) as docs/57's skills are - or forged at the Forge - and
    // then each slot does what the simulation's run does through the same bodies (DescentSimulation.Barrage.cs: FireBarrage,
    // AnchorTick): the Barrage fires three of the Mortar's shells at once on the densest point within its reach, the gate boss
    // half; the Coil Anchor slows and shocks what stands in its coil on the glyph's clock, the gate boss half slowed. The
    // fight is placed by hand (dummies on the hero's targets, the encounter and every attack off), as NewHeroSkillsFlowTests
    // places its own. Written without Unity (the agent's worktree): the lead runs them.
    public sealed class TessSkillsFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const float Frame = 1f / 60f;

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
            SceneManager.SetActiveScene(SceneManager.CreateScene("Tess skills cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        // The Voltwright's switch on, hero.txt naming her, and skills.txt's line (null: no file).
        private IEnumerator Load(string skills)
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "hall");
            File.WriteAllText(DevelopmentStart.VoltwrightPath, "on");
            File.WriteAllText(DevelopmentStart.HeroPath, VoltwrightRule.HeroId);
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

        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheSkillsFileTessCarriesSkillOneAlone()
        {
            yield return Load(null);
            Assert.That(_setup.Hero.Id, Is.EqualTo(VoltwrightRule.HeroId));
            Assert.That((_ability.SkillAt(2), _ability.SkillAt(3)), Is.EqualTo(((AbilityRuntime)null, (AbilityRuntime)null)));
            Assert.That(_ability.TryUse(2), Is.False);
            Assert.That(_setup.Hero.SkillAt(2).Kind, Is.EqualTo(AbilityKind.Barrage), "the asset carries it; the run does not");
            Assert.That(_setup.Hero.SkillAt(3).Kind, Is.EqualTo(AbilityKind.CoilAnchor));
            Assert.That(_ability.Anchor, Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        // The Barrage: a lone enemy behind the hero and a pack of three within the Mortar's reach - its three shells land on
        // the pack's member nearest the hero, each striking the whole pack for 34 scaled by the Mortar's build, the gate boss
        // among them half; the lone one and one beyond the reach untouched; three impacts shown; then cooling down for 12 s.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheBarrageFiresThreeShellsOnTheDensestPointTheGateBossHalf()
        {
            yield return Load("2");
            Assert.That(_ability.SkillAt(2).Kind, Is.EqualTo(AbilityKind.Barrage));
            Assert.That(_ability.SkillAt(3), Is.Null, "skills.txt 2: skill 2 alone");
            WeaponRuntime mortar = _ability.BarrageWeapon();
            Assert.That(mortar, Is.Not.Null);
            float reach = mortar.TargetReach, blast = mortar.SplashRadius;
            float x = reach - .5f;
            Assert.That(x - .6f + 1f, Is.GreaterThan(blast), "the lone one stands outside the pack's blast");
            Health[] dummies = Dummies(1000f, new Vector2(-1f, 0f), new Vector2(x, 0f), new Vector2(x - .6f, 0f), new Vector2(x, .6f),
                new Vector2(x + blast + 1f, 0f));
            Health lone = dummies[0], boss = dummies[3], far = dummies[4];
            _ability.IsGateBoss = enemy => ReferenceEquals(enemy, boss);
            float shell = SkillRule.Scaled(BarrageRule.ShellDamage, mortar.Damage, mortar.BaseDamage);

            Assert.That(_ability.TryUse(2), Is.True);
            Assert.That(1000f - dummies[1].Current, Is.EqualTo(3f * shell).Within(1e-2f), "three shells on the pack");
            Assert.That(1000f - dummies[2].Current, Is.EqualTo(3f * shell).Within(1e-2f), "the densest point: the pack's nearest");
            Assert.That(1000f - boss.Current, Is.EqualTo(3f * shell * BarrageRule.GateBossShare).Within(1e-2f), "the gate boss half");
            Assert.That(lone.Current, Is.EqualTo(1000f), "the lone one is not the densest point");
            Assert.That(far.Current, Is.EqualTo(1000f), "beyond the reach and the blast");
            Assert.That((_ability.BarrageShells, _ability.BarrageHits), Is.EqualTo((BarrageRule.Shells, 3 * BarrageRule.Shells)));
            Assert.That(_ability.BarrageDealt, Is.EqualTo(_ability.KitSkillDealt).Within(1e-2f));
            yield return null;
            Assert.That(_setup.KitView.ShownImpacts, Is.EqualTo(BarrageRule.Shells), "the three impacts");
            Assert.That(_ability.TryUse(2), Is.False, "cooling down for 12 s");
            LogAssert.NoUnexpectedReceived();
        }

        // The Coil Anchor: laid at the hero's feet, its ticks every half second slow what stands within 2.5 by 35 % (the gate
        // boss half) and shock it for 4 scaled by the first weapon; one outside untouched; the cyan coil shown while it lives,
        // ten ticks in its 5 s, then gone.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheCoilAnchorSlowsAndShocksWhatStandsInIt()
        {
            yield return Load("3");
            Assert.That((_ability.SkillAt(2).Kind, _ability.SkillAt(3).Kind), Is.EqualTo((AbilityKind.Barrage, AbilityKind.CoilAnchor)));
            Health[] dummies = Dummies(1000f, new Vector2(1f, 0f), new Vector2(0f, -2f), new Vector2(-1.5f, 1f), new Vector2(3f, 0f));
            Health boss = dummies[2], outside = dummies[3];
            _ability.IsGateBoss = enemy => ReferenceEquals(enemy, boss);
            float shock = SkillRule.Scaled(VoltwrightRule.CoilAnchorDamage, _setup.Weapon.Damage, _setup.Weapon.BaseDamage);

            Assert.That(_ability.TryUse(3), Is.True);
            yield return null;
            yield return null;
            for (int i = 0; i < 3; i++)
                Assert.That(1000f - dummies[i].Current, Is.EqualTo(shock).Within(1e-3f), "the first tick: " + dummies[i].name);
            Assert.That(dummies[0].GetComponent<SlowStatus>().Current, Is.EqualTo(VoltwrightRule.CoilAnchorSlow).Within(1e-6f));
            Assert.That(boss.GetComponent<SlowStatus>().Current,
                Is.EqualTo(SkillRule.SlowOn(VoltwrightRule.CoilAnchorSlow, true)).Within(1e-6f), "the gate boss half");
            Assert.That(outside.Current, Is.EqualTo(1000f), "3 is outside the coil");
            Assert.That(_setup.KitView.AnchorShown, Is.True, "the coil drawn");
            for (int i = 0; i < Mathf.CeilToInt(VoltwrightRule.CoilAnchorSeconds / Frame) + 10; i++)
                yield return null;
            int ticks = (int)(VoltwrightRule.CoilAnchorSeconds / BurnRule.TickSeconds + .5f);
            Assert.That(1000f - dummies[0].Current, Is.EqualTo(ticks * shock).Within(1e-2f), "a tick every half second");
            Assert.That(_ability.AnchorDealt, Is.EqualTo(3 * ticks * shock).Within(5e-2f));
            Assert.That(_ability.Anchor.IsLive, Is.False);
            Assert.That(_setup.KitView.AnchorShown, Is.False, "gone with its seconds");
            LogAssert.NoUnexpectedReceived();
        }

        // Pressed with nothing in reach, each is spent and wasted (docs/57 5.3's ability_wasted): the Barrage at the press, the
        // coil as it goes out with none of its ticks finding an enemy.
        [UnityTest, Timeout(90000)]
        public IEnumerator EachWithNothingInReachIsWasted()
        {
            yield return Load("3");
            Dummies(1000f, new Vector2(_ability.BarrageWeapon().TargetReach + 3f, 0f));
            int wasted = 0;
            _ability.Wasted += (slot, skill) => wasted++;
            Assert.That(_ability.TryUse(2), Is.True, "the Barrage");
            Assert.That(wasted, Is.EqualTo(1));
            Assert.That(_ability.TryUse(3), Is.True, "the coil");
            Assert.That(wasted, Is.EqualTo(1), "not yet: it lives");
            for (int i = 0; i < Mathf.CeilToInt(VoltwrightRule.CoilAnchorSeconds / Frame) + 10; i++)
                yield return null;
            Assert.That(wasted, Is.EqualTo(2), "the coil went out having found no one");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
