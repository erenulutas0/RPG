using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Trials
{
    // docs/89: the eight kinds, each two goals. The numbers were read with DailyTrialResearch (Tools/CombatChecks): every goal
    // is met in one try by a player with nothing (no gear, no relic, skill 1 alone) about as often as docs/89's table says.
    // A kind's place in All and its goals' order decide the calendar: a change to either gives every coming day another
    // trial, so append, never reorder, and raise TrialCalendar.Version when a day must change.
    public static class TrialCatalogue
    {
        public const string Vanguard = "hero_vanguard";
        public const string Ilya = "hero_cinder_arcanist";
        public const string Daggers = "weapon_daggers";
        // Data/Floors/Modifier_CursedGold.asset, the Quicksilver Vaults' modifier.
        public const string CursedGold = "modifier_cursed_gold";

        public const string GlassHammer = "trial_glass_hammer";
        public const string IronShell = "trial_iron_shell";
        public const string EarlyCurse = "trial_early_curse";
        public const string EmberGuest = "trial_ember_guest";
        public const string SwiftFeet = "trial_swift_feet";
        public const string BorrowedBlades = "trial_borrowed_blades";
        public const string WideFire = "trial_wide_fire";
        public const string LuckyDay = "trial_lucky_day";

        private static TrialLine Times(UpgradeStat stat, float amount) => new TrialLine(stat, ModifierOperation.Multiply, amount);

        private static TrialLine Plus(UpgradeStat stat, float amount) => new TrialLine(stat, ModifierOperation.Flat, amount);

        private static TrialObjective To(TrialGoal goal, int target = 1) => new TrialObjective(goal, target);

        private static readonly TrialKind[] Kinds =
        {
            new TrialKind(GlassHammer, Vanguard, null, false,
                new[] { Times(UpgradeStat.Damage, .5f), Times(UpgradeStat.MaxHealth, -.3f) },
                To(TrialGoal.ClearFoundry), To(TrialGoal.SkillFoes, 15)),
            new TrialKind(EmberGuest, Ilya, null, false,
                new[] { Times(UpgradeStat.Area, .25f) },
                To(TrialGoal.ClearFoundry), To(TrialGoal.FellFoes, 600)),
            new TrialKind(IronShell, Vanguard, null, false,
                new[] { Plus(UpgradeStat.Armor, 50f), Times(UpgradeStat.MoveSpeed, -.15f) },
                To(TrialGoal.ClearHealthy, 50), To(TrialGoal.SkillFoes, 20)),
            new TrialKind(EarlyCurse, Vanguard, null, true,
                new[] { Times(UpgradeStat.MaxHealth, .1f) },
                To(TrialGoal.GatherGold, 200), To(TrialGoal.ClearFoundry)),
            new TrialKind(WideFire, Ilya, null, false,
                new[] { Times(UpgradeStat.Area, .4f), Times(UpgradeStat.AttackSpeed, -.15f) },
                To(TrialGoal.FellFoes, 700), To(TrialGoal.ClearHealthy, 50)),
            new TrialKind(SwiftFeet, Vanguard, null, false,
                new[] { Times(UpgradeStat.MoveSpeed, .3f), Times(UpgradeStat.MaxHealth, -.1f) },
                To(TrialGoal.PitFoes, 2), To(TrialGoal.ReachLevel, 25)),
            new TrialKind(BorrowedBlades, Vanguard, Daggers, false,
                new[] { Plus(UpgradeStat.CritChance, .2f), Plus(UpgradeStat.Armor, 25f) },
                To(TrialGoal.FellCaptains, 2), To(TrialGoal.FellFoes, 600)),
            new TrialKind(LuckyDay, Ilya, null, false,
                new[] { Plus(UpgradeStat.Luck, 40f), Times(UpgradeStat.Difficulty, .1f) },
                To(TrialGoal.OpenChests), To(TrialGoal.ReachLevel, 28))
        };

        public static IReadOnlyList<TrialKind> All => Kinds;

        // The kind of this id, or null: a stamp or a climb of another build may name one this build does not have.
        public static TrialKind Find(string id)
        {
            for (int i = 0; i < Kinds.Length; i++)
                if (string.Equals(Kinds[i].Id, id, StringComparison.Ordinal))
                    return Kinds[i];
            return null;
        }
    }
}
