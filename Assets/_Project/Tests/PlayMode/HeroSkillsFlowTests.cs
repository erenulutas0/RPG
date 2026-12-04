using System.Collections;
using System.IO;
using System.Reflection;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/57's skills 2 and 3 in the scene (phase 1): off unless development/skills.txt asks, and then each slot does what
    // the simulation's run does through the same bodies - the guard's armour on the hero's sheet for its seconds, the Rush's
    // strike, daze and dash, the glyph's slow and light, the ward's pool and its striker's burn. The fight is placed by hand
    // (dummies on the hero's targets, the encounter and every attack off), as CinderArcanistTests places its own.
    public sealed class HeroSkillsFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private CombatSetup _setup;
        private Health _hero;
        private AbilityController _ability;
        private Targeting _targeting;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Skills cleanup"));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private IEnumerator Load(string heroId, string skills)
        {
            TestProfile.Begin();
            if (heroId != null)
                File.WriteAllText(DevelopmentStart.HeroPath, heroId);
            if (skills != null)
                File.WriteAllText(DevelopmentStart.SkillsPath, skills);
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f / 60;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
            _hero = GameObject.Find("Vanguard").GetComponent<Health>();
            _ability = _hero.GetComponent<AbilityController>();
            _targeting = _hero.GetComponent<Targeting>();
        }

        private Health[] Dummies(params Vector2[] offsets)
        {
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (AttackController attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            var dummies = new Health[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                dummies[i] = new GameObject("Skill dummy " + i).AddComponent<Health>();
                dummies[i].Initialize(1000);
                dummies[i].transform.position = _hero.transform.position +
                                                new Vector3(offsets[i].x, ArenaFloor.WorldY(offsets[i].y), 0f);
            }
            _targeting.SetCandidates(dummies);
            return dummies;
        }

        [UnityTest]
        public IEnumerator WithoutTheFileARunCarriesSkillOneAlone()
        {
            yield return Load(null, null);
            Assert.That(_ability.Ability, Is.Not.Null);
            Assert.That(_ability.SkillAt(2), Is.Null);
            Assert.That(_ability.SkillAt(3), Is.Null);
            Assert.That(_ability.TryUse(2), Is.False);
            Assert.That(_ability.Dash, Is.Null);
            Assert.That(_setup.Hero.SkillAt(2), Is.Not.Null, "the asset carries it; the run does not");
        }

        [UnityTest]
        public IEnumerator TheVanguardsGuardHoldsItsSecondsAndItsRushStrikesDazesAndStopsOnImpact()
        {
            yield return Load(null, "3");
            Assert.That(_ability.SkillAt(2).Kind, Is.EqualTo(AbilityKind.Guard));
            Assert.That(_ability.SkillAt(3).Kind, Is.EqualTo(AbilityKind.Rush));
            Health[] dummies = Dummies(new Vector2(2.5f, .3f), new Vector2(3.5f, 0f), new Vector2(2f, 2f));

            Assert.That(_hero.State.DamageReduction, Is.EqualTo(0f));
            Assert.That(_ability.TryUse(2), Is.True);
            Assert.That(_hero.State.DamageReduction, Is.EqualTo(.5f), "+100 armour on a bare hero");
            for (int frame = 0; frame < 250; frame++)
                yield return null;
            Assert.That(_hero.State.DamageReduction, Is.EqualTo(0f), "the guard ends after its 4 s");

            // The Rush stops on impact (SkillRule.RushStopsOnImpact): 0.6 short of the first enemy ahead, striking up to it.
            float startX = _hero.transform.position.x;
            Assert.That(_ability.TryUse(3, Vector2.right), Is.True);
            Assert.That(dummies[0].Current, Is.EqualTo(1000f - 15f).Within(1e-3f), "the first on the path: struck");
            Assert.That(dummies[1].Current, Is.EqualTo(1000f), "beyond the impact: spared");
            Assert.That(dummies[2].Current, Is.EqualTo(1000f), "off the path");
            Assert.That(dummies[0].GetComponent<SlowStatus>().IsDazed, Is.True);
            for (int frame = 0; frame < 30; frame++)
                yield return null;
            Assert.That(_hero.transform.position.x - startX, Is.EqualTo(2.5f - SkillRule.RushImpactGap).Within(.05f),
                "the Rush halts 0.6 short of what it struck");
            Assert.That(dummies[0].GetComponent<SlowStatus>().IsDazed, Is.False, "the daze lasts 0.5 s");
            Assert.That(_ability.TryUse(3, Vector2.right), Is.False, "cooling down");
        }

        [UnityTest]
        public IEnumerator IlyasGlyphSlowsAndLightsAndItsWardBurnsTheStriker()
        {
            yield return Load("hero_cinder_arcanist", "3");
            Assert.That(_ability.SkillAt(2).Kind, Is.EqualTo(AbilityKind.Sigil));
            Assert.That(_ability.SkillAt(3).Kind, Is.EqualTo(AbilityKind.Ward));
            Health[] dummies = Dummies(new Vector2(1f, 0f), new Vector2(0f, 2.4f), new Vector2(3f, 0f));

            Assert.That(_ability.TryUse(2), Is.True);
            yield return null;
            yield return null;
            SlowStatus inside = dummies[0].GetComponent<SlowStatus>();
            Assert.That(inside, Is.Not.Null);
            Assert.That(inside.Current, Is.EqualTo(.4f), "40 % slower inside");
            Assert.That(inside.CurrentHeat, Is.EqualTo(2f), "its burn doubled");
            Assert.That(dummies[0].GetComponent<BurnStatus>().IsBurning, Is.True, "an unburnt enemy inside catches a stack");
            Assert.That(dummies[1].GetComponent<SlowStatus>(), Is.Not.Null, "2.4 from the glyph's centre is inside");
            Assert.That(dummies[2].GetComponent<SlowStatus>(), Is.Null, "3 is outside");

            Assert.That(_ability.TryUse(3), Is.True);
            Assert.That(_hero.State.Ward, Is.EqualTo(18f).Within(1e-4f), "20 % of 90");
            float health = _hero.Current;
            _hero.ApplyDamage(new DamageContext(10f, dummies[2]));
            Assert.That(_hero.Current, Is.EqualTo(health), "the ward took the blow");
            Assert.That(dummies[2].GetComponent<BurnStatus>().Stacks, Is.EqualTo(SkillRule.WardStacks), "the striker caught fire");
            for (int frame = 0; frame < 130; frame++)
                yield return null;
            Assert.That(_hero.State.Ward, Is.EqualTo(0f), "the ward ends after its 2 s");
        }

        private static IEnumerator Frames(int count)
        {
            for (int frame = 0; frame < count; frame++)
                yield return null;
        }

        // The boss's reveal holds the fight (EncounterController.HoldForReveal, the hold BossRevealView sets) and docs/57's
        // skills with it, as it holds the weapons and the burns (the review of 2026-12-04: their clocks ran through its
        // ~2.6 s): the guard keeps its seconds and its armour, both cooldowns stand still, the Rush's daze keeps its seconds
        // on the dummy it struck, and the dash under way stops where it is. Once the hold lets go every clock runs on from
        // where it stood, and the hero walks no farther. GateBossFlowTests holds them under the reveal itself.
        [UnityTest]
        public IEnumerator TheFightsHoldKeepsTheGuardTheCooldownsAndTheDazeAndStopsTheDash()
        {
            yield return Load(null, "3");
            Health[] dummies = Dummies(new Vector2(3.5f, 0f));
            AbilityRuntime guard = _ability.SkillAt(2), rush = _ability.SkillAt(3);
            Assert.That(_ability.TryUse(2), Is.True);
            Assert.That(_ability.TryUse(3, Vector2.right), Is.True);
            SlowStatus daze = dummies[0].GetComponent<SlowStatus>();
            Assert.That(daze.IsDazed, Is.True, "struck and dazed");
            yield return null;
            Assert.That(_ability.Dash.IsDashing, Is.True, "the dash under way");

            _setup.Encounters.HoldForReveal(true);
            yield return null;
            Assert.That(_ability.IsHeld, Is.True);
            Assert.That(_ability.Dash.IsDashing, Is.False, "the hold stops the dash where it is");
            Vector3 stood = _hero.transform.position;
            float guardLeft = guard.ActiveLeft;
            (float, float, float, float) clocks = (guard.Remaining, guardLeft, rush.Remaining, daze.State.DazeLeft);
            for (int frame = 0; frame < 156; frame++)
            {
                yield return null;
                Assert.That((guard.Remaining, guard.ActiveLeft, rush.Remaining, daze.State.DazeLeft), Is.EqualTo(clocks),
                    "no skill clock runs while the fight is held");
            }
            Assert.That(_hero.State.DamageReduction, Is.EqualTo(.5f), "the guard's armour holds");
            Assert.That(daze.IsDazed, Is.True, "the daze keeps its seconds");
            Assert.That(_hero.transform.position, Is.EqualTo(stood), "the hero stands");

            _setup.Encounters.HoldForReveal(false);
            yield return Frames(31);
            Assert.That(daze.IsDazed, Is.False, "then the daze runs out its half second");
            Assert.That(guard.ActiveLeft, Is.EqualTo(guardLeft - 31f / 60f).Within(.02f), "and the guard runs on from where it stood");
            Assert.That(rush.Remaining, Is.LessThan(clocks.Item3), "and the cooldowns");
            Assert.That(_hero.transform.position, Is.EqualTo(stood), "no dash lunges on");
        }

        // The same hold over Ilya's: the glyph neither ticks nor fades, its slow keeps its seconds on the dummy inside, and
        // the ward keeps its pool and its seconds; once the hold lets go the glyph burns exactly the seconds it had left.
        [UnityTest]
        public IEnumerator TheFightsHoldKeepsIlyasGlyphItsSlowAndHerWard()
        {
            yield return Load("hero_cinder_arcanist", "3");
            Health[] dummies = Dummies(new Vector2(1f, 0f));
            AbilityRuntime sigil = _ability.SkillAt(2), ward = _ability.SkillAt(3);
            Assert.That(_ability.TryUse(2), Is.True);
            Assert.That(_ability.TryUse(3), Is.True);
            yield return null;
            yield return null;
            SlowStatus slowed = dummies[0].GetComponent<SlowStatus>();
            Assert.That(slowed.Current, Is.EqualTo(.4f), "slowed inside the glyph");

            _setup.Encounters.HoldForReveal(true);
            yield return null;
            SigilZone glyph = _ability.Sigil;
            float age = glyph.Elapsed;
            (float, int, float, float, float, float) clocks =
                (age, glyph.Ticks, sigil.Remaining, ward.Remaining, ward.ActiveLeft, slowed.State.SlowLeft);
            for (int frame = 0; frame < 156; frame++)
            {
                yield return null;
                Assert.That((glyph.Elapsed, glyph.Ticks, sigil.Remaining, ward.Remaining, ward.ActiveLeft, slowed.State.SlowLeft),
                    Is.EqualTo(clocks), "no skill clock runs while the fight is held");
            }
            Assert.That(glyph.IsLive, Is.True, "the glyph still burns");
            Assert.That(slowed.Current, Is.EqualTo(.4f), "its slow holds");
            Assert.That(_hero.State.Ward, Is.EqualTo(18f).Within(1e-4f), "the ward keeps its pool");

            _setup.Encounters.HoldForReveal(false);
            int burning = 0;
            while (glyph.IsLive && burning < 600)
            {
                yield return null;
                burning++;
            }
            Assert.That(burning / 60f, Is.EqualTo(sigil.Duration - age).Within(2f / 60f), "the glyph burns the seconds it had left");
            Assert.That(_hero.State.Ward, Is.EqualTo(0f), "the ward ran out its seconds after the hold");
        }

        // Skill 1 under the same hold (2026-12-05: the review of 2026-12-04 held skills 2 and 3 and left skill 1's cooldown
        // running through the reveal): pressed in a shipped run - skill 1 alone - the Vanguard's Forge Burst and Ilya's
        // Crucible Vent keep their cooldowns while the fight is held, then run on from where they stood. GateBossFlowTests
        // holds the Forge Burst under the reveal itself.
        [UnityTest]
        public IEnumerator TheFightsHoldKeepsTheForgeBurstsCooldown()
        {
            yield return SkillOneHeld(null, AbilityKind.Burst);
        }

        [UnityTest]
        public IEnumerator TheFightsHoldKeepsTheCrucibleVentsCooldown()
        {
            yield return SkillOneHeld("hero_cinder_arcanist", AbilityKind.Vent);
        }

        private IEnumerator SkillOneHeld(string heroId, AbilityKind kind)
        {
            yield return Load(heroId, null);
            Dummies(new Vector2(1f, 0f));
            AbilityRuntime first = _ability.Ability;
            Assert.That(first.Kind, Is.EqualTo(kind));
            Assert.That(_ability.SkillAt(2), Is.Null, "a shipped run carries skill 1 alone");
            Assert.That(_ability.TryUse(), Is.True);
            yield return Frames(30);
            float cooling = first.Remaining;
            Assert.That(cooling, Is.GreaterThan(0f).And.LessThan(first.Cooldown), "cooling down");

            _setup.Encounters.HoldForReveal(true);
            for (int frame = 0; frame < 156; frame++)
            {
                yield return null;
                Assert.That(_ability.IsHeld, Is.True);
                Assert.That(first.Remaining, Is.EqualTo(cooling), "its cooldown stands still while the fight is held");
            }

            _setup.Encounters.HoldForReveal(false);
            yield return Frames(30);
            Assert.That(first.Remaining, Is.EqualTo(cooling - .5f).Within(1.5f / 60f), "then it runs on from where it stood");
        }

        // Myrr's roots, set as her snare sets them (WardenSlamService's plant, a second): a planted hero cannot Rush - its
        // button greys, a press strikes nothing and spends nothing - while the guard still fires; and a dash under way as
        // the roots catch the hero stops where it is, nothing lunging on once they let go (the review of 2026-12-04: the
        // Rush struck and spent its 12 s at the press while its dash waited out the roots). MyrrFlowTests has her own snare.
        [UnityTest]
        public IEnumerator APlantedHeroCannotRushAndTheRootsStopADash()
        {
            yield return Load(null, "3");
            Health[] dummies = Dummies(new Vector2(3.5f, 0f));
            AbilityRuntime rush = _ability.SkillAt(3);
            // Slot 1 makes the skills' buttons in its first Update (SkillButtonsFlowTests).
            yield return null;
            yield return null;
            AbilityButtonView button = ButtonOf(3);
            Assert.That(button, Is.Not.Null, "the Rush's button shows");
            Assert.That(button.IsUsable, Is.True, "ready");

            Plant(1f);
            yield return null;
            Assert.That(_ability.IsPlanted, Is.True);
            Assert.That(_ability.IsBlockedByPlant(3), Is.True);
            Assert.That(_ability.IsBlockedByPlant(2), Is.False, "the guard stands where the hero stands");
            Assert.That(button.IsUsable, Is.False, "the Rush's button greys");
            Assert.That(ButtonOf(2).IsUsable, Is.True);
            Assert.That(_ability.TryUse(3, Vector2.right), Is.False, "the Rush refused");
            Assert.That((rush.IsReady, rush.UsesMade, dummies[0].Current), Is.EqualTo((true, 0, 1000f)), "nothing struck, nothing spent");
            Assert.That(_ability.TryUse(2), Is.True, "the guard fires");
            for (int frame = 0; frame < 90 && _setup.Warden.IsHeroPlanted; frame++)
                yield return null;
            yield return null;
            Assert.That(button.IsUsable, Is.True, "the roots gone, the button answers");

            Vector3 from = _hero.transform.position;
            Assert.That(_ability.TryUse(3, Vector2.right), Is.True, "and the Rush fires");
            yield return null;
            yield return null;
            Assert.That(_ability.Dash.IsDashing, Is.True, "the dash under way");
            Plant(1f);
            yield return null;
            Assert.That(_ability.Dash.IsDashing, Is.False, "the roots stop it");
            Vector3 stood = _hero.transform.position;
            Assert.That(stood.x - from.x, Is.GreaterThan(0f).And.LessThan(3.5f - SkillRule.RushImpactGap - .2f), "short of its end");
            for (int frame = 0; frame < 90 && _setup.Warden.IsHeroPlanted; frame++)
                yield return null;
            yield return Frames(30);
            Assert.That(_hero.transform.position, Is.EqualTo(stood), "nothing lunges on once the roots let go");
        }

        // The roots on the hero for seconds of scaled time, as WardenSlamService's snare plants it (MyrrRule.PlantedUntil).
        private void Plant(float seconds) =>
            typeof(WardenSlamService).GetField("_plantedUntil", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_setup.Warden, MyrrRule.PlantedUntil(Time.time, seconds));

        // The HUD's button for a slot: slot 1's, or the copy it made for slot 2 or 3.
        private static AbilityButtonView ButtonOf(int slot)
        {
            foreach (AbilityButtonView view in Object.FindObjectsByType<AbilityButtonView>(FindObjectsSortMode.None))
                if (view.Slot == 1)
                    return view.SkillButton(slot);
            return null;
        }
    }
}
