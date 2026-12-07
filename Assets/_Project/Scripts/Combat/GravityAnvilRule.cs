using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Gravity Anvil (docs/70; docs/63 section 3.4, docs/40 section 5.2): a shared weapon of the weapon roster, the pool's
    // crowd weapon once every older weapon is some hero's signature. An anvil falls on the nearest enemy within Reach and
    // crushes it and every enemy within Radius of it for the full blow (WeaponBehavior.Area, fraction 1: the Staff's and the
    // Magma Mortar's path, so the scene's AttackController and the simulation strike it with no new code), and its weight
    // pins them where they stand: each enemy it struck is dazed for DazeSeconds (SlowState.Daze, docs/57's daze - no walk,
    // no swing, the weapon's clock running on), an elite for EliteDazeShare of that, a gate boss never (docs/57: a gate boss
    // is never dazed). A pin, never a pull: no skill and no weapon moves an enemy (docs/57 section 3.2, PackMotion's
    // invariant), so docs/40's "knockback" is the daze.
    //
    // In the simulation behind FoundryLevers.SharedWeapons, in the scene behind shared-weapons.txt (docs/70 13); every number
    // here is the asset's (Data/Weapons/Weapon_GravityAnvil.asset), each beside the sweep docs/70 measured it in.
    public static class GravityAnvilRule
    {
        public const string WeaponId = "weapon_gravity_anvil";

        // The blow: 48 every 1.8 s (docs/70 section 4's probes; docs/40 5.2's 42 every 2.0 s left the single-target heroes
        // short - their careful climbs 90 / 48 / 60 % on seeds 1-60 - since the pool's crowd weapon now stands where the
        // Staff, the Mortar and the Saw stood).
        public const float Damage = 48f;
        public const float Interval = 1.8f;
        // Where it falls: the nearest enemy within Reach (probed 3 / 3.5: at 3.5 the clumsy Vanguard and Beaconkeeper live
        // longer - 23 -> 30 and 12 -> 20 climbs of 100), and the ring it crushes round that enemy at the full blow (probed 2.5
        // / 2.75; the Area stat - the Reach tome, its own line - widens it).
        public const float Reach = 3.5f;
        public const float Radius = 2.75f;
        public const float Fraction = 1f;

        // The pin (probed 0.6 / 0.8 / 1.2 s - the clears did not move between 0.8 and 1.2): seconds an enemy it struck stands
        // dazed; an elite EliteDazeShare of them; a gate boss none.
        public const float DazeSeconds = .8f;
        public const float EliteDazeShare = .5f;

        // The seconds a strike of weaponId dazes what it struck: the Anvil's DazeSeconds, every other weapon none. By id, as
        // the Sword's share on the gate boss (WardenRule.GateBossShareOf) and the Daggers' on the elites are.
        public static float DazeOf(string weaponId) => weaponId == WeaponId ? DazeSeconds : 0f;

        // The daze a strike of seconds lays on what it struck: all of it, an elite's share of it, none on a gate boss. One
        // body, never inlined, for the scene and the simulation.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float DazeOn(float seconds, bool gateBoss, bool elite) =>
            gateBoss ? 0f : elite ? seconds * EliteDazeShare : seconds;
    }
}
