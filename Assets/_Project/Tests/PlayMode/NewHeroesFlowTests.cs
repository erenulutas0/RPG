using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/69's three new heroes in the scene (built 2026-12-07 behind development/bastion.txt, voltwright.txt and
    // beaconkeeper.txt; docs/69 "Built in the scene"): each switch puts its hero on the roster and a run chosen through it
    // starts with its health, its signature weapon, its own rendered set and portrait (docs/68) and its kit; without the
    // switches nothing changes. Skill 1 does its job - Molten Guard blocks, Overclock speeds every weapon and adds arcs,
    // Signal Flare marks the heaviest enemy - and each passive fires - the Bastion's retort flares once its blocks banked
    // enough, an arc jumps off the Mortar's blast, the Bow's kindling builds on one target. The Voltwright's unlock feat
    // counts a strike that fells three; and a frame of each kit's own work allocates nothing.
    public sealed class NewHeroesFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const string VanguardId = "hero_vanguard";
        private const string ArcanistId = "hero_cinder_arcanist";
        private const float Frame = 1f / 60f;

        public static readonly string[] NewHeroIds = { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            RunStartRequest.Clear();
            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("New heroes cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private static string SwitchPath(string heroId) =>
            heroId == BastionRule.HeroId ? DevelopmentStart.BastionPath
            : heroId == VoltwrightRule.HeroId ? DevelopmentStart.VoltwrightPath
            : DevelopmentStart.BeaconkeeperPath;

        // switchText: the hero's file's line (null: no file); hero: hero.txt's (null: no file).
        private static IEnumerator Load(string heroId, string switchText, string hero, string region = "hall", PlayerProfile profile = null)
        {
            TestProfile.Begin(profile);
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, region);
            if (switchText != null)
                File.WriteAllText(SwitchPath(heroId), switchText);
            if (hero != null)
                File.WriteAllText(DevelopmentStart.HeroPath, hero);
            Time.timeScale = 1;
            Time.captureDeltaTime = Frame;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
        }

        private static CombatSetup Setup => Object.FindFirstObjectByType<CombatSetup>();
        private static Health Hero => GameObject.Find("Vanguard").GetComponent<Health>();

        private static List<string> Ids(IReadOnlyList<HeroDefinition> heroes)
        {
            var ids = new List<string>();
            foreach (HeroDefinition hero in heroes)
                ids.Add(hero != null ? hero.Id : null);
            return ids;
        }

        // The encounter and every attack off, and the hero's targets these dummies alone (floor x offsets from the hero), so a
        // test places its own fight.
        private static Health[] Dummies(float health, params float[] offsets)
        {
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            Health hero = Hero;
            var dummies = new Health[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                dummies[i] = new GameObject("Kit dummy " + i).AddComponent<Health>();
                dummies[i].Initialize(health);
                dummies[i].transform.position = hero.transform.position + Vector3.right * offsets[i];
            }
            hero.GetComponent<Targeting>().SetCandidates(dummies);
            return dummies;
        }

        private static IEnumerator Strike(AttackController attack, int strikes = 1)
        {
            int before = attack.AttackCount;
            attack.enabled = true;
            for (int i = 0; i < 600 && attack.AttackCount < before + strikes; i++)
                yield return null;
            attack.enabled = false;
            Assert.That(attack.AttackCount, Is.EqualTo(before + strikes), "the signature struck");
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator EachSwitchStartsARunWithItsHealthWeaponArtAndPortrait(
            [ValueSource(nameof(NewHeroIds))] string heroId)
        {
            yield return Load(heroId, "on", heroId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            Assert.That(Ids(setup.Heroes), Is.EqualTo(new[] { VanguardId, ArcanistId, heroId }), "the roster's third hero, alone");
            Assert.That(setup.Hero.Id, Is.EqualTo(heroId));
            (float health, string weapon, AbilityKind kind, System.Type kit, string art, string portrait) expected =
                heroId == BastionRule.HeroId
                    ? (BastionRule.MaximumHealth, WeaponRoster.CinderSawId, AbilityKind.Guard, typeof(BastionKit), "BastionArtSet",
                        "bastion_idle_south_0")
                    : heroId == VoltwrightRule.HeroId
                        ? (VoltwrightRule.MaximumHealth, WeaponRoster.MagmaMortarId, AbilityKind.Overclock, typeof(VoltwrightKit),
                            "VoltwrightArtSet", "voltwright_idle_south_0")
                        : (BeaconkeeperRule.MaximumHealth, WeaponRoster.ForgeBowId, AbilityKind.Flare, typeof(BeaconkeeperKit),
                            "BeaconkeeperArtSet", "beaconkeeper_idle_south_0");
            Assert.That(hero.Maximum, Is.EqualTo(expected.health));
            Assert.That(setup.HeroWeapon.Id, Is.EqualTo(expected.weapon), "its signature weapon, its own");
            Assert.That(setup.Ability.Kind, Is.EqualTo(expected.kind), "skill 1 on the one button");
            var ability = hero.GetComponent<AbilityController>();
            Assert.That((ability.SkillAt(2), ability.SkillAt(3)), Is.EqualTo(((AbilityRuntime)null, (AbilityRuntime)null)), "skill 1 alone");
            Assert.That(setup.Kit, Is.Not.Null);
            Assert.That(setup.Kit.GetType(), Is.EqualTo(expected.kit));
            Assert.That(hero.GetComponent<AttackController>().Kit, Is.SameAs(setup.Kit), "the kit rides the hero's attacker");
            Assert.That(setup.Kit.Signature, Is.SameAs(setup.Weapon), "the passive rides on the signature");
            Assert.That(setup.KitView, Is.Not.Null, "the greybox look");
            Assert.That(setup.RosterSignatures(), Does.Contain(expected.weapon), "its weapon a signature: it leaves every other hero's cards");
            var drawn = hero.GetComponent<RenderedCharacterAnimator>();
            Assert.That(drawn, Is.Not.Null, "drawn from a rendered set");
            Assert.That(drawn.Art, Is.SameAs(setup.Hero.RenderedArt));
            Assert.That(drawn.Art.name, Is.EqualTo(expected.art), "its own set (docs/68)");
            Assert.That(setup.Hero.Portrait.name, Is.EqualTo(expected.portrait), "its own portrait: its south idle");
            if (heroId == BastionRule.HeroId)
            {
                Assert.That(setup.HeroStats.Armor, Is.EqualTo(BastionRule.PlateArmor), "the plate");
                Assert.That(hero.State.DamageReduction,
                    Is.EqualTo(BastionRule.PlateArmor / (BastionRule.PlateArmor + HeroStats.ArmorSoftness)).Within(1e-6f));
                Assert.That(hero.ArmourKept, Is.Not.Null, "the halo banks what the plate keeps off");
                var effects = Object.FindFirstObjectByType<CombatEffectsView>();
                if (effects != null)
                    Assert.That(effects.WearsTheSaw, Is.True, "the halo is the Saw: no circling blade beside it");
            }
            else
            {
                Assert.That((setup.HeroStats.Armor, hero.State.DamageReduction), Is.EqualTo((0f, 0f)), "bare");
                Assert.That(hero.ArmourKept, Is.Null);
            }
            Assert.That(setup.Weapon.Mark, Is.EqualTo(heroId == BeaconkeeperRule.HeroId ? (IStrikeMark)setup.Kit : null),
                "the flare's mark on the Beaconkeeper's weapons alone");
            // Skill 1's press raises AbilityController.Used, and the drawing plays the hero's own Cast clip (docs/68: the
            // Bastion's Groundbreak slam, Tess's Overclock pose, Sable's raised bow).
            Assert.That(ability.TryUse(1), Is.True, "skill 1 ready at the run's start");
            Assert.That(drawn.Motion, Is.EqualTo(RenderedMotion.Cast), "its own cast at the press");
            LogAssert.NoUnexpectedReceived();
        }

        // The Bastion walks at 0.85 of every hero's pace (BastionRule.Walk, the simulation's one body): its walk against the
        // Vanguard's on the same scene.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheBastionWalksSlowerThanTheVanguard()
        {
            yield return Load(BastionRule.HeroId, null, null);
            float vanguard = Hero.GetComponent<HeroMovementInput>().Motion.Speed;
            yield return Unload();
            yield return Load(BastionRule.HeroId, "on", BastionRule.HeroId);
            Assert.That(Setup.Hero.Id, Is.EqualTo(BastionRule.HeroId));
            Assert.That(Hero.GetComponent<HeroMovementInput>().Motion.Speed,
                Is.EqualTo(BastionRule.Walk(vanguard, BastionRule.WalkFactor)).Within(1e-6f));
            LogAssert.NoUnexpectedReceived();
        }

        // Without the files (or with "off" in them) the roster is the two heroes as shipped, hero.txt and the profile naming a
        // new hero fall back to the default, and nothing of the kits is wired.
        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheSwitchesTheHeroChoiceIsUnchanged([Values(null, "off")] string switchText)
        {
            var profile = new PlayerProfile(0, null, null, 0);
            profile.SelectHero(BastionRule.HeroId);
            TestProfile.Begin(profile);
            if (switchText != null)
                foreach (string id in NewHeroIds)
                    File.WriteAllText(SwitchPath(id), switchText);
            File.WriteAllText(DevelopmentStart.HeroPath, VoltwrightRule.HeroId);
            Time.captureDeltaTime = Frame;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            CombatSetup setup = Setup;
            Health hero = Hero;
            Assert.That(Ids(setup.Heroes), Is.EqualTo(new[] { VanguardId, ArcanistId }), "the two heroes as shipped");
            Assert.That(setup.Hero.Id, Is.EqualTo(VanguardId), "a hero the roster lacks falls back to the default");
            Assert.That((hero.Maximum, setup.Ability.Kind), Is.EqualTo((100f, AbilityKind.Burst)));
            Assert.That((setup.Kit, setup.KitView), Is.EqualTo(((HeroKit)null, (HeroKitView)null)));
            Assert.That(hero.GetComponent<AttackController>().Kit, Is.Null);
            Assert.That((hero.ArmourKept, setup.Weapon.Mark), Is.EqualTo(((System.Action<float>)null, (IStrikeMark)null)));
            Assert.That((setup.HeroStats.Armor, hero.State.DamageReduction), Is.EqualTo((0f, 0f)));
            Assert.That(setup.RosterSignatures(), Is.EqualTo(new[] { "weapon_sword", "weapon_staff" }),
                "the Saw, the Mortar and the Bow stay shared");
            LogAssert.NoUnexpectedReceived();
        }

        // The map choice with every development hero on: six hero cards, docs/69's three after the Riftblade, each with its
        // own portrait and weapon, each choosable (a development build opens every hero).
        [UnityTest, Timeout(90000)]
        public IEnumerator TheMapChoiceShowsTheNewHeroesWithTheirPortraits()
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.Delete(DevelopmentStart.MapChoicePath);
            File.WriteAllText(DevelopmentStart.RiftbladePath, "on");
            foreach (string id in NewHeroIds)
                File.WriteAllText(SwitchPath(id), "on");
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            var view = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That(view, Is.Not.Null);
            Assert.That(view.HeroCardCount, Is.EqualTo(6));
            string[] names = { "Bastion", "Voltwright", "Beaconkeeper" };
            string[] subtitles = { "Orr Bramm", "Tess Coil", "Sable Quill" };
            string[] weapons = { "Weapon: Cinder Saw", "Weapon: Magma Mortar", "Weapon: Forge Bow" };
            string[] portraits = { "bastion_idle_south_0", "voltwright_idle_south_0", "beaconkeeper_idle_south_0" };
            for (int i = 0; i < 3; i++)
            {
                int slot = 3 + i;
                Assert.That(view.HeroAt(slot).Id, Is.EqualTo(NewHeroIds[i]));
                Assert.That(view.HeroNameAt(slot), Does.StartWith(names[i]).And.Contain(subtitles[i]));
                Assert.That(view.HeroWeaponAt(slot), Is.EqualTo(weapons[i]));
                Assert.That(view.HeroPortraitAt(slot), Is.Not.Null);
                Assert.That(view.HeroPortraitAt(slot).name, Is.EqualTo(portraits[i]));
                Assert.That(view.HeroStateAt(slot), Is.EqualTo(MapChoiceView.ChooseText));
            }
            Assert.That(Setup.RosterSignatures(), Is.EqualTo(new[]
            {
                "weapon_sword", "weapon_staff", EliteRule.DaggersId, WeaponRoster.CinderSawId, WeaponRoster.MagmaMortarId,
                WeaponRoster.ForgeBowId
            }), "all six on the roster: every weapon a signature, the pool empty (docs/69 section 6)");
            LogAssert.NoUnexpectedReceived();
        }

        // Molten Guard: pressed, its armour lies on the sheet for its seconds - a blow on the Bastion loses far less - and what
        // it keeps off goes to the halo's bank as the plate's does; then the armour comes off again.
        [UnityTest, Timeout(90000)]
        public IEnumerator MoltenGuardBlocksAndItsBlocksFeedTheHalo()
        {
            yield return Load(BastionRule.HeroId, "on", BastionRule.HeroId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            var kit = (BastionKit)setup.Kit;
            Health[] dummies = Dummies(1000f, 3f);
            float plate = BastionRule.PlateArmor / (BastionRule.PlateArmor + HeroStats.ArmorSoftness);
            float before = hero.Current;
            hero.ApplyDamage(new DamageContext(20f, dummies[0]));
            Assert.That(before - hero.Current, Is.EqualTo(20f * (1f - plate)).Within(1e-4f), "the plate alone");
            Assert.That(kit.ArmourPrevented, Is.EqualTo(BastionRule.Prevented(20f, plate)).Within(1e-4f), "banked");
            var ability = hero.GetComponent<AbilityController>();
            Assert.That(ability.TryUse(1), Is.True, "Molten Guard pressed");
            Assert.That(setup.HeroStats.GuardArmor, Is.EqualTo(BastionRule.MoltenGuardArmor));
            float armour = BastionRule.PlateArmor + BastionRule.MoltenGuardArmor;
            float guarded = armour / (armour + HeroStats.ArmorSoftness);
            Assert.That(hero.State.DamageReduction, Is.EqualTo(guarded).Within(1e-5f));
            float banked = kit.Retort.Bank;
            before = hero.Current;
            hero.ApplyDamage(new DamageContext(20f, dummies[0]));
            Assert.That(before - hero.Current, Is.EqualTo(20f * (1f - guarded)).Within(1e-4f), "the guard blocks most of the blow");
            Assert.That(kit.Retort.Bank - banked, Is.EqualTo(20f * guarded).Within(1e-4f), "what the guard keeps off feeds the halo");
            yield return null;
            Assert.That(setup.KitView.HeroRing.enabled, Is.True, "the molten shield shows");
            for (int i = 0; i < Mathf.CeilToInt(BastionRule.MoltenGuardSeconds / Frame) + 5; i++)
                yield return null;
            Assert.That((setup.HeroStats.GuardArmor, ability.Ability.IsActive), Is.EqualTo((0f, false)), "its seconds over, its armour off");
            Assert.That(hero.State.DamageReduction, Is.EqualTo(plate).Within(1e-6f));
            LogAssert.NoUnexpectedReceived();
        }

        // The Bastion's retort: blows on its plate bank what the armour kept off, and once the bank holds RetortThreshold the
        // Saw's next strike flares it x RetortShare onto every enemy in its circle, the bank emptied, the ember burst shown.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheRetortFlaresAfterBankedBlocks()
        {
            yield return Load(BastionRule.HeroId, "on", BastionRule.HeroId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            var kit = (BastionKit)setup.Kit;
            Health[] dummies = Dummies(10000f, .5f, 1.2f);
            // Blows on the plate, each healed, until the bank holds enough to flare.
            for (int blow = 0; blow < 200 && !kit.Retort.IsReady; blow++)
            {
                hero.ApplyDamage(new DamageContext(10f, dummies[0]));
                hero.Heal(10f);
            }
            Assert.That(kit.Retort.IsReady, Is.True, "blows on the plate banked enough");
            Assert.That(kit.ArmourPrevented, Is.EqualTo(kit.Retort.Bank).Within(1e-4f), "all of what the plate kept off");
            float bank = kit.Retort.Bank;
            float saw = setup.Weapon.Damage;
            var attack = hero.GetComponent<AttackController>();
            yield return Strike(attack);
            float flare = BastionRule.FlareDamage(bank, BastionRule.RetortShare);
            Assert.That((kit.Flares, kit.Retort.Bank), Is.EqualTo((1, 0f)), "one flare, the bank emptied");
            foreach (Health dummy in dummies)
                Assert.That(10000f - dummy.Current, Is.EqualTo(saw + flare).Within(1e-2f), "the Saw's bite and the flare: " + dummy.name);
            Assert.That(kit.RetortDealt, Is.EqualTo(2f * flare).Within(1e-2f));
            Assert.That(setup.KitView.BurstShown, Is.True, "the ember flare bursts from the halo");
            yield return Strike(attack);
            Assert.That(kit.Flares, Is.EqualTo(1), "an empty bank flares nothing");
            LogAssert.NoUnexpectedReceived();
        }

        // Conductive and Overclock: each Mortar shell arcs to ArcJumps enemies beyond its blast, each within ArcReach of a
        // conductor, for ArcShare of the shell's landing; pressed, Overclock readies the Mortar OverclockSpeed faster for its
        // seconds and every shell arcs OverclockJumps more.
        [UnityTest, Timeout(120000)]
        public IEnumerator OverclockSpeedsTheMortarAndAnArcJumps()
        {
            yield return Load(VoltwrightRule.HeroId, "on", VoltwrightRule.HeroId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            var kit = (VoltwrightKit)setup.Kit;
            // The shell's target at 2 (the Mortar's reach is 4); a chain of four beyond its 2.5 blast, 2.8 apart.
            Health[] dummies = Dummies(10000f, 2f, 4.8f, 7.6f, 10.4f, 13.2f);
            var attack = hero.GetComponent<AttackController>();
            yield return Strike(attack);
            float arc = VoltwrightRule.ArcDamage(setup.Weapon.LastLanding, VoltwrightRule.ArcShare);
            Assert.That(kit.ArcJumps, Is.EqualTo(VoltwrightRule.ArcJumps), "two arcs");
            Assert.That(10000f - dummies[1].Current, Is.EqualTo(arc).Within(1e-2f), "the first link, beyond the blast");
            Assert.That(10000f - dummies[2].Current, Is.EqualTo(arc).Within(1e-2f), "the second, off the first");
            Assert.That(dummies[3].Current, Is.EqualTo(10000f), "two jumps and no more");
            Assert.That(setup.KitView.ShownArcs, Is.GreaterThan(0), "the cyan arcs drawn");

            var ability = hero.GetComponent<AbilityController>();
            Assert.That(ability.TryUse(1), Is.True, "Overclock pressed");
            Assert.That(kit.IsOverclocked, Is.True);
            attack.enabled = true;
            float cooling = setup.Weapon.CooldownRemaining;
            yield return null;
            Assert.That(cooling - setup.Weapon.CooldownRemaining,
                Is.EqualTo(VoltwrightRule.OverclockStep(Frame, VoltwrightRule.OverclockSpeed)).Within(1e-5f), "60 % faster");
            attack.enabled = false;
            yield return null;
            Assert.That(setup.KitView.HeroRing.enabled, Is.True, "the coil's flare shows while it holds");
            int jumps = kit.ArcJumps;
            yield return Strike(attack);
            Assert.That(kit.ArcJumps - jumps, Is.EqualTo(VoltwrightRule.ArcJumps + VoltwrightRule.OverclockJumps), "four arcs overclocked");
            Assert.That(dummies[4].Current, Is.LessThan(10000f), "the chain's last link reached");
            Assert.That(kit.OverclockSeconds, Is.GreaterThan(0f));
            LogAssert.NoUnexpectedReceived();
        }

        // Signal Flare and the Beacon: the flare strikes the heaviest enemy within its reach and the enemies round it and marks
        // it - every landing of the Bow on it then deals FlareMarkShare more; the Bow aims at an elite or the gate boss over a
        // nearer enemy; and each shot on the same target kindles it a stack more.
        [UnityTest, Timeout(120000)]
        public IEnumerator SignalFlareMarksTheHeaviestAndTheBeaconBuildsOnOneTarget()
        {
            yield return Load(BeaconkeeperRule.HeroId, "on", BeaconkeeperRule.HeroId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            var kit = (BeaconkeeperKit)setup.Kit;
            Health[] dummies = Dummies(1000f, 3f, 1.5f);
            Health heavy = dummies[0], light = dummies[1];
            heavy.State.SetMaximum(5000f);
            var ability = hero.GetComponent<AbilityController>();
            float heavyBefore = heavy.Current, lightBefore = light.Current;
            Assert.That(ability.TryUse(1), Is.True, "Signal Flare pressed");
            Assert.That(heavyBefore - heavy.Current, Is.EqualTo(BeaconkeeperRule.FlareDamage).Within(1e-3f), "the heaviest within 7");
            Assert.That(lightBefore - light.Current, Is.EqualTo(BeaconkeeperRule.FlareSplashDamage).Within(1e-3f), "the splash round it");
            Assert.That(kit.Marked, Is.SameAs(heavy), "marked");
            yield return null;
            Assert.That(setup.KitView.MarkRing.enabled, Is.True, "the beacon's ring under it");

            // The Beacon's aim: the heavy one an elite as far as the Bow knows, the light one nearer.
            kit.IsHeavy = enemy => ReferenceEquals(enemy, heavy);
            var attack = hero.GetComponent<AttackController>();
            WeaponRuntime bow = setup.Weapon;
            for (int shot = 0; shot < 3; shot++)
            {
                float was = heavy.Current;
                yield return Strike(attack);
                float landing = bow.LastLanding;
                int stacks = Mathf.Min(shot, BeaconkeeperRule.KindleStacks);
                float mark = 1f + BeaconkeeperRule.FlareMarkShare;
                float expected = landing * mark + BeaconkeeperRule.KindleExtra(landing, stacks, BeaconkeeperRule.KindleShare) * mark;
                Assert.That(kit.KindleTarget, Is.SameAs(heavy), "the Bow aims at the elite over the nearer enemy");
                Assert.That(kit.KindleStacks, Is.EqualTo(stacks), "a stack a shot on the same target");
                Assert.That(was - heavy.Current, Is.EqualTo(expected).Within(1e-2f), "shot " + shot + ": marked, kindled");
            }
            Assert.That(light.Current, Is.EqualTo(lightBefore - BeaconkeeperRule.FlareSplashDamage).Within(1e-3f), "the Bow left it");
            yield return null;
            Assert.That(setup.KitView.ShownPips, Is.EqualTo(2), "the string's stacks over the target");
            Assert.That(kit.MarkDealt, Is.GreaterThan(0f));
            LogAssert.NoUnexpectedReceived();
        }

        // The Voltwright's unlock feat (HeroUnlock.ThreeKillStrikes): with it locked, every strike whose own landings fell
        // three counts; five, and the Quicksilver Vaults' clear unlocks it - The Foundry's does not.
        [UnityTest, Timeout(120000)]
        public IEnumerator FiveStrikesThatEachFellThreeUnlockTheVoltwrightOnTheVaults()
        {
            yield return Load(VoltwrightRule.HeroId, "on", VoltwrightRule.HeroId, profile: new PlayerProfile(0, null, null, 0));
            CombatSetup setup = Setup;
            Health hero = Hero;
            var attack = hero.GetComponent<AttackController>();
            Assert.That(attack.CountsFelled, Is.True, "counted while the hero is locked");
            for (int strike = 0; strike < HeroUnlock.ThreeKillStrikesNeeded; strike++)
            {
                Dummies(1f, 2f, 2.4f, 2.8f);
                yield return Strike(attack);
                Assert.That(attack.LastStrikeFelled, Is.GreaterThanOrEqualTo(HeroUnlock.StrikeKills), "the shell and its blast felled three");
                Assert.That(setup.Feats.ThreeKillStrikes, Is.EqualTo(strike + 1));
            }
            setup.UnlockHeroesForFloor(1);
            Assert.That(setup.Profile.HasUnlockedHero(VoltwrightRule.HeroId), Is.False, "The Foundry is not its floor");
            setup.UnlockHeroesForFloor(2);
            Assert.That(setup.Profile.HasUnlockedHero(VoltwrightRule.HeroId), Is.True, "the Vaults' clear with the feat done");
            LogAssert.NoUnexpectedReceived();
        }

        // A frame of each kit's own work allocates nothing: the Bastion's bank and flare, the Voltwright's arcs and step, the
        // Beaconkeeper's aim, kindling and mark - and the greybox view placing what it shows - GC.Alloc samples on this thread
        // as Unity's AllocatingGCMemoryConstraint counts them.
        [UnityTest, Timeout(90000)]
        public IEnumerator AFrameOfEachKitAllocatesNothing([ValueSource(nameof(NewHeroIds))] string heroId)
        {
            yield return Load(heroId, "on", heroId);
            CombatSetup setup = Setup;
            Health hero = Hero;
            Health[] dummies = Dummies(1000000f, 2f, 2.4f, 4.8f, 7.6f);
            var nearby = new List<IDamageable>(dummies);
            HeroKit kit = setup.Kit;
            HeroKitView view = setup.KitView;
            WeaponRuntime signature = setup.Weapon;
            System.Action work;
            if (kit is BastionKit bastion)
                work = () =>
                {
                    bastion.Kept(BastionRule.RetortThreshold);
                    bastion.Struck(signature, dummies[0], 2f, 0f, nearby);
                };
            else if (kit is VoltwrightKit voltwright)
                work = () =>
                {
                    signature.Tick(voltwright.WeaponStep(Frame));
                    signature.Tick(10f);
                    signature.TryAttack(dummies[0], hero);
                    voltwright.Struck(signature, dummies[0], 2f, 0f, nearby);
                    voltwright.Frame(Frame);
                };
            else
            {
                var beacon = (BeaconkeeperKit)kit;
                beacon.Mark(dummies[0], 1000f);
                work = () =>
                {
                    Health aimed = beacon.Aim(signature, signature.TargetReach);
                    signature.Tick(10f);
                    signature.TryAttack(aimed != null ? aimed : dummies[0], hero);
                    beacon.Struck(signature, dummies[0], 2f, 0f, null);
                };
            }
            System.Action look = () => view.Refresh(Frame);
            work();
            look();
            int total = 0;
            var report = new System.Text.StringBuilder();
            foreach (var (name, action) in new[] { ("kit", work), ("view", look) })
            {
                int count = Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total += count;
            }
            TestContext.Out.WriteLine("GC.Alloc samples a call with " + heroId + ": " + report);
            Assert.That(total, Is.Zero, report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        // GC.Alloc samples on this thread while the action runs, as RiftbladeFlowTests counts them.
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
