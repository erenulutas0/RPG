using System.Globalization;
using System.Text;
using Cryptforge.Progression.Achievements;

namespace Cryptforge.TelemetryReport;

// The achievements in the closed test's report (docs/73 task 65): each phone's lines through the game's own adapter
// (AchievementTelemetry) and engine, and what was earned on day 1, by D7 and in the first hour of play, beside docs/76
// section 4's simulated players.
public static class AchievementsReport
{
    public const double FirstHourSeconds = 3600;

    // One achievement as a phone earned it: the wall clock of the line that granted it, and the play until then.
    public sealed record Earned(string Id, DateTimeOffset At, double PlaySeconds);

    // One run read from its run_start to its run_end, and what its own events grant in a fresh engine (docs/76 section 4's "%").
    public sealed record WholeRun(string? Hero, HashSet<string> Granted);

    public sealed class PhoneAchievements
    {
        public Phone Phone = new();
        public DateOnly FirstDay;
        // Whether D7 is known: the phone's pull (or the last day read) is 7 days or more after its first day.
        public bool MatureD7;
        // The run clock's seconds over every run: the session's own clock in runs, choices and pauses in, the time in the
        // background and the play lost to a kill out.
        public double PlaySeconds;
        public HashSet<string> Heroes = new(StringComparer.Ordinal);
        public Dictionary<string, Earned> Earned = new(StringComparer.Ordinal);
        public List<WholeRun> Runs = new();
    }

    // One achievement over a set of phones: of those that could have earned it (its hero played, or any hero's).
    public sealed class Row
    {
        public string Id = "";
        public string? Hero;
        public int Phones, Day1;
        public int MatureD7, ByD7;
        public int PlayedAnHour, FirstHour;
        public int Runs, RunsGranting;
    }

    private static readonly Dictionary<string, AchievementDefinition> Catalogue =
        AchievementCatalogue.All().ToDictionary(d => d.Id, StringComparer.Ordinal);

    // The gate's Extract three: the telemetry tells them, and the simulated pilots never extract (docs/76 section 4).
    private static readonly string[] ExtractOnly = { "ach_double_or_nothing", "ach_keep_your_receipt", "ach_the_unpaid_debt" };

    // The one simulated row no telemetry line can grant (docs/76 section 3.1: a burn kill at its second).
    public const string RecordOnly = "ach_ilya_ash_to_ash";

    public static PhoneAchievements Read(Phone phone, DateOnly lastDay)
    {
        DateOnly first = ClosedTestReport.FirstOpen(phone).day;
        var result = new PhoneAchievements { Phone = phone, FirstDay = first, MatureD7 = first.AddDays(7) <= ClosedTestReport.CutOff(phone, lastDay) };
        var times = new Dictionary<(string, long), DateTimeOffset>();
        var lines = new List<AchievementTelemetry.Line>();
        foreach (TelemetryLine line in phone.Lines)
        {
            if (!AchievementTelemetry.Line.TryParse(line.Raw, out AchievementTelemetry.Line parsed))
                continue;
            lines.Add(parsed);
            times[(parsed.Session, parsed.Sequence)] = line.Time;
        }

        var all = AchievementCatalogue.All();
        var engine = new AchievementEngine(all);
        foreach (List<AchievementTelemetry.Line> run in AchievementTelemetry.Runs(lines))
        {
            var fresh = new AchievementEngine(all);
            string? hero = null;
            bool began = false, ended = false;
            DateTimeOffset at = default;
            double before = result.PlaySeconds, away = 0, leftAt = double.NaN;
            var reader = new AchievementTelemetry.Reader(e =>
            {
                hero ??= e.HeroId;
                // The feed's game time is the session's clock over the run; the trips away from the app come off it.
                result.PlaySeconds = Math.Max(result.PlaySeconds, before + e.GameMs / 1000.0 - away);
                fresh.Feed(e);
                foreach (string id in engine.Feed(e))
                    result.Earned[id] = new Earned(id, at, result.PlaySeconds);
            });
            foreach (AchievementTelemetry.Line line in run)
            {
                at = times[(line.Session, line.Sequence)];
                began |= line.Event == AchievementTelemetry.RunStart;
                ended |= line.Event == AchievementTelemetry.RunEnd;
                if (line.Event is AchievementTelemetry.RunStart or AchievementTelemetry.RunResume)
                    leftAt = double.NaN;
                else if (line.Event == "app_background")
                    leftAt = line.SessionSeconds;
                else if (line.Event == "app_foreground" && line.SessionSeconds > leftAt)
                    (away, leftAt) = (away + line.SessionSeconds - leftAt, double.NaN);
                reader.Read(line);
            }
            if (hero != null)
                result.Heroes.Add(hero);
            if (began && ended)
                result.Runs.Add(new WholeRun(hero, new HashSet<string>(fresh.Granted, StringComparer.Ordinal)));
        }
        return result;
    }

    // The achievements to show: docs/76 section 4's, the gate's Extract three, and any other a phone earned.
    public static List<string> Shown(IReadOnlyCollection<PhoneAchievements> phones) =>
        Sources.Simulated.Keys.Concat(ExtractOnly)
            .Concat(phones.SelectMany(p => p.Earned.Keys).Distinct().OrderBy(id => id, StringComparer.Ordinal)).Distinct().ToList();

    public static Row Count(string id, IEnumerable<PhoneAchievements> phones)
    {
        var row = new Row { Id = id, Hero = Catalogue.TryGetValue(id, out AchievementDefinition? d) ? d.HeroId : null };
        foreach (PhoneAchievements phone in phones)
        {
            if (phone.Heroes.Count == 0 || (row.Hero != null && !phone.Heroes.Contains(row.Hero)))
                continue;
            phone.Earned.TryGetValue(id, out Earned? earned);
            DateOnly? day = earned is null ? null : ClosedTestReport.Day(earned.At);
            row.Phones++;
            if (day <= phone.FirstDay)
                row.Day1++;
            if (phone.MatureD7)
            {
                row.MatureD7++;
                if (day <= phone.FirstDay.AddDays(7))
                    row.ByD7++;
            }
            if (phone.PlaySeconds >= FirstHourSeconds)
            {
                row.PlayedAnHour++;
                if (earned != null && earned.PlaySeconds <= FirstHourSeconds)
                    row.FirstHour++;
            }
            foreach (WholeRun run in phone.Runs.Where(r => row.Hero is null || r.Hero == row.Hero))
            {
                row.Runs++;
                if (run.Granted.Contains(id))
                    row.RunsGranting++;
            }
        }
        return row;
    }

    // The phones' share of runs against the simulated cells' range: outside it only when its whole 90 % Wilson interval is.
    public static string Against(Row row)
    {
        if (row.Id == RecordOnly)
            return "no line tells it";
        if (!Sources.Simulated.TryGetValue(row.Id, out List<SimulatedCell>? cells))
            return "not simulated";
        if (row.Runs == 0)
            return "no runs";
        const double z = 1.6449;
        double n = row.Runs, p = row.RunsGranting / n, width = 1 + z * z / n;
        double centre = (p + z * z / (2 * n)) / width, half = z * Math.Sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / width;
        return 100 * (centre - half) > cells.Max(c => c.RunPercent) ? "more often"
            : 100 * (centre + half) < cells.Min(c => c.RunPercent) ? "less often"
            : "within reach";
    }

    // "V 9.7-21.9 % of 2400 runs, run 3-6, 71-99 min": the three cohorts' range, the minutes a person's (docs/76: 1.7 times).
    private static string Simulated(string id)
    {
        if (!Sources.Simulated.TryGetValue(id, out List<SimulatedCell>? cells))
            return "-";
        return string.Join("; ", cells.GroupBy(c => c.Hero).Select(hero =>
        {
            string Range(IEnumerable<double> values, string format)
            {
                var v = values.ToList();
                if (v.Count == 0)
                    return "-";
                string low = v.Min().ToString(format, CultureInfo.InvariantCulture), high = v.Max().ToString(format, CultureInfo.InvariantCulture);
                return low == high ? low : low + "-" + high;
            }
            return $"{(hero.Key == AchievementCatalogue.Vanguard ? "V" : "I")} {Range(hero.Select(c => c.RunPercent), "0.#")} % of {Sources.SimulatedRuns} runs, " +
                   $"run {Range(hero.Where(c => c.Run.HasValue).Select(c => (double)c.Run!.Value), "0")}, " +
                   $"{Range(hero.Where(c => c.Minutes.HasValue).Select(c => c.Minutes!.Value * Sources.PersonFactor), "0")} min";
        }));
    }

    public static string Section(List<PhoneAchievements> phones)
    {
        var md = new StringBuilder();
        string Mature(int n, int of) => of == 0 ? "not yet" : ClosedTestReport.Pct(n, of);
        md.AppendLine("## Achievements, against docs/76 section 4").AppendLine();
        md.AppendLine("Each phone's lines go through the game's own adapter and engine (docs/76 section 3.1), so only what a line tells can be earned here. " +
                      "A hero's achievement counts the phones that played that hero, the others every phone that played. \"Day 1\" is the first-open day; \"by D7\" counts only phones " +
                      "old enough for it; \"first hour\" only phones with an hour of play or more (the run's clock with its choices and pauses, without the background). " +
                      "\"One run\" is the whole runs whose own events grant it. The simulated column is the range of the three cohorts (careful, first-card, clumsy): the share of " +
                      "single runs, the median run it came in and the median minutes, a person's (1.7 times the simulated). \"Against it\" compares the shares of runs: " +
                      "outside the range only when the whole 90 % interval of the phones' share is. " +
                      $"Phones whose first launch is not in their files, so that their day 1 is only the first day left there: {ClosedTestReport.Pct(phones.Count(p => !ClosedTestReport.FirstOpen(p.Phone).seen), phones.Count)}.").AppendLine();
        md.AppendLine("| Achievement | Day 1 | By D7 | First hour | One run | Simulated: one run, median run, minutes | Against it |");
        md.AppendLine("|---|---|---|---|---|---|---|");
        List<string> shown = Shown(phones);
        foreach (Row r in shown.Select(id => Count(id, phones)))
            md.AppendLine($"| {r.Id} | {ClosedTestReport.Pct(r.Day1, r.Phones)} | {Mature(r.ByD7, r.MatureD7)} | {Mature(r.FirstHour, r.PlayedAnHour)} | " +
                          $"{ClosedTestReport.Pct(r.RunsGranting, r.Runs)} | {Simulated(r.Id)} | {Against(r)} |");
        md.AppendLine();
        md.AppendLine("By first-open day (only what somebody of that day earned):").AppendLine();
        md.AppendLine("| First-open day | Achievement | Day 1 | By D7 | First hour |");
        md.AppendLine("|---|---|---|---|---|");
        foreach (var cohort in phones.GroupBy(p => p.FirstDay).OrderBy(g => g.Key))
        {
            foreach (Row r in shown.Where(id => cohort.Any(p => p.Earned.ContainsKey(id))).Select(id => Count(id, cohort)))
                md.AppendLine($"| {cohort.Key:yyyy-MM-dd} | {r.Id} | {ClosedTestReport.Pct(r.Day1, r.Phones)} | {Mature(r.ByD7, r.MatureD7)} | {Mature(r.FirstHour, r.PlayedAnHour)} |");
        }
        md.AppendLine();
        return md.ToString();
    }
}
