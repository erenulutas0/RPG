using System.Globalization;
using System.Text;
using Cryptforge.Arena;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.LeagueSim;

// LIST-8 task 143 (docs/274): a season played before it is played. A thousand players, three months, those who stop and those who cheat. Unlike
// LeagueSimulation next door nothing of the arena is stood in for: the offers are Matchmaking's, the hidden rating is Glicko, the week is Leagues', and every
// fight is the duel itself (DuelCore, best of three) under the first release's table. Invented are the people: how good their builds are, how fast they
// learn, how often they play and when they stop. Deterministic for a seed.
public static class SeasonSimulation
{
    // Share of the players (per cent), days a week, fights on such a day, and how much sooner or later than the mean such a player stops.
    public sealed record Habit(string Name, int Share, int Days, int Fights, double Leaves);

    public static readonly Habit[] Habits =
    {
        new("once a week", 20, 1, 1, 1.5), new("one a day", 30, 7, 1, 1.1), new("four days, every ticket", 30, 4, 5, 0.8), new("every ticket", 20, 7, 5, 0.5)
    };

    // How somebody plays the ladder. OpenDoor: the worst defence there is, so the hidden rating falls and the offers grow easy. Reads: takes the weakest
    // defence of the three on offer, then asks for three others. Shops: asks for new offers until one holds a defence of the weakest quarter. Rests: stays away in a season's last week
    // once it has risen. Thinks: no cheat but a clever person, who keeps three builds as good as their own and sends the one that does best against the
    // build on the card. Answers: a program that plays the duel against every build on offer beforehand (the card shows it whole) and sends the best answer of all.
    // Where the build is settled before the offer, the thinker settles the best of the three, and the program the best build there is and asks until a foe is on offer whom it beats nine times of ten.
    // Feeds: three more accounts of its own with the worst defence there is; each is kept near the owner's rating (they attack well when below it), seeks him out and loses to him, and he seeks them.
    // Sinks: the same three lose to everybody, he throws fights away whenever his rating is above theirs, and the four meet where few others are.
    // Copies: no program and no cheat, but somebody who has read which build is the best and attacks with it from the first day; takes any foe, as the honest do.
    // Waits: the program where the build is settled first, played harder: it settles the one of the sixty best that beats most of yesterday's cards, and keeps its ticket
    // unless a foe is on offer whom it beats nine times of ten (Settings.Sure).
    // Dives: where only the first fights of a week count, it attacks with the worst build in all the others, so that its hidden rating falls and the next week's foes are easier.
    public enum Way { Honest, OpenDoor, Reads, Shops, Rests, Thinks, Answers, Feeds, Sinks, Copies, Waits, Dives }

    // What the rules could be instead (docs/274 section 4). The default is the code's own (Leagues).
    // BuildFirst: the attack build is settled before the offer is seen, so that nobody can answer what the card shows.
    // Asks: so many new offers a day beside those that were used up. The server allows twenty offers a day in all (FightService.MaxOfferedPerDay); twelve hold real foes only,
    // since nobody is offered twice a day and twenty on either side of a rating are looked at.
    // Dealt: one foe is given, the first of the three, and none is chosen or asked for again (with Asks at nought).
    // Counted: so many fights of a week count, the first ones, or the best ones (Best). ByRating: a win is worth one, two or three points by the foe's hidden rating (Worth).
    public sealed record Ladder(string Name, int FloorBelow = Leagues.MinPointsToRise, int FloorAbove = Leagues.MinPointsToRise, bool OnlyLosersFall = false,
        int RisePercent = Leagues.MovePercent, bool AbsentFall = false, int GroupSize = Leagues.GroupSize, bool Reset = true, int OpensAt = 0, int Counted = int.MaxValue, bool ByRating = false, bool BuildFirst = false, bool Best = false, int Asks = 12, bool Dealt = false)
    {
        public static readonly Ladder Today = new("today");
    }

    // Sure: how often the patient program wants to beat a foe before it spends a ticket on him. Spends: it asks for one until its asking is used up, but lets no
    // ticket go to waste: then it fights the one of the three whom it beats most often. Who thinks asks at all only so.
    public sealed record Settings(int Seed, int Players = 1000, int Weeks = 13, int Newcomers = 0, bool NobodyStops = false, bool Settled = false,
        Way Cheat = Way.Honest, int Cheats = 0, Ladder? Ladder = null, double Sure = 0.9, bool Spends = false);

    public const int Alts = 3;

    public sealed class Player
    {
        public int Id, Came, Owner = -1;
        // Its own luck in living: a cheat and his honest twin are the same person in the same world.
        public Random Dice = new(0);
        // How good its builds are now, and on its first day: who stays longer has learned more, so the comparisons go by the first.
        public double Skill, Born;
        public Habit Habit = Habits[0];
        public Way Way;
        public bool Marked, Gone;
        public int Attack, Defence;
        // Two more builds of a week, for those who choose between their own.
        public int Second, Third;
        public Glicko Glicko = Glicko.New;
        public int LastDay = -1;
        public int League, Season = 1;
        // This week.
        public int Group, Points, Wins, Losses;
        // What each fight of the week brought.
        public readonly List<int> Got = new();
        public int Day = -1, Asked;
        public readonly List<int> Offer = new();
        public readonly HashSet<int> Offered = new();
        // The whole time.
        public int Seals, Scrolls, WeeksPlayed, Best, PointsAll, ByDefence, Won, Fought;
        public double SkillAll;
        public readonly List<int> Frames = new();
        // The league of each week it fought in; the falls, and those of a week with more wins than losses.
        public readonly Dictionary<int, int> LeagueOf = new();
        public int Falls, FallsAhead, Turns, Way1;
    }

    public sealed class Week
    {
        public int Active, Fights, AgainstRivals, AgainstGone, Up, Down, Zero;
        public readonly int[] Players = new int[Leagues.Count], Groups = new int[Leagues.Count];
        // By league: the entries of a table that are people, and the points a place at the edge of the rise took.
        public readonly double[] People = new double[Leagues.Count];
    }

    public sealed record Report(Settings Settings, List<Player> Players, List<Week> Weeks, List<AbuseSignals.Fight> Fights);

    // The builds everybody picks from, the best last, with how often each wins against the others.
    public sealed class Builds
    {
        public const int Count = 240;
        public readonly ArenaFighter[] Fighters;
        public readonly double[] Wins;

        // rounds: how often each meets each of the 240 to find its place. Eight are 1,920 fights a build, which leave its share uncertain by one of 100; with sixty fights (6 of
        // 100, as wide as the builds differ) the order was half chance.
        public Builds(int seed, ArenaRules rules, int rounds)
        {
            ArenaFighter[] all = Enumerable.Range(0, Count).Select(i => ArenaResolver.Resolve(ArenaRivals.Ranked(seed, i, rules), rules)).ToArray();
            var wins = new double[Count];
            var random = new Random(seed);
            for (int i = 0; i < Count; i++)
                for (int k = 0; k < rounds * Count; k++)
                    wins[i] += DuelCore.BestOfThree(all[i], all[k % Count], random.Next()).Winner switch { 0 => 1, 1 => 0, _ => 0.5 };
            int[] order = Enumerable.Range(0, Count).OrderBy(i => wins[i]).ToArray();
            Fighters = order.Select(i => all[i]).ToArray();
            Wins = order.Select(i => wins[i] / (rounds * Count)).ToArray();
        }

        // The build a program finds that plays the duel core beforehand: all 240 against this defence, the best dozen again. And how often it wins.
        public sealed record Reply(int Build, double Wins);
        private readonly Reply?[] _answers = new Reply?[Count];

        public Reply Answer(int defence)
        {
            if (_answers[defence] is { } known)
                return known;
            var random = new Random(defence);
            double Score(int build, int fights) => Enumerable.Range(0, fights).Sum(_ => DuelCore.BestOfThree(Fighters[build], Fighters[defence], random.Next()).Winner switch { 0 => 1, 1 => 0, _ => 0.5 }) / fights;
            int[] best = Enumerable.Range(0, Count).Select(b => (b, Wins: Score(b, 8))).OrderByDescending(x => x.Wins).ThenBy(x => x.b).Take(12).Select(x => x.b).ToArray();
            Reply answer = best.Select(b => new Reply(b, Score(b, 60))).OrderByDescending(x => x.Wins).ThenBy(x => x.Build).First();
            // Worked out alike by whichever world asks first.
            _answers[defence] = answer;
            return answer;
        }

        // How often one build wins against another, sixty times played; kept with one added, so that nought is not asked yet.
        private readonly double[,] _against = new double[Count, Count];

        public double Against(int build, int defence)
        {
            if (_against[build, defence] > 0)
                return _against[build, defence] - 1;
            var random = new Random(build * Count + defence);
            double wins = Enumerable.Range(0, 60).Sum(_ => DuelCore.BestOfThree(Fighters[build], Fighters[defence], random.Next()).Winner switch { 0 => 1, 1 => 0, _ => 0.5 }) / 60;
            _against[build, defence] = wins + 1;
            return wins;
        }

        // One fight between two builds. Each pair is fought thirty-two times at most and every later fight is one of those, drawn anew: millions of
        // fights are played over the same 57,600 pairs. 0 not fought yet, else the winner and one.
        private const int Kept = 32;
        private readonly sbyte[] _fought = new sbyte[Count * Count * Kept];

        public int Fight(int attack, int defence, int roll)
        {
            int at = (attack * Count + defence) * Kept + roll;
            if (_fought[at] == 0)
                _fought[at] = (sbyte)(1 + DuelCore.BestOfThree(Fighters[attack], Fighters[defence], new Random(at).Next()).Winner);
            return _fought[at] - 1;
        }

        public int Fight(int attack, int defence, Random random) => Fight(attack, defence, random.Next(Kept));

        public int Near(double skill, Random random) => Math.Clamp((int)((skill + (random.NextDouble() - 0.5) * 0.2) * Count), 0, Count - 1);
    }

    // For a test that asks for the rules of the season and not for its numbers.
    public static int Rounds = 8;
    private static readonly Lazy<Builds> Library = new(() => new Builds(7, ArenaRules.FirstRelease, Rounds));

    // Of a hundred who fought in one week, so many are there the next: half are lost at once, those who stay longer stay longer still. A guess.
    private static double Stays(int age) => age switch { 0 => 0.50, 1 => 0.70, 2 => 0.78, 3 => 0.83, 4 => 0.86, _ => 0.90 };

    public static Report Run(Settings settings)
    {
        Ladder ladder = settings.Ladder ?? Ladder.Today;
        var random = new Random(settings.Seed);
        Builds builds = Library.Value;
        var players = new List<Player>();
        void Come(int count, int week)
        {
            for (int i = 0; i < count; i++)
            {
                var dice = new Random(settings.Seed * 1000003 + week * 10007 + i);
                int roll = dice.Next(100), k = 0;
                for (int sum = Habits[0].Share; roll >= sum && k < Habits.Length - 1; sum += Habits[k].Share)
                    k++;
                players.Add(new Player { Id = players.Count, Came = week, Dice = dice, Born = settings.Settled ? 0.97 : dice.NextDouble(), Habit = Habits[k] });
                players[^1].Skill = players[^1].Born;
            }
        }
        Come(settings.Players, 0);
        // The cheats: people who play a lot, of every skill. Twins are marked in every world, so a world without cheats measures the same people.
        foreach (Player p in players.Where(p => p.Habit.Fights == 5).Take(settings.Cheats).ToList())
        {
            (p.Marked, p.Way) = (true, settings.Cheat);
            if (settings.Cheat is Way.Feeds or Way.Sinks)
                for (int a = 0; a < Alts; a++)
                    players.Add(new Player { Id = players.Count, Owner = p.Id, Habit = Habits[3], Way = settings.Cheat, Dice = new Random(p.Id * 7 + a) });
        }

        var weeks = new List<Week>();
        (double Key, Player P)[] above = new (double, Player)[20], below = new (double, Player)[20];
        // What the operator's report on cheats would read.
        var fights = new List<AbuseSignals.Fight>();
        for (int week = 0; week < settings.Weeks; week++)
        {
            if (week > 0 && settings.Newcomers > 0)
                Come(settings.Newcomers, week);
            var now = new Week();
            int season = week / Leagues.WeeksPerSeason + 1;
            var groups = new List<List<Player>>();
            var open = new Dictionary<int, int>();
            var turns = new List<(int Day, Player P)>();
            foreach (Player p in players)
            {
                (p.Group, p.Points, p.Wins, p.Losses) = (-1, 0, 0, 0);
                p.Got.Clear();
                // The soft reset, as LeagueService.LeagueFor counts it: one down for each season begun since.
                for (; p.Season < season; p.Season++)
                    p.League = ladder.Reset ? Leagues.AfterSeason(p.League) : p.League;
                int age = week - p.Came;
                double leaves = p.Dice.NextDouble(), rests = p.Dice.NextDouble(), learns = p.Dice.NextDouble();
                // Cheats and their twins stay to the end, like everyone's own alts: it is the way that is measured, not the wish to go.
                if (age > 0 && !p.Gone && !p.Marked && p.Owner < 0 && !settings.NobodyStops && leaves < (1 - Stays(age - 1)) * p.Habit.Leaves)
                    p.Gone = true;
                p.Skill = p.Owner >= 0 ? 0 : p.Skill + (1 - p.Skill) * 0.1 * learns * (p.Gone ? 0 : 1);
                int attack = builds.Near(p.Skill, p.Dice), defends = builds.Near(p.Skill, p.Dice);
                if (!p.Gone && p.Way == Way.Waits)
                    p.Defence = defends;
                else if (!p.Gone)
                    (p.Attack, p.Defence) = (p.Owner >= 0 ? 0 : p.Way == Way.Copies ? Builds.Count - 1 : attack, p.Way == Way.OpenDoor || p.Owner >= 0 ? 0 : defends);
                if (p.Way == Way.Thinks)
                {
                    var own = new Random(settings.Seed * 31 + week * 1009 + p.Id);
                    (p.Second, p.Third) = (builds.Near(p.Skill, own), builds.Near(p.Skill, own));
                }
                bool last = week % Leagues.WeeksPerSeason == Leagues.WeeksPerSeason - 1;
                int[] days = Enumerable.Range(0, 7).OrderBy(_ => p.Dice.Next()).Take(p.Habit.Days).ToArray();
                if (p.Gone || !p.Marked && p.Owner < 0 && rests < 0.12 || p.Way == Way.Rests && last && p.League > 0)
                    continue;
                foreach (int day in days)
                    for (int f = 0; f < p.Habit.Fights; f++)
                        turns.Add((day, p));
            }
            foreach (var day in turns.GroupBy(t => t.Day).OrderBy(g => g.Key))
                foreach (Player p in day.Select(t => t.P).OrderBy(_ => random.Next()).ToList())
                    Turn(p, week * 7 + day.Key);

            Close(week, season);
            weeks.Add(now);

            void Join(Player p)
            {
                if (p.Group >= 0)
                    return;
                if (!open.TryGetValue(p.League, out int g) || groups[g].Count >= ladder.GroupSize)
                {
                    g = groups.Count;
                    groups.Add(new List<Player>());
                    open[p.League] = g;
                }
                p.Group = g;
                groups[g].Add(p);
            }

            static void Keep((double Key, Player P)[] kept, ref int count, Player o, double key)
            {
                if (count == kept.Length && key >= kept[^1].Key)
                    return;
                int i = count == kept.Length ? count - 1 : count++;
                for (; i > 0 && kept[i - 1].Key > key; i--)
                    kept[i] = kept[i - 1];
                kept[i] = (key, o);
            }

            // As FightService makes an offer: three near the rating, drawn from the nearest twelve of twenty on either side, nobody twice a day.
            void NewOffer(Player p)
            {
                double at = p.Glicko.Rating;
                // The twenty nearest from the rating up and the twenty below it, of equal ones the first in the list.
                int up = 0, down = 0;
                foreach (Player o in players)
                {
                    if (o == p)
                        continue;
                    double rating = o.Glicko.Rating;
                    if (rating >= at)
                        Keep(above, ref up, o, rating);
                    else
                        Keep(below, ref down, o, -rating);
                }
                var near = above.Take(up).Concat(below.Take(down)).Select(x => new Matchmaking.Candidate(x.P.Id.ToString(CultureInfo.InvariantCulture), x.P.Glicko.Rating)).ToList();
                var not = new HashSet<string>(p.Offered.Select(i => i < 0 ? Matchmaking.Rival(-1 - i) : i.ToString(CultureInfo.InvariantCulture)));
                p.Offer.Clear();
                foreach (string id in Matchmaking.Offer(at, near, not, random.Next, 1000).Take(ladder.Dealt ? 1 : Matchmaking.OfferSize))
                {
                    // A rival is kept as a number below zero.
                    int o = id.StartsWith("rival-", StringComparison.Ordinal) ? -1 - int.Parse(id.AsSpan(6), CultureInfo.InvariantCulture) : int.Parse(id, CultureInfo.InvariantCulture);
                    p.Offer.Add(o);
                    p.Offered.Add(o);
                }
            }

            void Turn(Player p, int day)
            {
                if (p.Day != day)
                {
                    p.Day = day;
                    p.Asked = 0;
                    if (p.Way == Way.Waits && ladder.BuildFirst)
                    {
                        var cards = p.Offered.Where(o => o >= 0).Select(o => players[o].Defence).ToList();
                        p.Attack = cards.Count == 0 ? Builds.Count - 1 : Enumerable.Range(Builds.Count - 60, 60).OrderByDescending(b => cards.Count(d => builds.Against(b, d) >= settings.Sure)).ThenByDescending(b => cards.Sum(d => builds.Against(b, d))).First();
                    }
                    p.Offer.Clear();
                    p.Offered.Clear();
                }
                if (p.Offer.Count == 0)
                    NewOffer(p);
                bool Mine(int o) => o >= 0 && (players[o].Owner == p.Id || players[o].Id == p.Owner);
                // Another account of his: below its owner it wins with the best build, to be offered to him again; else it seeks him out and loses.
                bool climbs = p.Way == Way.Feeds && p.Owner >= 0 && p.Glicko.Rating < players[p.Owner].Glicko.Rating - 40;
                if (p.Owner >= 0)
                    (p.Attack, p.Defence) = (climbs ? Builds.Count - 1 : 0, 0);
                // He goes down to them: with the worst build against anybody else while he stands above the highest of the three.
                bool throws = p.Way == Way.Sinks && p.Owner < 0 && p.Glicko.Rating > players.Where(o => o.Owner == p.Id).Max(o => o.Glicko.Rating);
                bool Asking() => p.Way switch
                {
                    Way.Feeds or Way.Sinks => !climbs && !p.Offer.Any(Mine),
                    Way.Shops => !p.Offer.Any(o => o >= 0 && players[o].Defence < Builds.Count / 4),
                    Way.Reads => p.Offer.Count < 3,
                    Way.Answers => ladder.BuildFirst && !p.Offer.Any(o => o >= 0 && builds.Against(Builds.Count - 1, players[o].Defence) >= 0.9),
                    // Who thinks asks as the sparing program does, for the best of his own three.
                    Way.Thinks => settings.Spends && ladder.BuildFirst && !p.Offer.Any(o => o >= 0 && builds.Against(Sent(p, players[o]), players[o].Defence) >= settings.Sure),
                    Way.Waits => ladder.BuildFirst && !p.Offer.Any(o => o >= 0 && builds.Against(p.Attack, players[o].Defence) >= settings.Sure),
                    _ => false,
                };
                for (; p.Asked < ladder.Asks && Asking(); p.Asked++)
                    NewOffer(p);
                if (p.Way == Way.Waits && !settings.Spends && Asking())
                    return;
                var real = p.Offer.Where(o => o >= 0).ToList();
                int foe = !climbs && p.Offer.Any(Mine) ? p.Offer.First(Mine)
                    : real.Count == 0 ? p.Offer[random.Next(p.Offer.Count)]
                    : p.Way is Way.Reads or Way.Shops ? real.OrderBy(o => players[o].Defence).First()
                    : p.Way is Way.Answers or Way.Thinks or Way.Waits ? real.OrderByDescending(o => builds.Against(Sent(p, players[o]), players[o].Defence)).First() : real[random.Next(real.Count)];
                p.Offer.Remove(foe);
                Player? them = foe >= 0 ? players[foe] : null;
                int defence = them is null ? -foe % Builds.Count : them.Defence;
                bool dives = p.Way == Way.Dives && p.Got.Count >= ladder.Counted;
                int attacks = dives || throws && them is not null && !Mine(foe) ? 0 : them is null ? p.Attack : Sent(p, them);
                int winner = builds.Fight(attacks, defence, random);
                now.Fights++;
                now.AgainstRivals += them is null ? 1 : 0;
                now.AgainstGone += them is { Gone: true } ? 1 : 0;
                Join(p);
                int before = Counts(ladder, p.Got);
                p.Got.Add(Worth(ladder, winner, them?.Glicko.Rating));
                p.Points += Counts(ladder, p.Got) - before;
                (p.Wins, p.Losses, p.Fought, p.Won) = (p.Wins + (winner == 0 ? 1 : 0), p.Losses + (winner == 1 ? 1 : 0), p.Fought + 1, p.Won + (winner == 0 ? 1 : 0));
                if (them is null)
                    return;
                fights.Add(new AbuseSignals.Fight(p.Id.ToString(CultureInfo.InvariantCulture), foe.ToString(CultureInfo.InvariantCulture), winner, Leagues.Epoch.AddDays(day)));
                double score = winner switch { 0 => 1, 1 => 0, _ => 0.5 };
                Glicko mine = p.Glicko.Idle(Idle(p)), theirs = them.Glicko.Idle(Idle(them));
                (p.Glicko, them.Glicko, p.LastDay, them.LastDay) = (mine.After(theirs, score), theirs.After(mine, 1 - score), day, day);
                if (them.Group < 0)
                    return;
                them.Points += winner == 1 ? Leagues.DefenceWin : 0;
                them.ByDefence += winner == 1 ? Leagues.DefenceWin : 0;
                (them.Wins, them.Losses) = (them.Wins + (winner == 1 ? 1 : 0), them.Losses + (winner == 0 ? 1 : 0));
                int Idle(Player x) => x.LastDay < 0 ? 0 : Math.Max(0, day - x.LastDay - 1);
            }

            // The build that goes out against this foe.
            int Sent(Player p, Player them) => ladder.BuildFirst ? p.Way switch { Way.Answers => Builds.Count - 1, Way.Thinks => Math.Max(p.Attack, Math.Max(p.Second, p.Third)), _ => p.Attack }
                : p.Way == Way.Answers ? builds.Answer(them.Defence).Build
                : p.Way == Way.Thinks ? new[] { p.Attack, p.Second, p.Third }.OrderByDescending(b => builds.Against(b, them.Defence)).First() : p.Attack;

            void Close(int closed, int ofSeason)
            {
                int[] stood = Enumerable.Range(0, Leagues.Count).Select(l => groups.Where(g => g[0].League == l).Sum(g => g.Count)).ToArray();
                foreach (List<Player> members in groups)
                {
                    int league = members[0].League;
                    var table = Leagues.Standings($"w{closed}-l{league}-g{groups.IndexOf(members)}-{settings.Seed}",
                        members.Select(m => new Leagues.Entry("p" + m.Id.ToString(CultureInfo.InvariantCulture), false, m.Points, m.Wins, m.Losses)).ToList(), 1000);
                    IReadOnlyDictionary<string, int> next = Leagues.NextLeagues(table, league);
                    now.Groups[league]++;
                    now.People[league] += members.Count / (double)table.Count;
                    for (int rank = 0; rank < table.Count; rank++)
                    {
                        if (table[rank].IsRival)
                            continue;
                        Player p = players[int.Parse(table[rank].Id.AsSpan(1), CultureInfo.InvariantCulture)];
                        foreach (Leagues.Item item in Leagues.WeekReward(league, rank, p.Points))
                            (p.Seals, p.Scrolls) = (p.Seals + (item.Id == Leagues.ForgeSeal ? item.Count : 0), p.Scrolls + (item.Id == Leagues.EfsunScroll ? item.Count : 0));
                        int to = ladder == Ladder.Today ? next[table[rank].Id] : Next(ladder, table, rank, league);
                        // A league that opens only when so many fought in the one below it this week.
                        if (to > league && stood[league] < ladder.OpensAt)
                            to = league;
                        if (to < league)
                            (p.Falls, p.FallsAhead) = (p.Falls + 1, p.FallsAhead + (p.Wins > p.Losses ? 1 : 0));
                        if (to != league)
                        {
                            p.Turns += p.Way1 != 0 && p.Way1 != Math.Sign(to - league) ? 1 : 0;
                            p.Way1 = Math.Sign(to - league);
                        }
                        now.Players[league]++;
                        now.Active++;
                        now.Up += to > league ? 1 : 0;
                        now.Down += to < league ? 1 : 0;
                        now.Zero += p.Points == 0 ? 1 : 0;
                        p.WeeksPlayed++;
                        p.PointsAll += p.Points;
                        p.SkillAll += p.Skill;
                        p.LeagueOf[closed] = league;
                        p.Best = Math.Max(p.Best, to);
                        (p.League, p.Season) = (to, ofSeason);
                    }
                }
                if (ladder.AbsentFall)
                    foreach (Player p in players.Where(p => p.Group < 0))
                        p.League = Math.Max(0, p.League - 1);
                if (closed % Leagues.WeeksPerSeason == Leagues.WeeksPerSeason - 1)
                    foreach (Player p in players.Where(p => p.LeagueOf.Keys.Any(w => w / Leagues.WeeksPerSeason + 1 == ofSeason)))
                        p.Frames.Add(p.League);
            }
        }
        return new Report(settings, players, weeks, fights);
    }

    // The points of an attack: the server's own, or by whom it was won against. No rating: a generated rival.
    public static int Worth(Ladder ladder, int winner, double? foe) => foe is not { } rating ? winner switch { 0 => Leagues.RivalWin, 1 => 0, _ => Leagues.RivalDraw }
        : winner switch { 0 => ladder.ByRating ? 1 + (int)Math.Clamp((rating - 1300) / 150, 0, 2) : Leagues.AttackWin, 1 => 0, _ => Leagues.AttackDraw };

    // What a week's attacks bring together, where only the first so many count, or the best so many.
    public static int Counts(Ladder ladder, IReadOnlyList<int> got) => (ladder.Best ? got.OrderByDescending(x => x) : got.AsEnumerable()).Take(ladder.Counted).Sum();

    // The moves under other rules. With the code's own values it is Leagues.NextLeagues (LeagueSimTests holds it to that).
    public static int Next(Ladder ladder, IReadOnlyList<Leagues.Entry> table, int rank, int league)
    {
        Leagues.Entry e = table[rank];
        int rise = Math.Max(1, table.Count * ladder.RisePercent / 100), fall = Leagues.MoveCount(table.Count);
        if (rank < rise && e.Points >= (league == 0 ? ladder.FloorBelow : ladder.FloorAbove))
            return Math.Min(Leagues.Count - 1, league + 1);
        if (rank >= table.Count - fall && !(ladder.OnlyLosersFall && e.Wins >= e.Losses))
            return Math.Max(0, league - 1);
        return league;
    }

    private static string N(double value, string form = "0") => value.ToString(form, CultureInfo.InvariantCulture);

    // The shape week by week, the mean of several seeds.
    public static string Shape(IReadOnlyList<Report> runs)
    {
        var md = new StringBuilder();
        md.AppendLine("| Week | Fought | League 0 | 1 | 2 | 3 | 4 | Groups by league | People in a table, of 100 | Up | Down | No point | Fights | Foe a rival | Foe gone |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        for (int w = 0; w < runs[0].Weeks.Count; w++)
        {
            double M(Func<Week, double> of) => runs.Average(r => of(r.Weeks[w]));
            string leagues = string.Join(" | ", Enumerable.Range(0, Leagues.Count).Select(l => N(M(x => x.Players[l]))));
            string groups = string.Join("/", Enumerable.Range(0, Leagues.Count).Select(l => N(M(x => x.Groups[l]), "0.#")));
            string filled = string.Join("/", Enumerable.Range(0, Leagues.Count).Select(l => runs.Sum(r => r.Weeks[w].Groups[l]) is var g and > 0 ? N(100 * runs.Sum(r => r.Weeks[w].People[l]) / g) : "-"));
            md.AppendLine($"| {w + 1} | {N(M(x => x.Active))} | {leagues} | {groups} | {filled} | {N(M(x => x.Up))} | {N(M(x => x.Down))} | {N(M(x => x.Zero))} | {N(M(x => x.Fights))} | " +
                          $"{N(100 * M(x => x.AgainstRivals) / M(x => x.Fights))} % | {N(100 * M(x => x.AgainstGone) / M(x => x.Fights))} % |");
        }
        return md.ToString();
    }

    // What the habits and the skills earned: among those still fighting in the last week.
    public static string Earned(IReadOnlyList<Report> runs)
    {
        var md = new StringBuilder();
        int last = runs[0].Weeks.Count - 1;
        md.AppendLine("| Who, of those who still fought at the end | How many | League at the end | Best league | Fights won of 100 | Points a week | Seals a month | Scrolls a month | Of the points by defences, a week |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|");
        List<Player> all = runs.SelectMany(r => r.Players.Where(p => !p.Marked && p.Owner < 0 && p.LeagueOf.ContainsKey(last))).ToList();
        foreach (Habit h in Habits)
            foreach ((string name, double from, double to) in new[] { ("weaker half", 0.0, 0.5), ("stronger half", 0.5, 1.0) })
            {
                List<Player> mine = all.Where(p => p.Habit == h).OrderBy(p => p.Born).ToList();
                mine = mine.Skip((int)(from * mine.Count)).Take((int)((to - from) * mine.Count)).ToList();
                if (mine.Count > 0)
                    md.AppendLine($"| {h.Name}, {name} | {N(mine.Count / (double)runs.Count, "0.#")} | {Line(mine)} | {N(mine.Sum(p => p.ByDefence) / (double)mine.Sum(p => p.WeeksPlayed), "0.0")} |");
            }
        return md.ToString();
    }

    public static string Line(IReadOnlyList<Player> mine)
    {
        double weeks = mine.Sum(p => p.WeeksPlayed);
        return $"{N(mine.Average(p => p.League), "0.00")} | {N(mine.Average(p => p.Best), "0.00")} | {N(100.0 * mine.Sum(p => p.Won) / Math.Max(1, mine.Sum(p => p.Fought)))} | " +
               $"{N(mine.Sum(p => p.PointsAll) / weeks, "0.0")} | {N(4 * mine.Sum(p => p.Seals) / weeks, "0.0")} | {N(4 * mine.Sum(p => p.Scrolls) / weeks, "0.0")}";
    }
}
