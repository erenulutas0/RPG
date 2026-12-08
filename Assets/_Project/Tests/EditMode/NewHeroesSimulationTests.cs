using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/69's three new heroes in the foundry simulation (2026-12-06): each played through the pure bodies the scene build
    // will call (DescentSimulation.NewHeroes.cs), its passive on its signature weapon, its skill 1 pressed by its rule, and
    // the roster's interplay - while the Vanguard, Ilya and the Riftblade never reach any of it. The pure rules' own tests are
    // NewHeroRuleTests.
    public sealed class NewHeroesSimulationTests
    {
        [Test]
        public void TheNewHeroesAreDocs69sKits()
        {
            DescentSimulation.FoundryHero orr = DescentSimulation.Bastion();
            Assert.That((orr.Id, orr.MaximumHealth, orr.Weapon.Id), Is.EqualTo((BastionRule.HeroId, 130f, WeaponRoster.CinderSawId)));
            Assert.That((orr.Ability.Kind, orr.Ability.Amount, orr.Ability.Duration, orr.Ability.Cooldown),
                Is.EqualTo((AbilityKind.Guard, BastionRule.MoltenGuardArmor, BastionRule.MoltenGuardSeconds, BastionRule.MoltenGuardCooldown)));
            Assert.That((orr.Kit.Hero, orr.Kit.WalkFactor, orr.Kit.Armor, orr.Kit.HoldsGround),
                Is.EqualTo((DescentSimulation.NewHero.Bastion, BastionRule.WalkFactor, BastionRule.PlateArmor, true)));
            Assert.That(orr.Kit.Pace(3.5f), Is.EqualTo(BastionRule.Walk(3.5f, BastionRule.WalkFactor)));

            DescentSimulation.FoundryHero tess = DescentSimulation.Voltwright();
            Assert.That((tess.Id, tess.MaximumHealth, tess.Weapon.Id), Is.EqualTo((VoltwrightRule.HeroId, 80f, WeaponRoster.MagmaMortarId)));
            Assert.That((tess.Ability.Kind, tess.Ability.Amount, tess.Ability.Duration, tess.Ability.Cooldown),
                Is.EqualTo((AbilityKind.Overclock, VoltwrightRule.OverclockSpeed, VoltwrightRule.OverclockSeconds, VoltwrightRule.OverclockCooldown)));
            Assert.That((tess.Kit.ArcJumps, tess.Kit.ArcReach, tess.Kit.ArcShare, tess.Kit.WalkFactor, tess.Kit.Armor),
                Is.EqualTo((VoltwrightRule.ArcJumps, VoltwrightRule.ArcReach, VoltwrightRule.ArcShare, 1f, 0f)));

            DescentSimulation.FoundryHero sable = DescentSimulation.Beaconkeeper();
            Assert.That((sable.Id, sable.MaximumHealth, sable.Weapon.Id), Is.EqualTo((BeaconkeeperRule.HeroId, 90f, WeaponRoster.ForgeBowId)));
            Assert.That((sable.Ability.Kind, sable.Ability.Damage, sable.Ability.Radius, sable.Ability.Amount, sable.Ability.Duration),
                Is.EqualTo((AbilityKind.Flare, BeaconkeeperRule.FlareDamage, BeaconkeeperRule.FlareReach, BeaconkeeperRule.FlareMarkShare,
                    BeaconkeeperRule.FlareMarkSeconds)));
            Assert.That((sable.Kit.Aim, sable.Kit.KindleStacks, sable.Kit.KindleShare),
                Is.EqualTo((DescentSimulation.BeaconAim.Heavy, BeaconkeeperRule.KindleStacks, BeaconkeeperRule.KindleShare)));

            foreach (DescentSimulation.FoundryHero hero in DescentSimulation.NewHeroes())
                Assert.That((hero.Kit.PassiveOnEveryWeapon, hero.Kit.PassiveOff, hero.Kit.Skill2, hero.Kit.Skill3, hero.EmberMemory, hero.Rift),
                    Is.EqualTo((false, false, (DescentSimulation.KitSkill)null, (DescentSimulation.KitSkill)null, false,
                        (DescentSimulation.RiftbladeKit)null)), hero.Name + ": the passive on its signature, skill 1 alone");
            Assert.That(DescentSimulation.Vanguard().Kit, Is.Null);
            Assert.That(DescentSimulation.CinderArcanist().Kit, Is.Null);
            Assert.That(DescentSimulation.Riftblade().Kit, Is.Null);
        }

        // The game's heroes never reach a new hero's paths: none of the kits' accounting moves on their floors (the default
        // batch is held to the byte against lead-integrate-39's by hand, docs/69 section 6).
        [Test]
        public void TheGamesHeroesTakeNoneOfTheNewHeroesPaths()
        {
            DescentSimulation.FoundryLevers two = FoundryBatch.Shipped().Copy("two floors");
            two.Floors = 2;
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade() })
                for (DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(hero, 11, two); floor != null; floor = floor.NextFloor)
                {
                    string where = $"{hero.Name} floor {floor.Floor}";
                    Assert.That((floor.ArmorPrevented, floor.GuardKitPrevented, floor.RetortBanked, floor.RetortDealt, floor.ArcDealt,
                        floor.KindleDealt, floor.FlareDealt, floor.MarkDealt, floor.OverclockSeconds, floor.GuardKitSeconds),
                        Is.EqualTo((0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f)), where);
                    Assert.That((floor.RetortFlares, floor.ArcJumps, floor.KindledShots, floor.MarkedKills, floor.PassiveKills, floor.KitDazed,
                        floor.KitSlowed), Is.EqualTo((0, 0, 0, 0, 0, 0, 0)), where);
                }
        }

        // Each passive rides on its signature weapon and lands as that weapon's work: the halo's retort flares once the
        // armour has banked enough, the Mortar's shells arc, the Bow kindles a target it keeps; and each skill 1 is pressed.
        [Test]
        public void EachPassiveRidesOnItsSignatureWeapon()
        {
            foreach (int seed in new[] { 11, 33 })
            {
                DescentSimulation.FoundryResult orr = DescentSimulation.RunFoundry(DescentSimulation.Bastion(), seed);
                string where = $"the Bastion, seed {seed}";
                Assert.That(orr.WeaponWork[0].Id, Is.EqualTo(WeaponRoster.CinderSawId), where + ": the Saw is slot 0");
                Assert.That(orr.ArmorPrevented, Is.GreaterThan(0f), where + ": the plate keeps something off");
                Assert.That(orr.RetortBanked, Is.EqualTo(orr.ArmorPrevented).Within(1e-3f), where + ": all of it is banked");
                Assert.That(orr.RetortFlares, Is.GreaterThan(0), where + ": the halo flares");
                Assert.That(orr.RetortDealt, Is.GreaterThan(0f), where);
                Assert.That(orr.AbilityUses, Is.GreaterThan(0), where + ": Molten Guard is pressed");
                Assert.That(orr.GuardKitSeconds, Is.GreaterThan(0f), where);
                Assert.That(orr.GuardKitPrevented, Is.GreaterThan(0f), where + ": the guard keeps its own share off");

                DescentSimulation.FoundryResult tess = DescentSimulation.RunFoundry(DescentSimulation.Voltwright(), seed);
                where = $"the Voltwright, seed {seed}";
                Assert.That(tess.WeaponWork[0].Id, Is.EqualTo(WeaponRoster.MagmaMortarId), where);
                Assert.That((tess.ArcJumps > 0, tess.ArcDealt > 0f), Is.EqualTo((true, true)), where + ": the shells arc");
                Assert.That(tess.AbilityUses, Is.GreaterThan(0), where + ": Overclock is pressed");
                Assert.That(tess.OverclockSeconds, Is.GreaterThan(0f), where);
                Assert.That((tess.ArmorPrevented, tess.RetortFlares, tess.KindledShots), Is.EqualTo((0f, 0, 0)), where + ": no other kit's");

                DescentSimulation.FoundryResult sable = DescentSimulation.RunFoundry(DescentSimulation.Beaconkeeper(), seed);
                where = $"the Beaconkeeper, seed {seed}";
                Assert.That(sable.WeaponWork[0].Id, Is.EqualTo(WeaponRoster.ForgeBowId), where);
                Assert.That((sable.KindledShots > 0, sable.KindleDealt > 0f), Is.EqualTo((true, true)), where + ": the Bow kindles");
                Assert.That(sable.AbilityUses, Is.GreaterThan(0), where + ": Signal Flare is pressed");
                Assert.That((sable.FlareDealt > 0f, sable.MarkDealt > 0f), Is.EqualTo((true, true)), where + ": the flare and its mark");
                Assert.That(sable.DealtByAbility, Is.EqualTo(sable.FlareDealt + sable.MarkDealt).Within(1e-2f),
                    where + ": the flare's damage and its mark's extra are the ability's");
            }
        }

        // The Bastion's pilot holds its ground in the crowd (BastionRule.HoldsGround) and kites the gate boss: it kites less
        // than the same Bastion kiting as every hero does, and still kites in the Warden's fight; held, it takes more hits
        // and banks more for the halo. With the plate trimmed from docs/69's 25 to 11 (2026-12-07) its health dips under
        // HoldShare more often, so on these seeds it kites about 70 % as long as the kiting Bastion (under half at 25).
        [Test]
        public void TheBastionHoldsTheCrowdAndKitesTheGateBoss()
        {
            DescentSimulation.FoundryHero holds = DescentSimulation.Bastion();
            DescentSimulation.FoundryHero kites = DescentSimulation.Bastion();
            kites.Kit = kites.Kit.Copy();
            kites.Kit.HoldsGround = false;
            float held = 0f, kited = 0f, bankHeld = 0f, bankKited = 0f;
            foreach (int seed in new[] { 11, 22 })
            {
                DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(holds, seed);
                DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(kites, seed);
                held += a.KiteSeconds;
                kited += b.KiteSeconds;
                bankHeld += a.RetortBanked;
                bankKited += b.RetortBanked;
                Assert.That(a.WardenFought, Is.GreaterThan(0f), $"seed {seed}: the Warden fought");
            }
            Assert.That(held, Is.LessThan(kited * .8f), "it holds the crowd");
            Assert.That(held, Is.GreaterThan(0f), "and kites the gate boss");
            Assert.That(bankHeld, Is.GreaterThan(bankKited), "held, the plate keeps more off");
        }

        // The passives' extra landings are their weapon's work but no landing of its own: the halo's landings and strikes are
        // the same with and without the retort's share as long as the run plays alike; turned off, nothing of the kit lands.
        [Test]
        public void APassiveOffLandsNothingOfItsOwn()
        {
            foreach (DescentSimulation.FoundryHero hero in DescentSimulation.NewHeroes())
            {
                hero.Kit = hero.Kit.Copy();
                hero.Kit.PassiveOff = true;
                DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, 11);
                Assert.That((run.RetortFlares, run.ArcJumps, run.KindledShots, run.PassiveKills), Is.EqualTo((0, 0, 0, 0)), hero.Name);
                Assert.That((run.RetortDealt, run.ArcDealt, run.KindleDealt), Is.EqualTo((0f, 0f, 0f)), hero.Name);
            }
        }

        // The roster's interplay (docs/69 section 6): a new hero joining today's roster (the Riftblade on it) makes its own
        // weapon a signature - it leaves everyone else's cards - and draws from the other two new weapons; with all six on the
        // roster the pool is empty and every hero carries its own weapon alone.
        [Test]
        public void WithAllSixOnTheRosterThePoolIsEmpty()
        {
            DescentSimulation.FoundryLevers today = FoundryBatch.Shipped().Copy("today + the Bastion");
            today.RiftbladeOnRoster = true;
            today.NewHeroesOnRoster = new[] { BastionRule.HeroId };
            Assert.That(DescentSimulation.RosterSignaturesFor(today),
                Is.EqualTo(new[] { DescentSimulation.SwordId, DescentSimulation.StaffId, DescentSimulation.DaggersId, WeaponRoster.CinderSawId }));
            Assert.That(DescentSimulation.CatalogueFor(WeaponRoster.CinderSawId, today).Select(w => w.Id),
                Is.EqualTo(new[] { WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId }));
            Assert.That(DescentSimulation.CatalogueFor(DescentSimulation.SwordId, today).Select(w => w.Id),
                Is.EqualTo(new[] { DescentSimulation.SwordId, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId }),
                "the Vanguard loses the Saw to the Bastion");

            DescentSimulation.FoundryLevers six = FoundryBatch.Shipped().Copy("six on the roster");
            six.RiftbladeOnRoster = true;
            six.NewHeroesOnRoster = new[] { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };
            // docs/70's three new shared weapons refill this pool by default (SharedWeaponsTests); without them it is docs/69's.
            six.SharedWeapons = SharedWeaponsJoin.Never;
            Assert.That(DescentSimulation.RosterSignaturesFor(six).Length, Is.EqualTo(6));
            foreach (DescentSimulation.FoundryHero hero in DescentSimulation.RosterHeroes(true, six.NewHeroesOnRoster))
                Assert.That(DescentSimulation.CatalogueFor(hero.Weapon.Id, six).Select(w => w.Id), Is.EqualTo(new[] { hero.Weapon.Id }),
                    hero.Name + "'s own weapon alone");
            DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Voltwright(), 11, six);
            Assert.That(run.WeaponWork.Select(w => w.Id), Is.EqualTo(new[] { WeaponRoster.MagmaMortarId }), "one weapon the whole floor");
            Assert.That(run.PicksByCategory[(int)OfferCategory.NewWeapon], Is.EqualTo(0));

            // Off, the default reads nothing new: the shipped signatures, the very array.
            Assert.That(DescentSimulation.RosterSignaturesFor(FoundryBatch.Shipped()), Is.SameAs(DescentSimulation.RosterSignatures));
        }

        // docs/69's skills 2 and 3, played as if forged: each pressed - by the careful pilot at its moment, by the clumsy one on
        // cooldown (the careful Voltwright seldom stands surrounded enough to leap) - and dealing its damage as the skills'
        // work. The Bastion's and the Beaconkeeper's are built (docs/69 section 12) and carried by FoundryLevers.Skills, as
        // docs/57's are; the Voltwright's are research skills on its kit.
        [Test]
        public void TheProposedSkillsArePressedAsIfForged()
        {
            DescentSimulation.FoundryLevers careful = FoundryBatch.Shipped().Copy("careful");
            DescentSimulation.FoundryLevers clumsy = FoundryBatch.Shipped().Copy("clumsy");
            clumsy.Cohort = AutopilotCohort.Clumsy;
            foreach (DescentSimulation.FoundryHero hero in DescentSimulation.NewHeroes())
            {
                bool built = hero.Id != VoltwrightRule.HeroId;
                careful.Skills = clumsy.Skills = built ? 3 : 1;
                if (!built)
                {
                    hero.Kit = hero.Kit.Copy();
                    hero.Kit.Skill2 = DescentSimulation.CoilAnchor();
                    hero.Kit.Skill3 = DescentSimulation.GroundOut();
                }
                int[] uses = new int[2];
                float dealt = 0f;
                foreach (int seed in new[] { 11, 22 })
                    foreach (DescentSimulation.FoundryLevers levers in new[] { careful, clumsy })
                    {
                        DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seed, levers);
                        uses[0] += run.SkillUses[0];
                        uses[1] += run.SkillUses[1];
                        dealt += run.DealtBySkills;
                    }
                Assert.That(uses[0], Is.GreaterThan(0), hero.Name + "'s skill 2");
                Assert.That(uses[1], Is.GreaterThan(0), hero.Name + "'s skill 3");
                Assert.That(dealt, Is.GreaterThan(0f), hero.Name);
            }
        }
    }
}
