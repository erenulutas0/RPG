using System.Globalization;
using Cryptforge.Server.Rules;
using static Cryptforge.Server.LeagueSim.SeasonSimulation;

namespace Cryptforge.Server.LeagueSim;

// The worlds of docs/274: who comes and goes, who cheats, and other rules, each over the same seeds.
public static class SeasonStudy
{
    private static List<Report> Worlds(int first, int count, Func<int, Settings> of) =>
        Enumerable.Range(first, count).AsParallel().AsOrdered().WithDegreeOfParallelism(int.TryParse(Environment.GetEnvironmentVariable("SEASON_PARALLEL"), out int n) ? n : 2).Select(seed => Run(of(seed))).ToList();

    // Student's 90 % for so many worlds.
    private static double Student(int worlds) => worlds >= 16 ? 1.753 : worlds >= 8 ? 1.895 : 2.35;

    private static string N(double value, string form = "0.00") => value.ToString(form, CultureInfo.InvariantCulture);

    public static void Write(int first, int seeds, string only)
    {
        void Part(string name, Action print)
        {
            if (only.Length > 0 && !only.Split(',').Any(o => name.StartsWith(o, StringComparison.Ordinal)))
                return;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Console.WriteLine($"\n## {name}\n");
            print();
            Console.WriteLine($"\n({N(watch.Elapsed.TotalSeconds, "0")} s)");
        }
        Part("builds", () =>
        {
            var b = new Builds(7, Cryptforge.Arena.ArenaRules.FirstRelease, Rounds);
            Console.WriteLine("Fights won of 100 by the build at each tenth: " + string.Join(", ", Enumerable.Range(0, 11).Select(i => N(100 * b.Wins[Math.Min(Builds.Count - 1, i * Builds.Count / 10)], "0"))));
        });
        foreach ((string name, Func<int, Settings> of) in new (string, Func<int, Settings>)[]
                 {
                     ("wave: a thousand at once, nobody after them", s => new Settings(s)),
                     ("river: a thousand, then 150 new ones a week", s => new Settings(s, Newcomers: 150)),
                     ("still: a thousand and nobody stops", s => new Settings(s, NobodyStops: true)),
                     ("same: a thousand, 150 a week, and all have found the best builds", s => new Settings(s, Newcomers: 150, Settled: true)),
                 })
            Part(name, () =>
            {
                List<Report> runs = Worlds(first, seeds, of);
                Console.WriteLine(Shape(runs));
                Console.WriteLine(Earned(runs));
            });
        void Played(bool settled, string name, Ladder ladder, int each, params (Way Way, double Sure)[] ways) => PlayedSo(settled, false, name, ladder, each, ways);
        void PlayedSo(bool settled, bool spends, string name, Ladder ladder, int each, params (Way Way, double Sure)[] ways) => Part(name, () =>
        {
            // Against the honest twin of the same world, the band from seed to seed (Student's 90 % for so many).
            string Less(List<Report> runs, List<Report> honest, Func<Player, double> of, string form)
            {
                double[] d = runs.Zip(honest, (a, b) => a.Players.Where(p => p.Marked).Zip(b.Players.Where(p => p.Marked), (x, y) => of(x) - of(y)).Average()).ToArray();
                double mean = d.Average(), spread = Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, d.Length - 1) / d.Length) * Student(d.Length);
                return $"{(mean >= 0 ? "+" : "")}{N(mean, form)} (±{N(spread, form)})";
            }
            Console.WriteLine("| Way | Fights won of 100 | Points a week | less the honest twin | Mean league | less the twin | Scrolls a month | less the twin | Seals a month | less the twin | A season's frame | less the twin | Named by the week's report, he or an account of his, of 100 weeks | Others named a week | Everybody else: fights won of 100 / points a week |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            List<Report>? honest = null;
            foreach ((Way way, double sure) in ways)
            {
                List<Report> runs = Worlds(first, seeds, s => new Settings(s, Newcomers: 150, Settled: settled, Cheat: way, Cheats: each, Ladder: ladder, Sure: sure, Spends: spends));
                honest ??= runs;
                List<Player> mine = runs.SelectMany(r => r.Players.Where(p => p.Marked)).ToList();
                int caught = 0, wrong = 0, weeks = 0;
                foreach (Report r in runs)
                    foreach (var week in r.Fights.GroupBy(f => Leagues.WeekStart(f.FoughtAt)))
                    {
                        weeks++;
                        var said = AbuseSignals.Report(week).SelectMany(x => new[] { x.PlayerA }.Concat(x.PlayerB.Split(','))).Distinct()
                            .Select(id => r.Players[int.Parse(id, CultureInfo.InvariantCulture)]).ToList();
                        caught += said.Where(p => p.Marked || p.Owner >= 0).Select(p => p.Marked ? p.Id : p.Owner).Distinct().Count();
                        wrong += said.Count(p => !p.Marked && p.Owner < 0);
                    }
                // By the weeks there were, not by those he fought in: a week he stays away from brings him nothing.
                double all = runs[0].Weeks.Count;
                var others = runs.SelectMany(r => r.Players.Where(p => !p.Marked && p.Owner < 0 && p.WeeksPlayed > 0)).ToList();
                string Cell(Func<Player, double> of, string form = "0.0") => $"{N(mine.Average(of), form)} | {(way == Way.Honest ? "" : Less(runs, honest, of, form))}";
                Console.WriteLine($"| {way}{((way is Way.Waits or Way.Thinks) && sure != 0.9 ? " " + N(sure) : "")} | {N(100.0 * mine.Sum(p => p.Won) / mine.Sum(p => p.Fought), "0")} | {Cell(p => p.PointsAll / all)} | {Cell(p => p.LeagueOf.Values.Average(), "0.00")} | " +
                                  $"{Cell(p => 4.0 * p.Scrolls / all)} | {Cell(p => 4.0 * p.Seals / all)} | {Cell(p => p.Frames.Count == 0 ? 0 : p.Frames.Average(), "0.00")} | " +
                                  $"{N(100.0 * caught / weeks / each, "0")} | {N(wrong / (double)weeks, "0.0")} | {N(100.0 * others.Sum(p => p.Won) / others.Sum(p => p.Fought), "0")} / {N(others.Sum(p => p.PointsAll) / (double)others.Sum(p => p.WeeksPlayed), "0.0")} |");
            }
        });
        void CheatsIn(bool settled, string name, Ladder ladder, int each, params Way[] ways) => Played(settled, name, ladder, each, ways.Select(w => (w, 0.9)).ToArray());
        void Cheats(string name, Ladder ladder, int each, params Way[] ways) => CheatsIn(false, name, ladder, each, ways);
        Way[] every = Enum.GetValues<Way>();
        // Everything that is proposed, together.
        var proposal = new Ladder("the proposal", Counted: 15, ByRating: true, RisePercent: 30, Reset: false, BuildFirst: true);
        Cheats("cheats", Ladder.Today, 10, every.Where(w => w is not (Way.Waits or Way.Dives)).ToArray());
        Cheats("first: only the build settled before the offer", new Ladder("the build first", BuildFirst: true), 10, Way.Honest, Way.Reads, Way.Thinks, Way.Answers, Way.Copies, Way.Waits);
        // Does what is proposed open a door of its own?
        Cheats("under the proposal", proposal, 10, every.Where(w => w != Way.Dives).ToArray());
        Cheats("asked twice: the proposal with two new offers a day, not twelve", proposal with { Asks = 2 }, 10, Way.Honest, Way.Reads, Way.Shops, Way.Feeds, Way.Thinks, Way.Answers);
        // Which of its rules pays the one with the best build: the points by the foe? And where everybody has it?
        Cheats("not by the foe: the proposal, but every win pays two", proposal with { ByRating = false }, 10, Way.Honest, Way.Reads, Way.Shops, Way.Feeds, Way.Thinks, Way.Answers, Way.Copies, Way.Waits);
        CheatsIn(true, "found: the proposal, and all have found the best builds", proposal, 10, Way.Honest, Way.Reads, Way.Answers);
        // The foe is given and not chosen: does that leave the program only the best build?
        Way[] dealt = { Way.Honest, Way.Thinks, Way.Copies, Way.Waits };
        Cheats("dealt, today: the build settled first, and one foe given", new Ladder("dealt", BuildFirst: true, Asks: 0, Dealt: true), 10, dealt);
        Cheats("dealt, under the proposal: one foe given", proposal with { Asks = 0, Dealt = true }, 10, dealt);
        Cheats("dealt, and not by the foe: the proposal, one foe given, every win pays two", proposal with { Asks = 0, Dealt = true, ByRating = false }, 10, dealt);
        // And if the patient one is content with less than nine of ten? 0: he fights whomever he is given, with the build that does best against yesterday's cards.
        (Way, double)[] bars = { (Way.Honest, 0.9), (Way.Waits, 0), (Way.Waits, 0.4), (Way.Waits, 0.6), (Way.Waits, 0.75) };
        Played(false, "bars, today: the build settled first, one foe given; the patient one content with 0, 40, 60, 75 of 100", new Ladder("dealt", BuildFirst: true, Asks: 0, Dealt: true), 10, bars);
        Played(false, "bars, under the proposal: one foe given", proposal with { Asks = 0, Dealt = true }, 10, bars);
        Played(false, "bars, today: only the build settled first", new Ladder("the build first", BuildFirst: true), 10, bars);
        // The patient one that lets no ticket go to waste; and the old tricks where one foe is given, with a new one that the fights without pay would open.
        PlayedSo(false, true, "spends, today: only the build settled first; the patient one fights the best on offer when its asking is used up", new Ladder("the build first", BuildFirst: true), 10, (Way.Honest, 0.9), (Way.Waits, 0.9), (Way.Waits, 0.75), (Way.Waits, 0.6));
        PlayedSo(false, true, "asks, today: only the build settled first; who thinks asks for new offers too", new Ladder("the build first", BuildFirst: true), 10, (Way.Honest, 0.9), (Way.Thinks, 0.75), (Way.Thinks, 0.6));
        // The middle rule: the build settled first, three foes, no new offer; against a program that stops for the day when only worse foes are left, and with the four rules.
        Played(false, "middle, today: the build settled first, three foes and no new offer", new Ladder("the middle", BuildFirst: true, Asks: 0), 10, (Way.Honest, 0.9), (Way.Waits, 0.25), (Way.Waits, 0.4));
        Played(false, "middle, under the proposal: three foes and no new offer", proposal with { Asks = 0 }, 10, (Way.Honest, 0.9), (Way.Copies, 0.9), (Way.Waits, 0), (Way.Waits, 0.4), (Way.Waits, 0.6));
        Way[] tricks = { Way.Honest, Way.OpenDoor, Way.Feeds, Way.Dives };
        Cheats("tricks, under the proposal: one foe given", proposal with { Asks = 0, Dealt = true }, 10, tricks);
        Cheats("tricks, and not by the foe: the proposal, one foe given, every win pays two", proposal with { Asks = 0, Dealt = true, ByRating = false }, 10, tricks);
        // Three hundred of the first thousand who think, not ten.
        Cheats("many who think, today", Ladder.Today, 300, Way.Honest, Way.Thinks);
        Cheats("many who think, under the proposal", proposal, 300, Way.Honest, Way.Thinks);
        void Rules(string name, params Ladder[] ladders) => Part(name, () =>
        {
            Console.WriteLine("| Rules | Fought in week 13 | In leagues 0/1/2/3/4, of 100 | People in a table | One a day: ever rose, of 100 (from seed to seed) | Mean league of the last four weeks: one a day / four days / every ticket | Points a week: one a day / four days / every ticket | Falls of a player ahead, of 100 falls | Turned round, a player over the 13 weeks | Scrolls a month: one a day / four days / every ticket | Seals a month, the same | Place in the league explained by skill / by fights (from seed to seed) |");
            Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (Ladder ladder in ladders)
            {
                List<Report> runs = Worlds(first, seeds, s => new Settings(s, Newcomers: 150, Ladder: ladder));
                List<Player> Stayed(Report r) => r.Players.Where(p => p.LeagueOf.ContainsKey(12) && p.WeeksPlayed >= 8).ToList();
                List<Player> stayed = runs.SelectMany(Stayed).ToList();
                // Half the 90 % interval of a mean over the seeds.
                double Band(Func<List<Player>, double> of)
                {
                    double[] d = runs.Select(r => of(Stayed(r))).ToArray();
                    double mean = d.Average();
                    return Math.Sqrt(d.Sum(x => (x - mean) * (x - mean)) / Math.Max(1, d.Length - 1) / d.Length) * Student(d.Length);
                }
                string Three(Func<IEnumerable<Player>, double> of, string form) => string.Join(" / ", new[] { 1, 2, 3 }.Select(h => stayed.Where(p => p.Habit == Habits[h]).ToList() is { Count: > 0 } x ? N(of(x), form) : "-"));
                double Rose(List<Player> of) => 100.0 * of.Count(p => p.Habit == Habits[1] && p.LeagueOf.Values.Any(l => l > 0)) / Math.Max(1, of.Count(p => p.Habit == Habits[1]));
                double BySkill(List<Player> of) => Rank(of, p => p.SkillAll / p.WeeksPlayed);
                double ByFights(List<Player> of) => Rank(of, p => p.Fought / (double)p.WeeksPlayed);
                double active = runs.Average(r => r.Weeks[12].Active);
                // The last four weeks: a whole season.
                double Of(int l) => 100 * runs.Average(r => r.Weeks.Skip(9).Sum(w => w.Players[l]) / (double)r.Weeks.Skip(9).Sum(w => w.Active));
                string people = string.Join("/", Enumerable.Range(0, Leagues.Count).Select(l => runs.Sum(r => r.Weeks.Skip(9).Sum(w => w.Groups[l])) is var g and > 0
                    ? N(100 * runs.Sum(r => r.Weeks.Skip(9).Sum(w => w.People[l])) / g, "0") : "-"));
                Console.WriteLine($"| {ladder.Name} | {N(active, "0")} | {string.Join("/", Enumerable.Range(0, Leagues.Count).Select(l => N(Of(l), "0")))} | {people} | " +
                                  $"{N(Rose(stayed), "0")} (±{N(Band(Rose), "0.0")}) | {Three(x => x.Average(p => p.LeagueOf.Where(w => w.Key >= 9).Average(w => w.Value)), "0.00")} | {Three(x => x.Sum(p => p.PointsAll) / (double)x.Sum(p => p.WeeksPlayed), "0.0")} | " +
                                  $"{N(100.0 * stayed.Sum(p => p.FallsAhead) / Math.Max(1, stayed.Sum(p => p.Falls)), "0")} | {N(stayed.Average(p => p.Turns), "0.0")} | {Three(x => 4.0 * x.Sum(p => p.Scrolls) / x.Sum(p => p.WeeksPlayed), "0.0")} | {Three(x => 4.0 * x.Sum(p => p.Seals) / x.Sum(p => p.WeeksPlayed), "0.0")} | {N(BySkill(stayed))} (±{N(Band(BySkill))}) / {N(ByFights(stayed))} (±{N(Band(ByFights))}) |");
            }
        });
        Rules("rules",
            Ladder.Today, new Ladder("floor 6 in league 0", FloorBelow: 6), new Ladder("only who lost more falls", OnlyLosersFall: true),
            new Ladder("three tenths rise", RisePercent: 30), new Ladder("no reset between seasons", Reset: false), new Ladder("who stays away falls", AbsentFall: true),
            new Ladder("only the first fifteen fights of a week count", Counted: 15), new Ladder("only the best fifteen count", Counted: 15, Best: true), new Ladder("a win pays by the foe", ByRating: true),
            new Ladder("a league opens when 40 fight in the one below", OpensAt: 40));
        // The two that let skill in, with each other and with what moves people.
        Rules("together",
            new Ladder("the first fifteen count, and a win pays by the foe", Counted: 15, ByRating: true),
            new Ladder("the best fifteen count, and a win pays by the foe", Counted: 15, ByRating: true, Best: true),
            new Ladder("the same, three tenths rise", Counted: 15, ByRating: true, RisePercent: 30),
            new Ladder("the same, and no reset between seasons", Counted: 15, ByRating: true, RisePercent: 30, Reset: false),
            new Ladder("the first fifteen, three tenths rise, no reset, every win pays two", Counted: 15, RisePercent: 30, Reset: false),
            new Ladder("the best fifteen, by the foe, three tenths, no reset", Counted: 15, ByRating: true, RisePercent: 30, Reset: false, Best: true));
    }
    // Spearman's rank correlation of the mean league a player fought in with something of his; nought: nothing to do with it, one: all.
    private static double Rank(List<Player> players, Func<Player, double> of)
    {
        double[] a = Ranks(players.Select(p => p.LeagueOf.Values.Average()).ToArray()), b = Ranks(players.Select(of).ToArray());
        double ma = a.Average(), mb = b.Average();
        return a.Zip(b, (x, y) => (x - ma) * (y - mb)).Sum() / Math.Sqrt(a.Sum(x => (x - ma) * (x - ma)) * b.Sum(y => (y - mb) * (y - mb)));
    }

    private static double[] Ranks(double[] values)
    {
        var ranks = new double[values.Length];
        foreach (var same in values.Select((v, i) => (v, i)).OrderBy(x => x.v).Select((x, at) => (x.v, x.i, at)).GroupBy(x => x.v))
            foreach (var x in same)
                ranks[x.i] = same.Average(y => y.at);
        return ranks;
    }
}
