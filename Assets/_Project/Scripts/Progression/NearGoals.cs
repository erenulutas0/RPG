using System;
using System.Collections.Generic;
using Cryptforge.Core;
using Cryptforge.Progression.Achievements;

namespace Cryptforge.Progression
{
    // A hero of the roster as the goals read it. UnlockFloor's clear unlocks it, with the feat when it names one.
    public readonly struct GoalHero
    {
        public readonly string Id;
        public readonly bool OpenFromStart;
        public readonly int UnlockFloor;
        public readonly HeroUnlockFeat Feat;

        public GoalHero(string id, bool openFromStart, int unlockFloor, HeroUnlockFeat feat)
        {
            Id = id;
            OpenFromStart = openFromStart;
            UnlockFloor = unlockFloor;
            Feat = feat;
        }
    }

    // What this build has to give, and the hero and weapon the goals are read for. Anything null or empty gives no goal.
    public sealed class GoalCatalogue
    {
        public IReadOnlyList<GoalHero> Heroes;
        public IReadOnlyList<RelicOption> Relics;
        public string HeroId;
        public Func<int, bool> HeroHasSkill;
        public string WeaponId;
        public bool FloorsPlaced;
        // Null while the achievements' switch is off.
        public AchievementEngine Achievements;
    }

    // How far the run went, in the chain's own floor numbers. FeatCount: a feat's tally (UnlockFeats).
    public sealed class GoalRun
    {
        public DifficultyTier Tier;
        public int StartFloor = 1;
        public int Floor = 1;
        public int RoomsCleared;
        public int Rooms;
        public Func<HeroUnlockFeat, int> FeatCount;
    }

    // The profile before the run: only what a goal's progress is read from.
    public sealed class GoalMoment
    {
        public int Gold;
        public readonly int[] Materials = new int[GearCurrency.MaterialCount];
        public int Deepest;
        public readonly int[] TierDeepest = new int[DifficultyTiers.Count];
        public readonly bool[] TierCompleted = new bool[DifficultyTiers.Count];
        public readonly HashSet<string> Heroes = new HashSet<string>(StringComparer.Ordinal);
        public readonly Dictionary<string, long> Bests = new Dictionary<string, long>(StringComparer.Ordinal);

        public static GoalMoment Of(PlayerProfile profile, GoalCatalogue catalogue)
        {
            if (profile == null)
                throw new ArgumentNullException(nameof(profile));
            if (catalogue == null)
                throw new ArgumentNullException(nameof(catalogue));
            var moment = new GoalMoment { Gold = profile.Gold, Deepest = profile.DeepestFloorCleared };
            for (int i = 0; i < moment.Materials.Length; i++)
                moment.Materials[i] = profile.Gear.Material((MaterialKind)i);
            for (int i = 0; i < DifficultyTiers.Count; i++)
            {
                moment.TierDeepest[i] = profile.Tiers.DeepestFloorCleared((DifficultyTier)i, catalogue.FloorsPlaced);
                moment.TierCompleted[i] = profile.Tiers.HasCompleted((DifficultyTier)i);
            }
            foreach (string hero in profile.UnlockedHeroIds)
                moment.Heroes.Add(hero);
            if (catalogue.Achievements != null)
            {
                foreach (AchievementDefinition d in AchievementLive.All())
                    if (catalogue.Achievements.TryProgress(d.Id, out long best, out long _))
                        moment.Bests[d.Id] = best;
            }
            return moment;
        }

        // A climb gone on with after a kill (docs/75) loads a profile its earlier floors have already changed: what they
        // opened is taken back, so the result tells of the whole climb. The climb's own depth record is the one thing known
        // from before it (CombatSetup.DeepestFloorClearedAtStart); no tier and no hero can have been past it.
        public void RewindTo(int deepest, IReadOnlyList<GoalHero> heroes)
        {
            if (deepest >= Deepest)
                return;
            Deepest = deepest;
            for (int i = 0; i < TierDeepest.Length; i++)
                TierDeepest[i] = Math.Min(TierDeepest[i], deepest);
            for (int i = 0; heroes != null && i < heroes.Count; i++)
                if (heroes[i].UnlockFloor > deepest)
                    Heroes.Remove(heroes[i].Id);
        }
    }

    // The near goals after a run (docs/88; docs/04's "one more run"): everything the profile can still win, and the best three
    // of it. Pure and in whole numbers, so the same profile and run always give the same three.
    //
    // A goal is listed only when the player can work at it now: the next floor not yet cleared, a tier once every map of the
    // one below is open, skill 3 after skill 2, a strike while no reroll waits. What the run itself completed is listed too,
    // marked Completed; what was won before it never is.
    public static class NearGoals
    {
        public const int Most = 3;
        // Of the three at first asking: how many spend the same gold, and how many of those it can already pay for.
        private const int MostSpending = 2;
        private const int MostReady = 1;
        // An open goal's bar never looks full.
        private const int AlmostWhole = NearGoal.Whole - 1;

        public static IReadOnlyList<NearGoal> For(GoalCatalogue catalogue, GoalMoment before, PlayerProfile after, GoalRun run) =>
            Best(All(catalogue, before, after, run));

        // Every goal, the nearest first.
        public static List<NearGoal> All(GoalCatalogue catalogue, GoalMoment before, PlayerProfile after, GoalRun run)
        {
            if (catalogue == null)
                throw new ArgumentNullException(nameof(catalogue));
            if (before == null)
                throw new ArgumentNullException(nameof(before));
            if (after == null)
                throw new ArgumentNullException(nameof(after));
            run ??= new GoalRun();
            var goals = new List<NearGoal>();
            AddTier(goals, catalogue, before, after, run);
            AddHeroes(goals, catalogue, before, after, run);
            AddSkill(goals, catalogue, before, after, run);
            AddMap(goals, catalogue, before, after, run);
            AddRelics(goals, catalogue, before, after);
            AddStrikes(goals, catalogue, before, after);
            AddAchievements(goals, catalogue, before);
            for (int i = 0; i < goals.Count; i++)
            {
                goals[i].Order = i;
                goals[i].Before = Math.Max(0, Math.Min(goals[i].Before, goals[i].After));
            }
            goals.Sort(Compare);
            return goals;
        }

        // At most three, each of another kind. First with variety - no more than two that the same gold buys, one of them
        // already affordable, and one a floor to clear - then, where that leaves a row empty, whatever is nearest. An unlock
        // the run won always comes in: it is news, not a wish.
        public static IReadOnlyList<NearGoal> Best(IReadOnlyList<NearGoal> all)
        {
            var best = new List<NearGoal>(Most);
            if (all == null)
                return best;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < all.Count && best.Count < Most; i++)
                {
                    if (!best.Exists(g => g.Kind == all[i].Kind) && (pass == 1 || AddsVariety(best, all[i])))
                        best.Add(all[i]);
                }
            }
            best.Sort(Compare);
            return best;
        }

        private static bool AddsVariety(List<NearGoal> best, NearGoal goal)
        {
            if (goal.Spends)
                return best.FindAll(g => g.Spends).Count < MostSpending && !(goal.Ready && best.FindAll(g => g.Ready).Count >= MostReady);
            if (goal.Completed || goal.Floor <= 0)
                return true;
            return !best.Exists(g => !g.Completed && g.Floor == goal.Floor && g.Tier == goal.Tier);
        }

        private static int Compare(NearGoal a, NearGoal b)
        {
            int by = b.Completed.CompareTo(a.Completed);
            if (by == 0 && !a.Completed)
                by = b.After.CompareTo(a.After);
            if (by == 0)
                by = a.Kind.CompareTo(b.Kind);
            return by != 0 ? by : a.Order.CompareTo(b.Order);
        }

        // ---- Floors: the tier, the heroes, a skill not opened yet, the maps. ----

        // The lowest tier not open: the Ascent completed on the one below, once every map of that one is open.
        private static void AddTier(List<NearGoal> goals, GoalCatalogue catalogue, GoalMoment before, PlayerProfile after, GoalRun run)
        {
            for (int i = 1; i < DifficultyTiers.Count; i++)
            {
                var below = (DifficultyTier)(i - 1);
                bool open = after.Tiers.HasCompleted(below);
                if (open && before.TierCompleted[i - 1])
                    continue;
                int finale = DescentStart.FinaleFloorOf(catalogue.FloorsPlaced);
                int record = after.Tiers.DeepestFloorCleared(below, catalogue.FloorsPlaced);
                if (!open && record < DescentStart.DeepestStartOf(catalogue.FloorsPlaced) - 1)
                    return;
                NearGoal goal = ToClear(GoalKind.Tier, finale, below, before.TierDeepest[i - 1], record, run, open);
                goal.Step = i;
                goal.Need = GoalNeed.Ascent;
                goals.Add(goal);
                return;
            }
        }

        private static void AddHeroes(List<NearGoal> goals, GoalCatalogue catalogue, GoalMoment before, PlayerProfile after, GoalRun run)
        {
            for (int i = 0; catalogue.Heroes != null && i < catalogue.Heroes.Count; i++)
            {
                GoalHero hero = catalogue.Heroes[i];
                if (hero.OpenFromStart || string.IsNullOrEmpty(hero.Id) || before.Heroes.Contains(hero.Id))
                    continue;
                bool open = after.HasUnlockedHero(hero.Id);
                if (!open && hero.UnlockFloor > after.DeepestFloorCleared + 1)
                    continue;
                // Any tier's clear unlocks a hero: the run's own is the one to go on.
                NearGoal goal = ToClear(GoalKind.Hero, hero.UnlockFloor, run.Tier, before.Deepest, after.DeepestFloorCleared, run, open);
                goal.Id = hero.Id;
                if (hero.Feat != HeroUnlockFeat.None)
                    WithFeat(goal, hero, run);
                else if (!open && after.DeepestFloorCleared >= hero.UnlockFloor)
                    FromTheStart(goal, run);
                goals.Add(goal);
            }
        }

        // The floor and the feat are asked of one run, so nothing of an earlier run counts: half the bar is this run's way to
        // the floor's end, half its tally.
        private static void WithFeat(NearGoal goal, GoalHero hero, GoalRun run)
        {
            goal.Need = GoalNeed.Feat;
            goal.Feat = hero.Feat;
            goal.CountNeeded = Needed(hero.Feat);
            goal.Count = Math.Max(0, Math.Min(goal.CountNeeded, run.FeatCount != null ? run.FeatCount(hero.Feat) : 0));
            FromTheStart(goal, run);
            if (goal.Completed)
                return;
            int feat = goal.CountNeeded > 0 ? goal.Count * NearGoal.Whole / goal.CountNeeded : 0;
            goal.After = Math.Min(AlmostWhole, (goal.After + feat) / 2);
        }

        // A clear asked again, whatever the record says: only this run's own way to it shows, and none when it began below.
        private static void FromTheStart(NearGoal goal, GoalRun run)
        {
            goal.Before = 0;
            if (!goal.Completed)
                goal.After = run.StartFloor > goal.Floor ? 0 : Way(goal.Floor, 0, run);
        }

        public static int Needed(HeroUnlockFeat feat)
        {
            switch (feat)
            {
                case HeroUnlockFeat.WardenSlamTaken: return HeroUnlock.SlamsNeeded;
                case HeroUnlockFeat.ThreeKillStrikes: return HeroUnlock.ThreeKillStrikesNeeded;
                case HeroUnlockFeat.SwiftElites: return HeroUnlock.SwiftElitesNeeded;
                default: return 0;
            }
        }

        // The hero's next skill not forged: its floor's clear, then the Forge's gold.
        private static void AddSkill(List<NearGoal> goals, GoalCatalogue catalogue, GoalMoment before, PlayerProfile after, GoalRun run)
        {
            if (string.IsNullOrEmpty(catalogue.HeroId) || catalogue.HeroHasSkill == null)
                return;
            for (int slot = HeroSkillUnlock.FirstSlot + 1; slot <= HeroSkillUnlock.LastSlot; slot++)
            {
                if (after.HasForgedSkill(catalogue.HeroId, slot))
                    continue;
                if (!catalogue.HeroHasSkill(slot))
                    return;
                int floor = HeroSkillUnlock.OpeningFloor(slot);
                bool opened = HeroSkillUnlock.IsOpen(slot, after.DeepestFloorCleared);
                NearGoal goal;
                if (opened && HeroSkillUnlock.IsOpen(slot, before.Deepest))
                {
                    goal = ToPay(GoalKind.Skill, HeroSkillUnlock.Price(slot), before.Gold, after.Gold);
                }
                else
                {
                    if (!opened && floor > after.DeepestFloorCleared + 1)
                        return;
                    goal = ToClear(GoalKind.Skill, floor, run.Tier, before.Deepest, after.DeepestFloorCleared, run, opened);
                    goal.Price = HeroSkillUnlock.Price(slot);
                }
                goal.Step = slot;
                goals.Add(goal);
                return;
            }
        }

        // The deepest map this run opened, or the next one: on the tier chosen, then on another open one.
        private static void AddMap(List<NearGoal> goals, GoalCatalogue catalogue, GoalMoment before, PlayerProfile after, GoalRun run)
        {
            bool placed = catalogue.FloorsPlaced;
            int last = DescentStart.DeepestStartOf(placed);
            NearGoal next = null;
            for (int i = -1; i < DifficultyTiers.Count; i++)
            {
                DifficultyTier tier = i < 0 ? after.Tiers.Selected : (DifficultyTier)i;
                if (!after.Tiers.IsOpen(tier) || (i >= 0 && tier == after.Tiers.Selected))
                    continue;
                int record = after.Tiers.DeepestFloorCleared(tier, placed);
                int was = before.TierDeepest[(int)tier];
                int opened = Math.Min(last, record + 1);
                if (opened > Math.Min(last, was + 1))
                {
                    NearGoal won = ToClear(GoalKind.Map, opened - 1, tier, was, record, run, true);
                    won.Step = opened;
                    goals.Add(won);
                    return;
                }
                if (opened < last && next == null)
                {
                    next = ToClear(GoalKind.Map, opened, tier, was, record, run, false);
                    next.Step = opened + 1;
                }
            }
            if (next != null)
                goals.Add(next);
        }

        // A floor to clear: before, the floors cleared of those asked; after, this run's way on it as well.
        private static NearGoal ToClear(GoalKind kind, int floor, DifficultyTier tier, int before, int after, GoalRun run, bool done)
        {
            GoalRun reach = run.Tier == tier ? run : null;
            var goal = new NearGoal
            {
                Kind = kind, Need = GoalNeed.Floor, Floor = floor, Tier = tier, Completed = done,
                Before = Way(floor, before, null),
                After = done ? NearGoal.Whole : Way(floor, after, reach)
            };
            if (reach != null && reach.Floor == floor && reach.Rooms > 0)
            {
                goal.Rooms = reach.Rooms;
                goal.RoomsCleared = Math.Max(0, Math.Min(reach.Rooms, reach.RoomsCleared));
            }
            return goal;
        }

        private static int Way(int floor, int record, GoalRun run)
        {
            if (floor < 1)
                return 0;
            long way = Math.Max(0, Math.Min(record, floor)) * (long)NearGoal.Whole;
            if (run != null)
            {
                long reached = run.Floor > floor ? floor * (long)NearGoal.Whole
                    : Math.Max(0, run.Floor - 1) * (long)NearGoal.Whole +
                      (run.Rooms > 0 ? Math.Max(0, Math.Min(run.Rooms, run.RoomsCleared)) * (long)NearGoal.Whole / run.Rooms : 0);
                way = Math.Max(way, reached);
            }
            return (int)Math.Min(AlmostWhole, way / floor);
        }

        // ---- Gold: a relic, an opened skill, a strike. ----

        private static NearGoal ToPay(GoalKind kind, int price, int before, int after)
        {
            var goal = new NearGoal
            {
                Kind = kind, Need = GoalNeed.Gold, Price = price, GoldLeft = Math.Max(0, price - after),
                Before = Share(before, price), After = Share(after, price)
            };
            Settle(goal);
            return goal;
        }

        private static void Settle(NearGoal goal)
        {
            goal.Ready = goal.GoldLeft == 0 && goal.MaterialLeft == 0;
            goal.Completed = goal.Ready && goal.Before < NearGoal.Whole;
        }

        private static int Share(int have, int needed)
        {
            if (needed <= 0 || have >= needed)
                return NearGoal.Whole;
            return have <= 0 ? 0 : (int)((long)have * NearGoal.Whole / needed);
        }

        // The cheapest relic not owned, as the Forge names it (RelicShop.NextUnlock).
        private static void AddRelics(List<NearGoal> goals, GoalCatalogue catalogue, GoalMoment before, PlayerProfile after)
        {
            RelicOption next = null;
            for (int i = 0; catalogue.Relics != null && i < catalogue.Relics.Count; i++)
            {
                RelicOption relic = catalogue.Relics[i];
                if (relic != null && !after.Owns(relic.Id) && (next == null || relic.Price < next.Price))
                    next = relic;
            }
            if (next == null)
                return;
            NearGoal goal = ToPay(GoalKind.Relic, next.Price, before.Gold, after.Gold);
            goal.Id = next.Id;
            goals.Add(goal);
        }

        // The next strike on the weapon and on each piece worn.
        private static void AddStrikes(List<NearGoal> goals, GoalCatalogue catalogue, GoalMoment before, PlayerProfile after)
        {
            // A reroll waiting to be kept or dropped holds the Anvil (AnvilRefusal.RerollPending).
            if (after.Gear.PendingRerollPiece != null)
                return;
            if (!string.IsNullOrEmpty(catalogue.WeaponId))
            {
                ItemInstance weapon = after.Gear.WeaponGear(catalogue.WeaponId);
                AddStrike(goals, catalogue.WeaponId, weapon?.Level ?? 0, weapon?.Pity ?? 0, before, after);
            }
            for (GearSlot slot = GearSlot.Armour; slot <= GearSlot.Ring; slot++)
            {
                ItemInstance item = after.Gear.Equipped(slot);
                if (item != null)
                    AddStrike(goals, item.ItemId, item.Level, item.Pity, before, after);
            }
        }

        private static void AddStrike(List<NearGoal> goals, string id, int level, int pity, GoalMoment before, PlayerProfile after)
        {
            if (level < 0 || level >= AnvilTable.MaxLevel)
                return;
            NearGoal goal = ToPay(GoalKind.Strike, AnvilTable.GoldCost(level + 1), before.Gold, after.Gold);
            goal.Id = id;
            goal.Step = level + 1;
            goal.ChancePercent = AnvilRule.ChancePercent(level, Math.Max(0, pity), 0, false);
            if (AnvilTable.TryMaterialCost(level + 1, out MaterialKind material, out int amount))
            {
                int have = after.Gear.Material(material);
                goal.Material = material;
                goal.MaterialLeft = Math.Max(0, amount - have);
                // The bar is the shorter of the two: a strike is as near as what it lacks most.
                goal.Before = Math.Min(goal.Before, Share(before.Materials[(int)material], amount));
                goal.After = Math.Min(goal.After, Share(have, amount));
                Settle(goal);
            }
            goals.Add(goal);
        }

        // ---- Achievements: those under way, for the run's hero or any. The earned ones have a card of their own. ----

        private static void AddAchievements(List<NearGoal> goals, GoalCatalogue catalogue, GoalMoment before)
        {
            AchievementEngine engine = catalogue.Achievements;
            if (engine == null)
                return;
            foreach (AchievementDefinition d in AchievementLive.All())
            {
                if (d.Hidden || engine.IsGranted(d.Id) || (d.HeroId != null && d.HeroId != catalogue.HeroId))
                    continue;
                if (!engine.TryProgress(d.Id, out long best, out long threshold) || threshold < AchievementPage.LeastBar || best <= 0)
                    continue;
                before.Bests.TryGetValue(d.Id, out long was);
                goals.Add(new NearGoal
                {
                    Kind = GoalKind.Achievement, Id = d.Id, Need = GoalNeed.Count,
                    Count = (int)Math.Min(best, threshold), CountNeeded = (int)Math.Min(int.MaxValue, threshold),
                    Before = Math.Min(AlmostWhole, Parts(was, threshold)), After = Math.Min(AlmostWhole, Parts(best, threshold))
                });
            }
        }

        private static int Parts(long have, long needed) =>
            have <= 0 ? 0 : have >= needed ? NearGoal.Whole : (int)(have * NearGoal.Whole / needed);
    }
}
