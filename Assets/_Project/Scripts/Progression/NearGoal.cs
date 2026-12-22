namespace Cryptforge.Progression
{
    // What a near goal gives. The order is the fixed one that decides ties (NearGoals): the rarest unlock first.
    public enum GoalKind
    {
        Tier = 0,
        Hero = 1,
        Skill = 2,
        Map = 3,
        Relic = 4,
        Strike = 5,
        Achievement = 6
    }

    // What the player does for it.
    public enum GoalNeed
    {
        Gold = 0,
        Floor = 1,
        // A floor cleared with a hero's feat done in the same run (HeroUnlock.FeatDone).
        Feat = 2,
        // The whole Ascent on a tier.
        Ascent = 3,
        // An achievement's count, its best in any one run.
        Count = 4
    }

    // One goal of the result screen (docs/88), engine-free: what it gives, how far it stood before the run and stands after
    // it, and what is left. GoalWords says it; the view names the thing and finds its picture.
    public sealed class NearGoal
    {
        public const int Whole = 1000;

        public GoalKind Kind { get; internal set; }
        // The hero's, relic's, item's or achievement's id; null for a skill, a map and a tier.
        public string Id { get; internal set; }
        // The skill's slot, the map's floor, the tier's value or the level a strike aims at; 0 for the rest.
        public int Step { get; internal set; }
        public GoalNeed Need { get; internal set; }

        // Parts of Whole. Before never passes After, and a goal still open never reads whole.
        public int Before { get; internal set; }
        public int After { get; internal set; }
        // This run closed it: the unlock came, or the gold (and the material) now suffice.
        public bool Completed { get; internal set; }
        // The gold and the material are in hand: it waits at the Forge or the Anvil.
        public bool Ready { get; internal set; }

        // Gold: the price and what is short of it; a strike's material short, and its chance to hold.
        public int Price { get; internal set; }
        public int GoldLeft { get; internal set; }
        public MaterialKind Material { get; internal set; }
        public int MaterialLeft { get; internal set; }
        public int ChancePercent { get; internal set; }

        // Floor, feat and Ascent: the floor to clear and the tier it is cleared on; this run's rooms on it (0 when it did not
        // reach it, or played another tier).
        public int Floor { get; internal set; }
        public DifficultyTier Tier { get; internal set; }
        public int RoomsCleared { get; internal set; }
        public int Rooms { get; internal set; }
        public Core.HeroUnlockFeat Feat { get; internal set; }

        // A feat's tally in this run, or an achievement's best run, and what it takes.
        public int Count { get; internal set; }
        public int CountNeeded { get; internal set; }

        public bool Spends => Kind == GoalKind.Relic || Kind == GoalKind.Strike || (Kind == GoalKind.Skill && Need == GoalNeed.Gold);

        public bool IsSame(NearGoal other) => other != null && Kind == other.Kind && Id == other.Id && Step == other.Step;

        internal int Order;
    }
}
