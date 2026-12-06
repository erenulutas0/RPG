using System.Collections.Generic;
using Cryptforge.Content;
using Cryptforge.Progression;
using NUnit.Framework;
using UnityEditor;

namespace Cryptforge.Tests
{
    // The weapon lines and tomes exist twice - as assets the scene reads and as the Descent simulation's restatement -
    // and numbers restated by hand drift (docs/21, the movement budget). These hold the two equal, card for card and
    // tier for tier, and hold the assets to the rule docs/42 sets for the report's 5.3: a weapon line on Damage is Flat.
    public sealed class WeaponContentTests
    {
        private static readonly string[] HeroWeapons = { "Sword", "Staff", "Daggers" };
        // docs/63's shared weapons (the roster's, every foundry run's since section 15), and docs/70's three (research: in the
        // simulation's pool with all six heroes on the roster, in no scene catalogue yet): lines and bases, no evolution yet.
        private static readonly string[] RosterWeapons =
            { "MagmaMortar", "ForgeBow", "CinderSaw", "GravityAnvil", "EmberMines", "SearingLance" };
        private static readonly string[] AllHeroWeapons =
            { "Sword", "Staff", "Daggers", "MagmaMortar", "ForgeBow", "CinderSaw", "GravityAnvil", "EmberMines", "SearingLance" };
        private static readonly string[] TomeAssets = { "Tome_Force", "Tome_Tempo", "Tome_Reach", "Tome_Precision", "Tome_Vitality" };

        private static WeaponDefinition Weapon(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>($"Assets/_Project/Data/Weapons/Weapon_{name}.asset");
            Assert.That(weapon, Is.Not.Null, name);
            return weapon;
        }

        private static DescentSimulation.HeroWeapon Simulated(string name) => name switch
        {
            "Sword" => DescentSimulation.Sword(),
            "Staff" => DescentSimulation.Staff(),
            "MagmaMortar" => DescentSimulation.MagmaMortar(),
            "ForgeBow" => DescentSimulation.ForgeBow(),
            "CinderSaw" => DescentSimulation.CinderSaw(),
            "GravityAnvil" => DescentSimulation.GravityAnvil(),
            "EmberMines" => DescentSimulation.EmberMines(),
            "SearingLance" => DescentSimulation.SearingLance(),
            _ => DescentSimulation.Daggers()
        };

        private static void AssertSameCard(UpgradeOption expected, UpgradeOption actual, string where)
        {
            Assert.That(actual.Id, Is.EqualTo(expected.Id), where);
            Assert.That(actual.DisplayName, Is.EqualTo(expected.DisplayName), where);
            Assert.That(actual.DescriptionFormat, Is.EqualTo(expected.DescriptionFormat), where);
            Assert.That(actual.Stat, Is.EqualTo(expected.Stat), where);
            Assert.That(actual.MaxStacks, Is.EqualTo(expected.MaxStacks), where);
            foreach (UpgradeRarity rarity in new[] { UpgradeRarity.Common, UpgradeRarity.Rare, UpgradeRarity.Epic, UpgradeRarity.Gold })
            {
                Assert.That(actual.ModifierFor(rarity).Operation, Is.EqualTo(expected.ModifierFor(rarity).Operation),
                    $"{where} at {rarity}");
                Assert.That(actual.ModifierFor(rarity).Amount, Is.EqualTo(expected.ModifierFor(rarity).Amount),
                    $"{where} at {rarity}");
            }
        }

        [Test]
        public void TheSimulationsWeaponLinesAreTheAssets()
        {
            foreach (string name in AllHeroWeapons)
            {
                WeaponCard asset = Weapon(name).CreateCard();
                WeaponCard simulated = Simulated(name).CreateCard();
                Assert.That(asset.Id, Is.EqualTo(simulated.Id), name);
                Assert.That(asset.DisplayName, Is.EqualTo(simulated.DisplayName), name);
                Assert.That(asset.EvolvesWithTomeId, Is.EqualTo(simulated.EvolvesWithTomeId), name);
                Assert.That(asset.Lines.Count, Is.EqualTo(simulated.Lines.Count), name);
                for (int i = 0; i < asset.Lines.Count; i++)
                    AssertSameCard(simulated.Lines[i], asset.Lines[i], $"{name} line {i}");
            }
        }

        // The category-mode bases (docs/42, the owner's choice of 2026-10-26: the report's) as the simulation restates them.
        [Test]
        public void TheSimulationsCategoryBasesAreTheAssets()
        {
            foreach (string name in AllHeroWeapons)
            {
                Assert.That(Simulated(name).CreateCategoryRuntime().Damage, Is.EqualTo(Weapon(name).CategoryDamage), name);
                Assert.That(Simulated(name).CreateCategoryRuntime().Interval, Is.EqualTo(Weapon(name).CategoryInterval), name);
                Assert.That(Weapon(name).CreateCategoryRuntime().Damage, Is.EqualTo(Weapon(name).CategoryDamage), name);
            }
            Assert.That((Weapon("Sword").CategoryDamage, Weapon("Staff").CategoryDamage, Weapon("Daggers").CategoryDamage),
                Is.EqualTo((18f, 24f, 7f)), "The report's bases (docs/40 section 5.2).");
        }

        // The Sword is the Warden's weapon (WardenRule.SwordShare, docs/41 status 2026-11-10) by its asset's id: the rule
        // names the Sword the scene loads, and only the Sword.
        [Test]
        public void TheWardensWeaponIsTheSwordAsset()
        {
            Assert.That(Weapon("Sword").Id, Is.EqualTo(Cryptforge.Combat.WardenRule.SwordId));
            foreach (string name in AllHeroWeapons)
                Assert.That(Cryptforge.Combat.WardenRule.GateBossShareOf(Weapon(name).Id),
                    Is.EqualTo(name == "Sword" ? Cryptforge.Combat.WardenRule.SwordShare : 1f), name);
        }

        // The Daggers are the elites' weapon (docs/41, status 2026-11-11): EliteRule's id is Weapon_Daggers.asset's, only it
        // takes a share on the elites - beside docs/70's Searing Lance, whose +50 % its own card names - and its card says so
        // where a player reads the weapon - the forge's rack and the run's offer of it - which no other weapon's does.
        [Test]
        public void TheElitesWeaponIsTheDaggersAsset()
        {
            Assert.That(Weapon("Daggers").Id, Is.EqualTo(Cryptforge.Combat.EliteRule.DaggersId));
            Assert.That(Weapon("SearingLance").Id, Is.EqualTo(Cryptforge.Combat.SearingLanceRule.WeaponId));
            foreach (string name in AllHeroWeapons)
            {
                Assert.That(Cryptforge.Combat.EliteRule.EliteShareOf(Weapon(name).Id),
                    Is.EqualTo(name == "Daggers" ? Cryptforge.Combat.EliteRule.DaggersShare
                        : name == "SearingLance" ? Cryptforge.Combat.SearingLanceRule.EliteShare : 1f), name);
                string forge = Weapon(name).CreateForgeOption().Description;
                string offer = Weapon(name).CreateCard().Acquire.DescriptionFormat;
                if (name == "Daggers")
                {
                    Assert.That(Cryptforge.Combat.EliteRule.DaggersShare, Is.EqualTo(2f), "the card says double");
                    Assert.That(forge, Does.EndWith("Double damage to elites"), "the forge's rack");
                    Assert.That(offer, Does.EndWith("Double damage to elites"), "the run's offer of the weapon");
                }
                else if (name == "SearingLance")
                {
                    Assert.That(Cryptforge.Combat.SearingLanceRule.EliteShare, Is.EqualTo(1.5f), "the card says +50%");
                    Assert.That(forge, Does.EndWith("+50% damage to elites"), "the forge's words");
                    Assert.That(offer, Does.EndWith("+50% damage to elites"), "the run's offer of the weapon");
                }
                else
                {
                    Assert.That(forge, Does.Not.Contain("elite"), name);
                    Assert.That(offer, Does.Not.Contain("elite"), name);
                }
            }
        }

        // The three evolutions (docs/42, PR 5; the Staff's is Cinder Nova, KillBurstRule): as the simulation restates
        // them, evolving from their own weapon with the tome the asset names.
        [Test]
        public void TheSimulationsEvolutionsAreTheAssets()
        {
            foreach (string name in HeroWeapons)
            {
                WeaponCard asset = Weapon(name).CreateCard();
                WeaponCard simulated = Simulated(name).CreateCard();
                Assert.That(asset.Evolution, Is.Not.Null, name);
                Assert.That(simulated.Evolution, Is.Not.Null, name);
                AssertSameCard(simulated.Evolution, asset.Evolution, $"{name} evolution");
                Assert.That(asset.Evolution.IsEvolution, Is.True, name);
                Assert.That(asset.Evolution.EvolvesFromId, Is.EqualTo(asset.Id), name);
                Assert.That(asset.Evolution.Category, Is.EqualTo(OfferCategory.WeaponUpgrade), name);
            }

            Assert.That(Weapon("Sword").Evolution.Stat, Is.EqualTo(UpgradeStat.PulseDamage));
            Assert.That(Weapon("Sword").EvolvesWithTome, Is.EqualTo("tome_force"));
            Assert.That(Weapon("Daggers").Evolution.Stat, Is.EqualTo(UpgradeStat.CritSplash));
            Assert.That(Weapon("Daggers").EvolvesWithTome, Is.EqualTo("tome_precision"));
            Assert.That(Weapon("Staff").Evolution.Stat, Is.EqualTo(UpgradeStat.KillBurst));
            Assert.That(Weapon("Staff").EvolvesWithTome, Is.EqualTo("tome_reach"));
        }

        // Each evolution is the general card that used to grant its stat, tier for tier: Forge Pulse for the Sword and
        // Splintering Crit for the Daggers, which leave the general pool in category mode for exactly this.
        [Test]
        public void EachEvolutionCarriesTheValuesOfTheCardItReplaces()
        {
            AssertSameTiers("Upgrade_Pulse", Weapon("Sword").Evolution);
            AssertSameTiers("Upgrade_CritSplash", Weapon("Daggers").Evolution);
        }

        // The Staff's replaces no general card - no card ever made kills burst - so it takes the splinter's tiers, the
        // other evolution that is a share of a strike landing near what it hit, and like both it is one stack whose gate
        // is the weapon's and the tome's.
        [Test]
        public void TheStaffsEvolutionCarriesTheSplintersTiers()
        {
            UpgradeDefinition staff = Weapon("Staff").Evolution;
            var splinter = AssetDatabase.LoadAssetAtPath<UpgradeDefinition>("Assets/_Project/Data/Upgrades/Upgrade_CritSplash.asset");
            Assert.That(splinter, Is.Not.Null);
            Assert.That(staff.Id, Is.EqualTo("evolution_staff"));
            Assert.That(staff.Operation, Is.EqualTo(ModifierOperation.Flat));
            Assert.That((staff.Amount, staff.RareAmount, staff.EpicAmount, staff.GoldAmount),
                Is.EqualTo((splinter.Amount, splinter.RareAmount, splinter.EpicAmount, splinter.GoldAmount)));
            Assert.That(staff.MaxStacks, Is.EqualTo(1));
            Assert.That(staff.Requires, Is.Null);
            Assert.That(staff.EvolvesFrom, Is.Null);
        }

        private static void AssertSameTiers(string generalAsset, UpgradeDefinition evolution)
        {
            var general = AssetDatabase.LoadAssetAtPath<UpgradeDefinition>($"Assets/_Project/Data/Upgrades/{generalAsset}.asset");
            Assert.That(general, Is.Not.Null, generalAsset);
            Assert.That(evolution.Stat, Is.EqualTo(general.Stat), generalAsset);
            Assert.That(evolution.Operation, Is.EqualTo(general.Operation), generalAsset);
            Assert.That(evolution.Amount, Is.EqualTo(general.Amount), generalAsset);
            Assert.That(evolution.RareAmount, Is.EqualTo(general.RareAmount), generalAsset);
            Assert.That(evolution.EpicAmount, Is.EqualTo(general.EpicAmount), generalAsset);
            Assert.That(evolution.GoldAmount, Is.EqualTo(general.GoldAmount), generalAsset);
            Assert.That(evolution.Requires, Is.Null, generalAsset);
            Assert.That(evolution.EvolvesFrom, Is.Null, generalAsset);
        }

        [Test]
        public void TheSimulationsTomesAreTheAssets()
        {
            UpgradeOption[] simulated = DescentSimulation.Tomes();
            Assert.That(simulated.Length, Is.EqualTo(TomeAssets.Length));
            for (int i = 0; i < TomeAssets.Length; i++)
            {
                var tome = AssetDatabase.LoadAssetAtPath<UpgradeDefinition>(
                    $"Assets/_Project/Data/Upgrades/Tomes/{TomeAssets[i]}.asset");
                Assert.That(tome, Is.Not.Null, TomeAssets[i]);
                AssertSameCard(simulated[i], tome.CreateOption(), TomeAssets[i]);
            }
        }

        // Every weapon asset that carries lines, not only the three the simulation restates, so a weapon added later is
        // held to the rule the moment it is authored.
        [Test]
        public void EveryWeaponLineOnDamageIsFlat()
        {
            int lines = 0;
            var ids = new HashSet<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:WeaponDefinition", new[] { "Assets/_Project/Data/Weapons" }))
            {
                var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                for (int i = 0; i < weapon.LevelUpCount; i++)
                {
                    UpgradeDefinition line = weapon.LevelUpAt(i);
                    Assert.That(line, Is.Not.Null, $"{weapon.Id} line {i}");
                    Assert.That(ids.Add(line.Id), Is.True, $"{line.Id} is a line of two weapons");
                    if (line.Stat == UpgradeStat.Damage)
                        Assert.That(line.Operation, Is.EqualTo(ModifierOperation.Flat),
                            $"{weapon.Id}: {line.Id} would fall into the global damage bucket");
                    lines++;
                }
            }
            Assert.That(lines, Is.EqualTo(27),
                "Three lines on each of the Sword, the Staff, the Daggers, the Magma Mortar, the Forge Bow, the Cinder Saw and " +
                "docs/70's Gravity Anvil, Ember Mines and Searing Lance.");
        }

        // docs/63's shared weapons as the simulation plays them (DescentSimulation.MagmaMortar, ForgeBow, CinderSaw): the same
        // attack, reach and cadence, one base for the legacy engine and the category mode (they have no legacy role), no
        // evolution yet, and the ids WeaponRoster names. The roster's weapon list in the scene is CombatSetup's
        // _rosterWeapons (FoundrySimulationSceneValueTests).
        [Test]
        public void TheRostersSharedWeaponsAreTheSimulations()
        {
            foreach (string name in RosterWeapons)
            {
                WeaponDefinition asset = Weapon(name);
                DescentSimulation.HeroWeapon simulated = Simulated(name);
                Assert.That(asset.Id, Is.EqualTo(simulated.Id), name);
                Assert.That((asset.Damage, asset.Interval, asset.Range), Is.EqualTo((simulated.Damage, simulated.Interval, simulated.Range)), name);
                Assert.That((asset.CategoryDamage, asset.CategoryInterval), Is.EqualTo((asset.Damage, asset.Interval)),
                    $"{name}: one base, the legacy engine's and the category mode's");
                Cryptforge.Combat.AttackPattern pattern = asset.CreateRuntime().Pattern;
                Assert.That(pattern.Behavior, Is.EqualTo(simulated.Pattern.Behavior), name);
                Assert.That(pattern.SplashRadius, Is.EqualTo(simulated.Pattern.SplashRadius), name);
                Assert.That(pattern.SplashFraction, Is.EqualTo(simulated.Pattern.SplashFraction), name);
                Assert.That(pattern.CritEvery, Is.EqualTo(simulated.Pattern.CritEvery), name);
                Assert.That(pattern.CritMultiplier, Is.EqualTo(simulated.Pattern.CritMultiplier), name);
                Assert.That(asset.Evolution, Is.Null, $"{name}: no evolution yet (docs/63 section 3.2's hook)");
                Assert.That(asset.EvolvesWithTome, Is.Null, name);
                Assert.That(asset.ForgePrice, Is.Zero, $"{name}: the forge sells no weapon");
            }
            Assert.That(Weapon("MagmaMortar").Id, Is.EqualTo(WeaponRoster.MagmaMortarId));
            Assert.That(Weapon("ForgeBow").Id, Is.EqualTo(WeaponRoster.ForgeBowId));
            Assert.That(Weapon("CinderSaw").Id, Is.EqualTo(WeaponRoster.CinderSawId));
            Assert.That(Weapon("GravityAnvil").Id, Is.EqualTo(Cryptforge.Combat.GravityAnvilRule.WeaponId));
            Assert.That(Weapon("EmberMines").Id, Is.EqualTo(Cryptforge.Combat.EmberMineRule.WeaponId));
            Assert.That(Weapon("SearingLance").Id, Is.EqualTo(Cryptforge.Combat.SearingLanceRule.WeaponId));
        }
    }
}
