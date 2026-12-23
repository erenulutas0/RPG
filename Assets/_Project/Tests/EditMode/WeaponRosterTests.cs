using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/63's weapon roster, the pure rules: a hero's own weapon is its alone, every other hero weapon is shared, the
    // Daggers stay shared until their hero joins the roster, and the shared weapons - the Magma Mortar, the Forge Bow and
    // the Cinder Saw - strike through the weapon code every weapon uses. The simulation plays the roster through the same
    // body (FoundryLevers.WeaponRoster): no hero meets another's own weapon, three slots at most, and with three held no new
    // weapon is offered. Since the switch (docs/63 section 15) the shipped levers play it with the crowd-weapon guarantee -
    // section 14's confirmed `p3-saw8`, run for run, with its companions C4 and C5a since section 18.6 - and LegacyLevers
    // gives back the open catalogue of before, with the gates it was measured with.
    public sealed class WeaponRosterTests
    {
        private const string Sword = "weapon_sword";
        private const string Staff = "weapon_staff";
        private const string Daggers = "weapon_daggers";
        private static readonly string[] Shipped = { Sword, Staff };

        [Test]
        public void AHerosOwnWeaponIsOfferedToItAloneAndEveryOtherToAll()
        {
            Assert.That(WeaponRoster.Offers(Sword, Sword, Shipped), Is.True, "The Vanguard's own Sword, for its levels.");
            Assert.That(WeaponRoster.Offers(Sword, Staff, Shipped), Is.False, "Ilya's Staff is never the Vanguard's.");
            Assert.That(WeaponRoster.Offers(Staff, Sword, Shipped), Is.False, "The Vanguard's Sword is never Ilya's.");
            Assert.That(WeaponRoster.Offers(Staff, Staff, Shipped), Is.True);
            foreach (string shared in new[] { Daggers, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId })
            {
                Assert.That(WeaponRoster.Offers(Sword, shared, Shipped), Is.True, shared);
                Assert.That(WeaponRoster.Offers(Staff, shared, Shipped), Is.True, shared);
            }
            Assert.Throws<ArgumentException>(() => WeaponRoster.Offers(null, Sword, Shipped));
            Assert.Throws<ArgumentException>(() => WeaponRoster.Offers(Sword, "", Shipped));
            Assert.Throws<ArgumentNullException>(() => WeaponRoster.Offers(Sword, Staff, null));
        }

        [Test]
        public void TheCatalogueKeepsItsOrderAndHoldsTheRunsOwnWeapon()
        {
            string[] all = { Sword, Staff, Daggers, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId };
            Assert.That(WeaponRoster.Catalogue(Sword, all, Shipped), Is.EqualTo(new[] { 0, 2, 3, 4 }));
            Assert.That(WeaponRoster.Catalogue(Staff, all, Shipped), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(WeaponRoster.Catalogue(Sword, all, new string[0]), Is.EqualTo(new[] { 0, 1, 2, 3, 4 }),
                "No signature, every weapon for every hero: today's catalogue and the two shared ones.");
            Assert.Throws<ArgumentException>(() => WeaponRoster.Catalogue("weapon_unknown", all, Shipped),
                "A run's own weapon must be in its catalogue: its levels are cards.");
            Assert.Throws<ArgumentException>(() => WeaponRoster.Catalogue(Sword, new[] { Sword, Daggers, Daggers }, Shipped));
        }

        // docs/63 section 3.3: the Daggers are the Riftblade's own, but while no hero of the roster starts with them they are
        // shared; the day the Riftblade joins (its starting weapon among the signatures) they leave the others by the same
        // rule, and the Riftblade keeps them.
        [Test]
        public void TheDaggersStaySharedUntilTheRiftbladeJoinsTheRoster()
        {
            Assert.That(WeaponRoster.Offers(Sword, Daggers, Shipped), Is.True, "Today: shared.");
            string[] withRiftblade = { Sword, Staff, Daggers };
            Assert.That(WeaponRoster.Offers(Sword, Daggers, withRiftblade), Is.False, "The Riftblade's own, once it joins.");
            Assert.That(WeaponRoster.Offers(Staff, Daggers, withRiftblade), Is.False);
            Assert.That(WeaponRoster.Offers(Daggers, Daggers, withRiftblade), Is.True);
            Assert.That(WeaponRoster.Offers(Daggers, WeaponRoster.MagmaMortarId, withRiftblade), Is.True);
        }

        // docs/46's Riftblade joins the roster behind the scene's development/nix.txt (CombatSetup.Heroes) and the
        // simulation's FoundryLevers.RiftbladeOnRoster, both off as shipped; one body reads the signatures in both
        // (WeaponRoster.Signatures over the roster heroes' starting weapons). Without it: the Sword and the Staff, the Daggers
        // shared. With it the Daggers too, so the Vanguard's and Ilya's cards draw from the Mortar, the Bow and the Saw alone,
        // and the Riftblade's own catalogue - its Daggers, then the three - is the same either way. The open catalogue
        // (legacy) reads no signature, and the research's own signatures stand where it names them.
        [Test]
        public void WithTheRiftbladeOnTheRosterTheDaggersAreItsOwnAndLeaveTheOthersCards()
        {
            Assert.That(WeaponRoster.Signatures(new[] { Sword, null, Staff, Sword, "", Daggers }), Is.EqualTo(new[] { Sword, Staff, Daggers }),
                "Each hero's starting weapon once, in the roster's order; a hero without one adds none.");
            Assert.Throws<ArgumentNullException>(() => WeaponRoster.Signatures(null));

            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(shipped.RiftbladeOnRoster, Is.False, "Off as shipped: a release build never reads nix.txt.");
            Assert.That(DescentSimulation.RosterHeroes(false).Select(h => h.Weapon.Id), Is.EqualTo(DescentSimulation.RosterSignatures),
                "The two heroes as shipped start with the signatures as shipped.");
            Assert.That(DescentSimulation.RosterSignaturesFor(shipped), Is.EqualTo(new[] { Sword, Staff }));
            DescentSimulation.FoundryLevers nix = shipped.Copy("nix.txt");
            nix.RiftbladeOnRoster = true;
            Assert.That(DescentSimulation.RosterHeroes(true).Select(h => h.Id),
                Is.EqualTo(new[] { "hero_vanguard", "hero_cinder_arcanist", "hero_riftblade" }), "The scene's order: the Riftblade third.");
            Assert.That(DescentSimulation.RosterSignaturesFor(nix), Is.EqualTo(new[] { Sword, Staff, Daggers }));
            Assert.That(shipped.RiftbladeOnRoster, Is.False, "A copy, the shipped levers untouched.");

            string[] shared = { WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId };
            Assert.That(Ids(DescentSimulation.CatalogueFor(Sword, nix)), Is.EqualTo(new[] { Sword }.Concat(shared)), "The Vanguard: no Daggers.");
            Assert.That(Ids(DescentSimulation.CatalogueFor(Staff, nix)), Is.EqualTo(new[] { Staff }.Concat(shared)), "Ilya: no Daggers.");
            Assert.That(Ids(DescentSimulation.CatalogueFor(Sword, shipped)), Is.EqualTo(new[] { Sword, Daggers }.Concat(shared)),
                "Without it the Daggers stay shared.");
            Assert.That(Ids(DescentSimulation.CatalogueFor(Staff, shipped)), Is.EqualTo(new[] { Staff, Daggers }.Concat(shared)));
            Assert.That(Ids(DescentSimulation.CatalogueFor(Daggers, nix)), Is.EqualTo(new[] { Daggers }.Concat(shared)),
                "The Riftblade: its own Daggers, then the three.");
            Assert.That(Ids(DescentSimulation.CatalogueFor(Daggers, shipped)), Is.EqualTo(Ids(DescentSimulation.CatalogueFor(Daggers, nix))),
                "The Riftblade's catalogue does not read the lever.");

            DescentSimulation.FoundryLevers legacy = DescentSimulation.LegacyLevers(nix);
            Assert.That(legacy.RiftbladeOnRoster, Is.True);
            Assert.That(Ids(DescentSimulation.CatalogueFor(Sword, legacy)), Is.EqualTo(new[] { Sword, Staff, Daggers }),
                "The open catalogue reads no signature: every hero weapon for every hero.");
            DescentSimulation.FoundryLevers research = nix.Copy("research");
            research.RosterSignatureIds = new string[0];
            Assert.That(DescentSimulation.RosterSignaturesFor(research), Is.Empty, "The research's own signatures where it names them.");
        }

        // The Riftblade's runs start with its Daggers and play the same climb with the lever or without it (its catalogue is
        // the same); with the lever the Vanguard and Ilya are never offered the Daggers, and never hold them.
        [Test]
        public void TheRiftbladesRunsStartWithItsDaggersAndOnTheRosterNoOtherHeroMeetsThem()
        {
            DescentSimulation.FoundryLevers off = FoundryBatch.Shipped().Copy("shipped, logged");
            off.LogsPicks = true;
            DescentSimulation.FoundryLevers on = off.Copy("nix.txt, logged");
            on.RiftbladeOnRoster = true;
            for (int seed = 1; seed <= 3; seed++)
            {
                DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(DescentSimulation.Riftblade(), seed, off);
                DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(DescentSimulation.Riftblade(), seed, on);
                string where = $"Nix seed {seed}";
                Assert.That(b.WeaponWork[0].Id, Is.EqualTo(Daggers), where + ": slot 0, its own Daggers");
                Assert.That(b.WeaponWork[0].HeldFrom, Is.LessThanOrEqualTo(1f / 60f), where + ": from the run's first frame");
                Assert.That((b.Outcome, b.Cleared, b.FloorSeconds, b.HeroHealth, b.Kills.Count),
                    Is.EqualTo((a.Outcome, a.Cleared, a.FloorSeconds, a.HeroHealth, a.Kills.Count)), where);
                Assert.That(b.Picks, Is.EqualTo(a.Picks), where + ": every card taken");
                Assert.That(b.WeaponWork.Select(w => (w.Id, w.Dealt)), Is.EqualTo(a.WeaponWork.Select(w => (w.Id, w.Dealt))), where);
                Assert.That(b.WeaponWork.Any(w => w.Id == Sword || w.Id == Staff), Is.False, where + ": never another hero's own");
            }
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            {
                int offers = 0;
                for (int seed = 1; seed <= 4; seed++)
                {
                    DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seed, on);
                    string where = $"{hero.Name} seed {seed}";
                    Assert.That(run.WeaponWork.Any(w => w.Id == Daggers), Is.False, where + ": holds the Riftblade's Daggers");
                    foreach (DescentSimulation.FoundryPick pick in run.PickLog)
                    {
                        offers++;
                        foreach (UpgradeOption card in pick.Offer.Choices)
                            Assert.That(card.Id, Is.Not.EqualTo(Daggers), where + ": offered the Riftblade's Daggers");
                    }
                }
                Assert.That(offers, Is.GreaterThan(0), hero.Name + ": offers were read");
            }
        }

        [Test]
        public void TheSimulationsRosterCatalogueIsTheRulesForEachHero()
        {
            Assert.That(DescentSimulation.RosterSignatures, Is.EqualTo(new[] { Sword, Staff }));
            Assert.That(Ids(DescentSimulation.RosterCatalogue(Sword)),
                Is.EqualTo(new[] { Sword, Daggers, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId }),
                "The Vanguard.");
            Assert.That(Ids(DescentSimulation.RosterCatalogue(Staff)),
                Is.EqualTo(new[] { Staff, Daggers, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId }),
                "Ilya.");
            Assert.That(Ids(DescentSimulation.RosterCatalogue(Daggers)),
                Is.EqualTo(new[] { Daggers, WeaponRoster.MagmaMortarId, WeaponRoster.ForgeBowId, WeaponRoster.CinderSawId }),
                "The simulated Riftblade: the Daggers its own, and no other hero's.");
            Assert.That(Ids(DescentSimulation.CatalogueFor(Sword, new DescentSimulation.FoundryLevers())),
                Is.EqualTo(Ids(DescentSimulation.RosterCatalogue(Sword))), "Shipped since the switch: the roster.");
            Assert.That(Ids(DescentSimulation.CatalogueFor(Staff, new DescentSimulation.FoundryLevers())),
                Is.EqualTo(Ids(DescentSimulation.RosterCatalogue(Staff))));
            DescentSimulation.FoundryLevers legacy = DescentSimulation.LegacyLevers(new DescentSimulation.FoundryLevers());
            Assert.That(Ids(DescentSimulation.CatalogueFor(Sword, legacy)), Is.EqualTo(new[] { Sword, Staff, Daggers }),
                "Legacy, the open catalogue before the switch, for every hero.");
            Assert.That(Ids(DescentSimulation.CatalogueFor(Staff, legacy)), Is.EqualTo(new[] { Sword, Staff, Daggers }));
        }

        // The switch (docs/63 section 15): the simulation's shipped levers play the roster with the crowd-weapon guarantee,
        // as the scene does with no development file (WeaponRosterFlowTests) - the default batch, the cohorts' levers and
        // every research's `shipped` alike. LegacyLevers turns both off, the scene's development/weapon-roster.txt "off" and
        // the research's `legacy`; RosterLevers turns the roster back on and leaves the guarantee as it finds it.
        [Test]
        public void TheShippedLeversPlayTheRosterWithItsGuaranteeAndLegacyIsTheOpenCatalogue()
        {
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That((shipped.WeaponRoster, shipped.CrowdWeaponGuarantee), Is.EqualTo((true, true)));
            Assert.That((shipped.RosterPool, shipped.RosterSignatureIds), Is.EqualTo(((DescentSimulation.HeroWeapon[])null, (string[])null)),
                "The roster's own pool and signatures.");
            foreach (DescentSimulation.FoundryLevers levers in new[]
                     {
                         FoundryBatch.Shipped(), FoundryCohorts.Levers(AutopilotCohort.Clumsy, DescentSimulation.FinaleFloor),
                         shipped.Copy("a copy")
                     })
                Assert.That((levers.WeaponRoster, levers.CrowdWeaponGuarantee), Is.EqualTo((true, true)), levers.Name);
            DescentSimulation.FoundryLevers legacy = DescentSimulation.LegacyLevers(shipped);
            Assert.That((legacy.WeaponRoster, legacy.CrowdWeaponGuarantee, legacy.Name), Is.EqualTo((false, false, "legacy")));
            // ...with the gates the open catalogue was measured with (docs/63 section 18.6, GatesBeforeC4): the Forge Warden
            // at 8.5 and the Glass Regent at 7, each with its own blow and weapon.
            Assert.That((legacy.WardenHealthShare, legacy.WardenBlowScale, legacy.WardenWeaponScale), Is.EqualTo((WardenRule.GateHealthShare, 1f, 1f)));
            Assert.That((legacy.RegentHealthShare, legacy.RegentBlowScale, legacy.RegentWeaponScale), Is.EqualTo((7f, 1f, 1f)));
            Assert.That((shipped.WeaponRoster, shipped.CrowdWeaponGuarantee), Is.EqualTo((true, true)), "A copy, the shipped levers untouched.");
            Assert.That((shipped.WardenHealthShare, shipped.RegentHealthShare), Is.EqualTo((DescentSimulation.FloorOneGateShare, 0f)), "floor 1's own, floor 2 its own");
            DescentSimulation.FoundryLevers back = DescentSimulation.RosterLevers(legacy);
            Assert.That((back.WeaponRoster, back.CrowdWeaponGuarantee), Is.EqualTo((true, false)), "Phase 1's roster: no guarantee.");
        }

        // docs/63 section 14's confirmation read `p3-saw8` on 14801-18000 - the roster, the guarantee and a pool given as
        // levers, the Mortar at 2.5 every 1.8 s and the Saw striking 8 every 0.2 s within 2.0 (DescentSimulation.SawCandidate,
        // the research's own body) - and the shipped levers play the very same climb, run for run, on seeds of that block:
        // every floor's outcome, length, health and kills, and each weapon's work. So the switch ships what was confirmed.
        // A sample of the block, both heroes, the careful and clumsy cohorts with typical hands as the read played them, the
        // whole climb through GloamChain; the whole block is read by WeaponRosterResearch (docs/63 section 15). Both sides
        // play the shipped gates (docs/82's; docs/63's C4 and C5a before them): this holds the roster's own part.
        [Test]
        public void TheShippedLeversPlayTheConfirmedP3Saw8RunForRun()
        {
            PilotRealism typical = PilotRealism.Named("typical");
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            {
                DescentSimulation.FoundryLevers shipped = FoundryCohorts.Levers(cohort, DescentSimulation.FinaleFloor, typical);
                DescentSimulation.FoundryLevers candidate = shipped.Copy("p3-saw8");
                DescentSimulation.SawCandidate(candidate, 8f);
                Assert.That(candidate.RosterPool, Is.Not.Null, "The candidate's pool is given as levers, not the shipped one.");
                Assert.That(Ids(candidate.RosterPool), Is.EqualTo(Ids(DescentSimulation.RosterWeapons())));
                foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
                foreach (int seed in new[] { 14801, 16613 })
                {
                    DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(hero, seed, shipped, DescentSimulation.GloamChain(shipped));
                    DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(hero, seed, candidate, DescentSimulation.GloamChain(candidate));
                    int floors = 0;
                    for (int floor = 1; a != null; floor++, a = a.NextFloor, b = b.NextFloor)
                    {
                        string where = $"{cohort.Name} {hero.Name} seed {seed} floor {floor}";
                        Assert.That(b, Is.Not.Null, where);
                        Assert.That((b.Outcome, b.Cleared, b.FloorSeconds, b.HeroHealth, b.Kills.Count),
                            Is.EqualTo((a.Outcome, a.Cleared, a.FloorSeconds, a.HeroHealth, a.Kills.Count)), where);
                        Assert.That(b.Picks, Is.EqualTo(a.Picks), where + ": every card taken");
                        Assert.That(b.WeaponWork.Select(w => (w.Id, w.Dealt)), Is.EqualTo(a.WeaponWork.Select(w => (w.Id, w.Dealt))), where);
                        floors++;
                    }
                    Assert.That(b, Is.Null, $"{cohort.Name} {hero.Name} seed {seed}: the same floors");
                    Assert.That(floors, Is.GreaterThan(0));
                }
            }
        }

        // docs/63 section 18.6: the roster ships with its companions, confirmed one on top of the other - C4 (section 17.8,
        // 19201-22400: floor 1's Forge Warden at share 10, its slam and its hammer x 8.5 / 10) and C5a (section 18,
        // 25601-28800: floor 2's Glass Regent at share 11, its lane and its rod x 7 / 11). WeaponRosterResearch read C5a as
        // `c4~f2=11:blow:weapon`: the roster with the gates before them (GatesBeforeC4), then each boss's share and its scales
        // by the measured share over the new one, as its parse divides them. They were the shipped gates until docs/82's softer
        // ones; the game before those (GatesBeforeSoftBosses, the whole climb's `gates-before`) carries those floats bit for
        // bit and plays the very same climb, run for run, on seeds of the C5a block: both heroes, the careful and clumsy
        // cohorts with typical hands, the whole climb through GloamChain.
        [Test]
        public void TheGatesBeforePlayTheConfirmedC4AndC5aRunForRun()
        {
            float wardenShare = 10f, regentShare = 11f;
            float wardenScale = WardenRule.GateHealthShare / wardenShare;
            float regentScale = DescentSimulation.FloorTwoRegentShare / regentShare;
            int Bits(float value) => BitConverter.SingleToInt32Bits(value);
            PilotRealism typical = PilotRealism.Named("typical");
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            {
                DescentSimulation.FoundryLevers shipped = FoundryCohorts.Levers(cohort, DescentSimulation.FinaleFloor, typical);
                Assert.That((shipped.RegentHealthShare, shipped.RegentBlowScale, shipped.RegentWeaponScale), Is.EqualTo((0f, 0f, 0f)),
                    "The shipped levers leave floor 2 its own.");
                DescentSimulation.FoundryLevers candidate = DescentSimulation.GatesBeforeC4(shipped.Copy("c4~f2=11:blow:weapon"));
                DescentSimulation.FoundryLevers before = DescentSimulation.GatesBeforeSoftBosses(shipped.Copy("gates-before"));
                candidate.WardenHealthShare = wardenShare;
                candidate.WardenBlowScale = wardenScale;
                candidate.WardenWeaponScale = wardenScale;
                candidate.RegentHealthShare = regentShare;
                candidate.RegentBlowScale = regentScale;
                candidate.RegentWeaponScale = regentScale;
                Assert.That((Bits(before.WardenHealthShare), Bits(before.WardenBlowScale), Bits(before.WardenWeaponScale)),
                    Is.EqualTo((Bits(wardenShare), Bits(wardenScale), Bits(wardenScale))), "C4's floats.");
                DescentSimulation.FoundryFloor two = DescentSimulation.GloamChain(before).Next, read = DescentSimulation.GloamChain(candidate).Next;
                Assert.That((Bits(two.GateHealthShare), Bits(two.GateBlowScale), Bits(two.GateWeaponScale)),
                    Is.EqualTo((Bits(read.GateHealthShare), Bits(read.GateBlowScale), Bits(read.GateWeaponScale))), "C5a's floats.");
                foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
                foreach (int seed in new[] { 25601, 27207 })
                {
                    DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(hero, seed, before, DescentSimulation.GloamChain(before));
                    DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(hero, seed, candidate, DescentSimulation.GloamChain(candidate));
                    int floors = 0;
                    for (int floor = 1; a != null; floor++, a = a.NextFloor, b = b.NextFloor)
                    {
                        string where = $"{cohort.Name} {hero.Name} seed {seed} floor {floor}";
                        Assert.That(b, Is.Not.Null, where);
                        Assert.That((b.Outcome, b.Cleared, b.FloorSeconds, b.HeroHealth, b.Kills.Count, b.WardenSeconds, b.TakenFromSlams, b.TakenFromWarden),
                            Is.EqualTo((a.Outcome, a.Cleared, a.FloorSeconds, a.HeroHealth, a.Kills.Count, a.WardenSeconds, a.TakenFromSlams, a.TakenFromWarden)), where);
                        Assert.That(b.Picks, Is.EqualTo(a.Picks), where + ": every card taken");
                        Assert.That(b.WeaponWork.Select(w => (w.Id, w.Dealt)), Is.EqualTo(a.WeaponWork.Select(w => (w.Id, w.Dealt))), where);
                        floors++;
                    }
                    Assert.That(b, Is.Null, $"{cohort.Name} {hero.Name} seed {seed}: the same floors");
                    Assert.That(floors, Is.GreaterThan(0));
                }
            }
        }

        // docs/63 section 16's evolutions for the shared weapons, research only (FoundryLevers.RosterEvolutions): off on the
        // shipped levers, so no catalogue's Mortar, Bow or Saw carries one and every run is what it was; on, each takes an
        // existing behavioural stat with its tome - the Mortar Reach's kill burst, the Bow Precision's splinter, the Saw
        // Tempo's kill burst - at the shipped evolutions' tiers, and the Sword, the Staff and the Daggers keep their own.
        [Test]
        public void TheSharedWeaponsEvolutionsAreResearchOnlyAndEachTakesAnExistingBehaviourWithItsTome()
        {
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(shipped.RosterEvolutions, Is.False, "Off as shipped: the scene has none.");
            foreach (string own in new[] { Sword, Staff })
            foreach (DescentSimulation.HeroWeapon weapon in DescentSimulation.CatalogueFor(own, shipped))
                if (weapon.Id == WeaponRoster.MagmaMortarId || weapon.Id == WeaponRoster.ForgeBowId || weapon.Id == WeaponRoster.CinderSawId)
                    Assert.That((weapon.Evolution, weapon.EvolvesWithTome), Is.EqualTo(((UpgradeOption)null, (string)null)), weapon.Id);

            DescentSimulation.FoundryLevers on = shipped.Copy("evolutions");
            on.RosterEvolutions = true;
            var expected = new Dictionary<string, (string Id, UpgradeStat Stat, string Tome)>
            {
                [WeaponRoster.MagmaMortarId] = ("evolution_magma_mortar", UpgradeStat.KillBurst, "tome_reach"),
                [WeaponRoster.ForgeBowId] = ("evolution_forge_bow", UpgradeStat.CritSplash, "tome_precision"),
                [WeaponRoster.CinderSawId] = ("evolution_cinder_saw", UpgradeStat.KillBurst, "tome_tempo"),
                [Sword] = (DescentSimulation.SwordEvolution().Id, UpgradeStat.PulseDamage, "tome_force"),
                [Staff] = (DescentSimulation.StaffEvolution().Id, UpgradeStat.KillBurst, "tome_reach"),
                [Daggers] = (DescentSimulation.DaggersEvolution().Id, UpgradeStat.CritSplash, "tome_precision")
            };
            foreach (string own in new[] { Sword, Staff })
            {
                DescentSimulation.HeroWeapon[] catalogue = DescentSimulation.CatalogueFor(own, on);
                Assert.That(Ids(catalogue), Is.EqualTo(Ids(DescentSimulation.CatalogueFor(own, shipped))), "The same weapons, in the same order.");
                foreach (DescentSimulation.HeroWeapon weapon in catalogue)
                {
                    (string id, UpgradeStat stat, string tome) = expected[weapon.Id];
                    Assert.That((weapon.Evolution.Id, weapon.Evolution.Stat, weapon.EvolvesWithTome), Is.EqualTo((id, stat, tome)), weapon.Id);
                    Assert.That(weapon.Evolution.MaxStacks, Is.EqualTo(1), weapon.Id);
                    Assert.That(DescentSimulation.Tomes().Any(t => t.Id == tome), weapon.Id + ": its tome is offered");
                    float[] tiers = new[] { UpgradeRarity.Common, UpgradeRarity.Rare, UpgradeRarity.Epic, UpgradeRarity.Gold }
                        .Select(r => weapon.Evolution.ModifierFor(r).Amount).ToArray();
                    float[] shippedTiers = weapon.Id == Sword ? new[] { .4f, .65f, 1f, 1.33f } : new[] { .4f, .6f, 1f, 1.33f };
                    Assert.That(tiers, Is.EqualTo(shippedTiers), weapon.Id + ": the tiers of the shipped evolution of its stat");
                }
            }
            Assert.That(DescentSimulation.MagmaMortar().Evolution, Is.Null, "The pool itself is untouched: the lever hands copies.");
            Assert.That(shipped.RosterEvolutions, Is.False, "A copy, the shipped levers untouched.");
        }

        // The evolutions in the foundry simulation's own strike: with the lever on, the careful Vanguard's floor 1 evolves the
        // Mortar (seed 1), the Saw (seed 2) and the Bow (seed 29), each by its tome, and each one's procs - the kill bursts,
        // the splinter - land; with the lever off the same seeds evolve none of the three. Seeds from docs/63 section 16's
        // exploration read (1-200, the gate's frame-perfect careful pilot).
        [Test]
        public void UnderTheLeverEachSharedWeaponEvolvesInTheFoundryAndItsProcsLand()
        {
            DescentSimulation.FoundryLevers off = FoundryBatch.Shipped();
            DescentSimulation.FoundryLevers on = off.Copy("evolutions");
            on.RosterEvolutions = true;
            foreach ((int seed, string weapon) in new[] { (1, WeaponRoster.MagmaMortarId), (2, WeaponRoster.CinderSawId), (29, WeaponRoster.ForgeBowId) })
            {
                DescentSimulation.FoundryResult evolved = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, on);
                DescentSimulation.FoundryWeaponWork work = evolved.WeaponWork.FirstOrDefault(w => w.Id == weapon);
                Assert.That(work, Is.Not.Null, $"seed {seed}: {weapon} held");
                Assert.That(work.EvolvedAt, Is.GreaterThanOrEqualTo(0f), $"seed {seed}: {weapon} evolved on floor 1");
                Assert.That(work.DealtByProcs, Is.GreaterThan(0f), $"seed {seed}: {weapon}'s procs landed");
                Assert.That(evolved.Evolutions, Is.GreaterThanOrEqualTo(1), $"seed {seed}: an evolution taken");
                Assert.That(evolved.Difficulty, Is.GreaterThan(1f), $"seed {seed}: and its cost paid, a harder world");
                DescentSimulation.FoundryResult plain = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, off);
                Assert.That(plain.WeaponWork.Where(w => w.Id == WeaponRoster.MagmaMortarId || w.Id == WeaponRoster.ForgeBowId ||
                                                        w.Id == WeaponRoster.CinderSawId).All(w => w.EvolvedAt < 0f),
                    $"seed {seed}: off, no shared weapon evolves");
            }
        }

        private static string[] Ids(DescentSimulation.HeroWeapon[] weapons) => weapons.Select(w => w.Id).ToArray();

        // The roster played, as it ships: each hero's offers over a floor never show the other hero's own weapon, never more
        // than three weapons are held, and with three held no new weapon is offered - the full-slot rule on a catalogue where
        // a fourth exists.
        [Test]
        public void UnderTheRosterNoHeroMeetsAnothersOwnWeaponAndThreeSlotsCloseTheNewWeapons()
        {
            var foundry = new[] { (DescentSimulation.Vanguard(), Staff), (DescentSimulation.CinderArcanist(), Sword) };
            foreach ((DescentSimulation.FoundryHero hero, string other) in foundry)
            {
                int fullOffers = 0;
                var held = new HashSet<string>();
                for (int seed = 1; seed <= 6; seed++)
                {
                    DescentSimulation.FoundryLevers levers = new DescentSimulation.FoundryLevers().Copy("shipped, logged");
                    Assert.That(levers.WeaponRoster, Is.True);
                    levers.LogsPicks = true;
                    DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seed, levers);
                    string where = $"{hero.Name} seed {seed}";
                    Assert.That(run.WeaponWork.Count, Is.InRange(1, WeaponLoadout.MaxSlots), where);
                    Assert.That(run.WeaponWork.Any(w => w.Id == other), Is.False, $"{where}: holds the other hero's own weapon");
                    foreach (DescentSimulation.FoundryWeaponWork work in run.WeaponWork)
                        held.Add(work.Id);
                    foreach (DescentSimulation.FoundryPick pick in run.PickLog)
                    {
                        foreach (UpgradeOption card in pick.Offer.Choices)
                        {
                            Assert.That(card.Id, Is.Not.EqualTo(other), $"{where}: offered the other hero's own weapon");
                            if (pick.WeaponsHeld == WeaponLoadout.MaxSlots)
                                Assert.That(card.Category, Is.Not.EqualTo(OfferCategory.NewWeapon), $"{where}: a fourth weapon");
                        }
                        if (pick.WeaponsHeld == WeaponLoadout.MaxSlots)
                            fullOffers++;
                    }
                }
                Assert.That(fullOffers, Is.GreaterThan(0), $"{hero.Name}: the slots filled and the offers went on");
                Assert.That(held.Count, Is.GreaterThan(WeaponLoadout.MaxSlots),
                    $"{hero.Name}: over six runs more than three weapons were held - the roster is a choice");
            }
        }

        // ---- The new weapons' math, through the weapon code every weapon uses ----

        private static WeaponRuntime Runtime(DescentSimulation.HeroWeapon weapon) => weapon.CreateCard().CreateRuntime();

        [Test]
        public void TheMortarsBlastLandsInFullOnEveryEnemyWithinItsRadiusOfTheTarget()
        {
            WeaponRuntime mortar = Runtime(DescentSimulation.MagmaMortar());
            Assert.That((mortar.Damage, mortar.Interval, mortar.Range, mortar.SplashRadius), Is.EqualTo((34f, 1.8f, 4f, 2.5f)));
            var target = new HealthState(500f);
            var near = new HealthState(500f);
            var nearer = new HealthState(500f);
            var hero = new HealthState(100f);
            Assert.That(mortar.TryAttack(target, hero, new IDamageable[] { nearer, near }), Is.True);
            Assert.That(target.Current, Is.EqualTo(466f));
            Assert.That((nearer.Current, near.Current), Is.EqualTo((466f, 466f)), "Fraction 1: the whole blast on each.");
            Assert.That(mortar.TryAttack(target, hero), Is.False, "Its cadence: 1.8 s.");
            mortar.Tick(1.7f);
            Assert.That(mortar.IsReady, Is.False);
            mortar.Tick(.2f);
            Assert.That(mortar.IsReady, Is.True);

            // Its area line (+15 %) and the Reach tome (+8 %) add in one bucket on the radius: 2.5 x 1.23.
            mortar.AddModifier(UpgradeStat.Area, DescentSimulation.MagmaMortarLines()[1].ModifierFor(UpgradeRarity.Common));
            mortar.AddModifier(UpgradeStat.Area, DescentSimulation.Reach().ModifierFor(UpgradeRarity.Common));
            Assert.That(mortar.SplashRadius, Is.EqualTo(2.5f * 1.23f).Within(1e-5f));
            // Its damage line is Flat, before Force's percent (docs/42): (34 + 6) x 1.08.
            mortar.AddModifier(UpgradeStat.Damage, DescentSimulation.MagmaMortarLines()[0].ModifierFor(UpgradeRarity.Common));
            mortar.AddModifier(UpgradeStat.Damage, DescentSimulation.Force().ModifierFor(UpgradeRarity.Common));
            Assert.That(mortar.Damage, Is.EqualTo(40f * 1.08f).Within(1e-4f));
        }

        [Test]
        public void TheBowCritsEveryFourthShotAndReachesFurthest()
        {
            WeaponRuntime bow = Runtime(DescentSimulation.ForgeBow());
            Assert.That((bow.Damage, bow.Interval, bow.Range), Is.EqualTo((25f, 1.2f, 5f)));
            foreach (DescentSimulation.HeroWeapon other in DescentSimulation.RosterWeapons())
                if (other.Id != WeaponRoster.ForgeBowId)
                    Assert.That(bow.Range, Is.GreaterThan(other.Range), other.Id);
            var target = new HealthState(10000f);
            var bystander = new HealthState(10000f);
            var landed = new List<float>();
            for (int shot = 1; shot <= 8; shot++)
            {
                float before = target.Current;
                Assert.That(bow.TryAttack(target, null, new IDamageable[] { bystander }), Is.True, $"shot {shot}");
                landed.Add(before - target.Current);
                bow.Tick(bow.Interval);
            }
            Assert.That(landed, Is.EqualTo(new[] { 25f, 25f, 25f, 50f, 25f, 25f, 25f, 50f }), "A crit on every fourth, x2.");
            Assert.That(bystander.Current, Is.EqualTo(10000f), "A direct hit: nothing beside its target.");

            // Its crit line rolls between the rhythm's crits (the run's seed and the shot's number, as every weapon's).
            bow.AddModifier(UpgradeStat.CritChance, new StatModifier(ModifierOperation.Flat, 1f));
            float hp = target.Current;
            bow.TryAttack(target);
            Assert.That(hp - target.Current, Is.EqualTo(50f), "A sure roll doubles the shot.");
            // Its reach line lengthens its reach, flat.
            bow.AddModifier(UpgradeStat.Range, DescentSimulation.ForgeBowLines()[2].ModifierFor(UpgradeRarity.Common));
            Assert.That(bow.Range, Is.EqualTo(5.5f).Within(1e-5f));
        }

        // ---- Phase 2 (docs/63 section 13): the Cinder Saw and the crowd-weapon guarantee ----

        // The Saw is an aura: every enemy within its circle round the hero takes the full 8 once a strike, wherever it stands
        // about the hero - beside or behind it as much as the nearest - and nothing outside the circle does. The circle is
        // also its reach: with nothing inside it, it does not strike, whatever its Range; Area widens both together. The
        // simulation's legacy strike (StrikeInSlotOrder) gathers the circle round the hero as AttackController does.
        [Test]
        public void TheCinderSawStrikesEveryEnemyRoundTheHeroAndNothingBeyondItsCircle()
        {
            WeaponRuntime saw = Runtime(DescentSimulation.CinderSaw());
            Assert.That((saw.Damage, saw.Interval, saw.Range, saw.SplashRadius, saw.TargetReach), Is.EqualTo((8f, .2f, 2f, 2f, 2f)));
            Assert.That((saw.Pattern.Behavior, saw.Pattern.SplashFraction), Is.EqualTo((WeaponBehavior.Aura, 1f)));
            Assert.That(saw.Pattern.StrikesRoundWielder && saw.Pattern.HoldsACrowd, Is.True);
            var loadout = new WeaponLoadout(0);
            loadout.TryAdd(WeaponRoster.CinderSawId, saw);
            // In front 1.5 out (the nearest: the strike's target), 1.9 to the left (2.42 from the target: beyond a 2-unit
            // splash round it, inside the circle round the hero), 1.70 out on the right, and 2.3 out: outside the circle.
            var front = new HealthState(8f);
            var left = new HealthState(8f);
            var right = new HealthState(8f);
            var beyond = new HealthState(100f);
            var enemies = new[] { front, left, right, beyond };
            var motion = new PackMotion(DescentSimulation.BodySpacing, PackLayout.HalfWidth);
            motion.Add(front, 0f, 1.5f, 0f, 1f);
            motion.Add(left, -1.9f, 0f, 0f, 1f);
            motion.Add(right, 1.2f, 1.2f, 0f, 1f);
            motion.Add(beyond, 2.3f, 0f, 0f, 1f);
            Assert.That(DescentSimulation.StrikeInSlotOrder(loadout, motion, enemies, 0f, 0f), Is.EqualTo(1));
            Assert.That(enemies.Select(e => e.Current).ToArray(), Is.EqualTo(new[] { 0f, 0f, 0f, 100f }),
                "The full 8 on each of the three inside the circle, once; nothing on the one outside.");
            Assert.That(saw.IsReady, Is.False);
            saw.Tick(.2f);
            Assert.That(saw.IsReady, Is.True, "Its cadence: 0.2 s.");
            Assert.That(DescentSimulation.StrikeInSlotOrder(loadout, motion, enemies, 0f, 0f), Is.Zero,
                "Nothing inside the circle: no strike, though the one outside stands 2.3 away.");

            // Its area line (+10 %) and the Reach tome (+8 %): 2 x 1.18 = 2.36 - the circle and its reach together.
            saw.AddModifier(UpgradeStat.Area, DescentSimulation.CinderSawLines()[1].ModifierFor(UpgradeRarity.Common));
            saw.AddModifier(UpgradeStat.Area, DescentSimulation.Reach().ModifierFor(UpgradeRarity.Common));
            Assert.That(saw.TargetReach, Is.EqualTo(2f * 1.18f).Within(1e-5f));
            Assert.That(saw.Range, Is.EqualTo(2f), "Its Range is not what it acquires within.");
            Assert.That(DescentSimulation.StrikeInSlotOrder(loadout, motion, enemies, 0f, 0f), Is.EqualTo(1));
            Assert.That(beyond.Current, Is.EqualTo(92f));
            // Its damage line is Flat, before Force's percent (docs/42): (8 + 0.8) x 1.08.
            saw.AddModifier(UpgradeStat.Damage, DescentSimulation.CinderSawLines()[0].ModifierFor(UpgradeRarity.Common));
            saw.AddModifier(UpgradeStat.Damage, DescentSimulation.Force().ModifierFor(UpgradeRarity.Common));
            Assert.That(saw.Damage, Is.EqualTo(8.8f * 1.08f).Within(1e-4f));
        }

        // Every other weapon acquires within its Range exactly, as before the aura existed: TargetReach is Range for them,
        // and the Area that widens their circles never moves their reach.
        [Test]
        public void EveryWeaponButAnAuraAcquiresWithinItsRange()
        {
            foreach (DescentSimulation.HeroWeapon weapon in DescentSimulation.RosterWeapons())
            {
                WeaponRuntime runtime = Runtime(weapon);
                runtime.AddModifier(UpgradeStat.Area, DescentSimulation.Reach().ModifierFor(UpgradeRarity.Common));
                if (weapon.Id == WeaponRoster.CinderSawId)
                    Assert.That(runtime.TargetReach, Is.EqualTo(runtime.SplashRadius), weapon.Id);
                else
                    Assert.That(runtime.TargetReach, Is.EqualTo(runtime.Range), weapon.Id);
                Assert.That(runtime.Pattern.HoldsACrowd,
                    Is.EqualTo(weapon.Id == Staff || weapon.Id == WeaponRoster.MagmaMortarId || weapon.Id == WeaponRoster.CinderSawId),
                    $"{weapon.Id}: the Staff, the Mortar and the Saw hold a crowd; the Sword cleaves one neighbour");
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => new AttackPattern(WeaponBehavior.Aura, 0f, 1f), "An aura needs its circle.");
            Assert.Throws<ArgumentOutOfRangeException>(() => new AttackPattern(WeaponBehavior.Aura, 2f, 0f), "And a share in (0, 1].");
        }

        // The Saw in the foundry simulation's own strike (FoundryRun.HeroAttacks, AttackController's mirror): taken up from
        // an offer under the roster, it deals damage and fells enemies over a floor. The guarantee hands it to the Vanguard
        // first, the only crowd weapon its catalogue holds here.
        [Test]
        public void TheSawFightsInTheFoundrySimulation()
        {
            DescentSimulation.FoundryLevers levers = DescentSimulation.RosterLevers(new DescentSimulation.FoundryLevers());
            levers.RosterPool = new[] { DescentSimulation.Sword(), DescentSimulation.Daggers(), DescentSimulation.ForgeBow(), DescentSimulation.CinderSaw() };
            levers.CrowdWeaponGuarantee = true;
            int fought = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers);
                DescentSimulation.FoundryWeaponWork saw = run.WeaponWork.FirstOrDefault(w => w.Id == WeaponRoster.CinderSawId);
                if (run.WeaponWork.Count < 2)
                    continue;
                Assert.That(run.WeaponWork[1].Id, Is.EqualTo(WeaponRoster.CinderSawId), $"seed {seed}: the first weapon taken");
                Assert.That(saw.Dealt, Is.GreaterThan(0f), $"seed {seed}");
                Assert.That(run.Kills.Count(k => k.By == WeaponRoster.CinderSawId), Is.GreaterThan(0), $"seed {seed}");
                fought++;
            }
            Assert.That(fought, Is.GreaterThan(0), "The Saw was taken up and fought in at least one run.");
        }

        // docs/63 section 13's C1, UpgradeService's crowd-weapon guarantee: while the hero holds no crowd weapon (an Area or an
        // Aura) and a slot is free, every new-weapon card it is shown is a crowd weapon; once it holds one, every weapon is
        // offered again. Off, the offers are what they always were; a hero that starts with a crowd weapon (Ilya's Staff),
        // and a catalogue with no crowd weapon to give, draw exactly what they draw with it off.
        [Test]
        public void TheGuaranteeShowsOnlyCrowdWeaponsUntilOneIsHeld()
        {
            WeaponCard[] cards = Cards(DescentSimulation.RosterCatalogue(Sword));
            int narrowed = 0, openedAgain = 0, offOther = 0;
            for (int seed = 0; seed < 30; seed++)
            {
                foreach (bool on in new[] { true, false })
                {
                    UpgradeService service = Guarded(seed, cards, on, out WeaponLoadout loadout, out RunState run);
                    Assert.That(service.GuaranteesCrowdWeapon, Is.EqualTo(on));
                    for (int round = 0; round < 40; round++)
                    {
                        run.GrantBonusUpgrade();
                        while (service.CurrentOffer != null)
                        {
                            UpgradeOffer offer = service.CurrentOffer;
                            bool crowdHeld = Enumerable.Range(0, loadout.Count).Any(i => loadout.At(i).Runtime.Pattern.HoldsACrowd);
                            foreach (UpgradeOption card in offer.Choices.Where(c => c.Category == OfferCategory.NewWeapon))
                            {
                                bool crowd = card.Id == WeaponRoster.MagmaMortarId || card.Id == WeaponRoster.CinderSawId;
                                if (on && !crowdHeld)
                                {
                                    Assert.That(crowd, Is.True, $"seed {seed}, offer {offer.Index}: {card.Id} before a crowd weapon is held");
                                    narrowed++;
                                }
                                else if (on && !crowd)
                                    openedAgain++;
                                else if (!on && !crowdHeld && !crowd)
                                    offOther++;
                            }
                            // The hero takes a new weapon when one is shown, else the first card.
                            int slot = 0;
                            for (int i = 0; i < offer.Choices.Count; i++)
                                if (offer.Choices[i].Category == OfferCategory.NewWeapon)
                                    slot = i;
                            Assert.That(service.TrySelect(offer, slot), Is.True);
                        }
                    }
                }
            }
            Assert.That(narrowed, Is.GreaterThan(0), "The guarantee was met.");
            Assert.That(openedAgain, Is.GreaterThan(0), "With a crowd weapon held, the Daggers and the Bow came back.");
            Assert.That(offOther, Is.GreaterThan(0), "Off, a hero with no crowd weapon is shown the others too.");
        }

        [Test]
        public void TheGuaranteeChangesNothingForAHeroWithACrowdWeaponOrACatalogueWithoutOne()
        {
            WeaponCard[] ilyas = Cards(DescentSimulation.RosterCatalogue(Staff));
            WeaponCard[] noCrowd = Cards(new[] { DescentSimulation.Sword(), DescentSimulation.Daggers(), DescentSimulation.ForgeBow() });
            foreach (WeaponCard[] cards in new[] { ilyas, noCrowd })
                for (int seed = 0; seed < 10; seed++)
                {
                    var shown = new List<string>[2];
                    for (int pass = 0; pass < 2; pass++)
                    {
                        shown[pass] = new List<string>();
                        UpgradeService service = Guarded(seed, cards, pass == 0, out WeaponLoadout _, out RunState run);
                        for (int round = 0; round < 30; round++)
                        {
                            run.GrantBonusUpgrade();
                            while (service.CurrentOffer != null)
                            {
                                UpgradeOffer offer = service.CurrentOffer;
                                shown[pass].Add(string.Join(",", offer.Choices.Select(c => c.Id)));
                                Assert.That(service.TrySelect(offer, offer.Choices.Count - 1), Is.True);
                            }
                        }
                    }
                    Assert.That(shown[0], Is.EqualTo(shown[1]), $"{cards[0].Id}, seed {seed}: the same offers, card for card");
                }
            Assert.Throws<ArgumentException>(() => new UpgradeService(new RunState(10, .5f, 2, 1), new WeaponRuntime(10f, 1f, 2f),
                DescentSimulation.Pool(), 3, guaranteesCrowdWeapon: true), "A category-mode rule.");
        }

        private static WeaponCard[] Cards(DescentSimulation.HeroWeapon[] weapons) => weapons.Select(w => w.CreateCard()).ToArray();

        // A category-mode service whose loadout starts with the catalogue's first weapon (the hero's own).
        private static UpgradeService Guarded(int seed, WeaponCard[] cards, bool guarantee, out WeaponLoadout loadout, out RunState run)
        {
            run = new RunState(10, 0.5f, 2, seed);
            loadout = new WeaponLoadout(seed);
            WeaponRuntime primary = cards[0].CreateRuntime();
            loadout.TryAdd(cards[0].Id, primary);
            return new UpgradeService(run, primary, DescentSimulation.Pool(), 3,
                new HeroStats(100f, 2.5f, HeroStamina.DefaultBar), false, loadout, cards, DescentSimulation.Tomes(), guarantee);
        }
    }
}
