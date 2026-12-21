using System.Globalization;
using System.Text;

namespace Cryptforge.TelemetryReport;

// The closed test's page (docs/73 task 32): many phones' telemetry against docs/59 section 5's gates. Every share is printed
// with its count ("3 of 12 (25 %)"), never alone. Days are Europe/Istanbul days (docs/59: retention is cohorted by first-open
// day on Istanbul days).
public static class ClosedTestReport
{
    public static readonly TimeZoneInfo Istanbul = FindIstanbul();

    private static TimeZoneInfo FindIstanbul()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Turkey keeps UTC+3 all year since 2016.
            return TimeZoneInfo.CreateCustomTimeZone("Istanbul", TimeSpan.FromHours(3), "Istanbul", "Istanbul");
        }
    }

    public static DateOnly Day(DateTimeOffset time) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time, Istanbul).DateTime);

    public static string Pct(int n, int of) =>
        of == 0 ? $"{n} of 0 (-)" : string.Create(CultureInfo.InvariantCulture, $"{n} of {of} ({100.0 * n / of:0} %)");

    // "-" for no value (nothing to take a quantile of), never "NaN".
    private static string F(double value, string format = "0.0") => double.IsNaN(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);

    private static double Quantile(List<double> sorted, double q) => sorted.Count == 0 ? double.NaN : sorted[Math.Min(sorted.Count - 1, (int)(q * sorted.Count))];

    // A session whose wall clock jumped: a line's time went back more than 5 s, or moved more than 10 minutes away from the
    // session's own clock between two lines. Its days are the phone's clock's, read as they are.
    public static bool ClockJumped(List<TelemetryLine> session)
    {
        for (int i = 1; i < session.Count; i++)
        {
            double wall = (session[i].Time - session[i - 1].Time).TotalSeconds;
            double own = session[i].SessionSeconds - session[i - 1].SessionSeconds;
            if (wall < -5 || (!double.IsNaN(own) && Math.Abs(wall - own) > 600))
                return true;
        }
        return false;
    }

    public sealed class Cohort
    {
        public DateOnly Day;
        public int Installs;
        public int[] Retained = new int[3];
        public int[] Mature = new int[3];
    }

    public static readonly int[] RetentionDays = { 1, 7, 30 };

    // Each phone's first-open day: its first_open line, else its first session_start (said so in the page).
    public static (DateOnly day, bool seen) FirstOpen(Phone phone)
    {
        TelemetryLine? first = phone.Lines.FirstOrDefault(l => l.Event == "first_open");
        if (first != null)
            return (Day(first.Time), true);
        TelemetryLine? start = phone.Lines.Where(l => l.Event == "session_start").OrderBy(l => l.Time).FirstOrDefault();
        return (start != null ? Day(start.Time) : Day(phone.Lines.Min(l => l.Time)), false);
    }

    // A phone's active days (task 44): the days it began a play session, by a launch (session_start) or by a return that
    // started a new one (play_session: a phone left open overnight and back in the morning writes no session_start).
    public static bool BeginsASession(TelemetryLine line) => line.Event is "session_start" or "play_session";

    public static HashSet<DateOnly> ActiveDays(Phone phone) => new(phone.Lines.Where(BeginsASession).Select(l => Day(l.Time)));

    // The last day a phone's cohort days can be known (task 44): its own pull's date, from its folder's name; a phone whose
    // folder names no date takes `lastDay`, the latest session begun in any phone's files.
    public static DateOnly CutOff(Phone phone, DateOnly lastDay) => phone.Pulled ?? lastDay;

    // The latest play session begun in any phone's files, by a launch or a return; needs a line.
    public static DateOnly LastDay(List<Phone> phones) =>
        phones.SelectMany(p => p.Lines.GroupBy(l => l.Session).Select(g => g.FirstOrDefault(l => l.Event == "session_start") ?? g.MinBy(l => l.Seq)!)
            .Concat(p.Lines.Where(l => l.Event == "play_session"))).Max(l => Day(l.Time));

    // Each run that ended in defeat: the last room's floor_index ("?" for a death before any room) and run_end's killer.
    public static List<(string Floor, string Killer)> Deaths(List<Phone> phones)
    {
        var deaths = new List<(string Floor, string Killer)>();
        foreach (Phone phone in phones)
        {
            foreach (TelemetryLine end in phone.Lines.Where(l => l.Event == "run_end" && l.Text("result") == "defeat"))
            {
                TelemetryLine? lastRoom = phone.Lines.LastOrDefault(l => l.Run == end.Run && l.Event == "room_start");
                string floor = lastRoom?.Number("floor_index") is double f ? f.ToString("0", CultureInfo.InvariantCulture) : "?";
                string cause = end.Text("cause") ?? "";
                deaths.Add((floor, cause.StartsWith("killed_by:", StringComparison.Ordinal) ? cause["killed_by:".Length..] : cause.Length == 0 ? "(none)" : cause));
            }
        }
        return deaths;
    }

    public static List<Cohort> Retention(List<Phone> phones, DateOnly lastDay)
    {
        var cohorts = new SortedDictionary<DateOnly, Cohort>();
        foreach (Phone phone in phones.Where(p => p.Lines.Count > 0))
        {
            DateOnly day = FirstOpen(phone).day;
            if (!cohorts.TryGetValue(day, out Cohort? cohort))
                cohorts[day] = cohort = new Cohort { Day = day };
            cohort.Installs++;
            HashSet<DateOnly> active = ActiveDays(phone);
            DateOnly cutOff = CutOff(phone, lastDay);
            for (int i = 0; i < RetentionDays.Length; i++)
            {
                if (day > DateOnly.MaxValue.AddDays(-RetentionDays[i]))
                    continue;
                DateOnly target = day.AddDays(RetentionDays[i]);
                if (target > cutOff)
                    continue;
                cohort.Mature[i]++;
                if (active.Contains(target))
                    cohort.Retained[i]++;
            }
        }
        return cohorts.Values.ToList();
    }

    public static string Build(List<Phone> phones)
    {
        var md = new StringBuilder();
        var all = phones.SelectMany(p => p.Lines).ToList();
        if (all.Count == 0)
            return "# The closed test\n\nNo telemetry lines were read.\n";
        var sessions = phones.SelectMany(p => p.Lines.GroupBy(l => l.Session).Select(g => (Phone: p, Lines: g.OrderBy(l => l.Seq).ToList()))).ToList();
        // The last day read: the latest session begun, by a launch or a return (tasks 38 and 44) - a line from a clock thrown
        // ahead mid-session would otherwise make every cohort old enough for D7 and D30, with nobody back. A pull whose folder
        // names its date is cut off at that date instead (CutOff).
        DateOnly lastDay = LastDay(phones);
        int jumped = sessions.Count(s => ClockJumped(s.Lines));
        // docs/75 section 13: a climb killed and resumed in a later launch writes run_resume under its first launch's run id
        // in place of a second run_start, so every count below that goes by run_start, run_end or run id reads it once.
        var resumes = phones.SelectMany(p => p.Lines.Where(l => l.Event == "run_resume" && l.Run != null).Select(l => (p.Name, l.Run))).ToList();
        md.AppendLine("# The closed test: telemetry against docs/59 section 5").AppendLine();
        md.AppendLine($"{phones.Count} phones, {sessions.Count} sessions (launches), {all.Count} lines, Istanbul days {all.Min(l => Day(l.Time)):yyyy-MM-dd} to {lastDay:yyyy-MM-dd}. " +
                      $"Lines that did not parse (cut or broken): {phones.Sum(p => p.Broken)}; lines read twice (the same session and sequence) and dropped: {phones.Sum(p => p.Doubled)}; " +
                      $"sessions whose phone clock jumped: {Pct(jumped, sessions.Count)} (their days are the phone's clock's)." +
                      (resumes.Count == 0 ? "" : $" Runs killed and resumed (`run_resume`, docs/75 section 13), each read as one run: " +
                                                 $"{resumes.Distinct().Count()} runs, {resumes.Count} resumes.")).AppendLine();
        md.AppendLine("**One tester is a large step**: in a closed test of 12-24 people one phone moves a share by 4-8 points (docs/59). The page reads behaviour and bugs, not market fit.").AppendLine();

        // Builds.
        md.AppendLine("## Builds").AppendLine();
        md.AppendLine("| Build | Development | Phones | Sessions | Runs ended | Victories | Deaths |");
        md.AppendLine("|---|---|---|---|---|---|---|");
        var starts = sessions.Select(s => (s.Phone, s.Lines, Start: s.Lines.FirstOrDefault(l => l.Event == "session_start"))).ToList();
        foreach (var build in starts.GroupBy(s => (Version: s.Start?.Text("app_version") ?? "(no session_start)", Dev: s.Start?.Flag("development"))).OrderBy(g => g.Key.Version, StringComparer.Ordinal))
        {
            var ends = build.SelectMany(s => s.Lines).Where(l => l.Event == "run_end").ToList();
            md.AppendLine($"| {build.Key.Version} | {(build.Key.Dev is null ? "-" : build.Key.Dev.Value ? "yes" : "no")} | {build.Select(s => s.Phone).Distinct().Count()} | {build.Count()} | " +
                          $"{ends.Count} | {Pct(ends.Count(e => e.Text("result") == "victory"), ends.Count)} | {Pct(ends.Count(e => e.Text("result") == "defeat"), ends.Count)} |");
        }
        md.AppendLine();

        // Retention.
        List<Cohort> cohorts = Retention(phones, lastDay);
        int unseen = phones.Count(p => p.Lines.Count > 0 && !FirstOpen(p).seen);
        int undated = phones.Count(p => p.Lines.Count > 0 && p.Pulled is null);
        md.AppendLine("## Retention by first-open day (Istanbul)").AppendLine();
        md.AppendLine("Targets (docs/59): D1 30-35 %, D7 10-12 %, D30 4-6 %. A phone is back on a day it began a play session (a launch, or a return that started a new one: `play_session`). " +
                      "A day is counted only for phones old enough to have it (\"mature\") by their own pull's date, read from the pull folder's name (`device-yyyyMMdd-HHmmss`); D30 only after a cohort's full 30 days. " +
                      $"Phones whose folders name no date are cut off at the last day read ({lastDay:yyyy-MM-dd}): {Pct(undated, phones.Count)}. " +
                      $"Phones whose first_open was not in their files (an install older than its pull's files, or counters not this build's) take their first session's day: {Pct(unseen, phones.Count)}.").AppendLine();
        md.AppendLine("| First-open day | Installs | D1 | D7 | D30 |");
        md.AppendLine("|---|---|---|---|---|");
        foreach (Cohort c in cohorts)
            md.AppendLine($"| {c.Day:yyyy-MM-dd} | {c.Installs} | {string.Join(" | ", Enumerable.Range(0, 3).Select(i => c.Mature[i] == 0 ? "not yet" : Pct(c.Retained[i], c.Mature[i])))} |");
        md.AppendLine($"| **All** | {cohorts.Sum(c => c.Installs)} | {string.Join(" | ", Enumerable.Range(0, 3).Select(i => cohorts.Sum(c => c.Mature[i]) == 0 ? "not yet" : Pct(cohorts.Sum(c => c.Retained[i]), cohorts.Sum(c => c.Mature[i]))))} |");
        md.AppendLine();

        // Sessions.
        var lengths = all.Where(l => l.Event == "play_session").Select(l => l.Number("ended_sec")).Where(v => v is > 0).Select(v => v!.Value / 60.0).OrderBy(v => v).ToList();
        // Play sessions begun a day (task 44): launches and returns, over each phone's active days.
        var perDay = phones.SelectMany(p => p.Lines.Where(BeginsASession).GroupBy(l => Day(l.Time)).Select(g => (double)g.Count())).OrderBy(v => v).ToList();
        md.AppendLine("## Sessions").AppendLine();
        md.AppendLine("Targets (docs/59): play sessions of 6-10 minutes, 2-4 a day. A play session begins at a launch (`session_start`) or at a return from a trip long enough to end the one before " +
                      "(`play_session`, written on that return with the ended session's length). A length is read from `play_session`, so a session still open when the files were pulled, " +
                      "or the last one before the app was closed, has none.").AppendLine();
        md.AppendLine($"- Play session length, minutes: P25 / P50 / P75 **{F(Quantile(lengths, .25))} / {F(Quantile(lengths, .5))} / {F(Quantile(lengths, .75))}** of {lengths.Count} ended sessions; " +
                      $"in 6-10 minutes: {Pct(lengths.Count(v => v >= 6 && v <= 10), lengths.Count)}.");
        md.AppendLine($"- Play sessions begun a day (launches and returns), of the phone-days with either: P50 {F(Quantile(perDay, .5), "0")}; 2-4: {Pct(perDay.Count(v => v >= 2 && v <= 4), perDay.Count)}.").AppendLine();

        // The first run.
        md.AppendLine("## The first run's steps (each phone's first run)").AppendLine();
        int withRun = 0, firstRoom = 0, floorOne = 0, boss = 0, ended = 0, second = 0, firstDeath = 0;
        var toRun = new List<double>();
        foreach (Phone phone in phones)
        {
            TelemetryLine? runStart = phone.Lines.FirstOrDefault(l => l.Event == "run_start");
            if (phone.Lines.Any(l => l.Event == "first_death"))
                firstDeath++;
            if (phone.Lines.Count(l => l.Event == "run_start") >= 2)
                second++;
            if (runStart?.Run is null)
                continue;
            withRun++;
            TelemetryLine? sessionStart = phone.Lines.FirstOrDefault(l => l.Session == runStart.Session && l.Event == "session_start");
            if (sessionStart != null && !double.IsNaN(runStart.SessionSeconds))
                toRun.Add(runStart.SessionSeconds - sessionStart.SessionSeconds);
            var run = phone.Lines.Where(l => l.Run == runStart.Run).ToList();
            if (run.Any(l => l.Event == "room_complete" && l.Text("result") == "cleared"))
                firstRoom++;
            if (run.Any(l => l.Event == "floor_complete"))
                floorOne++;
            if (run.Any(l => l.Event == "boss_end" && l.Text("result") == "defeated"))
                boss++;
            if (run.Any(l => l.Event == "run_end"))
                ended++;
        }
        toRun.Sort();
        md.AppendLine("| Step | Phones |");
        md.AppendLine("|---|---|");
        md.AppendLine($"| Opened the game | {phones.Count} |");
        md.AppendLine($"| Started a run | {Pct(withRun, phones.Count)} |");
        md.AppendLine($"| Cleared the first run's first room | {Pct(firstRoom, phones.Count)} |");
        md.AppendLine($"| Felled the first run's first boss | {Pct(boss, phones.Count)} |");
        md.AppendLine($"| Cleared the first run's first floor | {Pct(floorOne, phones.Count)} |");
        md.AppendLine($"| Ended the first run (death, extract or victory) | {Pct(ended, phones.Count)} |");
        md.AppendLine($"| Died at least once (first_death) | {Pct(firstDeath, phones.Count)} |");
        md.AppendLine($"| Started a second run | {Pct(second, phones.Count)} |");
        md.AppendLine();
        md.AppendLine($"From the launch to the first run's start: P50 {F(Quantile(toRun, .5), "0")} s of {toRun.Count} phones.").AppendLine();

        // Deaths.
        List<(string Floor, string Killer)> deaths = Deaths(phones);
        md.AppendLine("## Deaths by floor and killer").AppendLine();
        md.AppendLine("A death is a run that ended in defeat; its floor is the last room's `floor_index` as the game writes it, its killer `run_end.cause`.").AppendLine();
        md.AppendLine("| Floor (`floor_index`) | Deaths |");
        md.AppendLine("|---|---|");
        foreach (var g in deaths.GroupBy(d => d.Floor).OrderBy(g => g.Key, StringComparer.Ordinal))
            md.AppendLine($"| {g.Key} | {Pct(g.Count(), deaths.Count)} |");
        md.AppendLine();
        md.AppendLine("| Killer | Deaths | Floors |");
        md.AppendLine("|---|---|---|");
        foreach (var g in deaths.GroupBy(d => d.Killer).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Take(12))
            md.AppendLine($"| {g.Key} | {Pct(g.Count(), deaths.Count)} | {string.Join(", ", g.GroupBy(d => d.Floor).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + ": " + x.Count()))} |");
        md.AppendLine();

        md.Append(AchievementsReport.Section(phones.Where(p => p.Lines.Count > 0).Select(p => AchievementsReport.Read(p, lastDay)).ToList()));

        // Frame times.
        md.AppendLine("## Frame times by phone").AppendLine();
        md.AppendLine("Not in the telemetry: FrameTimeProbe writes them to the Unity log only. Read from each phone's `logcat*.txt` where its pull holds one.").AppendLine();
        md.AppendLine("| Phone | Windows | p95 of the windows, P50 / worst (ms) | Frames over 35 ms |");
        md.AppendLine("|---|---|---|---|");
        foreach (Phone phone in phones)
        {
            var p95 = phone.FrameP95.OrderBy(v => v).ToList();
            md.AppendLine(p95.Count == 0
                ? $"| {phone.Name} | none | - | - |"
                : $"| {phone.Name} | {p95.Count} | {F(Quantile(p95, .5))} / {F(p95[^1])} | {Pct(phone.FramesOver35, phone.Frames)} |");
        }
        md.AppendLine();

        // Offers.
        var offers = all.Where(l => l.Event == "reward_offer").ToList();
        var results = all.Where(l => l.Event == "reward_result").ToList();
        int videoOffers = offers.Count(o => o.Text("offer") == "video");
        md.AppendLine("## Reward offers").AppendLine();
        md.AppendLine($"- Offers seen: {offers.Count} ({videoOffers} with a video button, {offers.Count - videoOffers} skips owned).");
        md.AppendLine($"- Watched (`reward_result` watched) of the video offers: {Pct(results.Count(r => r.Text("result") == "watched"), videoOffers)}; credited: {Pct(results.Count(r => r.Flag("credited") == true), results.Count)} of the results.");
        md.AppendLine("- Results: " + (results.Count == 0 ? "none" : string.Join(", ", results.GroupBy(r => r.Text("result") ?? "?").OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {Pct(g.Count(), results.Count)}"))) + ".").AppendLine();

        md.AppendLine("## What docs/59 asks that these events cannot answer").AppendLine();
        md.AppendLine("- **Paid, organic and friends kept apart:** no line says where an install came from.");
        md.AppendLine("- **Turkey:** no line names a country (by design).");
        md.AppendLine("- **Frame times in the field:** only in the Unity log, not the telemetry; a pull without logcat has none.");
        md.AppendLine("- **Purchases' revenue:** `store_purchase` names the product and result, not a price or currency.");
        md.AppendLine("- **The phone model:** nothing names the device (by design), so \"by phone\" here is by pull folder.");
        md.AppendLine("- **A death's floor on every run:** `run_end` carries no floor; it is read from the last `room_start`, so a death before any room has none.");
        md.AppendLine("- **D30:** only for cohorts 30 days old when the files were pulled.");
        return md.ToString();
    }
}
