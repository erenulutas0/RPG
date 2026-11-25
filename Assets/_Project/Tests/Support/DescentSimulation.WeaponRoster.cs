using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/63's weapon roster in the foundry simulation (2026-11-23): each hero's own weapon kept to that hero, and the
    // shared pool - the Daggers until the Riftblade ships, the Magma Mortar, the Forge Bow and the Cinder Saw - for every
    // hero, with the crowd-weapon guarantee, as the scene plays it (CombatSetup's roster catalogue). On by default since the
    // switch (docs/63 section 15: FoundryLevers.WeaponRoster and CrowdWeaponGuarantee), exactly what the confirmation read
    // as `p3-saw8` (section 14); both off is the open catalogue every hero drew from before - the scene's
    // development/weapon-roster.txt "off", the research's `legacy` (LegacyLevers).
    internal static partial class DescentSimulation
    {
        public const string StaffId = "weapon_staff";

        // The roster heroes' own weapons, as CombatSetup reads them from its heroes (Hero_Vanguard's Sword,
        // Hero_CinderArcanist's Staff); FoundrySimulationSceneValueTests holds it to the scene. The Daggers join it the day
        // the Riftblade joins the scene's heroes (docs/63 section 3.3).
        public static readonly string[] RosterSignatures = { SwordId, StaffId };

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
            // docs/63 section 13's C1: UpgradeService's crowd-weapon guarantee - while the hero holds no crowd weapon (an
            // Area or an Aura) and a slot is free, every new-weapon card is a crowd weapon while the catalogue holds one.
            // On by default since docs/63 section 15, with the roster: the scene turns it on wherever the roster is on.
            public bool CrowdWeaponGuarantee = true;
        }

        // The weapons a run's cards draw from: the roster's when the lever is on (as shipped), the open catalogue otherwise.
        internal static HeroWeapon[] CatalogueFor(string ownWeaponId, FoundryLevers levers) =>
            levers.WeaponRoster ? RosterCatalogue(ownWeaponId, levers.RosterPool, levers.RosterSignatureIds) : WeaponCatalogue();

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
        // and its guarantee off - the Sword, the Staff and the Daggers for both heroes, no guarantee - as the scene plays
        // behind development/weapon-roster.txt "off" and the research reads as `legacy`.
        internal static FoundryLevers LegacyLevers(FoundryLevers shipped, string name = "legacy")
        {
            FoundryLevers levers = (shipped ?? new FoundryLevers()).Copy(name);
            levers.WeaponRoster = false;
            levers.CrowdWeaponGuarantee = false;
            return levers;
        }
    }
}
