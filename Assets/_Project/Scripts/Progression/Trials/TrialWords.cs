using System;
using System.Collections.Generic;
using Cryptforge.Localisation;

namespace Cryptforge.Progression.Trials
{
    // What the trial of the day says (docs/89), the English beside its key as everywhere (Loc); the Turkish waits for the
    // owner. A twist's numbers are its lines' own (TrialCatalogue), so the words cannot promise another run than is played.
    public static class TrialWords
    {
        private static readonly Dictionary<string, (LocText Name, LocText Twist, string Icon)> Kinds =
            new Dictionary<string, (LocText, LocText, string)>
        {
            [TrialCatalogue.GlassHammer] = (new LocText("daily.glass_hammer.name", "Glass Hammer"),
                new LocText("daily.glass_hammer.twist", "Damage +{0:0}%, health -{1:0}%"), "upgrade_damage"),
            [TrialCatalogue.EmberGuest] = (new LocText("daily.ember_guest.name", "Ember Guest"),
                new LocText("daily.ember_guest.twist", "You play Ilya: her area +{0:0}%"), "weapon_staff"),
            [TrialCatalogue.IronShell] = (new LocText("daily.iron_shell.name", "Iron Shell"),
                new LocText("daily.iron_shell.twist", "Armour +{0:0}, walk -{1:0}%"), "upgrade_armor"),
            [TrialCatalogue.EarlyCurse] = (new LocText("daily.early_curse.name", "Early Curse"),
                new LocText("daily.early_curse.twist", "Foes hit +{0:0}%, gold +{1:0}%, your health +{2:0}%"), "upgrade_damage_evolved"),
            [TrialCatalogue.WideFire] = (new LocText("daily.wide_fire.name", "Wide Fire"),
                new LocText("daily.wide_fire.twist", "You play Ilya: area +{0:0}%, attack speed -{1:0}%"), "line_staff_area"),
            [TrialCatalogue.SwiftFeet] = (new LocText("daily.swift_feet.name", "Swift Feet"),
                new LocText("daily.swift_feet.twist", "Walk +{0:0}%, health -{1:0}%"), "upgrade_move_speed"),
            [TrialCatalogue.BorrowedBlades] = (new LocText("daily.borrowed_blades.name", "Borrowed Blades"),
                new LocText("daily.borrowed_blades.twist", "Daggers for your sword: crit +{0:0}%, armour +{1:0}"), "weapon_daggers"),
            [TrialCatalogue.LuckyDay] = (new LocText("daily.lucky_day.name", "Lucky Day"),
                new LocText("daily.lucky_day.twist", "You play Ilya: luck +{0:0}, foes {1:0}% tougher"), "upgrade_luck")
        };

        public static string Title => Loc.Text("daily.title", "Trial of the Day");
        public static string StampsTitle => Loc.Text("daily.stamps_title", "Trial Stamps");
        public static string Stamped => Loc.Text("daily.stamped", "Stamped");

        public static string Name(string kindId) => Kinds.TryGetValue(kindId ?? string.Empty, out var words) ? words.Name.ToString() : string.Empty;

        // The game's own icon a kind's badge shows (UpgradeIconSet); null for a kind this build does not know.
        public static string Icon(string kindId) => Kinds.TryGetValue(kindId ?? string.Empty, out var words) ? words.Icon : null;

        // "Trial of the Day: Glass Hammer".
        public static string CardTitle(TrialKind kind) => Loc.Format("daily.card_title", "Trial of the Day: {0}", Name(kind.Id));

        // What the kind does to the run. The curse's two numbers come first where the kind has one: the modifier's own.
        public static string Twist(TrialKind kind, float curseDamage = .2f, float curseGold = .5f)
        {
            var numbers = new List<object>();
            if (kind.CursesFirstFloor)
            {
                numbers.Add(Percent(curseDamage));
                numbers.Add(Percent(curseGold));
            }
            foreach (TrialLine line in kind.Lines)
            {
                bool share = line.Modifier.Operation != ModifierOperation.Flat || line.Stat == UpgradeStat.CritChance;
                numbers.Add(share ? Percent(line.Modifier.Amount) : Math.Abs(line.Modifier.Amount));
            }
            LocText twist = Kinds[kind.Id].Twist;
            return Loc.Format(twist.Key, twist.English, numbers.ToArray());
        }

        private static float Percent(float share) => (float)Math.Round(Math.Abs(share) * 100f);

        public static string Goal(TrialObjective objective)
        {
            int n = objective.Target;
            switch (objective.Goal)
            {
                case TrialGoal.ClearFoundry: return Loc.Text("daily.goal.clear", "Clear The Foundry");
                case TrialGoal.ClearHealthy: return Loc.Format("daily.goal.clear_healthy", "Clear the floor with {0}%+ health", n);
                case TrialGoal.FellFoes: return Loc.Format("daily.goal.foes", "Fell {0} foes", n);
                case TrialGoal.SkillFoes: return Loc.Format("daily.goal.skill", "Fell {0} foes with your skill", n);
                case TrialGoal.PitFoes: return Loc.Format("daily.goal.pit", "Fell {0} foes with the pit", n);
                case TrialGoal.FellCaptains: return Loc.Format("daily.goal.captains", "Fell {0} elites", n);
                case TrialGoal.GatherGold: return Loc.Format("daily.goal.gold", "Gather {0} gold in the run", n);
                case TrialGoal.ReachLevel: return Loc.Format("daily.goal.level", "Reach level {0}", n);
                case TrialGoal.OpenChests: return n == 1 ? Loc.Text("daily.goal.chest", "Open a chest")
                    : Loc.Format("daily.goal.chests", "Open {0} chests", n);
                default: throw new ArgumentOutOfRangeException(nameof(objective));
            }
        }

        // The card's third line: the goal, and what it pays while the day has no stamp.
        public static string GoalLine(DailyTrial trial, bool stamped) => stamped
            ? Loc.Format("daily.goal_line_done", "Goal: {0}", Goal(trial.Objective))
            : Loc.Format("daily.goal_line", "Goal: {0}  ·  +{1} gold", Goal(trial.Objective), TrialReward.Daily);

        // The HUD's small line beside the floor's clock.
        public static string Hud(TrialProgress progress)
        {
            if (progress.IsMet)
                return Loc.Text("daily.hud_met", "Trial met");
            if (progress.Counts)
                return Loc.Format("daily.hud_count", "Trial {0}/{1}", progress.Value, progress.Objective.Target);
            switch (progress.Objective.Goal)
            {
                case TrialGoal.ClearHealthy:
                    return Loc.Format("daily.hud_healthy", "Trial: gate, {0}% health", progress.Objective.Target);
                case TrialGoal.OpenChests:
                    return Loc.Text("daily.hud_chest", "Trial: a chest");
                default:
                    return Loc.Text("daily.hud_clear", "Trial: the gate");
            }
        }

        // The result's one line. earned: what this run was paid, 0 where the day had its stamp; stamps: the count with it.
        public static string Result(TrialProgress progress, int earned, int stamps)
        {
            if (progress.IsMet && earned > TrialReward.Daily)
                return Loc.Format("daily.result_milestone", "Trial of the Day met: +{0} gold with stamp {1}'s gift", earned, stamps);
            if (progress.IsMet)
                return earned > 0
                    ? Loc.Format("daily.result_met", "Trial of the Day met: +{0} gold", earned)
                    : Loc.Text("daily.result_again", "Trial of the Day met again");
            return progress.Counts
                ? Loc.Format("daily.result_missed_count", "Trial of the Day not met: {0}/{1}", progress.Value, progress.Objective.Target)
                : Loc.Text("daily.result_missed", "Trial of the Day not met");
        }

        // ---- The stamp page. ----

        public static string StampsButton(int count) => Loc.Format("daily.stamps_button", "Stamps\n{0}", count);

        public static string Count(int count) => Loc.Format("daily.stamps_count", "Stamps: {0}", count);

        public static string NextGift(int stamps, int gold) => Loc.Format("daily.stamps_next", "At {0} stamps: +{1} gold", stamps, gold);

        public static string AllGifts => Loc.Text("daily.stamps_all", "Every gift taken");

        public static string PageFoot => Loc.Text("daily.stamps_foot", "One stamp a day. A missed day costs nothing.");

        public static string Today => Loc.Text("daily.today", "Today");

        public static string Date(int day)
        {
            if (!TrialCalendar.TryDate(day, out DateTime date))
                return string.Empty;
            string[] months = Loc.Text("daily.months", "Jan Feb Mar Apr May Jun Jul Aug Sep Oct Nov Dec").Split(' ');
            return Loc.Format("daily.date", "{0} {1}", date.Day, months.Length == 12 ? months[date.Month - 1] : string.Empty);
        }
    }
}
