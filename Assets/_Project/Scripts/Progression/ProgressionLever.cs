using System;
using System.Runtime.CompilerServices;
using Cryptforge.Combat;
using Cryptforge.Economy;

namespace Cryptforge.Progression
{
    // docs/67's progression and time pressure, as one research lever (the owner's phone session of 2026-12-06): the scene
    // plays it behind development/progression.txt (DevelopmentStart.Progression), the simulation behind
    // FoundryLevers.Progression. Null - every shipped run, a release build, the default batch - is today's game to the byte.
    //
    // Its parts:
    // - Danger: the floor's clock grows the horde by FloorDanger in HordeClock's place, and the horde always pays its
    //   experience (the anti-farm rule moved from "no pay" to "rising danger").
    // - OverlevelShare: a weapon or tome at its last level (WeaponLoadout.MaxLevel, UpgradeService.MaxTomeLevel) keeps
    //   levelling - level 9, 10, ... - each overlevel worth this share of its line's or tome's own card at the tier drawn
    //   (Overlevel). An overlevel only fills an offer the authored cards leave short of three (UpgradeService's
    //   OverlevelFill), so an offer that had three cards is today's. The three fixed slots and the full-slot rule stand: no
    //   slot is added, and an offer still shows at most one card per weapon and per tome. 0 keeps the cap.
    // - SweepExperienceShare: the share of the experience still lying on the floor that the floor's end sweeps to the hero
    //   (GroundDrops.CollectAll); 1 is today's whole sweep. Gold is always swept whole.
    // - MagnetRadius (2026-12-07, docs/67 section 14): while the floor's gate boss stands - from its walk out of the gate to
    //   the floor's sweep - the drops that fall are picked up from this far (GroundDrops.SetMagnet), so the boss room's kills
    //   drift to the hero through the fight; the drops lying as it walks out and every hall keep the hero's own reach. 0 is
    //   no magnet.
    public sealed class ProgressionLever
    {
        public FloorDanger Danger = new FloorDanger();
        public float OverlevelShare = Overlevel.Share;
        public float SweepExperienceShare = 1f;
        public float MagnetRadius = DropRule.MagnetRadius;

        public ProgressionLever Copy()
        {
            var copy = (ProgressionLever)MemberwiseClone();
            copy.Danger = Danger?.Copy();
            return copy;
        }

        // The proposal docs/67 section 7 makes, as the scene plays it with development/progression.txt.
        public static ProgressionLever Proposed() => new ProgressionLever();
    }

    // A weapon's or a tome's levels past its last (docs/67): the line or tome card drawn, at the tier drawn, worth Share of
    // itself. Pure, so the scene and the simulation offer the same overlevel card at the same value.
    public static class Overlevel
    {
        // docs/67 section 7's proposal: half a level's worth, the tier's colour kept (a gold overlevel is still twice a green
        // one).
        public const float Share = .5f;

        // Whether a pick of a weapon or tome now standing at this level is an overlevel: it is at or past its last.
        public static bool IsOverlevel(int level, int lastLevel) => level >= lastLevel;

        // The card an overlevel shows: the same id, name, text, stat and limits - so its icon, its words and the telemetry's
        // id are the line's own - each tier's magnitude times share, as an offer of this category draws it.
        public static UpgradeOption Of(UpgradeOption card, float share, OfferCategory category)
        {
            if (card == null)
                throw new ArgumentNullException(nameof(card));
            if (float.IsNaN(share) || share <= 0f || share > 1f)
                throw new ArgumentOutOfRangeException(nameof(share));
            return new UpgradeOption(card.Id, card.DisplayName, card.DescriptionFormat, card.Stat,
                Scaled(card.ModifierFor(UpgradeRarity.Common), share), Scaled(card.ModifierFor(UpgradeRarity.Rare), share),
                Scaled(card.ModifierFor(UpgradeRarity.Epic), share), Scaled(card.ModifierFor(UpgradeRarity.Gold), share),
                card.MaxStacks, card.RequiresId, card.EvolvesFromId, category);
        }

        // One body, never inlined, for the scene's assembly and the simulation's.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float ScaledAmount(float amount, float share) => (float)(amount * share);

        private static StatModifier Scaled(StatModifier modifier, float share) =>
            new StatModifier(modifier.Operation, ScaledAmount(modifier.Amount, share));
    }
}
