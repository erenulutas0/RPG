using System.Globalization;
using System.Text;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.LeagueSim;

// docs/73 task 18: twelve weeks of the league rules (Leagues: groups of up to 50 in the order players first fight, rivals
// below 20 at their weekly targets, the top fifth up with at least 10 points, the bottom fifth down, a soft reset every
// four weeks, the weekly boosters) for players of known strength and uneven diligence. What it is not: the duel - a fight's
// winner is drawn from the two strengths (a logistic of their difference, draws 2 %), and a generated rival is a player of
// strength 0. Matchmaking is "someone of the same league this week" two times in three and a rival one in three, as the
// offers fill with rivals when few players are near. Deterministic for a seed.
public static class LeagueSimulation
{
    public sealed record Diligence(string Name, int Share, int Days, int FightsADay);

    // Who fights how much: share of the players (per cent), days a week, fights on such a day (five tickets at most).
    public static readonly Diligence[] Cohorts =
    {
        new("once a week", 20, 1, 1),
        new("one a day", 30, 7, 1),
        new("four days, every ticket", 30, 4, 5),
        new("every ticket", 20, 7, 5)
    };

    public sealed class Player
    {
        public int Id;
        public double Strength;
        public Diligence Diligence = Cohorts[0];
        public int League;
        public int Points, Wins, Losses;
        public int Group = -1;
        public int FirstTop = -1;
        public readonly List<int> Leagues = new();
        public int Seals, Scrolls;
    }

    public sealed record Report(int Size, int Weeks, List<Player> Players, int[][] LeagueCounts, int[][] Groups);

    public static Report Run(int size, int weeks, int seed)
    {
        var random = new Random(seed);
        var players = new List<Player>(size);
        for (int i = 0; i < size; i++)
            players.Add(new Player { Id = i, Strength = Normal(random) });
        // Each player's cohort by a shuffled deal of the shares, so strength and diligence are independent.
        var deal = new List<Diligence>();
        foreach (Diligence d in Cohorts)
            for (int k = 0; k < (int)Math.Round(size * d.Share / 100.0); k++)
                deal.Add(d);
        while (deal.Count < size)
            deal.Add(Cohorts[1]);
        Shuffle(deal, random);
        for (int i = 0; i < size; i++)
            players[i].Diligence = deal[i];

        var leagueCounts = new int[weeks][];
        var groups = new int[weeks][];
        for (int week = 0; week < weeks; week++)
        {
            foreach (Player p in players)
            {
                p.Points = p.Wins = p.Losses = 0;
                p.Group = -1;
            }
            // The week's fights, day by day: each player's days drawn from its cohort, fights in a random order a day.
            var fightsOn = new List<(Player p, int day)>();
            foreach (Player p in players)
            {
                var days = Enumerable.Range(0, 7).OrderBy(_ => random.Next()).Take(p.Diligence.Days);
                foreach (int day in days)
                    for (int f = 0; f < p.Diligence.FightsADay; f++)
                        fightsOn.Add((p, day));
            }
            var byGroup = new List<List<Player>>();
            var openGroup = new Dictionary<int, int>();
            foreach (var dayFights in fightsOn.GroupBy(f => f.day).OrderBy(g => g.Key))
            {
                var order = dayFights.Select(f => f.p).OrderBy(_ => random.Next()).ToList();
                foreach (Player p in order)
                {
                    if (p.Group < 0)
                    {
                        // Groups of up to 50 in the order players first fight (SqliteSession.JoinGroup).
                        if (!openGroup.TryGetValue(p.League, out int g) || byGroup[g].Count >= Leagues.GroupSize)
                        {
                            g = byGroup.Count;
                            byGroup.Add(new List<Player>());
                            openGroup[p.League] = g;
                        }
                        p.Group = g;
                        byGroup[g].Add(p);
                    }
                    Fight(p, byGroup, players, random);
                }
            }
            // The close: each group's table with its rivals at their full targets, the moves, the rewards.
            for (int g = 0; g < byGroup.Count; g++)
            {
                List<Player> members = byGroup[g];
                int league = members[0].League;
                string id = $"w{week}-l{league}-g{g}";
                var entries = members.Select(m => new Leagues.Entry("p" + m.Id.ToString(CultureInfo.InvariantCulture), false, m.Points, m.Wins, m.Losses)).ToList();
                IReadOnlyList<Leagues.Entry> table = Leagues.Standings(id, entries, 1000);
                IReadOnlyDictionary<string, int> next = Leagues.NextLeagues(table, league);
                for (int rank = 0; rank < table.Count; rank++)
                {
                    if (table[rank].IsRival)
                        continue;
                    Player p = players[int.Parse(table[rank].Id.AsSpan(1), CultureInfo.InvariantCulture)];
                    foreach (Leagues.Item item in Leagues.WeekReward(league, rank, table[rank].Points))
                    {
                        if (item.Id == Leagues.ForgeSeal)
                            p.Seals += item.Count;
                        else if (item.Id == Leagues.EfsunScroll)
                            p.Scrolls += item.Count;
                    }
                    p.League = next[table[rank].Id];
                }
            }
            // A season's end: the soft reset.
            if ((week + 1) % Leagues.WeeksPerSeason == 0)
                foreach (Player p in players)
                    p.League = Leagues.AfterSeason(p.League);
            foreach (Player p in players)
            {
                p.Leagues.Add(p.League);
                if (p.League == Leagues.Count - 1 && p.FirstTop < 0)
                    p.FirstTop = week + 1;
            }
            leagueCounts[week] = Enumerable.Range(0, Leagues.Count).Select(l => players.Count(p => p.League == l)).ToArray();
            groups[week] = Enumerable.Range(0, Leagues.Count).Select(l => byGroup.Count(gr => gr[0].League == l)).ToArray();
        }
        return new Report(size, weeks, players, leagueCounts, groups);
    }

    private static void Fight(Player p, List<List<Player>> groups, List<Player> all, Random random)
    {
        List<Player> mine = groups[p.Group];
        bool rival = random.Next(3) == 0 || mine.Count < 4;
        Player? foe = null;
        if (!rival)
        {
            foe = mine[random.Next(mine.Count)];
            if (foe == p)
                rival = true;
        }
        double them = rival ? 0 : foe!.Strength;
        double roll = random.NextDouble();
        int winner = roll < 0.02 ? -1 : roll < 0.02 + 0.98 / (1 + Math.Exp(-(p.Strength - them))) ? 0 : 1;
        if (rival)
            p.Points += winner == 0 ? Leagues.RivalWin : winner == -1 ? Leagues.RivalDraw : 0;
        else
        {
            p.Points += winner == 0 ? Leagues.AttackWin : winner == -1 ? Leagues.AttackDraw : 0;
            if (winner == 1 && foe!.Group == p.Group)
                foe.Points += Leagues.DefenceWin;
        }
        if (winner == 0)
            p.Wins++;
        else if (winner == 1)
            p.Losses++;
    }

    private static double Normal(Random random)
    {
        double u = 1 - random.NextDouble(), v = random.NextDouble();
        return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }

    private static void Shuffle<T>(List<T> list, Random random)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static string P(double share) => (share * 100).ToString("0", CultureInfo.InvariantCulture) + " %";

    private static string F(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    public static string Markdown(Report r)
    {
        var md = new StringBuilder();
        md.AppendLine($"#### {r.Size:N0} players, {r.Weeks} weeks").AppendLine();
        // The strongest tenth: when they first reach the top league.
        var strongest = r.Players.OrderByDescending(p => p.Strength).Take(Math.Max(1, r.Size / 10)).ToList();
        var reached = strongest.Where(p => p.FirstTop > 0).Select(p => p.FirstTop).OrderBy(w => w).ToList();
        md.AppendLine($"- The strongest tenth ({strongest.Count}): {P(reached.Count / (double)strongest.Count)} reach the top league in {r.Weeks} weeks" +
                      (reached.Count > 0 ? $", the median at week {reached[reached.Count / 2]}, the first at week {reached[0]}" : "") + ".");
        foreach (Diligence d in Cohorts)
        {
            var mine = strongest.Where(p => p.Diligence == d).ToList();
            if (mine.Count > 0)
                md.Append($"  {d.Name}: {mine.Count(p => p.FirstTop > 0)} of {mine.Count};");
        }
        md.AppendLine();
        md.AppendLine();
        md.AppendLine("Players by league after the week's close (and, in brackets, the groups that played in that league during the week):").AppendLine();
        md.AppendLine("| Week | " + string.Join(" | ", Enumerable.Range(0, Leagues.Count).Select(l => $"League {l}")) + " |");
        md.AppendLine("|---|" + string.Join("|", Enumerable.Range(0, Leagues.Count).Select(_ => "---")) + "|");
        foreach (int w in new[] { 0, 3, 4, 7, 8, r.Weeks - 1 }.Where(w => w < r.Weeks).Distinct())
            md.AppendLine($"| {w + 1} | " + string.Join(" | ", Enumerable.Range(0, Leagues.Count).Select(l => $"{r.LeagueCounts[w][l]} ({r.Groups[w][l]})")) + " |");
        md.AppendLine();
        // Up and down: a reversal is a move the other way from the last move.
        int Moves(Player p) => Enumerable.Range(1, p.Leagues.Count - 1).Count(i => p.Leagues[i] != p.Leagues[i - 1]);
        int Reversals(Player p)
        {
            int last = 0, count = 0;
            for (int i = 1; i < p.Leagues.Count; i++)
            {
                int step = Math.Sign(p.Leagues[i] - p.Leagues[i - 1]);
                if (step == 0)
                    continue;
                if (last != 0 && step != last)
                    count++;
                last = step;
            }
            return count;
        }
        md.AppendLine($"- Moves a player over {r.Weeks} weeks (the season's reset not counted apart): mean {F(r.Players.Average(Moves))}; " +
                      $"{P(r.Players.Count(p => Reversals(p) >= 2) / (double)r.Size)} turn round twice or more (up then down then up), " +
                      $"{P(r.Players.Count(p => Reversals(p) >= 4) / (double)r.Size)} four times or more.");
        md.AppendLine();
        md.AppendLine("| Diligence | Players | Seals a week | Scrolls a week | Final league (mean) |");
        md.AppendLine("|---|---|---|---|---|");
        foreach (Diligence d in Cohorts)
        {
            var mine = r.Players.Where(p => p.Diligence == d).ToList();
            if (mine.Count == 0)
                continue;
            md.AppendLine($"| {d.Name} ({d.Days} days x {d.FightsADay}) | {mine.Count} | {mine.Average(p => p.Seals / (double)r.Weeks).ToString("0.00", CultureInfo.InvariantCulture)} | " +
                          $"{mine.Average(p => p.Scrolls / (double)r.Weeks).ToString("0.00", CultureInfo.InvariantCulture)} | {F(mine.Average(p => p.League))} |");
        }
        md.AppendLine();
        return md.ToString();
    }
}
