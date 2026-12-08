using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Voltwright's skill 2, the Barrage (docs/69 section 13, 2026-12-08): Tess plants the coil and the Magma Mortar
    // fires Shells shells at once onto the densest point within its reach - crowd artillery that deepens the Mortar rather
    // than moves her (docs/57 3.0: skill 2 deepens the hero's identity; Ground Out, the leap, failed - docs/69 5.8). Research
    // only so far: the foundry simulation plays it behind NewHeroesResearch's `barrage` word; no AbilityKind, asset or scene
    // code carries it yet (docs/69 13.6 lists what the scene build would need). Every number lives here, each beside the read
    // that set it, and every piece of arithmetic the scene and the simulation will share is one body, never inlined (the
    // stamina lesson, docs/21).
    //
    // - Aim: every living enemy within the Mortar's reach (its TargetReach, the Reach tome's and its lines' widened) is a
    //   candidate centre; its count is the living enemies within the Mortar's blast (its SplashRadius, the area line's
    //   widened) of it, itself included. The densest is the candidate with the most (Denser), the nearer to the hero on a
    //   tie, the earlier in Targeting's order on a second tie. No aim asked of the player (docs/57 3.0: one tap, no aim).
    // - Shells: each lands at once on its centre (no projectile object, docs/57 3.0: an instant CollectNear) and deals
    //   ShellDamage scaled by the Mortar's build (SkillRule.Scaled over the Mortar's damage and base) to every living enemy
    //   within the blast, a gate boss GateBossShare of it (OnGateBoss: half, as the kit's passives give it). The salvo (the
    //   design) puts every shell on the densest point, each gathering its blast anew (what the first felled the next finds
    //   gone); the research's spread lever aims each next shell at the densest point of the enemies no shell has struck.
    // - The pilot (one body with the scene's autopilot when built): the timing cohorts fire when the densest point holds
    //   Crowd or more (FiresNow); the clumsy one on cooldown with any enemy within the Mortar's reach.
    public static class BarrageRule
    {
        // The salvo (docs/69 13.2): three of the Mortar's own shells - ShellDamage is the Mortar's base 34, so a shell lands what
        // a Mortar shell of the same build lands - every Cooldown. Probed on seeds 1-200/400 against 3 x 20 (the clumsy climb
        // +6.5 / +9 points against +12 / +13.5, today's / six), the spread and the shells' arcs (within noise of the salvo).
        public const int Shells = 3;
        public const float ShellDamage = 34f;
        public const float Cooldown = 12f;
        // The timing pilot's crowd at the densest point (probed 3: more presses, the same climbs).
        public const int Crowd = 4;
        // A gate boss takes this share of a shell (as Conductive's arcs, docs/69 3.1): the boss's fight stays the gate's.
        public const float GateBossShare = .5f;

        // A shell's damage on what it lands on: all of it, or share of it on a gate boss. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float OnGateBoss(float amount, bool gateBoss, float share) => gateBoss ? amount * share : amount;

        // Whether an enemy stands within a shell's blast of its centre: the squared floor distance against the squared blast
        // cast to float (PollenRule.Near's lesson: Mono kept r * r wider than .NET). One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool InBlast(float x, float y, float centreX, float centreY, float blast) =>
            SkillRule.Within(x, y, centreX, centreY, blast);

        // Whether a candidate centre beats the best so far: more enemies in its blast, or as many and nearer the hero
        // (squared floor distances); the first candidate always. A tie on both keeps the earlier.
        public static bool Denser(int count, float distanceSquared, bool haveBest, int bestCount, float bestDistanceSquared) =>
            !haveBest || count > bestCount || (count == bestCount && distanceSquared < bestDistanceSquared);

        // Whether the timing pilot fires: the densest point holds crowd or more.
        public static bool FiresNow(int densest, int crowd) => densest >= crowd;
    }
}
