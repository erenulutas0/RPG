using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Bastion, Orr Bramm (docs/69; docs/44 section 2.4): the tank who stands in the crowd and grinds it with its halo,
    // the Cinder Saw. Designed and measured in the foundry simulation on 2026-12-06 (docs/69 sections 2 and 5), built in the
    // scene on 2026-12-07 behind development/bastion.txt (docs/69 "Built in the scene": Hero_Bastion, BastionKit). Every
    // number lives here, each beside the sweep docs/69 measured it in, so the scene's CombatSetup, Health and BastionKit and
    // the simulation's FoundryRun call the same bodies.
    //
    // - The body: MaximumHealth, the slowest walk (WalkFactor of the foundry's 3.5 units a second, Walk) and a plate of
    //   PlateArmor on HeroStats' armour pool (reduction = armour / (armour + 100)), under the cards' and the gear's.
    // - Retort, the passive, on the Cinder Saw alone (HeroPassive.Retort): whatever the hero's armour keeps off a hit -
    //   the plate, the cards' and the gear's armour, Molten Guard's - is banked in the halo (RetortState.Bank, the
    //   Prevented body); once RetortThreshold is banked the Saw's next strike flares, and every enemy inside its circle
    //   takes the bank times RetortShare on top of the strike (FlareDamage), the bank emptied - a gate boss
    //   RetortBossShare of it (OnGateBoss).
    // - Molten Guard, skill 1 (AbilityKind.Guard, the Iron Resolve body: HeroStats.SetGuardArmor): MoltenGuardArmor more
    //   armour for MoltenGuardSeconds, every MoltenGuardCooldown - and what it keeps off feeds the retort as the plate's does.
    // - The pilot (HoldsGround): the Bastion stands in the crowd rather than kiting it while its health holds; the gate
    //   boss it kites as every hero does.
    public static class BastionRule
    {
        public const string HeroId = "hero_bastion";

        // The body (docs/69 2.1; swept 120 / 140, 0.8 / 0.9 / 1.0, 0 / 15 / 40). The plate was docs/69's 25 and is trimmed to
        // 11 for the scene build (the lead's call of 2026-12-07: the clumsy cohort's climb near 170 of 200 with human hands;
        // seeds 1-1000, the climb 850 of 1000 at 11 against 922 at 25, the careful 997; docs/69 "Built in the scene").
        public const float MaximumHealth = 130f;
        public const float WalkFactor = .85f;
        public const float PlateArmor = 11f;

        // Retort (docs/69 2.1; swept 6 x 4, 6 x 12, 3 x 8, 8 x 8).
        public const float RetortThreshold = 4f;
        public const float RetortShare = 8f;

        // Molten Guard, skill 1 (docs/69 2.1; swept armour 100 / 300, seconds 2 / 4, cooldown 9 / 16): its asset's numbers
        // as the simulation restates them. MoltenGuardReach is the crowd its pilot counts (SkillFootwork.CrowdReach).
        public const float MoltenGuardArmor = 200f;
        public const float MoltenGuardSeconds = 3f;
        public const float MoltenGuardCooldown = 12f;
        public const float MoltenGuardReach = 2f;
        // The pilot presses it with this many enemies within MoltenGuardReach, or a blow taken under GuardHealth of the
        // maximum, or the gate boss's blow due on the hero within the guard's seconds.
        public const int GuardCrowd = 3;
        public const float GuardHealth = .7f;

        // A gate boss takes this share of a flare (docs/69 2.1, as docs/57's skills give a gate boss half their slow and heat:
        // the boss's fight stays the gate's 45-65 s; swept 1 / 0).
        public const float RetortBossShare = .5f;

        // The pilot holds its ground in the crowd - no kite - while its health is at least this share of its maximum and no
        // gate boss stands; under it, or against the gate boss, it kites as every hero does (docs/69 2.1; swept 0 = always
        // holds, 1 = kites as every hero, 0.35 / 0.65, and holding at the gate boss too).
        public const float HoldShare = .5f;

        // Groundbreak, skill 2 (docs/69 2.2; built 2026-12-08 behind development/bastion.txt and skills.txt, docs/69 section
        // 12; AbilityKind.Groundbreak, Ability_Groundbreak): the halo driven into the floor - every enemy within
        // GroundbreakReach takes GroundbreakDamage (scaled by the first weapon's build, SkillRule.Scaled) plus the halo's whole
        // bank times RetortShare (the asset's amount; RetortState.Cash, no flare counted: GroundbreakStrike), and is dazed
        // GroundbreakDaze seconds - an elite too, a gate boss never - every GroundbreakCooldown. The timing pilot presses it
        // with SkillFootwork.GuardCrowd enemies or an elite within its reach (SkillFootwork.Groundbreaks).
        public const float GroundbreakDamage = 15f;
        public const float GroundbreakReach = 2.5f;
        public const float GroundbreakDaze = 1f;
        public const float GroundbreakCooldown = 16f;

        // Halo Cast, skill 3 (docs/69 2.3; built 2026-12-08 as Groundbreak; AbilityKind.HaloCast, Ability_HaloCast): the halo
        // thrown along a line and back - HaloCastDamage (the Saw's 8 x 4, scaled) to every enemy within HaloCastWidth of a
        // HaloCastLength line toward the heaviest elite or gate boss beyond the first weapon's reach (one capsule at the
        // press, SkillRule.OnPath; no projectile object), every HaloCastCooldown.
        public const float HaloCastDamage = 32f;
        public const float HaloCastWidth = .9f;
        public const float HaloCastLength = 5f;
        public const float HaloCastCooldown = 14f;

        // Groundbreak's blow on each enemy it reaches: its scaled damage and the bank cashed times share. One body, never
        // inlined, for the scene's AbilityController and the simulation (the research's damage + FlareDamage, moved here).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float GroundbreakStrike(float scaled, float bank, float share) => scaled + bank * share;

        // The Bastion's walk: the foundry's pace times WalkFactor, one body never inlined for the scene's HeroMovementInput
        // and the simulation (the stamina lesson, docs/21).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Walk(float pace, float factor) => pace * factor;

        // What a hit's armour keeps off it: the hit times the hero's damage reduction (HealthState.DamageReduction, read
        // before the hit lands). One body for the scene's Health observer and the simulation's HeroDamaged.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Prevented(float amount, float reduction) => reduction > 0f ? amount * reduction : 0f;

        // A flare's damage on every enemy inside the halo's circle: the bank released, times the share.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float FlareDamage(float bank, float share) => bank * share;

        // What a flare deals on what it lands on: all of it, or share of it on a gate boss. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float OnGateBoss(float amount, bool gateBoss, float share) => gateBoss ? amount * share : amount;

        // Whether the pilot holds its ground (no kite) at this health, with or without a gate boss standing.
        public static bool HoldsGround(float health, float maximum, float share, bool gateBossStanding) =>
            !gateBossStanding && health >= maximum * share;

        // Whether the pilot presses Molten Guard: a crowd within its reach, or a blow just taken under GuardHealth of the
        // maximum, or the gate boss's blow due on the hero within the guard (the caller reads the mark and the telegraph,
        // SkillFootwork.BlowDueWithin).
        public static bool GuardsNow(int crowdWithin, bool blowJustTaken, float health, float maximum, bool bossBlowDue) =>
            bossBlowDue || crowdWithin >= GuardCrowd || (blowJustTaken && health < maximum * GuardHealth);
    }

    // The halo's bank: what the armour kept off, until RetortThreshold of it lets the Saw's next strike flare. One a run of
    // the Bastion; the scene's halo view reads Bank for its glow.
    public sealed partial class RetortState
    {
        public float Threshold { get; }
        public float Bank { get; private set; }
        // Over the run: everything banked, and the flares released.
        public float Banked { get; private set; }
        public int Flares { get; private set; }

        public RetortState(float threshold = BastionRule.RetortThreshold)
        {
            if (!(threshold > 0f) || float.IsInfinity(threshold))
                throw new ArgumentOutOfRangeException(nameof(threshold));
            Threshold = threshold;
        }

        public bool IsReady => Bank >= Threshold;

        public void Add(float prevented)
        {
            if (float.IsNaN(prevented) || float.IsInfinity(prevented) || prevented < 0f)
                throw new ArgumentOutOfRangeException(nameof(prevented));
            Bank += prevented;
            Banked += prevented;
        }

        // The flare: the whole bank, emptied; 0 and nothing changed while it holds less than the threshold.
        public float Release()
        {
            if (!IsReady)
                return 0f;
            float bank = Bank;
            Bank = 0f;
            Flares++;
            return bank;
        }

        // The bank emptied without a flare (docs/69's Groundbreak, skill 2, cashes it): what it held.
        public float Cash()
        {
            float bank = Bank;
            Bank = 0f;
            return bank;
        }
    }
}
