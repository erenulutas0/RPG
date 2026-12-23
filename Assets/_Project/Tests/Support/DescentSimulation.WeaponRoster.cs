using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/63's weapon roster in the foundry simulation (2026-11-23): each hero's own weapon kept to that hero, and the
    // shared pool - the Daggers while the Riftblade is off the roster, the Magma Mortar, the Forge Bow and the Cinder Saw -
    // for every hero, with the crowd-weapon guarantee, as the scene plays it (CombatSetup's roster catalogue). On by default
    // since the switch (docs/63 section 15: FoundryLevers.WeaponRoster and CrowdWeaponGuarantee), exactly what the
    // confirmation read as `p3-saw8` (section 14), and shipped to players with the owner's yes on 2026-12-06; both off is
    // the open catalogue every hero drew from before - the scene's development/weapon-roster.txt "off", the research's
    // `legacy` (LegacyLevers). The Riftblade (docs/46) joins the roster behind the scene's development/nix.txt and the
    // simulation's FoundryLevers.RiftbladeOnRoster, both off: then its Daggers are a signature (RosterSignaturesFor).
    internal static partial class DescentSimulation
    {
        public const string StaffId = "weapon_staff";

        // The roster heroes' own weapons as shipped, as CombatSetup reads them from its heroes without development/nix.txt
        // (Hero_Vanguard's Sword, Hero_CinderArcanist's Staff); WeaponRosterFlowTests holds it to the scene.
        public static readonly string[] RosterSignatures = { SwordId, StaffId };

        // The heroes on the roster: the two as shipped, then the Riftblade where it joins them (docs/46: the scene's
        // development/nix.txt, CombatSetup.Heroes; the simulation's FoundryLevers.RiftbladeOnRoster), in the scene's order.
        public static FoundryHero[] RosterHeroes(bool riftblade) =>
            riftblade ? new[] { Vanguard(), CinderArcanist(), Riftblade() } : new[] { Vanguard(), CinderArcanist() };

        // The roster's signatures a run plays with (docs/63 section 3.3): its heroes' starting weapons through
        // WeaponRoster.Signatures, the scene's body - the Sword and the Staff, and the Daggers with the Riftblade on the
        // roster, so they leave the Vanguard's and Ilya's cards there and stay the Riftblade's own. The research's
        // RosterSignatureIds in their place where it names them.
        public static string[] RosterSignaturesFor(FoundryLevers levers)
        {
            if (levers.RosterSignatureIds != null)
                return levers.RosterSignatureIds;
            // docs/69's new heroes on the roster (research, FoundryLevers.NewHeroesOnRoster, off): their signatures too.
            if (!levers.RiftbladeOnRoster && levers.NewHeroesOnRoster == null)
                return RosterSignatures;
            FoundryHero[] heroes = RosterHeroes(levers.RiftbladeOnRoster, levers.NewHeroesOnRoster);
            var starting = new string[heroes.Length];
            for (int i = 0; i < starting.Length; i++)
                starting[i] = heroes[i].Weapon.Id;
            return WeaponRoster.Signatures(starting);
        }

        // Every hero weapon in the scene's order: CombatSetup._weapons (Sword, Staff, Daggers), then _rosterWeapons
        // (Magma Mortar, Forge Bow, and phase 2's Cinder Saw, docs/63 section 13).
        public static HeroWeapon[] RosterWeapons() => new[] { Sword(), Staff(), Daggers(), MagmaMortar(), ForgeBow(), CinderSaw() };

        // The weapons a run that starts with ownWeaponId draws its cards from under the roster: WeaponRoster's body over
        // RosterWeapons and RosterSignatures, in their order - the scene's CombatSetup calls the same body. The research may
        // hand another pool or other signatures (FoundryLevers.RosterPool, RosterSignatureIds); null is the roster's own.
        public static HeroWeapon[] RosterCatalogue(string ownWeaponId, HeroWeapon[] pool = null, string[] signatures = null)
        {
            HeroWeapon[] all = pool ?? RosterWeapons();
            var ids = new string[all.Length];
            for (int i = 0; i < all.Length; i++)
                ids[i] = all[i].Id;
            List<int> kept = WeaponRoster.Catalogue(ownWeaponId, ids, signatures ?? RosterSignatures);
            var catalogue = new HeroWeapon[kept.Count];
            for (int i = 0; i < catalogue.Length; i++)
                catalogue[i] = all[kept[i]];
            return catalogue;
        }

        internal sealed partial class FoundryLevers
        {
            // docs/63: a run's weapon cards come from RosterCatalogue (the hero's own weapon, then the shared pool, another
            // hero's own never) rather than WeaponCatalogue (every hero weapon for every hero, as shipped before the switch).
            // On by default since docs/63 section 15, as DevelopmentStart.WeaponRoster is in the scene.
            public bool WeaponRoster = true;
            // Research only (WeaponRosterResearch's decomposition and candidates): the weapons the roster draws from in
            // place of RosterWeapons (a pool without the new two, or with their numbers tuned), and the signatures in place
            // of RosterSignatures (none: every weapon for every hero). Null, the roster's own.
            public HeroWeapon[] RosterPool;
            public string[] RosterSignatureIds;
            // docs/46's Riftblade on the roster, as the scene's development/nix.txt puts it there (off, as every release
            // build and the default batch play): its Daggers become a signature (RosterSignaturesFor), so the Vanguard's
            // and Ilya's cards draw from the Mortar, the Bow and the Saw alone (docs/63 section 3.3). A Riftblade run's own
            // catalogue is the same either way - the Daggers are its own weapon - so the lever reads in the others' runs.
            public bool RiftbladeOnRoster;
            // docs/63 section 13's C1: UpgradeService's crowd-weapon guarantee - while the hero holds no crowd weapon (an
            // Area or an Aura) and a slot is free, every new-weapon card is a crowd weapon while the catalogue holds one.
            // On by default since docs/63 section 15, with the roster: the scene turns it on wherever the roster is on.
            public bool CrowdWeaponGuarantee = true;
            // Research only, off by default (docs/63 section 16): the shared weapons' evolutions - the Magma Mortar with
            // Reach, the Forge Bow with Precision, the Cinder Saw with Tempo (WithRosterEvolutions) - on the roster's pool,
            // so each can evolve as the Sword, the Staff and the Daggers do. The scene has none: off is the game as it ships.
            public bool RosterEvolutions;
            // Research only: the tomes the Mortar, the Bow and the Saw evolve with under RosterEvolutions, in that order, in
            // place of section 16's (RosterEvolutionTomes); null is section 16's. The 1-200 probe's first pairing gave the
            // Mortar Force (the research's "~evo=force/precision/tempo").
            public string[] RosterEvolutionTomeIds;
            // Research only: Magma Eruption's four tiers times this (1, section 16's: Cinder Nova's). Ilya's guard reads it.
            public float RosterEvolutionMortarScale = 1f;
        }

        // The weapons a run's cards draw from: the roster's when the lever is on (as shipped), the open catalogue otherwise;
        // with RosterEvolutions the roster's pool carries the shared weapons' evolutions; with docs/70's new shared weapons in
        // (FoundryLevers.SharedWeapons: by default when all three of docs/69's new heroes stand on the roster) the pool holds
        // them after the shipped six (SharedPoolFor, null otherwise: the shipped path unchanged).
        internal static HeroWeapon[] CatalogueFor(string ownWeaponId, FoundryLevers levers) =>
            levers.WeaponRoster
                ? RosterCatalogue(ownWeaponId,
                    levers.RosterEvolutions
                        ? WithRosterEvolutions(levers.RosterPool ?? SharedPoolFor(levers) ?? RosterWeapons(), levers.RosterEvolutionTomeIds, levers.RosterEvolutionMortarScale)
                        : levers.RosterPool ?? SharedPoolFor(levers),
                    RosterSignaturesFor(levers))
                : WeaponCatalogue();

        // docs/63 section 16's evolutions for the shared weapons, in docs/42's pattern: what a weapon becomes at level 5 with
        // its tome at level 2 is an existing behavioural stat on that weapon's runtime alone (WeaponRuntime: the pulse, the
        // splinter, the kill burst), at the tiers of the evolution that already carries the same stat, and it raises the
        // world's difficulty like every evolution (EvolutionRule). Research only (FoundryLevers.RosterEvolutions): no asset
        // holds them yet, so WeaponContentTests holds the shipped weapons without them.
        // - The Magma Mortar with Reach: Magma Eruption, its kills burst (KillBurst, Cinder Nova's 0.4 / 0.6 / 1.0 / 1.33).
        //   A shell that fells a pack sets off the next ring round it: the target-centred blast becomes a chain. Reach, not
        //   the Force docs/63 section 3.2 proposed, after the 1-200 probe (section 16): with Force the Vanguard's likely
        //   three (the Sword, the Mortar, the Saw) evolved with two tomes of five where the open catalogue's three evolved
        //   with three; with Reach, the blast's own tome, three, and the circle its kills burst from widens with it. Measured
        //   (section 16.4): at Cinder Nova's tiers and at half of them it tips Ilya's guard - her Staff no longer out-deals
        //   the Mortar where both are held - while the Bow's and the Saw's leave it.
        // - The Forge Bow with Precision: Shatter Arrow, its crits splinter (CritSplash, Rift Echo's 0.4 / 0.6 / 1.0 / 1.33).
        //   The single-target shot at the longest reach throws its crit into the pack its target stands in.
        // - The Cinder Saw with Tempo: Spark Shower, its kills burst (KillBurst, the same tiers). The aura already strikes
        //   round the hero, so a pulse round the hero (the Sword's Resonant Edge) would change nothing but its number; a
        //   burst where each cut enemy falls reaches past the circle, so the crowd melts from the inside out. Tempo, the one
        //   tome no weapon evolved with, is the spinning blade's.
        public static UpgradeOption MagmaMortarEvolution(float scale = 1f) =>
            Tiered("evolution_magma_mortar", "Magma Eruption", "Kills erupt for {0:0%} damage nearby, and a harder world",
                UpgradeStat.KillBurst, ModifierOperation.Flat, 0.4f * scale, 0.6f * scale, 1f * scale, 1.33f * scale, 1);

        public static UpgradeOption ForgeBowEvolution() =>
            Tiered("evolution_forge_bow", "Shatter Arrow", "Crits shatter for {0:0%} nearby, and a harder world",
                UpgradeStat.CritSplash, ModifierOperation.Flat, 0.4f, 0.6f, 1f, 1.33f, 1);

        public static UpgradeOption CinderSawEvolution() =>
            Tiered("evolution_cinder_saw", "Spark Shower", "Kills burst into sparks for {0:0%} damage nearby, and a harder world",
                UpgradeStat.KillBurst, ModifierOperation.Flat, 0.4f, 0.6f, 1f, 1.33f, 1);

        // The tomes section 16 pairs with the Mortar, the Bow and the Saw, in that order.
        public static readonly string[] RosterEvolutionTomes = { "tome_reach", "tome_precision", "tome_tempo" };

        // A pool with each shared weapon that has none given its evolution and its tome (copies; every other weapon as given):
        // tomes are the Mortar's, the Bow's and the Saw's, RosterEvolutionTomes where null.
        internal static HeroWeapon[] WithRosterEvolutions(HeroWeapon[] pool, string[] tomes = null, float mortarScale = 1f)
        {
            tomes = tomes ?? RosterEvolutionTomes;
            var evolved = new HeroWeapon[pool.Length];
            for (int i = 0; i < pool.Length; i++)
            {
                evolved[i] = pool[i];
                if (pool[i].Evolution != null)
                    continue;
                UpgradeOption evolution;
                string tome;
                if (pool[i].Id == WeaponRoster.MagmaMortarId)
                {
                    evolution = MagmaMortarEvolution(mortarScale);
                    tome = tomes[0];
                }
                else if (pool[i].Id == WeaponRoster.ForgeBowId)
                {
                    evolution = ForgeBowEvolution();
                    tome = tomes[1];
                }
                else if (pool[i].Id == WeaponRoster.CinderSawId)
                {
                    evolution = CinderSawEvolution();
                    tome = tomes[2];
                }
                // docs/70's three new shared weapons, with their proposals' tomes (SharedEvolutionTomes).
                else if (pool[i].Id == GravityAnvilRule.WeaponId)
                {
                    evolution = GravityAnvilEvolution();
                    tome = SharedEvolutionTomes[0];
                }
                else if (pool[i].Id == EmberMineRule.WeaponId)
                {
                    evolution = EmberMinesEvolution();
                    tome = SharedEvolutionTomes[1];
                }
                else if (pool[i].Id == SearingLanceRule.WeaponId)
                {
                    evolution = SearingLanceEvolution();
                    tome = SharedEvolutionTomes[2];
                }
                else
                {
                    continue;
                }
                // A research pairing may leave a weapon without one (a null tome).
                if (tome == null)
                    continue;
                evolved[i] = pool[i].Copy();
                evolved[i].Evolution = evolution;
                evolved[i].EvolvesWithTome = tome;
            }
            return evolved;
        }

        // The levers given with the roster on, under a name of its own - the shipped levers since docs/63 section 15, so
        // this changes only levers a caller turned it off on. The guarantee is left as given.
        internal static FoundryLevers RosterLevers(FoundryLevers shipped, string name = "roster")
        {
            FoundryLevers levers = (shipped ?? new FoundryLevers()).Copy(name);
            levers.WeaponRoster = true;
            return levers;
        }

        // A pool with the Magma Mortar's blast radius and cadence changed, or the Cinder Saw's strike, cadence and circle
        // (WeaponRosterResearch's candidates, docs/63 sections 9 and 13): the other weapons as given, the tuned one a copy.
        internal static HeroWeapon[] MortarAt(float radius, float interval, HeroWeapon[] pool)
        {
            var tuned = new HeroWeapon[pool.Length];
            for (int i = 0; i < pool.Length; i++)
            {
                tuned[i] = pool[i];
                if (pool[i].Id != WeaponRoster.MagmaMortarId)
                    continue;
                tuned[i] = pool[i].Copy();
                tuned[i].Pattern = new AttackPattern(WeaponBehavior.Area, radius, 1f);
                tuned[i].Interval = interval;
            }
            return tuned;
        }

        internal static HeroWeapon[] SawAt(float damage, float interval, float radius, HeroWeapon[] pool)
        {
            var tuned = new HeroWeapon[pool.Length];
            for (int i = 0; i < pool.Length; i++)
            {
                tuned[i] = pool[i];
                if (pool[i].Id != WeaponRoster.CinderSawId)
                    continue;
                tuned[i] = pool[i].Copy();
                tuned[i].Damage = damage;
                tuned[i].Interval = interval;
                tuned[i].Range = radius;
                tuned[i].Pattern = new AttackPattern(WeaponBehavior.Aura, radius, 1f);
            }
            return tuned;
        }

        // docs/63 section 13.6's candidates as the research reads them (`p3-saw8`, `p3-saw10`): the roster, the crowd-weapon
        // guarantee, and a pool given as levers - the Magma Mortar at 2.5 every 1.8 s and the Cinder Saw striking sawDamage
        // every 0.2 s within 2.0. `p3-saw8`, section 14's confirmed shape, is the shipped levers' numbers (the assets'), so
        // the shipped levers play it run for run (WeaponRosterTests.TheShippedLeversPlayTheConfirmedP3Saw8RunForRun).
        internal static void SawCandidate(FoundryLevers levers, float sawDamage)
        {
            levers.WeaponRoster = true;
            levers.RosterPool = SawAt(sawDamage, .2f, 2f, MortarAt(2.5f, 1.8f, RosterWeapons()));
            levers.CrowdWeaponGuarantee = true;
        }

        // The levers given with the open catalogue every hero drew from before the switch (docs/63 section 15): the roster
        // and its guarantee off - the Sword, the Staff and the Daggers for both heroes, no guarantee - as the scene's cards
        // are behind development/weapon-roster.txt "off", and the gate bosses the open catalogue was measured with
        // (GatesBeforeC4): the game before the switch, which the research reads as `legacy`. The scene's "off" file gives
        // back the cards alone; its floors keep their assets' gates.
        internal static FoundryLevers LegacyLevers(FoundryLevers shipped, string name = "legacy")
        {
            FoundryLevers levers = (shipped ?? new FoundryLevers()).Copy(name);
            levers.WeaponRoster = false;
            levers.CrowdWeaponGuarantee = false;
            GatesBeforeC4(levers);
            return levers;
        }

        // The gate bosses of floors 1 and 2 as the open catalogue measured them and the roster first shipped them (docs/63
        // sections 15-17), before C4 and C5a shipped with the roster (section 18.6): the Forge Warden at
        // WardenRule.GateHealthShare (8.5) with its own slam and hammer, the Glass Regent at FloorTwoRegentShare (7) with its
        // own lane and rod. Floor 1's through the run's Warden levers; floor 2's through the Regent's (RegentHealthShare,
        // RegentBlowScale, RegentWeaponScale), which VaultsChain reads - so a run past floor 1 plays them through VaultsChain
        // or GloamChain, as every research does. A scale of 1 is the rule's own blow and the authored weapon, bit for bit
        // (WardenRule.BlowShare, GateWeaponMultiplier): the runs are those read before section 18.6, floor 3's gate, the new
        // floors' and floor 1's pit as they stood then too (GatesBeforeSoftBosses).
        internal static FoundryLevers GatesBeforeC4(FoundryLevers levers)
        {
            GatesBeforeSoftBosses(levers);
            levers.WardenHealthShare = WardenRule.GateHealthShare;
            levers.WardenBlowScale = 1f;
            levers.WardenWeaponScale = 1f;
            levers.RegentHealthShare = FloorTwoRegentShare;
            levers.RegentBlowScale = 1f;
            levers.RegentWeaponScale = 1f;
            return levers;
        }

        // The five gates and floor 1's pit as the game played them before docs/82's softer bosses: docs/63 section 18.6's C4
        // and C5a on floors 1 and 2, docs/64's Myrr, docs/71's fitted Nine and Astronomer (his sextant docs/72's), and a spill
        // of PitEruptionRule.HeroShare on floor 1 as on the others. Floors 2 and 3's are read through VaultsChain or
        // GloamChain, as GatesBeforeC4's. The Beaconkeeper's shares are her kit's: SharesBeforeSoftBosses.
        internal static FoundryLevers GatesBeforeSoftBosses(FoundryLevers levers)
        {
            levers.WardenHealthShare = 10f;
            levers.WardenBlowScale = WardenRule.GateHealthShare / 10f;
            levers.WardenWeaponScale = WardenRule.GateHealthShare / 10f;
            levers.RegentHealthShare = 11f;
            levers.RegentBlowScale = FloorTwoRegentShare / 11f;
            levers.RegentWeaponScale = FloorTwoRegentShare / 11f;
            levers.MyrrHealthShare = FloorThreeMyrrShare;
            levers.MyrrBlowScale = 1f;
            levers.MyrrWeaponScale = 1f;
            levers.NineHealthShare = NineFittedShare;
            levers.NineBlowScale = 1f;
            levers.NineWeaponScale = NineFittedWeaponScale;
            levers.AstronomerHealthShare = AstronomerFittedShare;
            levers.AstronomerBlowScale = 1f;
            levers.AstronomerWeaponScale = MothHordeSextantScale;
            levers.PitFloorOne = PitEruptionRule.AsBuilt;
            return levers;
        }

        // ...and the Beaconkeeper's Bow and skills at all of their damage on a gate boss; nothing on any other hero.
        internal static FoundryHero SharesBeforeSoftBosses(FoundryHero hero)
        {
            if (hero.Kit != null && hero.Id == BeaconkeeperRule.HeroId)
            {
                hero.Kit.SignatureBossShare = 1f;
                hero.Kit.SkillsBossShare = 1f;
            }
            return hero;
        }
    }
}
