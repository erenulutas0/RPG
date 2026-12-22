using Cryptforge.Localisation;

namespace Cryptforge.Progression
{
    // A near goal's words (docs/88), in the language the game speaks. Plain: what it gives, and what is left. Pure, so
    // CombatChecks reads every one of them.
    public static class GoalWords
    {
        public static string Heading => Loc.Text("goals.heading", "Next goals");

        // The Forge's gold beside the heading, as the forge's hint said it.
        public static string ForgeGold(int gold) => Loc.Format("goals.forge_gold", "Forge gold: {0}", GearText.Gold(gold));

        // name: the hero's, the map's, the tier's, the skill's, the relic's, the piece's or the achievement's.
        public static string Title(NearGoal goal, string name)
        {
            switch (goal.Kind)
            {
                case GoalKind.Tier: return Loc.Format("goals.tier", "New difficulty: {0}", name);
                case GoalKind.Hero: return Loc.Format("goals.hero", "New hero: {0}", name);
                case GoalKind.Skill: return Loc.Format("goals.skill", "New skill: {0}", name);
                case GoalKind.Map: return Loc.Format("goals.map", "New map: {0}", name);
                case GoalKind.Relic: return Loc.Format("goals.relic", "New relic: {0}", name);
                case GoalKind.Strike: return Loc.Format("goals.strike", "Upgrade: {0} {1}", name, GearText.Level(goal.Step));
                default: return Loc.Format("goals.achievement", "Achievement: {0}", name);
            }
        }

        // tier: the name of the tier the floor is asked on. small: a row of one line, without this run's own count.
        public static string Left(NearGoal goal, string tier, bool small)
        {
            if (goal.Completed && !goal.Ready)
                return goal.Kind == GoalKind.Skill
                    ? Loc.Format("goals.opened_skill", "Opened! Forge it for {0} gold", GearText.Gold(goal.Price))
                    : Loc.Text("goals.opened", "Opened!");
            switch (goal.Need)
            {
                case GoalNeed.Gold: return Gold(goal);
                case GoalNeed.Feat: return Feat(goal, small);
                case GoalNeed.Ascent: return Loc.Format("tier.unlock_hint", "Complete the Ascent on {0}", tier);
                case GoalNeed.Count: return Loc.Format("goals.left_count", "Best run: {0} / {1}", goal.Count, goal.CountNeeded);
                default:
                    // Another tier than the one asked on every other row is named: its record is its own.
                    if (goal.Kind == GoalKind.Map && goal.Tier != DifficultyTier.Forged)
                        return Loc.Format("goals.left_floor_tier", "Clear floor {0} on {1}", goal.Floor, tier);
                    return small || goal.RoomsCleared <= 0
                        ? Loc.Format("goals.left_floor", "Clear floor {0}", goal.Floor)
                        : Loc.Format("goals.left_floor_rooms", "Clear floor {0} (this run: {1} / {2} rooms)", goal.Floor,
                            goal.RoomsCleared, goal.Rooms);
            }
        }

        private static string Gold(NearGoal goal)
        {
            if (goal.Ready)
            {
                if (goal.Kind != GoalKind.Strike)
                    return Loc.Text("goals.ready_forge", "Ready at the Relic Forge");
                return goal.ChancePercent >= 100
                    ? Loc.Text("goals.ready_anvil", "Ready at the Anvil")
                    : Loc.Format("goals.ready_anvil_chance", "Ready at the Anvil: {0} to hold", GearText.Percent(goal.ChancePercent));
            }
            if (goal.MaterialLeft <= 0)
                return Loc.Format("goals.left_gold", "{0} gold to go", GearText.Gold(goal.GoldLeft));
            string material = GearText.MaterialName(goal.Material);
            return goal.GoldLeft <= 0
                ? Loc.Format("goals.left_material", "{0} {1} to go", goal.MaterialLeft, material)
                : Loc.Format("goals.left_both", "{0} gold and {1} {2} to go", GearText.Gold(goal.GoldLeft), goal.MaterialLeft, material);
        }

        private static string Feat(NearGoal goal, bool small)
        {
            if (small)
                return Loc.Format("goals.feat_small", "Clear floor {0} with its feat: {1} / {2}", goal.Floor, goal.Count, goal.CountNeeded);
            switch (goal.Feat)
            {
                case Core.HeroUnlockFeat.WardenSlamTaken:
                    return Loc.Format("goals.feat_slam", "Clear floor {0} after a Warden slam lands on you", goal.Floor);
                case Core.HeroUnlockFeat.ThreeKillStrikes:
                    return Loc.Format("goals.feat_strikes", "Clear floor {0}, {1} strikes felling three each (this run: {2})", goal.Floor,
                        goal.CountNeeded, goal.Count);
                default:
                    return Loc.Format("goals.feat_elites", "Clear floor {0}, {1} elites felled within 10s (this run: {2})", goal.Floor,
                        goal.CountNeeded, goal.Count);
            }
        }
    }
}
