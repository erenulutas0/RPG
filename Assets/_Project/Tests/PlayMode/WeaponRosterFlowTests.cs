using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // docs/63's weapon roster in the Gameplay scene, every foundry run's since the switch (docs/63 section 15) with no
    // development file: each hero's catalogue is its own weapon and the shared ones (the Daggers, the Magma Mortar, the
    // Forge Bow, the Cinder Saw), another hero's own never, with the crowd-weapon guarantee - the simulation's shipped
    // levers (FoundryLevers.WeaponRoster and CrowdWeaponGuarantee); the first offer is the one the simulation draws for
    // the same seed; with three weapons held the offers show no fourth; the Mortar, the Bow and the Saw, picked up from the
    // offers, fire; and Ilya unlocks on the Vanguard's clear of The Foundry, since no card could hand it the Staff, her hint
    // saying so. development/weapon-roster.txt "off" gives back the open catalogue of before (the simulation's
    // LegacyLevers): every hero weapon for every hero, no guarantee, Ilya's own hint and unlock.
    public sealed class WeaponRosterFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const string ArcanistId = "hero_cinder_arcanist";
        private CombatSetup _setup;
        private AttackController _attack;

        [UnitySetUp]
        public IEnumerator Begin()
        {
            TestProfile.Begin();
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            Scene old = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Weapon roster cleanup " + System.Guid.NewGuid().ToString("N")));
            if (old.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(old);
            TestProfile.End();
        }

        // The foundry as players play it - the roster, no development file - or with development/weapon-roster.txt holding
        // rosterFile ("off" turns the roster off), the Vanguard or Ilya, and a run seed when one is named.
        private IEnumerator Load(string rosterFile = null, bool arcanist = false, int seed = 0)
        {
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            if (rosterFile != null)
                File.WriteAllText(DevelopmentStart.WeaponRosterPath, rosterFile);
            if (arcanist)
                File.WriteAllText(DevelopmentStart.HeroPath, ArcanistId);
            if (seed != 0)
                File.WriteAllText(DevelopmentStart.RunSeedPath, seed.ToString(CultureInfo.InvariantCulture));
            Time.captureDeltaTime = 1f / 60f;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
            _attack = Object.FindFirstObjectByType<HeroMovementInput>().GetComponent<AttackController>();
        }

        private string[] Catalogue() => _setup.Upgrades.WeaponCards.Select(c => c.Id).ToArray();

        // Answers the open offer with the card choose names (a slot), through the run's choices as a tap does.
        private void Answer(System.Func<UpgradeOffer, int> choose)
        {
            UpgradeOffer offer = _setup.Upgrades.CurrentOffer;
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, choose(offer)), Is.True);
        }

        private static int SlotOf(UpgradeOffer offer, System.Predicate<UpgradeOption> wanted)
        {
            for (int i = 0; i < offer.Choices.Count; i++)
                if (wanted(offer.Choices[i]))
                    return i;
            return -1;
        }

        // The switch (docs/63 section 15): with no development file the scene plays the roster and its guarantee - the
        // simulation's shipped levers, catalogue for catalogue - as a release build always does.
        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheFileEveryHeroDrawsFromTheRosterAsTheSimulationsShippedLevers()
        {
            yield return Load();
            Assert.That(File.Exists(DevelopmentStart.WeaponRosterPath), Is.False);
            Assert.That(DevelopmentStart.WeaponRoster(), Is.True);
            Assert.That(_setup.Upgrades.IsCategoryMode, Is.True);
            Assert.That(Catalogue(), Is.EqualTo(new[]
            {
                "weapon_sword", "weapon_daggers", WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId
            }));
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That((shipped.WeaponRoster, shipped.CrowdWeaponGuarantee), Is.EqualTo((true, true)), "The simulation ships it too.");
            Assert.That(Catalogue(), Is.EqualTo(DescentSimulation.CatalogueFor("weapon_sword", shipped).Select(w => w.Id).ToArray()),
                "The simulation's shipped catalogue, in its order.");
            Assert.That(_setup.Upgrades.GuaranteesCrowdWeapon, Is.EqualTo(shipped.CrowdWeaponGuarantee), "The guarantee, as shipped.");
            LogAssert.NoUnexpectedReceived();
        }

        // "off" in the file restores the open catalogue every hero drew from before the switch - the Sword, the Staff and the
        // Daggers, no guarantee - the simulation's legacy levers; any other text leaves the roster on, as a development
        // profile that still holds the "on" the lever once needed; the legacy hall never plays it.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheOffFileRestoresTodaysCatalogue()
        {
            yield return Load(DevelopmentStart.WeaponRosterOff);
            Assert.That(DevelopmentStart.WeaponRoster(), Is.False);
            Assert.That(_setup.Upgrades.IsCategoryMode, Is.True);
            Assert.That(Catalogue(), Is.EqualTo(new[] { "weapon_sword", "weapon_staff", "weapon_daggers" }));
            DescentSimulation.FoundryLevers legacy = DescentSimulation.LegacyLevers(new DescentSimulation.FoundryLevers());
            Assert.That(Catalogue(), Is.EqualTo(DescentSimulation.CatalogueFor("weapon_sword", legacy).Select(w => w.Id).ToArray()));
            Assert.That(_setup.Upgrades.GuaranteesCrowdWeapon, Is.False);
            Assert.That(legacy.CrowdWeaponGuarantee, Is.False);

            File.WriteAllText(DevelopmentStart.WeaponRosterPath, "on");
            Assert.That(DevelopmentStart.WeaponRoster(), Is.True, "Any text but \"off\" leaves the roster on.");
            File.WriteAllText(DevelopmentStart.WeaponRosterPath, "  off  ");
            Assert.That(DevelopmentStart.WeaponRoster(), Is.False, "Its first line, trimmed.");
            File.Delete(DevelopmentStart.WeaponRosterPath);
            Assert.That(DevelopmentStart.WeaponRoster(), Is.True);
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "hall");
            Assert.That(DevelopmentStart.WeaponRoster(), Is.False, "The legacy hall hands out no weapon card: never the roster.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TheRosterKeepsTheVanguardsSwordToItAndIlyasStaffAway()
        {
            yield return Load();
            Assert.That(_setup.HeroWeapon.Id, Is.EqualTo("weapon_sword"));
            Assert.That(Catalogue(), Is.EqualTo(new[]
                {
                    "weapon_sword", "weapon_daggers", WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId
                }), "Its own Sword, then the shared weapons; never Ilya's Staff.");
            Assert.That(_setup.RosterSignatures(), Is.EqualTo(DescentSimulation.RosterSignatures), "The simulation's signatures.");
            Assert.That(Catalogue(), Is.EqualTo(DescentSimulation.RosterCatalogue("weapon_sword").Select(w => w.Id).ToArray()),
                "The simulation's roster catalogue, in its order.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator TheRosterKeepsIlyasStaffToItAndTheVanguardsSwordAway()
        {
            yield return Load(arcanist: true);
            Assert.That(_setup.HeroWeapon.Id, Is.EqualTo("weapon_staff"));
            Assert.That(Catalogue(), Is.EqualTo(new[]
            {
                "weapon_staff", "weapon_daggers", WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId
            }));
            Assert.That(Catalogue(), Is.EqualTo(DescentSimulation.RosterCatalogue("weapon_staff").Select(w => w.Id).ToArray()));
            LogAssert.NoUnexpectedReceived();
        }

        // docs/46's Riftblade on the roster (development/nix.txt; docs/63 section 3.3 and "Shipped (2026-12-06)"): the scene's
        // third hero, so its Daggers are a signature - the simulation's signatures with FoundryLevers.RiftbladeOnRoster,
        // through the same body (WeaponRoster.Signatures) - and the Vanguard's cards draw from the Mortar, the Bow and the Saw
        // alone; Nix's own run starts with its Daggers, then the three shared weapons, another hero's own never. Each the
        // simulation's catalogue for that weapon with the lever on, in its order, with the guarantee as shipped.
        [UnityTest, Timeout(90000)]
        public IEnumerator WithTheRiftbladeOnTheRosterTheDaggersAreItsOwn([Values(false, true)] bool nixRun)
        {
            const string riftbladeId = "hero_riftblade";
            File.WriteAllText(DevelopmentStart.RiftbladePath, "on");
            if (nixRun)
                File.WriteAllText(DevelopmentStart.HeroPath, riftbladeId);
            yield return Load();
            var nix = new DescentSimulation.FoundryLevers { RiftbladeOnRoster = true };
            Assert.That(_setup.Heroes.Select(h => h.Id).ToArray(), Is.EqualTo(new[] { "hero_vanguard", ArcanistId, riftbladeId }),
                "The Riftblade third on the roster.");
            Assert.That(_setup.RosterSignatures(), Is.EqualTo(new[] { "weapon_sword", "weapon_staff", "weapon_daggers" }));
            Assert.That(_setup.RosterSignatures(), Is.EqualTo(DescentSimulation.RosterSignaturesFor(nix)), "The simulation's signatures.");
            string own = nixRun ? "weapon_daggers" : "weapon_sword";
            Assert.That((_setup.Hero.Id, _setup.HeroWeapon.Id), Is.EqualTo((nixRun ? riftbladeId : "hero_vanguard", own)),
                nixRun ? "Nix starts with its own Daggers." : "The Vanguard with its Sword.");
            Assert.That(Catalogue(), Is.EqualTo(new[] { own, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId }),
                "Its own weapon, then the three shared ones; no Daggers for the Vanguard.");
            Assert.That(Catalogue(), Is.EqualTo(DescentSimulation.CatalogueFor(own, nix).Select(w => w.Id).ToArray()),
                "The simulation's catalogue with the Riftblade on the roster, in its order.");
            Assert.That(_setup.Upgrades.GuaranteesCrowdWeapon, Is.EqualTo(nix.CrowdWeaponGuarantee).And.True);
            LogAssert.NoUnexpectedReceived();
        }

        // Parity: the scene's first offer under the roster - a bonus level-up granted before anything else happens - is the
        // offer the simulation's roster run draws for the same seed: the same catalogue in the same order, the same pool,
        // the same tomes, the same streams.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheRostersFirstOfferIsTheSimulations()
        {
            const int seed = 6311;
            yield return Load(seed: seed);
            Assert.That(_setup.Run.Seed, Is.EqualTo(seed));
            Assert.That(_setup.Upgrades.CurrentOffer, Is.Null, "Nothing is offered before a level.");
            _setup.Run.GrantBonusUpgrade();
            UpgradeOffer scene = _setup.Upgrades.CurrentOffer;
            Assert.That(scene, Is.Not.Null);

            var run = new RunState(DescentSimulation.ExperiencePerLevel, .5f, DescentSimulation.ExperienceGrowth, seed);
            DescentSimulation.HeroWeapon sword = DescentSimulation.Sword();
            WeaponRuntime primary = sword.CreateCategoryRuntime();
            var loadout = new WeaponLoadout(seed);
            loadout.TryAdd(sword.Id, primary);
            // The simulation's shipped levers: the roster's catalogue and the crowd-weapon guarantee (docs/63 sections 13
            // and 15), which the scene plays with no file.
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(_setup.Upgrades.GuaranteesCrowdWeapon, Is.EqualTo(shipped.CrowdWeaponGuarantee).And.True);
            WeaponCard[] cards = DescentSimulation.CatalogueFor(sword.Id, shipped).Select(w => w.CreateCard()).ToArray();
            var simulated = new UpgradeService(run, primary, DescentSimulation.Pool(), DescentSimulation.FoundryChoiceCount,
                new HeroStats(100f, 2.5f, HeroStamina.DefaultBar), HeroStamina.CurrentRulesEnabled, loadout, cards,
                DescentSimulation.Tomes(), shipped.CrowdWeaponGuarantee);
            run.GrantBonusUpgrade();
            UpgradeOffer expected = simulated.CurrentOffer;
            Assert.That(scene.Choices.Select(c => c.Id).ToArray(), Is.EqualTo(expected.Choices.Select(c => c.Id).ToArray()));
            for (int i = 0; i < expected.Choices.Count; i++)
                Assert.That(scene.RarityAt(i), Is.EqualTo(expected.RarityAt(i)), $"card {i}");
            LogAssert.NoUnexpectedReceived();
        }

        // The full-slot rule in the scene, on a catalogue where a fourth weapon exists: the hero takes every new weapon it
        // is shown until three are held, and then twenty more offers show none, while the three held keep levelling.
        [UnityTest, Timeout(120000)]
        public IEnumerator OnceThreeWeaponsAreHeldTheScenesOffersShowNoFourth()
        {
            yield return Load(seed: 2311);
            _attack.enabled = false;
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            UpgradeService upgrades = _setup.Upgrades;
            for (int i = 0; i < 80 && upgrades.Loadout.Count < WeaponLoadout.MaxSlots; i++)
            {
                if (upgrades.CurrentOffer == null)
                    _setup.Run.GrantBonusUpgrade();
                Answer(offer => System.Math.Max(0, SlotOf(offer, c => c.Category == OfferCategory.NewWeapon)));
            }
            Assert.That(upgrades.Loadout.Count, Is.EqualTo(WeaponLoadout.MaxSlots), "Three held within eighty offers.");
            Assert.That(_attack.WeaponCount, Is.EqualTo(WeaponLoadout.MaxSlots), "Each joined the hero's attack.");
            bool levelled = false;
            for (int i = 0; i < 20; i++)
            {
                if (upgrades.CurrentOffer == null)
                    _setup.Run.GrantBonusUpgrade();
                UpgradeOffer offer = upgrades.CurrentOffer;
                foreach (UpgradeOption card in offer.Choices)
                {
                    Assert.That(card.Category, Is.Not.EqualTo(OfferCategory.NewWeapon), $"offer {offer.Index}: {card.Id}");
                    levelled |= card.Category == OfferCategory.WeaponUpgrade;
                }
                Answer(o => 0);
            }
            Assert.That(upgrades.Loadout.Count, Is.EqualTo(WeaponLoadout.MaxSlots));
            Assert.That(levelled, Is.True, "The weapons held were still offered their levels.");
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }

        // The Mortar and the Bow taken from the offers (any other offer answered with a card that is not a weapon) join the
        // hero's attack and strike the foundry's enemies, each through its own runtime.
        [UnityTest, Timeout(180000)]
        public IEnumerator ThePickedUpMortarAndBowStrikeInTheScene()
        {
            yield return Load(seed: 4242);
            // The hero cannot fall while it waits for both to strike.
            _setup.HeroStats.AddModifier(UpgradeStat.MaxHealth, new StatModifier(ModifierOperation.Flat, 1000000f));
            _attack.GetComponent<Health>().Heal(1000000f);
            UpgradeService upgrades = _setup.Upgrades;
            var wanted = new HashSet<string> { WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId };
            for (int i = 0; i < 120 && wanted.Any(id => !upgrades.Loadout.Owns(id)); i++)
            {
                if (upgrades.CurrentOffer == null)
                    _setup.Run.GrantBonusUpgrade();
                Answer(offer =>
                {
                    int take = SlotOf(offer, c => c.Category == OfferCategory.NewWeapon && wanted.Contains(c.Id));
                    if (take >= 0)
                        return take;
                    take = SlotOf(offer, c => c.Category != OfferCategory.NewWeapon);
                    return take >= 0 ? take : 0;
                });
            }
            Assert.That(upgrades.Loadout.Owns(WeaponRoster.MagmaMortarId) && upgrades.Loadout.Owns(WeaponRoster.ForgeBowId), Is.True,
                "Both offered and taken within 120 offers.");
            WeaponRuntime mortar = upgrades.Loadout.At(upgrades.Loadout.IndexOf(WeaponRoster.MagmaMortarId)).Runtime;
            WeaponRuntime bow = upgrades.Loadout.At(upgrades.Loadout.IndexOf(WeaponRoster.ForgeBowId)).Runtime;
            Assert.That((mortar.Pattern.Behavior, mortar.Range), Is.EqualTo((WeaponBehavior.Area, 4f)));
            Assert.That((bow.Pattern.Behavior, bow.Range), Is.EqualTo((WeaponBehavior.DirectHit, 5f)));
            int mortarStrikes = 0, bowStrikes = 0;
            float farthestShot = 0f;
            System.Action<Health, WeaponRuntime> count = (target, weapon) =>
            {
                if (weapon == mortar)
                    mortarStrikes++;
                if (weapon == bow)
                {
                    bowStrikes++;
                    farthestShot = Mathf.Max(farthestShot, Vector3.Distance(target.transform.position, _attack.transform.position));
                }
            };
            _attack.StruckWith += count;
            try
            {
                for (int frame = 0; frame < 60 * 60 && (mortarStrikes == 0 || bowStrikes == 0); frame++)
                {
                    yield return null;
                    if (_setup.Choices.IsOpen)
                        _setup.Choices.TrySelect(_setup.Choices.Current, 0);
                }
            }
            finally
            {
                _attack.StruckWith -= count;
            }
            Assert.That(mortarStrikes, Is.GreaterThan(0), "The Mortar struck.");
            Assert.That(bowStrikes, Is.GreaterThan(0), "The Bow struck.");
            Assert.That(mortar.AttacksMade, Is.GreaterThan(0));
            Assert.That(bow.AttacksMade, Is.GreaterThan(0));
            LogAssert.NoUnexpectedReceived();
        }

        // docs/63 section 13's Cinder Saw in the scene: taken from an offer, it joins the hero's attack as an aura - every
        // strike's target within its circle round the hero (TargetReach, not the Range a target-centred weapon reaches with),
        // every enemy standing inside that circle at the strike taking the full blow, none outside it - and its blade circles
        // the hero (CombatEffectsView) just inside the circle while it is held: the strike set's painted blade, turning,
        // and once a second the painted ring at the circle's edge (SplashRadius, not the Staff's shown half of it).
        [UnityTest, Timeout(180000)]
        public IEnumerator ThePickedUpSawStrikesRoundTheHeroAndItsBladeCircles()
        {
            yield return Load(seed: 5150);
            _setup.HeroStats.AddModifier(UpgradeStat.MaxHealth, new StatModifier(ModifierOperation.Flat, 1000000f));
            _attack.GetComponent<Health>().Heal(1000000f);
            UpgradeService upgrades = _setup.Upgrades;
            var effects = Object.FindFirstObjectByType<CombatEffectsView>();
            Assert.That(effects.SawCircling, Is.False, "No blade before the Saw is held.");
            Assert.That(effects.UsesPaintedSaw, Is.True, "The scene's strike set carries the painted blade and ring.");
            Transform pool = effects.transform.Find("Combat Effects");
            var turned = new HashSet<Sprite>();
            bool ringed = false;
            float ringReach = 0f;
            for (int i = 0; i < 120 && !upgrades.Loadout.Owns(WeaponRoster.CinderSawId); i++)
            {
                if (upgrades.CurrentOffer == null)
                    _setup.Run.GrantBonusUpgrade();
                Answer(offer =>
                {
                    int take = SlotOf(offer, c => c.Category == OfferCategory.NewWeapon && c.Id == WeaponRoster.CinderSawId);
                    if (take >= 0)
                        return take;
                    take = SlotOf(offer, c => c.Category != OfferCategory.NewWeapon);
                    return take >= 0 ? take : 0;
                });
            }
            Assert.That(upgrades.Loadout.Owns(WeaponRoster.CinderSawId), Is.True, "Offered and taken within 120 offers.");
            WeaponRuntime saw = upgrades.Loadout.At(upgrades.Loadout.IndexOf(WeaponRoster.CinderSawId)).Runtime;
            Assert.That((saw.Pattern.Behavior, saw.TargetReach, saw.Interval), Is.EqualTo((WeaponBehavior.Aura, 2f, .2f)));
            float FloorDistance(Vector3 at) =>
                Mathf.Sqrt(ArenaFloor.DistanceSquared(at.x - _attack.transform.position.x, at.y - _attack.transform.position.y));
            int strikes = 0;
            int circling = 0;
            System.Action<Health, WeaponRuntime> count = (target, weapon) =>
            {
                if (weapon != saw)
                    return;
                strikes++;
                Assert.That(FloorDistance(target.transform.position), Is.LessThanOrEqualTo(saw.TargetReach + 1e-3f),
                    "Its target inside its circle.");
            };
            _attack.StruckWith += count;
            try
            {
                for (int frame = 0; frame < 60 * 60 && strikes < 10; frame++)
                {
                    yield return null;
                    if (_setup.Choices.IsOpen)
                        _setup.Choices.TrySelect(_setup.Choices.Current, 0);
                    if (effects.SawCircling)
                    {
                        // The blade stands SawLift above the floor point it circles through.
                        float outward = FloorDistance(effects.SawPosition - Vector3.up * .18f);
                        Assert.That(outward, Is.InRange(saw.SplashRadius * .8f, saw.SplashRadius * .9f), "The blade just inside the circle.");
                        Assert.That(effects.SawSprite.name, Does.StartWith("VFX Saw Blade "), "The painted blade.");
                        turned.Add(effects.SawSprite);
                        circling++;
                    }
                    foreach (SpriteRenderer renderer in pool.GetComponentsInChildren<SpriteRenderer>())
                    {
                        if (!renderer.enabled || renderer.sprite == null || !renderer.sprite.name.StartsWith("VFX Saw Ring "))
                            continue;
                        ringed = true;
                        ringReach = Mathf.Max(ringReach, renderer.transform.localScale.x);
                    }
                }
            }
            finally
            {
                _attack.StruckWith -= count;
            }
            Assert.That(strikes, Is.GreaterThanOrEqualTo(10), "The Saw struck again and again.");
            Assert.That(circling, Is.GreaterThan(0), "Its blade circled the hero while it was held.");
            Assert.That(turned.Count, Is.GreaterThan(1), "Its frames turned as it circled.");
            Assert.That(ringed, Is.True, "Its painted ring marked the circle's edge.");
            Assert.That(ringReach, Is.InRange(saw.SplashRadius * 24f / 38f - 1e-3f, saw.SplashRadius + 1e-3f),
                "The ring grows toward the circle that strikes, never past it.");
            Assert.That(saw.AttacksMade, Is.GreaterThanOrEqualTo(10));
            LogAssert.NoUnexpectedReceived();
        }

        // The painted Saw's fallback, as the Staff's (PaintedStaffBlastTests): a strike set without the Saw's strips, or with
        // a broken one, gives a view EffectArt's pixel blade and the procedural ring; the scene's set, the painted ones.
        [UnityTest, Timeout(90000)]
        public IEnumerator AStrikeSetWithoutTheSawsStripsDrawsThePixelBladeAndTheProceduralRing()
        {
            const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
            yield return Load();
            var effects = Object.FindFirstObjectByType<CombatEffectsView>();
            FieldInfo blade = typeof(CombatEffectsView).GetField("_saw", Private);
            FieldInfo ring = typeof(CombatEffectsView).GetField("_sawRing", Private);
            var scene = (StrikeArtSet)typeof(CombatEffectsView).GetField("_paintedArt", Private).GetValue(effects);
            Assert.That(effects.UsesPaintedSaw, Is.True);
            var painted = (Sprite[])blade.GetValue(effects);
            Assert.That(painted.Length, Is.EqualTo(scene.SawBlade.Length));
            Assert.That(painted.All(s => s.name.StartsWith("VFX Saw Blade ")), Is.True, "The scene's blade is painted.");
            Assert.That(((Sprite[])ring.GetValue(effects)).All(s => s.name.StartsWith("VFX Saw Ring ")), Is.True);

            // The scene's set but for the Saw's strips, and the scene's set with its ring's sheet gone, as a missing texture
            // would leave it.
            var bare = ScriptableObject.CreateInstance<StrikeArtSet>();
            foreach (string field in new[] { "_slash", "_spark", "_staffRing", "_staffBurst" })
            {
                FieldInfo info = typeof(StrikeArtSet).GetField(field, Private);
                info.SetValue(bare, info.GetValue(scene));
            }
            StrikeArtSet broken = Object.Instantiate(scene);
            broken.SawRing.Sheet = null;
            foreach (StrikeArtSet set in new[] { bare, broken })
            {
                string at = set == bare ? "Without the Saw's strips" : "With a broken ring";
                Assert.That(set.HasCinderSaw, Is.False, at);
                var holder = new GameObject("Pixel Saw");
                holder.SetActive(false);
                var view = holder.AddComponent<CombatEffectsView>();
                foreach (string field in new[] { "_encounter", "_hero", "_heroAttack", "_heroAbility", "_chests", "_camera", "_material",
                             "_skillArt", "_feedbackArt", "_ringSplashFraction" })
                {
                    FieldInfo info = typeof(CombatEffectsView).GetField(field, Private);
                    Assert.That(info, Is.Not.Null, field);
                    info.SetValue(view, info.GetValue(effects));
                }
                typeof(CombatEffectsView).GetField("_paintedArt", Private).SetValue(view, set);
                holder.SetActive(true);
                Assert.That(view.UsesPaintedSaw, Is.False, at);
                Assert.That(view.UsesPaintedStaffBlast, Is.True, $"{at}: the Staff's painted hit is untouched.");
                var pixel = (Sprite[])blade.GetValue(view);
                Assert.That(pixel.Length, Is.EqualTo(EffectArt.SawFrameCount), $"{at}: the pixel blade.");
                Assert.That(pixel.All(s => s.name.StartsWith("VFX Cinder Saw ")), Is.True, at);
                var procedural = (Sprite[])ring.GetValue(view);
                Assert.That(procedural.Length == 1 && procedural[0] == StaffSplashArt.Get(), Is.True, $"{at}: the procedural ring.");
                Object.Destroy(holder);
                yield return null;
            }
            Object.Destroy(bare);
            Object.Destroy(broken);
            LogAssert.NoUnexpectedReceived();
        }

        // docs/63 section 13's C1 in the scene, with the roster as shipped: while the Vanguard holds no crowd weapon, every
        // new-weapon card it is shown is the Mortar or the Saw; Ilya, whose Staff holds a crowd, is shown every shared weapon.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheRostersGuaranteeShowsTheVanguardOnlyCrowdWeaponsFirst()
        {
            yield return Load(seed: 7311);
            _attack.enabled = false;
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            UpgradeService upgrades = _setup.Upgrades;
            Assert.That(upgrades.GuaranteesCrowdWeapon, Is.True, "The roster ships with the guarantee.");
            int shown = 0;
            for (int i = 0; i < 40 && upgrades.Loadout.Count == 1; i++)
            {
                if (upgrades.CurrentOffer == null)
                    _setup.Run.GrantBonusUpgrade();
                UpgradeOffer offer = upgrades.CurrentOffer;
                foreach (UpgradeOption card in offer.Choices)
                    if (card.Category == OfferCategory.NewWeapon)
                    {
                        Assert.That(card.Id == WeaponRoster.MagmaMortarId || card.Id == WeaponRoster.CinderSawId, Is.True,
                            $"offer {offer.Index}: {card.Id} before a crowd weapon is held");
                        shown++;
                    }
                // Never a new weapon while another card is shown, so the guarantee stays in force (the loop ends if one is taken).
                Answer(o => System.Math.Max(0, SlotOf(o, c => c.Category != OfferCategory.NewWeapon)));
            }
            Assert.That(shown, Is.GreaterThan(0), "New weapons were shown, each a crowd weapon.");
            LogAssert.NoUnexpectedReceived();
        }

        // Ilya's unlock (docs/63 sections 6 and 15): on the foundry under the roster - every player's run since the switch -
        // the Vanguard's cards can never hand it the Staff, so any clear of The Foundry unlocks Ilya; under the off file the
        // Staff could come, and the Sword alone unlocks nothing.
        [UnityTest, Timeout(90000)]
        public IEnumerator UnderTheRosterTheVanguardsClearOfTheFoundryUnlocksIlya()
        {
            yield return Load();
            Assert.That(_setup.Profile.HasUnlockedHero(ArcanistId), Is.False);
            Assert.That(Catalogue(), Does.Not.Contain("weapon_staff"), "No card holds the Staff.");
            _setup.UnlockHeroesForTheFoundry();
            Assert.That(_setup.Profile.HasUnlockedHero(ArcanistId), Is.True, "No card could hand over the Staff.");
            Assert.That(TestProfile.ReadSaved().HasUnlockedHero(ArcanistId), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        // A profile that unlocked Ilya before the switch - the Staff carried through The Foundry - keeps her, and the
        // retired rack's record with her: the switch reads and writes nothing new in the save, and a clear under the roster
        // changes nothing of it.
        [UnityTest, Timeout(90000)]
        public IEnumerator AProfileThatUnlockedIlyaBeforeTheSwitchKeepsHer()
        {
            var before = new PlayerProfile(120, null, null, 1, new[] { "weapon_staff" }, "weapon_staff", new[] { ArcanistId });
            TestProfile.Begin(before);
            yield return Load();
            Assert.That(_setup.Profile.HasUnlockedHero(ArcanistId), Is.True, "Unlocked before the switch, unlocked after.");
            _setup.UnlockHeroesForTheFoundry();
            PlayerProfile saved = TestProfile.ReadSaved();
            Assert.That(saved.HasUnlockedHero(ArcanistId), Is.True);
            Assert.That(saved.OwnedWeaponIds, Is.EqualTo(new[] { "weapon_staff" }), "The retired rack's record kept (docs/63 section 5).");
            Assert.That(saved.EquippedWeaponId, Is.EqualTo("weapon_staff"));
            LogAssert.NoUnexpectedReceived();
        }

        // Her locked hint follows (docs/63 sections 6 and 15): "Clear The Foundry" under the roster, in English and Turkish,
        // where the chooser, the map choice and the arena read it (CombatSetup.UnlockHint); the Vanguard has none to change.
        [UnityTest, Timeout(90000)]
        public IEnumerator UnderTheRosterIlyasHintIsTheClearAlone()
        {
            yield return Load();
            HeroDefinition ilya = _setup.Heroes.First(h => h != null && h.Id == ArcanistId);
            Language? before = Loc.Override;
            try
            {
                Loc.Override = Language.English;
                Assert.That(_setup.UnlockHint(ilya), Is.EqualTo("Clear The Foundry"));
                Loc.Override = Language.Turkish;
                Assert.That(_setup.UnlockHint(ilya), Is.EqualTo("Dökümhane katını temizle"));
            }
            finally
            {
                Loc.Override = before;
            }
            Assert.That(_setup.UnlockHint(_setup.Heroes[0]), Is.EqualTo(HeroText.UnlockHint(_setup.Heroes[0])));
            LogAssert.NoUnexpectedReceived();
        }

        // Under the off file the hint is exactly what it was before the switch: the Staff carried through The Foundry.
        [UnityTest, Timeout(90000)]
        public IEnumerator UnderTheOffFileIlyasHintIsHerOwn()
        {
            yield return Load(DevelopmentStart.WeaponRosterOff);
            HeroDefinition ilya = _setup.Heroes.First(h => h != null && h.Id == ArcanistId);
            Assert.That(_setup.UnlockHint(ilya), Is.EqualTo(HeroText.UnlockHint(ilya)));
            Assert.That(_setup.UnlockHint(ilya), Is.EqualTo("Clear The Foundry with the Staff"));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator UnderTheOffFileTheVanguardsSwordAloneUnlocksNothing()
        {
            yield return Load(DevelopmentStart.WeaponRosterOff);
            _setup.UnlockHeroesForTheFoundry();
            Assert.That(_setup.Profile.HasUnlockedHero(ArcanistId), Is.False, "The Staff could have come as a card, and did not.");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
