using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Cryptforge.TelemetryReport;
using NUnit.Framework;

namespace Cryptforge.TelemetryReport.Tests;

// Generated phones with known answers (docs/73 task 32): retention by Istanbul day, the first run's steps, deaths by floor
// and killer, sessions, offers; broken and cut files, lines doubled across rotated files, two builds and a clock that jumps.
public sealed class ClosedTestReportTests
{
    private string _root = "";

    [SetUp]
    public void Folder()
    {
        _root = Path.Combine(Path.GetTempPath(), "cryptforge-telemetry-report-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TearDown]
    public void Remove() => Directory.Delete(_root, true);

    // Writes one phone's lines as the game does (TelemetryJson's envelope, flat fields).
    internal sealed class PhoneWriter
    {
        private readonly List<string> _lines = new();
        private string _session = "";
        private long _seq;
        private int _runs;
        // The session's own clock (st): the time the session has run, whatever the phone's wall clock does.
        private double _own;
        public string? Run;
        public DateTimeOffset Now;

        public void Launch(DateTimeOffset at, string version = "0.1.0", bool first = false, bool development = false)
        {
            _session = Guid.NewGuid().ToString("N");
            _seq = 0;
            _runs = 0;
            Now = at;
            _own = 0;
            Run = null;
            Write("session_start", $"\"schema\":2,\"app_version\":\"{version}\",\"platform\":\"android\",\"development\":{(development ? "true" : "false")},\"launch_ordinal\":1");
            if (first)
                Write("first_open", "");
        }

        public void Write(string name, string fields, double after = 1)
        {
            Now = Now.AddSeconds(after);
            _own += after;
            _seq++;
            var line = new StringBuilder();
            line.Append("{\"v\":2,\"seq\":").Append(_seq).Append(",\"t\":\"").Append(Now.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture))
                .Append("\",\"st\":").Append(_own.ToString("0.000", CultureInfo.InvariantCulture))
                .Append(",\"session\":\"").Append(_session).Append('"');
            if (Run != null)
                line.Append(",\"run\":\"").Append(Run).Append('"');
            line.Append(",\"event\":\"").Append(name).Append('"');
            if (fields.Length > 0)
                line.Append(',').Append(fields);
            line.Append('}');
            _lines.Add(line.ToString());
        }

        public string Session => _session;

        public void BeginRun() => Run = _session + "-" + (++_runs);

        // A run: the first room cleared, then death on floor_index `floor` by `killer` (null: a victory).
        public void PlayRun(int floor, string? killer)
        {
            BeginRun();
            Write("run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\"", 20);
            Write("room_start", "\"floor_index\":1,\"room_index\":0");
            Write("room_complete", "\"floor_index\":1,\"room_index\":0,\"result\":\"cleared\"", 30);
            for (int f = 1; f <= floor; f++)
                Write("room_start", $"\"floor_index\":{f},\"room_index\":1", 30);
            if (killer is null)
            {
                Write("boss_end", "\"floor_index\":1,\"result\":\"defeated\"", 30);
                Write("floor_complete", "\"floor_index\":1", 5);
                Write("run_end", "\"result\":\"victory\",\"cause\":\"victory\"", 60);
            }
            else
                Write("run_end", $"\"result\":\"defeat\",\"cause\":\"killed_by:{killer}\"", 60);
            Run = null;
        }

        // A return that starts a new play session, `after` seconds on (the trip away): its line ends the one before.
        public void PlaySession(double minutes, double after = 1) =>
            Write("play_session", $"\"ordinal\":1,\"ended_sec\":{(minutes * 60).ToString("0.000", CultureInfo.InvariantCulture)}", after);

        public void Save(string folder, string file = "events.jsonl", int from = 0, int count = -1, string tail = "")
        {
            Directory.CreateDirectory(folder);
            IEnumerable<string> lines = _lines.Skip(from);
            if (count >= 0)
                lines = lines.Take(count);
            File.WriteAllText(Path.Combine(folder, file), string.Join("\n", lines) + "\n" + tail);
        }
    }

    // 22:30 UTC is already the next day in Istanbul (UTC+3).
    private static readonly DateTimeOffset Day1 = new(2027, 2, 1, 10, 0, 0, TimeSpan.Zero);

    private List<Phone> Phones()
    {
        // A: opens day 1, back on day 2 and day 8: D1 and D7. Dies on floor 2 to the Warden, then wins.
        var a = new PhoneWriter();
        a.Launch(Day1, first: true);
        a.PlayRun(2, "enemy_forge_warden");
        a.PlayRun(1, null);
        a.PlaySession(8);
        a.Launch(Day1.AddDays(1));
        a.PlaySession(5);
        a.Launch(Day1.AddDays(7));
        a.PlayRun(1, "pit");
        a.PlaySession(12);
        // Its files: rotated, with three lines in both (a retried batch), and a cut last line.
        string fa = Path.Combine(_root, "phone-a", "telemetry");
        a.Save(fa, "events.1.jsonl", 0, 12);
        a.Save(fa, "events.jsonl", 9, -1, "{\"v\":2,\"seq\":99,\"t\":\"2027-02-08T1");

        // B: opens day 1 at 22:30 UTC (Istanbul day 2), never again: no D1. Dies on floor 1 to the pit. Another build.
        var b = new PhoneWriter();
        b.Launch(Day1.AddHours(12.5), version: "0.2.0", first: true);
        b.PlayRun(1, "pit");
        b.PlaySession(7);
        b.Save(Path.Combine(_root, "phone-b"));

        // C: opens day 1, back on day 2 with its clock thrown a day ahead mid-session. No run. A broken line.
        var c = new PhoneWriter();
        c.Launch(Day1.AddHours(1), first: true);
        c.PlaySession(3);
        c.Launch(Day1.AddDays(1).AddHours(2));
        c.Write("app_background", "\"run_active\":false");
        c.Now = c.Now.AddDays(1);
        c.Write("app_foreground", "\"background_sec\":20");
        c.Save(Path.Combine(_root, "phone-c"), tail: "not json at all\n");
        return TelemetryReader.ReadAll(_root);
    }

    [Test]
    public void TheReaderDropsWhatItMust()
    {
        List<Phone> phones = Phones();
        Assert.That(phones.Select(p => p.Name), Is.EqualTo(new[] { "phone-a", "phone-b", "phone-c" }));
        Phone a = phones[0];
        Assert.That(a.Doubled, Is.EqualTo(3), "the lines in both rotated files read once");
        Assert.That(a.Broken, Is.EqualTo(1), "the cut last line");
        Assert.That(phones[2].Broken, Is.EqualTo(1));
        Assert.That(a.Lines.Select(l => (l.Session, l.Seq)).Distinct().Count(), Is.EqualTo(a.Lines.Count));
    }

    [Test]
    public void RetentionIsByIstanbulDay()
    {
        List<Phone> phones = Phones();
        DateOnly last = phones.SelectMany(p => p.Lines).Max(l => ClosedTestReport.Day(l.Time));
        List<ClosedTestReport.Cohort> cohorts = ClosedTestReport.Retention(phones, last);
        // A and C open on Istanbul day 1; B's 22:30 UTC is Istanbul day 2.
        Assert.That(cohorts.Select(c => (c.Day.Day, c.Installs)), Is.EqualTo(new[] { (1, 2), (2, 1) }));
        Assert.That(cohorts[0].Retained[0], Is.EqualTo(2), "A and C came back on day 2");
        Assert.That(cohorts[0].Retained[1], Is.EqualTo(1), "A came back on day 8");
        Assert.That(cohorts[0].Mature[2], Is.Zero, "no cohort is 30 days old");
        Assert.That(cohorts[1].Retained[0], Is.Zero, "B never came back");
    }

    [Test]
    public void ThePageReadsTheKnownAnswers()
    {
        string page = ClosedTestReport.Build(Phones());
        TestContext.Out.WriteLine(page);
        StringAssert.Contains("| Started a run | 2 of 3 (67 %) |", page);
        StringAssert.Contains("| Started a second run | 1 of 3 (33 %) |", page);
        StringAssert.Contains("| pit | 2 of 3 (67 %) | 1: 2 |", page);
        StringAssert.Contains("| enemy_forge_warden | 1 of 3 (33 %) | 2: 1 |", page);
        StringAssert.Contains("sessions whose phone clock jumped: 1 of 6 (17 %)", page);
        StringAssert.Contains("| 0.2.0 |", page);
        StringAssert.Contains("| 0.1.0 |", page);
        StringAssert.Contains("in 6-10 minutes: 2 of 5 (40 %)", page);
        // B opened on Istanbul day 2: its D7 (day 9) comes after the last day read, so it is not counted yet.
        StringAssert.Contains("| **All** | 3 | 2 of 3 (67 %) | 1 of 2 (50 %) | not yet |", page);
    }

    [Test]
    public void NoShareWithoutItsCount()
    {
        string page = ClosedTestReport.Build(Phones());
        foreach (Match m in Regex.Matches(page, @"[^\n]{0,24}%"))
        {
            // A share is "n of m (x %)"; the only other % are the targets' and docs/59's words.
            // docs/76's simulated shares name their 2400 runs right after them, and its 90 % interval is a rule, not a share.
            if (page[(m.Index + m.Length)..].StartsWith(" of 2400 runs", StringComparison.Ordinal) || m.Value.EndsWith("whole 90 %", StringComparison.Ordinal))
                continue;
            if (m.Value.Contains("Targets") || m.Value.Contains("D1 30-35") || Regex.IsMatch(m.Value, @"\d+-\d+ %") || m.Value.Contains("D7 10-12") || m.Value.Contains("D30 4-6"))
                continue;
            Assert.That(m.Value, Does.Match(@"\d+ of \d+ \(\d+ %$"), "a share printed without its count: " + m.Value);
        }
    }

    // Task 38: a tester pulled twice (device-A on day 7, device-B on day 30) is one phone, its lines once.
    [Test]
    public void OnePhonePulledTwiceIsOnePhone()
    {
        var p = new PhoneWriter();
        p.Launch(Day1, first: true);
        p.PlayRun(1, "pit");
        p.Save(Path.Combine(_root, "device-A", "telemetry"));
        p.Launch(Day1.AddDays(2));
        p.PlayRun(2, "enemy_forge_warden");
        p.Save(Path.Combine(_root, "device-B", "telemetry"));
        List<Phone> phones = TelemetryReader.ReadAll(_root);
        Assert.That(phones, Has.Count.EqualTo(1));
        Assert.That(phones[0].Lines.Count(l => l.Event == "run_end"), Is.EqualTo(2));
    }

    // Task 38: a number past a double's range is a line read, never an exception that ends the report.
    [Test]
    public void AHugeNumberNeverThrows()
    {
        TelemetryLine? line = TelemetryReader.Parse("{\"v\":2,\"seq\":1,\"t\":\"2027-02-01T10:00:00.000Z\",\"st\":1e400,\"session\":\"s\",\"event\":\"play_session\",\"ended_sec\":1e400}");
        Assert.That(line, Is.Not.Null);
        Assert.That(line!.Number("ended_sec"), Is.Null);
    }

    // Task 38: one line from a clock thrown years ahead does not make every cohort "old enough" with nobody retained.
    [Test]
    public void AClockThrownAheadDoesNotAgeTheCohorts()
    {
        var p = new PhoneWriter();
        p.Launch(Day1, first: true);
        p.Write("app_background", "\"run_active\":false");
        p.Now = p.Now.AddYears(3);
        p.Write("app_foreground", "\"background_sec\":20");
        p.Save(Path.Combine(_root, "jumper"));
        string page = ClosedTestReport.Build(TelemetryReader.ReadAll(_root));
        StringAssert.Contains("| **All** | 1 | not yet | not yet | not yet |", page);
    }

    [Test]
    public void AnEmptyMeasureReadsADashNotNaN()
    {
        var p = new PhoneWriter();
        p.Launch(Day1, first: true);
        p.Save(Path.Combine(_root, "only"));
        string page = ClosedTestReport.Build(TelemetryReader.ReadAll(_root));
        Assert.That(page, Does.Not.Contain("NaN"));
        StringAssert.Contains("**- / - / -** of 0 ended sessions", page);
    }

    [Test]
    public void NothingReadIsAPageThatSaysSo()
    {
        Assert.That(ClosedTestReport.Build(TelemetryReader.ReadAll(_root)), Does.Contain("No telemetry lines were read."));
    }

    // Task 44: a play session begins at a launch (session_start) or at a return that starts a new one (play_session, docs/58
    // 7.8 point 4). A day of one launch and two returns is three sessions, not the two play_session lines.
    [Test]
    public void SessionsADayCountLaunchesAndReturns()
    {
        var p = new PhoneWriter();
        p.Launch(Day1, first: true);
        p.PlaySession(7, 1800);
        p.PlaySession(8, 1800);
        p.Launch(Day1.AddDays(1));
        p.Save(Path.Combine(_root, "phone"));
        string page = ClosedTestReport.Build(TelemetryReader.ReadAll(_root));
        TestContext.Out.WriteLine(page);
        // Day 1: one launch and two returns, 3; day 2: one launch, 1.
        StringAssert.Contains("P50 3; 2-4: 1 of 2 (50 %)", page);
    }

    // Task 44: a phone left open overnight and back the next morning writes no session_start that day, only play_session.
    // That day is an active day: the phone came back.
    [Test]
    public void APlaySessionDayIsAnActiveDay()
    {
        var p = new PhoneWriter();
        p.Launch(Day1, first: true);
        p.PlaySession(6, 86400);
        p.Save(Path.Combine(_root, "phone"));
        List<Phone> phones = TelemetryReader.ReadAll(_root);
        List<ClosedTestReport.Cohort> cohorts = ClosedTestReport.Retention(phones, ClosedTestReport.Day(Day1).AddDays(7));
        Assert.That(cohorts[0].Retained[0], Is.EqualTo(1), "back on day 2 by a return");
        // The page's own last day reads the return too, so day 2 is mature.
        StringAssert.Contains("| **All** | 1 | 1 of 1 (100 %) | not yet | not yet |", ClosedTestReport.Build(phones));
    }

    // Task 44: each phone's cohort days are mature up to its own pull's date (Pull-DeviceEvidence.ps1's device-yyyyMMdd-HHmmss
    // folder), not the latest day any phone was read: a phone pulled on day 3 cannot show its D7.
    [Test]
    public void TheMatureCutOffIsEachPullsOwnDate()
    {
        // Opens 1 February, never back, pulled 3 February: D1 known (no), D7 not yet.
        var early = new PhoneWriter();
        early.Launch(Day1, first: true);
        early.PlaySession(7);
        early.Save(Path.Combine(_root, "device-20270203-120000", "telemetry"));
        // Opens 1 February, back on 8 February, pulled 10 February: D1 no, D7 yes.
        var late = new PhoneWriter();
        late.Launch(Day1, first: true);
        late.Launch(Day1.AddDays(7));
        late.Save(Path.Combine(_root, "device-20270210-120000", "telemetry"));
        List<Phone> phones = TelemetryReader.ReadAll(_root);
        string page = ClosedTestReport.Build(phones);
        TestContext.Out.WriteLine(page);
        StringAssert.Contains("| **All** | 2 | 0 of 2 (0 %) | 1 of 1 (100 %) | not yet |", page);
    }

    // Task 44: the README's numbers for Tools/CombatChecks/DeviceSamples are what the reader reads there.
    [Test]
    public void TheReadmeSampleNumbersAreTheSamples()
    {
        DirectoryInfo? repo = new(TestContext.CurrentContext.TestDirectory);
        while (repo != null && !Directory.Exists(Path.Combine(repo.FullName, "Tools", "CombatChecks", "DeviceSamples")))
            repo = repo.Parent;
        Assert.That(repo, Is.Not.Null, "the repository above the test's folder");
        string readme = File.ReadAllText(Path.Combine(repo!.FullName, "Tools", "TelemetryReport", "README.md"));
        Match m = Regex.Match(readme, @"it reads (\d+) phones?,\s+(\d+) sessions\s+and\s+(\d+)\s+lines");
        Assert.That(m.Success, "the README's sentence on the samples");
        List<Phone> phones = TelemetryReader.ReadAll(Path.Combine(repo.FullName, "Tools", "CombatChecks", "DeviceSamples"));
        var lines = phones.SelectMany(p => p.Lines).ToList();
        Assert.That((int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)),
            Is.EqualTo((phones.Count, lines.Select(l => l.Session).Distinct().Count(), lines.Count)));
    }

    // docs/75 section 13: a climb killed on floor 2 and resumed in a later launch (run_resume under the first launch's run
    // id) is one run, begun once and ended once, its death on the floor it fell on.
    [Test]
    public void AClimbKilledAndResumedIsOneRun()
    {
        var p = new PhoneWriter();
        p.Launch(Day1, first: true);
        p.Run = "s1-1";
        p.Write("run_start", "\"run_ordinal\":1,\"hero_id\":\"hero_vanguard\"", 20);
        p.Write("room_start", "\"floor_index\":1,\"room_index\":0");
        p.Write("room_complete", "\"floor_index\":1,\"room_index\":0,\"result\":\"cleared\"", 30);
        p.Write("floor_complete", "\"floor_index\":1", 5);
        p.Write("extract_choice", "\"floor_index\":1,\"choice\":\"descend\"");
        p.Write("run_interrupted", "\"reason\":\"quit\"", 2);
        p.Run = null;
        p.Launch(Day1.AddMinutes(30));
        p.Run = "s1-1";
        p.Write("run_resume", "\"floor_index\":2,\"start_floor\":1,\"hero_id\":\"hero_vanguard\",\"seed\":7,\"tier\":0,\"run_level\":4", 10);
        p.Write("room_start", "\"floor_index\":2,\"room_index\":0");
        p.Write("run_end", "\"result\":\"defeat\",\"cause\":\"killed_by:enemy_forge_warden\"", 60);
        p.Run = null;
        p.Save(Path.Combine(_root, "phone"));
        string page = ClosedTestReport.Build(TelemetryReader.ReadAll(_root));
        TestContext.Out.WriteLine(page);
        StringAssert.Contains("| 0.1.0 | no | 1 | 2 | 1 | 0 of 1 (0 %) | 1 of 1 (100 %) |", page);
        StringAssert.Contains("| Ended the first run (death, extract or victory) | 1 of 1 (100 %) |", page);
        StringAssert.Contains("| Started a second run | 0 of 1 (0 %) |", page);
        StringAssert.Contains("| 2 | 1 of 1 (100 %) |", page);
        StringAssert.Contains("| enemy_forge_warden | 1 of 1 (100 %) | 2: 1 |", page);
        StringAssert.Contains("Runs killed and resumed (`run_resume`, docs/75 section 13), each read as one run: 1 runs, 1 resumes", page);
    }
}
