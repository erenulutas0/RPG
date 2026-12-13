using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Analytics;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // docs/46's Riftblade, Nix Vane (built 2026-12-06 behind development/nix.txt): the switch puts it on the roster and a
    // run starts with its 85 health, its Daggers, Phase Dash on the button and its own rendered look (docs/46 "Nix's
    // art", RiftbladeAnimationTests); without the switch nothing changes; Phase Dash walks the hero 3 units in 0.2 s and its
    // guard turns a Warden's slam away; its Daggers' crits open a bleed that ticks and kills; and a frame with Nix
    // allocates nothing.
    public sealed class RiftbladeFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const string RiftbladeId = "hero_riftblade";
        private const string VanguardId = "hero_vanguard";
        private const string ArcanistId = "hero_cinder_arcanist";
        private const float Frame = 1f / 60f;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            RunStartRequest.Clear();
            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Riftblade cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        // switchText: nix.txt's line (null: no file); hero: hero.txt's (null: no file); floor: start-floor.txt's.
        private static IEnumerator Load(string switchText, string hero, string region = "hall", string floor = null,
            PlayerProfile profile = null)
        {
            TestProfile.Begin(profile);
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, region);
            if (switchText != null)
                File.WriteAllText(DevelopmentStart.RiftbladePath, switchText);
            if (hero != null)
                File.WriteAllText(DevelopmentStart.HeroPath, hero);
            if (floor != null)
                File.WriteAllText(DevelopmentStart.StartFloorPath, floor);
            Time.timeScale = 1;
            Time.captureDeltaTime = Frame;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
        }

        private static CombatSetup Setup => Object.FindFirstObjectByType<CombatSetup>();
        private static Health Hero => GameObject.Find("Vanguard").GetComponent<Health>();

        private static string AbilityIcon()
        {
            foreach (var image in GameObject.Find("Ability Button").GetComponentsInChildren<Image>(true))
                if (image.sprite != null && image.sprite.name.StartsWith("UI_Icon_"))
                    return image.sprite.name;
            return string.Empty;
        }

        private static List<string> Ids(IReadOnlyList<Content.HeroDefinition> heroes)
        {
            var ids = new List<string>();
            foreach (Content.HeroDefinition hero in heroes)
                ids.Add(hero != null ? hero.Id : null);
            return ids;
        }

        // The encounter and every attack off, and the hero's targets these dummies alone, so a test places its own fight.
        private static Health[] Dummies(float health, params float[] offsets)
        {
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            Health hero = Hero;
            var dummies = new Health[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                dummies[i] = new GameObject("Bleed dummy " + i).AddComponent<Health>();
                dummies[i].Initialize(health);
                dummies[i].transform.position = hero.transform.position + Vector3.right * offsets[i];
            }
            hero.GetComponent<Targeting>().SetCandidates(dummies);
            return dummies;
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TheSwitchStartsARunWithNixsHealthDaggersDashAndItsOwnLook()
        {
            yield return Load("on", RiftbladeId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            Assert.That(Ids(setup.Heroes), Is.EqualTo(new[] { VanguardId, ArcanistId, RiftbladeId }), "the roster's third hero");
            Assert.That((setup.Hero.Id, setup.Hero.DisplayName, setup.Hero.Subtitle), Is.EqualTo((RiftbladeId, "Riftblade", "Nix Vane")));
            Assert.That(hero.Maximum, Is.EqualTo(85f), "the most fragile of the three");
            Assert.That(setup.HeroWeapon.Id, Is.EqualTo(EliteRule.DaggersId), "the Daggers, its own");
            Assert.That(setup.Ability.Kind, Is.EqualTo(AbilityKind.Dash), "Phase Dash on the one button");
            Assert.That((setup.Ability.Radius, setup.Ability.Cooldown), Is.EqualTo((PhaseDashRule.Length, PhaseDashRule.CooldownSeconds)));
            var ability = hero.GetComponent<AbilityController>();
            var movement = hero.GetComponent<HeroMovementInput>();
            Assert.That(ability.Dash, Is.Not.Null);
            Assert.That(ability.Dash.GuardSeconds, Is.EqualTo(PhaseDashRule.GuardSeconds));
            Assert.That(movement.Dash, Is.SameAs(ability.Dash), "the walk step moves the dash");
            Assert.That(setup.Momentum, Is.Not.Null, "Quicksilver Stride");
            Assert.That((setup.Weapon.Momentum, movement.Momentum), Is.EqualTo((setup.Momentum, setup.Momentum)),
                "the Daggers carry the stride, the walk feeds it");
            Assert.That(setup.HeroWeapon.Range, Is.EqualTo(1.8f), "the Daggers' own reach");
            Assert.That(setup.Weapon.Range, Is.EqualTo(1.8f + RiftbladeReachRule.DaggersReachBonus).Within(1e-5f),
                "its Daggers reach 2.2 (docs/70 section 15)");
            Assert.That((ability.SkillAt(2), ability.SkillAt(3)), Is.EqualTo(((AbilityRuntime)null, (AbilityRuntime)null)),
                "skill 1 alone without skills.txt (its skills 2 and 3: RiftbladeSkillsFlowTests)");
            Assert.That(setup.BleedMarks, Is.Not.Null, "the bleed's marks");
            Assert.That(AbilityIcon(), Does.Contain("PhaseDash"), "its own painted icon");
            Assert.That(GameObject.Find("Hero Label").GetComponent<Text>().text, Does.Contain("Riftblade"));
            var drawn = hero.GetComponent<RenderedCharacterAnimator>();
            Assert.That(drawn, Is.Not.Null, "drawn from a rendered set");
            Content.HeroDefinition ilya = setup.Heroes[1];
            Assert.That(drawn.Art, Is.SameAs(setup.Hero.RenderedArt), "its own set");
            Assert.That(drawn.Art.name, Is.EqualTo("RiftbladeArtSet"));
            Assert.That(drawn.Art, Is.Not.SameAs(ilya.RenderedArt), "nothing of Ilya's");
            Assert.That(drawn.Renderer.color, Is.EqualTo(Color.white), "drawn as rendered, untinted");
            LogAssert.NoUnexpectedReceived();
        }

        // Without nix.txt (or with "off" in it) the roster is the two heroes as shipped, hero.txt and the profile naming the
        // Riftblade fall back to the default, and nothing of the Riftblade's is wired.
        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheSwitchTheHeroChoiceIsUnchanged([Values(null, "off")] string switchText)
        {
            var profile = new PlayerProfile(0, null, null, 0);
            profile.SelectHero(RiftbladeId);
            yield return Load(switchText, RiftbladeId, profile: profile);
            CombatSetup setup = Setup;
            Health hero = Hero;
            Assert.That(Ids(setup.Heroes), Is.EqualTo(new[] { VanguardId, ArcanistId }), "the two heroes as shipped");
            Assert.That(setup.Hero.Id, Is.EqualTo(VanguardId), "a hero the roster lacks falls back to the default");
            Assert.That(hero.Maximum, Is.EqualTo(100f));
            Assert.That(setup.Ability.Kind, Is.EqualTo(AbilityKind.Burst));
            Assert.That((setup.Momentum, setup.Weapon.Momentum, hero.GetComponent<HeroMovementInput>().Momentum),
                Is.EqualTo(((MomentumState)null, (MomentumState)null, (MomentumState)null)));
            Assert.That(setup.Weapon.Range, Is.EqualTo(setup.HeroWeapon.Range), "no reach but the weapon's own");
            Assert.That(hero.GetComponent<AbilityController>().Dash, Is.Null);
            Assert.That(setup.BleedMarks, Is.Null);
            Assert.That(setup.GetComponent<BleedMarksView>(), Is.Null);
            Assert.That(AbilityIcon(), Does.Contain("ForgeBurst"));
            LogAssert.NoUnexpectedReceived();
        }

        // The map choice with the switch: a third hero card, the Riftblade's, with its own portrait (its south idle).
        [UnityTest, Timeout(90000)]
        public IEnumerator TheMapChoiceShowsNixThirdWithItsOwnPortrait()
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.Delete(DevelopmentStart.MapChoicePath);
            File.WriteAllText(DevelopmentStart.RiftbladePath, "on");
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            var view = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That(view, Is.Not.Null);
            Assert.That(view.HeroCardCount, Is.EqualTo(3));
            Assert.That(view.HeroAt(2).Id, Is.EqualTo(RiftbladeId));
            Assert.That(view.HeroNameAt(2), Does.StartWith("Riftblade").And.Contain("Nix Vane"));
            Assert.That(view.HeroWeaponAt(2), Is.EqualTo("Weapon: Daggers"));
            Assert.That(view.HeroPortraitAt(2), Is.SameAs(view.HeroAt(2).Portrait).And.Not.Null);
            Assert.That(view.HeroPortraitAt(2).name, Is.EqualTo("riftblade_idle_south_0"), "its own south idle");
            Assert.That(view.HeroPortraitAt(2), Is.Not.SameAs(view.HeroPortraitAt(1)), "not Ilya's");
            Assert.That(view.HeroStateAt(2), Is.EqualTo(MapChoiceView.ChooseText), "a development build opens every hero");
            LogAssert.NoUnexpectedReceived();
        }

        // Phase Dash: pressed along a heading, the next walk step takes it - 3 floor units in 0.2 s - and its travel primes the
        // Daggers' crit. Then, the dash pressed as the Warden's blow comes due within its guard (and its travel stopped, so the
        // hero stays on the mark), the blow comes down on the hero and is turned away: no health lost, SlamTurned raised.
        [UnityTest, Timeout(120000)]
        public IEnumerator PhaseDashMovesAndItsGuardTurnsTheWardensSlam()
        {
            yield return Load("on", RiftbladeId, "foundry", "floor_gate_boss_proof");
            CombatSetup setup = Setup;
            Health hero = Hero;
            foreach (var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            var ability = hero.GetComponent<AbilityController>();
            var movement = hero.GetComponent<HeroMovementInput>();
            EncounterController encounter = setup.Encounters;
            WardenSlamService warden = setup.Warden;
            float deadline = Time.realtimeSinceStartup + 40f;
            while (!(warden.IsFighting && !encounter.IsRevealHeld) && Time.realtimeSinceStartup < deadline)
            {
                ResolveUpgrades(setup);
                yield return null;
            }
            Assert.That(warden.IsFighting, Is.True, "the gate boss is fought");
            yield return null;

            // The dash's travel, along a heading the court leaves open for its whole length.
            float x0 = movement.Motion.X, y0 = movement.Motion.Y;
            IFloorMap map = Object.FindFirstObjectByType<ArenaView>().Geometry.Map;
            Vector2 heading = Vector2.zero;
            for (int i = 0; i < 8 && heading == Vector2.zero; i++)
            {
                float angle = (i * 45f + 270f) * Mathf.Deg2Rad;
                var candidate = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float tx = x0 + candidate.x * (PhaseDashRule.Length + .5f), ty = y0 + candidate.y * (PhaseDashRule.Length + .5f);
                if (map == null || map.Segment(x0, y0, tx, ty, HeroMotion.EdgeMargin))
                    heading = candidate;
            }
            Assert.That(heading, Is.Not.EqualTo(Vector2.zero), "an open heading round the hero");
            Assert.That(ability.TryUse(1, heading), Is.True);
            Assert.That(ability.Ability.IsReady, Is.False, "the cooldown spent");
            for (int i = 0; i < 14; i++)
                yield return null;
            float travelled = MomentumRule.Stride(x0, y0, movement.Motion.X, movement.Motion.Y);
            Assert.That(travelled, Is.EqualTo(PhaseDashRule.Length).Within(.05f), "3 floor units in 0.2 s");
            Assert.That(ability.Dash.IsDashing, Is.False);
            Assert.That(setup.Momentum.Walked, Is.EqualTo(MomentumRule.StrideUnits), "its travel is walking: the stride is full");

            // The guard against the slam: a mark down round the hero with the dash ready again, the press as the blow comes
            // due; only the blow after the press is read (one before it, with the dash still cooling, lands as ever).
            float full = hero.Current;
            bool turned = false, slammed = false, hit = false, pressed = false;
            warden.SlamTurned += () => turned |= pressed;
            warden.Slammed += h =>
            {
                if (!pressed)
                    return;
                slammed = true;
                hit = h;
            };
            deadline = Time.realtimeSinceStartup + 60f;
            while (!slammed && hero.IsAlive && Time.realtimeSinceStartup < deadline)
            {
                ResolveUpgrades(setup);
                if (!pressed && warden.Clock.IsMarked && ability.Ability.IsReady &&
                    SkillFootwork.BlowDueWithin(warden.Clock.TelegraphProgress, warden.Clock.Telegraph, PhaseDashRule.GuardSeconds, Frame))
                {
                    Assert.That(ability.TryUse(1, new Vector2(1f, 0f)), Is.True);
                    // Its travel stopped where it stands: the guard runs on its own clock, and the hero stays on the mark.
                    ability.Dash.Stop();
                    pressed = true;
                    full = hero.Current;
                }
                yield return null;
            }
            Assert.That((pressed, slammed), Is.EqualTo((true, true)), "pressed as the blow came due, and the blow came down");
            Assert.That(hit, Is.True, "the hero stood on the mark");
            Assert.That(turned, Is.True, "the guard turned the slam away");
            Assert.That(hero.Current, Is.EqualTo(full), "no health lost");
            for (int i = 0; i < 30; i++)
                yield return null;
            Assert.That(hero.State.Guarded, Is.False, "the guard lasts its 0.3 s and no longer");
            LogAssert.NoUnexpectedReceived();
        }

        // A crit of the Daggers opens a bleed of 60 % of its landing that ticks the enemy down over 3 s, and a bleed whose
        // pool outlasts the enemy kills it - a bleed kill, the hero's damage.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheDaggersCritOpensABleedThatTicksAndKills()
        {
            yield return Load("on", RiftbladeId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            Health[] dummies = Dummies(1000f, .3f);
            var attack = hero.GetComponent<AttackController>();
            setup.Momentum.Walk(MomentumRule.StrideUnits);
            var landings = new List<float>();
            dummies[0].Damaged += hit => landings.Add(hit.Amount);
            int struckBefore = attack.AttackCount;
            attack.enabled = true;
            for (int i = 0; i < 120 && attack.AttackCount == struckBefore; i++)
                yield return null;
            attack.enabled = false;
            Assert.That(attack.AttackCount, Is.EqualTo(struckBefore + 1));
            Assert.That(setup.Weapon.LastStrikeCritical, Is.True, "the strike crits");
            Assert.That(setup.Weapon.LastStrikePrimed || setup.Weapon.Pattern.IsCritical(setup.Weapon.AttacksMade), Is.True,
                "the primed crit, unless the rhythm's came first");
            var bleed = dummies[0].GetComponent<BleedStatus>();
            Assert.That(bleed, Is.Not.Null, "the crit opened a bleed");
            float wound = BleedRule.WoundOf(setup.Weapon.LastLanding, BleedRule.WoundShare);
            Assert.That(bleed.State.Pool, Is.EqualTo(wound).Within(1e-4f), "60 % of the crit as it landed");
            yield return null;
            Assert.That(setup.BleedMarks.On(dummies[0]), Is.Not.Null, "the mark over it");
            Assert.That(setup.BleedMarks.On(dummies[0]).sprite.name, Is.EqualTo("VFX Bleed Mark 0"), "one wound, one cut");
            float before = dummies[0].Current;
            bool shed = false;
            for (int i = 0; i < 200; i++)
            {
                yield return null;
                shed |= setup.BleedMarks.SheddingOn(dummies[0]);
            }
            Assert.That(shed, Is.True, "a tick sheds a droplet");
            Assert.That(setup.BleedMarks.SheddingOn(dummies[0]), Is.False, "and it is gone with the bleed");
            Assert.That(before - dummies[0].Current, Is.EqualTo(wound).Within(1e-3f), "the wound paid in full over 3 s");
            Assert.That(bleed.IsBleeding, Is.False);
            Assert.That(setup.BleedMarks.On(dummies[0]), Is.Null, "the mark goes with the bleed");

            // Each further wound on a bleeding enemy adds a cut, three at most.
            for (int cut = 0; cut < 4; cut++)
            {
                BleedStatus.On(dummies[0]).Wound(1f, hero, setup.Encounters.FightHold);
                yield return null;
                Assert.That(setup.BleedMarks.On(dummies[0]).sprite.name, Is.EqualTo("VFX Bleed Mark " + Mathf.Min(cut, 2)),
                    $"{cut + 1} wounds");
            }

            // A pool the enemy cannot outlast: the bleed's tick fells it.
            Health frail = Dummies(3f, 2f)[0];
            Health killed = null;
            System.Action<Health> onKill = enemy => killed = enemy;
            BleedStatus.BleedKill += onKill;
            try
            {
                BleedStatus.On(frail).Wound(12f, hero, setup.Encounters.FightHold);
                // Two ticks of 2 at 0.5 s and 1 s fell a body of 3.
                for (int i = 0; i < 90 && frail.IsAlive; i++)
                    yield return null;
            }
            finally
            {
                BleedStatus.BleedKill -= onKill;
            }
            Assert.That(frail.IsAlive, Is.False, "the bleed killed it");
            Assert.That(killed, Is.SameAs(frail), "a bleed kill");
            LogAssert.NoUnexpectedReceived();
        }

        // A frame with Nix's own work allocates nothing: the walk step's dash and guard and the stride it feeds, a Daggers
        // strike that takes the primed crit and opens a wound, a bleed's tick, the bleed's marks and the telemetry's hold -
        // GC.Alloc samples on this thread as Unity's AllocatingGCMemoryConstraint counts them.
        [UnityTest, Timeout(90000)]
        public IEnumerator AFrameWithNixAllocatesNothing()
        {
            yield return Load("on", RiftbladeId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            Health[] dummies = Dummies(1000000f, .3f, .6f);
            var ability = hero.GetComponent<AbilityController>();
            var movement = hero.GetComponent<HeroMovementInput>();
            var arena = Object.FindFirstObjectByType<ArenaView>();
            ArenaGeometry geometry = arena.Geometry;
            HeroDash dash = ability.Dash;
            MomentumState stride = setup.Momentum;
            WeaponRuntime daggers = setup.Weapon;
            var bridge = setup.GetComponent<RunTelemetryBridge>();
            BleedStatus.On(dummies[1]).Wound(1000f, hero, setup.Encounters.FightHold);
            BleedStatus bleed = dummies[1].GetComponent<BleedStatus>();
            System.Action walk = () =>
            {
                dash.Begin(1f, 0f);
                dash.StepGuard(Frame);
                hero.State.SetGuarded(dash.Guarded);
                float x = movement.Motion.X, y = movement.Motion.Y;
                dash.Move(movement.Motion, geometry, Frame);
                dash.Begin(-1f, 0f);
                dash.Move(movement.Motion, geometry, Frame);
                stride.Tick(Frame);
                stride.Walk(MomentumRule.Stride(x, y, movement.Motion.X, movement.Motion.Y));
                dash.Stop();
                dash.StepGuard(1f);
                hero.State.SetGuarded(false);
            };
            System.Action strike = () =>
            {
                stride.Walk(MomentumRule.StrideUnits);
                stride.Tick(MomentumRule.CooldownSeconds);
                daggers.Tick(10f);
                daggers.TryAttack(dummies[0], hero);
                if (daggers.LastStrikeCritical)
                    BleedStatus.On(dummies[0]).Wound(BleedRule.WoundOf(daggers.LastLanding, BleedRule.WoundShare), hero);
            };
            System.Action tick = () => bleed.Tick(.5f);
            System.Action marks = () => setup.BleedMarks.Refresh(1f / 60f);
            System.Action hold = () => bridge.ObserveDashHold(Frame);
            // Warm each once: the first pass adds the statuses and grows what it keeps.
            walk(); strike(); tick(); marks(); hold();
            var report = new System.Text.StringBuilder();
            int total = 0;
            foreach (var (name, action) in new[] { ("walk", walk), ("strike", strike), ("bleed", tick), ("marks", marks), ("hold", hold) })
            {
                int count = Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total += count;
            }
            TestContext.Out.WriteLine("GC.Alloc samples a call with Nix: " + report);
            Assert.That(total, Is.Zero, report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        private static void ResolveUpgrades(CombatSetup setup)
        {
            for (int i = 0; i < 8 && setup.Choices.Current != null && setup.Choices.Current.Kind == ChoiceKind.Upgrade; i++)
                setup.Choices.TrySelect(setup.Choices.Current, 0);
        }

        // GC.Alloc samples on this thread while the action runs, as FoundryActorDepthTests counts them.
        private static int Allocations(System.Action action)
        {
            Recorder recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            action();
            recorder.enabled = false;
            recorder.CollectFromAllThreads();
            return recorder.sampleBlockCount;
        }
    }
}
