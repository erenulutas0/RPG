using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Voltwright's skill 2, the Barrage (docs/69 section 13, 2026-12-08): Tess plants the coil and the Magma Mortar
    // fires Shells shells at once onto the densest point within its reach - crowd artillery that deepens the Mortar rather
    // than moves her (docs/57 3.0: skill 2 deepens the hero's identity; Ground Out, the leap, failed - docs/69 5.8). Designed
    // and measured in the foundry simulation on 2026-12-08 (docs/69 section 13), built on 2026-12-09 as AbilityKind.Barrage
    // (Ability_Barrage, skill 2 of Hero_Voltwright) behind development/voltwright.txt and development/skills.txt (docs/69
    // section 14): the scene's AbilityController and DevelopmentAutopilot and the simulation's UseSkill and pilot call the
    // bodies below. Every number lives here, each beside the read that set it, and every piece of arithmetic the scene and
    // the simulation share is one body, never inlined (the stamina lesson, docs/21).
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
    // - The pilot (one body with the scene's autopilot): the timing cohorts fire when the densest point holds Crowd or more
    //   (FiresNow over Densest); the clumsy one on cooldown with any enemy within the Mortar's reach (SkillFootwork.ReachOf).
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
        // The Magma Mortar's own reach as authored (its Range): the asset's radius, the Forge's words; a press reads the
        // Mortar's TargetReach and SplashRadius as the run has grown them.
        public const float MortarReach = 4f;

        // The shells a press fires, from the asset's amount (a whole count stored as a float).
        public static int ShellsOf(float amount) => (int)(amount + .5f);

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

        // The densest point within reach of the hero at (heroX, heroY): over the count living enemies at (xs[i], ys[i]) in the
        // caller's order (Targeting's candidates, the simulation's targets), every one within reach (SkillRule.Within) is a
        // candidate centre; its count is the enemies within blast of it (InBlast), itself included, less any skip marks (the
        // research's spread: the enemies a shell already struck; null for none). The index of the densest (Denser: the most,
        // the nearer to the hero on a tie, the earlier on a second), -1 with none within reach; densest its count. One body,
        // never inlined, for the scene's AbilityController and DevelopmentAutopilot and the simulation.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Densest(float[] xs, float[] ys, bool[] skip, int count, float heroX, float heroY, float reach, float blast,
            out int densest)
        {
            int best = -1;
            densest = 0;
            float bestDistance = 0f;
            for (int i = 0; i < count; i++)
            {
                float cx = xs[i], cy = ys[i];
                if (!SkillRule.Within(cx, cy, heroX, heroY, reach))
                    continue;
                int inBlast = 0;
                for (int j = 0; j < count; j++)
                    if ((skip == null || !skip[j]) && InBlast(xs[j], ys[j], cx, cy, blast))
                        inBlast++;
                float d = ArenaFloor.FloorDistanceSquared(cx, cy, heroX, heroY);
                if (Denser(inBlast, d, best >= 0, densest, bestDistance))
                {
                    best = i;
                    densest = inBlast;
                    bestDistance = d;
                }
            }
            return best;
        }
    }
}
