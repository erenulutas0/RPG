using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Voltwright, Tess Coil (docs/69; docs/44 section 2.5): the artillerist who breaks crowds from range with the Magma
    // Mortar, fragile up close. Designed and measured in the foundry simulation on 2026-12-06 (docs/69 sections 3 and 5),
    // built in the scene on 2026-12-07 behind development/voltwright.txt (docs/69 "Built in the scene": Hero_Voltwright,
    // VoltwrightKit). Every number lives here, each beside the sweep docs/69 measured it in.
    //
    // - The body: MaximumHealth, the lightest of the six; the foundry's walk.
    // - Conductive, the passive, on the Magma Mortar alone (HeroPassive.Conductive): every shell that lands arcs out of its
    //   blast to ArcJumps more enemies. The shell's target and every enemy its blast struck conduct; each jump takes the
    //   living enemy nearest any conductor (its squared floor distance to the nearest of them) within ArcReach, the earlier
    //   on a tie (Targeting's order), never one already struck by the shell or an arc of it, and that enemy conducts in
    //   turn. Each arc deals ArcShare of the shell's landing on its target (ArcDamage), a gate boss ArcBossShare of that
    //   (OnGateBoss).
    // - Overclock, skill 1 (AbilityKind.Overclock): for OverclockSeconds every weapon Tess carries readies OverclockSpeed
    //   faster (its cooldown ticks at 1 + OverclockSpeed, OverclockStep) and every shell arcs OverclockJumps more, every
    //   OverclockCooldown.
    // - Coil Anchor, skill 3 (AbilityKind.CoilAnchor; docs/69 3.2's numbers, moved from skill 2's slot to skill 3's by docs/69
    //   5.8 and section 13, built 2026-12-09 behind development/voltwright.txt and skills.txt, docs/69 section 14): a coil of
    //   CoilAnchorReach at Tess's feet for CoilAnchorSeconds, whose ticks (SigilZone's clock, BurnRule.TickSeconds) slow every
    //   enemy inside by CoilAnchorSlow (the gate boss half, SkillRule.SlowOn) and shock it for CoilAnchorDamage scaled by the
    //   first weapon at the press (SkillRule.Scaled), every CoilAnchorCooldown. Skill 2 is the Barrage (BarrageRule).
    public static class VoltwrightRule
    {
        public const string HeroId = "hero_voltwright";

        // The body (docs/69 3.1; swept 70 / 90).
        public const float MaximumHealth = 80f;

        // Conductive (docs/69 3.1; swept jumps 1 / 3, share 0.3 / 0.7, reach 2 / 4).
        public const int ArcJumps = 2;
        public const float ArcReach = 3f;
        public const float ArcShare = .5f;
        // A gate boss takes this share of an arc (docs/69 3.1, as docs/57's skills give a gate boss half their slow and heat;
        // swept 1 / 0).
        public const float ArcBossShare = .5f;

        // Overclock, skill 1 (docs/69 3.1; swept speed 0.4 / 0.8, seconds 3 / 5, cooldown 12 / 20): its asset's numbers as
        // the simulation restates them. OverclockReach is what its pilot reads: the Mortar's own reach.
        public const float OverclockSpeed = .6f;
        public const int OverclockJumps = 2;
        public const float OverclockSeconds = 4f;
        public const float OverclockCooldown = 16f;
        public const float OverclockReach = 4f;
        // The pilot presses it with this many enemies within OverclockReach, or the gate boss within it.
        public const int OverclockCrowd = 3;

        // Coil Anchor, skill 3 (docs/69 3.2; read as skill 3 in 5.8 and section 13): its asset's numbers as the simulation
        // restates them. The timing pilot presses it with SkillFootwork.GuardCrowd within its reach or the gate boss within it
        // (SkillFootwork.Anchors).
        public const float CoilAnchorDamage = 4f;
        public const float CoilAnchorReach = 2.5f;
        public const float CoilAnchorSeconds = 5f;
        public const float CoilAnchorSlow = .35f;
        public const float CoilAnchorCooldown = 20f;

        // An arc's damage: share of the shell's landing on its target. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float ArcDamage(float landing, float share) => landing * share;

        // What an arc deals on what it lands on: all of it, or share of it on a gate boss. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float OnGateBoss(float amount, bool gateBoss, float share) => gateBoss ? amount * share : amount;

        // A weapon's cooldown step under Overclock: the frame's seconds times 1 + speed. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float OverclockStep(float deltaTime, float speed) => deltaTime * (1f + speed);

        // Whether a link of the chain lies within reach of the last: squared floor distance against the squared reach cast
        // to float (PollenRule.Near's lesson: Mono kept r * r wider than .NET).
        public static bool WithinArc(float distanceSquared, float reach) => distanceSquared <= (float)(reach * reach);

        // Whether the pilot presses Overclock.
        public static bool OverclocksNow(int crowdWithinReach, bool gateBossWithinReach) =>
            gateBossWithinReach || crowdWithinReach >= OverclockCrowd;
    }
}
