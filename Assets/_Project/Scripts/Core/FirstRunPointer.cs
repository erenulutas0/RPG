using System;
using Cryptforge.Economy;
using Cryptforge.Progression;

namespace Cryptforge.Core
{
    // What the first result points a new player at.
    public enum FirstRunStep
    {
        // The Forge can do nothing yet: another run.
        Retry = 0,
        // An item lies in the bag and nothing is worn in its slot (free).
        Equip = 1,
        Relic = 2,
        Skill = 3,
        // The hero's weapon can be upgraded, and the strike is certain to hold.
        Strike = 4
    }

    public readonly struct FirstRunAdvice
    {
        public readonly FirstRunStep Step;
        // The item, relic or weapon the step is about; null for Retry and Skill.
        public readonly string Id;
        // The skill's slot for Skill, else 0.
        public readonly int Slot;

        public FirstRunAdvice(FirstRunStep step, string id = null, int slot = 0)
        {
            Step = step;
            Id = id;
            Slot = slot;
        }

        public bool PointsAtForge => Step != FirstRunStep.Retry;
    }

    // Which button makes sense after a new player's first run: the Forge only when it can really do something with what the
    // player holds right now, the free thing first and never a strike that could fail; otherwise another run.
    public static class FirstRunPointer
    {
        public static FirstRunAdvice For(PlayerProfile profile, RelicShop relics, Anvil anvil, string heroId,
            Func<int, bool> heroHasSkill, string weaponId)
        {
            if (profile == null)
                throw new ArgumentNullException(nameof(profile));
            ProfileGear gear = profile.Gear;
            for (int i = 0; i < gear.Bag.Count; i++)
                if (!gear.Bag[i].IsWeapon && gear.Equipped(gear.Bag[i].Slot) == null)
                    return new FirstRunAdvice(FirstRunStep.Equip, gear.Bag[i].ItemId);

            RelicOption relic = relics?.NextUnlock;
            if (relic != null && profile.Gold >= relic.Price)
                return new FirstRunAdvice(FirstRunStep.Relic, relic.Id);

            for (int slot = HeroSkillUnlock.FirstSlot + 1; slot <= HeroSkillUnlock.LastSlot; slot++)
                if (heroHasSkill != null && heroHasSkill(slot) &&
                    profile.SkillStatusOf(heroId, slot) == SkillForgeStatus.Affordable)
                    return new FirstRunAdvice(FirstRunStep.Skill, null, slot);

            return CanStrikeForCertain(profile, anvil, weaponId)
                ? new FirstRunAdvice(FirstRunStep.Strike, weaponId)
                : new FirstRunAdvice(FirstRunStep.Retry);
        }

        // The step's id in the telemetry.
        public static string IdOf(FirstRunStep step)
        {
            switch (step)
            {
                case FirstRunStep.Equip: return "equip";
                case FirstRunStep.Relic: return "relic";
                case FirstRunStep.Skill: return "skill";
                case FirstRunStep.Strike: return "strike";
                default: return "retry";
            }
        }

        private static bool CanStrikeForCertain(PlayerProfile profile, Anvil anvil, string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId))
                return false;
            ItemInstance weapon = profile.Gear.WeaponGear(weaponId);
            if (weapon != null)
            {
                if (anvil == null)
                    return false;
                AnvilQuote quote = anvil.Quote(weapon);
                return quote.CanStrike && quote.ChancePercent >= 100;
            }
            // A weapon never struck has no piece until the Anvil opens on it (Anvil.GearForWeapon draws one): read off the
            // table, so looking at the result changes nothing.
            return AnvilTable.BaseChancePercent(1) >= 100 && !AnvilTable.TryMaterialCost(1, out _, out _) &&
                   profile.Gold >= AnvilTable.GoldCost(1);
        }
    }
}
