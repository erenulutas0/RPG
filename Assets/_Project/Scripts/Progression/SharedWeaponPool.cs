using System;
using System.Collections.Generic;
using Cryptforge.Combat;

namespace Cryptforge.Progression
{
    // When docs/70's three new shared weapons - the Gravity Anvil, Ember Mines and the Searing Lance - join the roster's pool.
    // The simulation's FoundryLevers.SharedWeapons holds one (WithTheNewHeroes by default); the scene's
    // development/shared-weapons.txt is Always while it is on and Never without it (DevelopmentStart.SharedWeapons).
    public enum SharedWeaponsJoin
    {
        // Exactly when all three of docs/69's new heroes stand on the roster, the pool their signatures empty.
        WithTheNewHeroes,
        // Never: the shipped pool (docs/69's empty six-hero pool, run for run).
        Never,
        // On any roster (docs/70 section 6: today's and the shipped roster with the three added).
        Always
    }

    // docs/70's shared pool, one body for the scene's CombatSetup (its catalogue behind development/shared-weapons.txt, built in
    // the scene 2026-12-07) and the simulation's SharedPoolFor (FoundryLevers.SharedWeapons): whether the three join, and the
    // pool they make - the shipped pool's weapons in their order, then the three after them. A weapon is shared exactly when
    // no hero of the roster starts with it (WeaponRoster), so with all six heroes on the roster each hero's cards are its own
    // weapon, then the Anvil, the Mines and the Lance.
    public static class SharedWeaponPool
    {
        // The three in the pool's order: the Anvil, the Mines, the Lance (docs/70 section 2).
        public static readonly string[] WeaponIds =
            { GravityAnvilRule.WeaponId, EmberMineRule.WeaponId, SearingLanceRule.WeaponId };

        // docs/69's three new heroes, whose signatures (the Cinder Saw, the Magma Mortar, the Forge Bow) empty the shipped pool.
        public static readonly string[] NewHeroIds = { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };

        // Whether the three join a roster of these heroes (their ids, in any order; null is none).
        public static bool Joins(SharedWeaponsJoin when, IReadOnlyList<string> rosterHeroIds)
        {
            switch (when)
            {
                case SharedWeaponsJoin.Always:
                    return true;
                case SharedWeaponsJoin.Never:
                    return false;
                case SharedWeaponsJoin.WithTheNewHeroes:
                    if (rosterHeroIds == null)
                        return false;
                    for (int i = 0; i < NewHeroIds.Length; i++)
                    {
                        bool standing = false;
                        for (int j = 0; j < rosterHeroIds.Count && !standing; j++)
                            standing = rosterHeroIds[j] == NewHeroIds[i];
                        if (!standing)
                            return false;
                    }
                    return true;
                default:
                    throw new ArgumentOutOfRangeException(nameof(when));
            }
        }

        // The pool the roster draws from: shipped in its order, then each of shared not already among them, in its order -
        // where joins; shipped itself (as given) where not. Neither list may hold a null.
        public static T[] Pool<T>(IReadOnlyList<T> shipped, IReadOnlyList<T> shared, bool joins) where T : class
        {
            if (shipped == null)
                throw new ArgumentNullException(nameof(shipped));
            var pool = new List<T>(shipped.Count + (shared != null ? shared.Count : 0));
            for (int i = 0; i < shipped.Count; i++)
                pool.Add(shipped[i] ?? throw new ArgumentException("The shipped pool holds a null.", nameof(shipped)));
            if (joins && shared != null)
                for (int i = 0; i < shared.Count; i++)
                {
                    T weapon = shared[i] ?? throw new ArgumentException("The shared weapons hold a null.", nameof(shared));
                    if (!pool.Contains(weapon))
                        pool.Add(weapon);
                }
            return pool.ToArray();
        }
    }
}
