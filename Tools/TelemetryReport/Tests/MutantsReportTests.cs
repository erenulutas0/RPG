using System.Globalization;
using Cryptforge.TelemetryReport;
using NUnit.Framework;

namespace Cryptforge.TelemetryReport.Tests;

// docs/73 task 70: the closed test page's rules at their edges, each phone made by hand with a known answer.
public sealed class MutantsReportTests
{
    private static readonly DateTimeOffset Open = new(2027, 2, 1, 9, 0, 0, TimeSpan.Zero);

    private static TelemetryLine Line(string json) => TelemetryReader.Parse(json) ?? throw new ArgumentException(json);

    // A line `seconds` into a session begun on day `day` after Open, its own clock beside the wall's unless `own` says other.
    private static TelemetryLine At(string session, long seq, string name, double day = 0, double seconds = 0, string fields = "", double? own = null, string? run = null) =>
        Line("{\"v\":2,\"seq\":" + seq + ",\"t\":\"" + Open.AddDays(day).AddSeconds(seconds).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) +
             "\",\"st\":" + (own ?? seconds).ToString(CultureInfo.InvariantCulture) + ",\"session\":\"" + session + "\"" + (run is null ? "" : ",\"run\":\"" + run + "\"") +
             ",\"event\":\"" + name + "\"" + (fields.Length > 0 ? "," + fields : "") + "}");

    private static Phone Of(string name, params TelemetryLine[] lines) => new() { Name = name, Lines = lines.ToList() };

    private static string Page(params Phone[] phones) => ClosedTestReport.Build(phones.ToList());

    // Back more than 5 s, or more than 10 minutes from the session's own clock: a jump. Up to those, a phone's clock set right.
    [TestCase(-5, 0, false)]
    [TestCase(-5.5, 0, true)]
    [TestCase(600, 0, false)]
    [TestCase(601, 0, true)]
    [TestCase(3600, 3600, false)]
    [TestCase(10, 611, true)]
    public void AClockJumpsPastItsAllowance(double wall, double own, bool jumped) =>
        Assert.That(ClosedTestReport.ClockJumped(new List<TelemetryLine> { At("s", 1, "a", 0, 0, own: 0), At("s", 2, "b", 0, wall, own: own) }), Is.EqualTo(jumped));

    // A cohort's D1, D7 and D30 are each known on the very day, and not the day before.
    [TestCase(0, "not yet | not yet | not yet")]
    [TestCase(1, "0 of 1 (0 %) | not yet | not yet")]
    [TestCase(6, "0 of 1 (0 %) | not yet | not yet")]
    [TestCase(7, "0 of 1 (0 %) | 0 of 1 (0 %) | not yet")]
    [TestCase(29, "0 of 1 (0 %) | 0 of 1 (0 %) | not yet")]
    [TestCase(30, "0 of 1 (0 %) | 0 of 1 (0 %) | 0 of 1 (0 %)")]
    public void ADayIsKnownOnceThePullReachesIt(int pulledAfter, string columns)
    {
        Phone phone = Of("p", At("s", 1, "session_start"), At("s", 2, "first_open"));
        phone.Pulled = ClosedTestReport.Day(Open).AddDays(pulledAfter);
        Assert.That(Page(phone), Does.Contain("| 2027-02-01 | 1 | " + columns + " |"));
    }

    // Without a first_open the first session is the phone's day, and the page says how many phones that is.
    [Test]
    public void APhoneWithoutItsFirstOpenTakesItsFirstSession()
    {
        Phone seen = Of("a", At("a", 1, "session_start", 2), At("a", 2, "first_open", 2));
        Phone unseen = Of("b", At("b", 1, "app_background", 3), At("c", 1, "session_start", 5), At("d", 1, "session_start", 4));
        Assert.That(ClosedTestReport.FirstOpen(seen), Is.EqualTo((new DateOnly(2027, 2, 3), true)));
        Assert.That(ClosedTestReport.FirstOpen(unseen), Is.EqualTo((new DateOnly(2027, 2, 5), false)), "the earliest launch");
        Assert.That(ClosedTestReport.FirstOpen(Of("n", At("n", 2, "x", 3), At("n", 1, "y", 1))), Is.EqualTo((new DateOnly(2027, 2, 2), false)), "no launch: its first line");
        Assert.That(Page(seen, unseen), Does.Contain("take their first session's day: 1 of 2 (50 %)."));
    }

    // A phone whose files hold nothing but broken lines is a phone pulled, but no install: it has no day to begin on.
    [Test]
    public void APhoneOfOnlyBrokenLinesHasNoDay()
    {
        string page = Page(Of("one line", At("a", 1, "session_start")), new Phone { Name = "broken", Broken = 4 });
        Assert.That(page, Does.Contain("2 phones, 1 sessions (launches), 1 lines"));
        Assert.That(page, Does.Contain("(cut or broken): 4;"));
        Assert.That(page, Does.Contain("| **All** | 1 |"));
        Assert.That(page, Does.Contain("at the last day read (2027-02-01): 1 of 2 (50 %)."));
        Assert.That(page, Does.Contain("take their first session's day: 1 of 2 (50 %)."));
    }

    // The last day read is the last session begun: a line whose clock ran three years ahead makes no cohort old.
    [Test]
    public void ALateLineOfASessionIsNotItsDay() =>
        Assert.That(Page(Of("p", At("s", 1, "session_start"), At("s", 2, "app_foreground", 1100))), Does.Contain("| **All** | 1 | not yet | not yet | not yet |"));

    // docs/59's bands hold their ends: 6 and 10 minutes, 2 and 4 sessions a day.
    [Test]
    public void TheTargetBandsHoldTheirEnds()
    {
        var lines = new List<TelemetryLine>();
        long seq = 0;
        // Sessions begun on five days: 1, 2, 4, 5, 3. Lengths, in minutes, on day 3's returns and day 1's.
        int[] days = { 1, 2, 4, 5, 3 };
        double[] minutes = { 5.9, 6, 10, 10.1, 0, 20, 2, 8, 3, 4 };
        int ended = 0;
        for (int day = 0; day < days.Length; day++)
        {
            lines.Add(At("s" + day, ++seq, "session_start", day));
            for (int i = 1; i < days[day]; i++)
                lines.Add(At("s" + day, ++seq, "play_session", day, i * 1000, "\"ended_sec\":" + (minutes[ended++] * 60).ToString(CultureInfo.InvariantCulture)));
        }
        string page = Page(Of("p", lines.ToArray()));
        Assert.That(ended, Is.EqualTo(10));
        // Nine lengths above 0: 2 3 4 5.9 6 8 10 10.1 20.
        Assert.That(page, Does.Contain("P25 / P50 / P75 **4.0 / 6.0 / 10.0** of 9 ended sessions; in 6-10 minutes: 3 of 9 (33 %)."));
        Assert.That(page, Does.Contain("P50 3; 2-4: 3 of 5 (60 %)."));
    }

    // The first run's steps are the first run's: what a later run did does not count, a fail does not clear, and the time to
    // it runs from its own launch.
    [Test]
    public void TheStepsAreTheFirstRunsOwn()
    {
        TelemetryLine[] Climb(string session, string run, long seq, double day, string room, string boss, bool floor) => new[]
        {
            At(session, seq, "run_start", day, 40, run: run),
            At(session, seq + 1, "room_complete", day, 50, "\"result\":\"" + room + "\"", run: run),
            At(session, seq + 2, "boss_end", day, 60, "\"result\":\"" + boss + "\"", run: run),
            At(session, seq + 3, floor ? "floor_complete" : "other", day, 70, run: run)
        };
        Phone late = Of("late", new[] { At("a", 1, "session_start", 0, 10) }
            .Concat(Climb("a", "r1", 2, 0, "failed", "lost", false)).Concat(new[] { At("a", 8, "first_death", 0, 75) })
            .Concat(Climb("a", "r2", 10, 1, "cleared", "defeated", true)).Append(At("a", 20, "run_end", 1, 90, "\"result\":\"victory\"", run: "r2")).ToArray());
        Phone good = Of("good", new[] { At("b", 1, "session_start") }.Concat(Climb("b", "r3", 2, 0, "cleared", "defeated", true))
            .Append(At("b", 9, "run_end", 0, 90, "\"result\":\"extract\"", run: "r3")).ToArray());
        Phone twin = Of("twin", new[] { At("d", 1, "session_start") }.Concat(Climb("d", "r4", 2, 0, "cleared", "defeated", true))
            .Append(At("d", 9, "run_end", 0, 90, "\"result\":\"extract\"", run: "r4")).ToArray());
        Phone idle = Of("idle", At("c", 1, "session_start"));
        string page = Page(late, good, twin, idle);
        foreach (string row in new[]
                 {
                     "| Opened the game | 4 |", "| Started a run | 3 of 4 (75 %) |", "| Cleared the first run's first room | 2 of 4 (50 %) |",
                     "| Felled the first run's first boss | 2 of 4 (50 %) |", "| Cleared the first run's first floor | 2 of 4 (50 %) |",
                     "| Ended the first run (death, extract or victory) | 2 of 4 (50 %) |", "| Died at least once (first_death) | 1 of 4 (25 %) |",
                     "| Started a second run | 1 of 4 (25 %) |", "P50 40 s of 3 phones."
                 })
            Assert.That(page, Does.Contain(row));
    }

    // A death with no room before it has no floor, one with no cause no killer, and other endings are not deaths.
    [Test]
    public void ADeathsFloorAndKillerAreItsOwnRuns()
    {
        string page = Page(Of("p",
            At("s", 1, "session_start", fields: "\"app_version\":\"1.0\",\"development\":true"),
            At("s", 2, "room_start", 0, 1, "\"floor_index\":4", run: "a"), At("s", 3, "room_start", 0, 2, "\"floor_index\":5", run: "a"),
            At("s", 4, "run_end", 0, 3, "\"result\":\"defeat\",\"cause\":\"killed_by:pit\"", run: "a"),
            At("s", 5, "run_end", 0, 4, "\"result\":\"defeat\"", run: "b"),
            At("s", 6, "run_end", 0, 5, "\"result\":\"defeat\",\"cause\":\"quit\"", run: "c"),
            At("s", 7, "run_end", 0, 6, "\"result\":\"extract\"", run: "d")));
        foreach (string row in new[]
                 {
                     "| 1.0 | yes | 1 | 1 | 4 | 0 of 4 (0 %) | 3 of 4 (75 %) |", "| 5 | 1 of 3 (33 %) |", "| ? | 2 of 3 (67 %) |",
                     "| pit | 1 of 3 (33 %) | 5: 1 |", "| (none) | 1 of 3 (33 %) | ?: 1 |", "| quit | 1 of 3 (33 %) | ?: 1 |"
                 })
            Assert.That(page, Does.Contain(row));
    }

    [Test]
    public void AnOffersAnswersAreCountedOverTheVideosOffered()
    {
        Assert.That(Page(Of("p", At("s", 1, "session_start"))), Does.Contain("- Results: none."));
        string page = Page(Of("p", At("s", 1, "session_start"),
            At("s", 2, "reward_offer", fields: "\"offer\":\"video\""), At("s", 3, "reward_offer", fields: "\"offer\":\"video\""),
            At("s", 4, "reward_offer", fields: "\"offer\":\"video\""), At("s", 5, "reward_offer", fields: "\"offer\":\"owned\""),
            At("s", 6, "reward_result", fields: "\"result\":\"watched\",\"credited\":true"), At("s", 7, "reward_result", fields: "\"result\":\"watched\",\"credited\":false"),
            At("s", 8, "reward_result", fields: "\"result\":\"closed\"")));
        Assert.That(page, Does.Contain("- Offers seen: 4 (3 with a video button, 1 skips owned)."));
        Assert.That(page, Does.Contain("of the video offers: 2 of 3 (67 %); credited: 1 of 3 (33 %) of the results."));
        Assert.That(page, Does.Contain("- Results: watched 2 of 3 (67 %), closed 1 of 3 (33 %)."));
    }

    // A line must name its session, event, time and sequence; the version and the session's clock may be missing.
    [Test]
    public void ALineIsReadOnlyWithItsFourNames()
    {
        const string good = "{\"seq\":3,\"t\":\"2027-02-01T10:00:00.000Z\",\"session\":\"s\",\"event\":\"e\",\"n\":2,\"b\":false,\"w\":\"x\"}";
        TelemetryLine line = Line(good);
        Assert.That((line.Version, line.Seq, line.Run, double.IsNaN(line.SessionSeconds)), Is.EqualTo((1, 3L, (string?)null, true)));
        Assert.That((line.Number("n"), line.Flag("b"), line.Text("w")), Is.EqualTo(((double?)2, (bool?)false, (string?)"x")));
        Assert.That((line.Number("w"), line.Flag("n"), line.Text("b"), line.Text("none")), Is.EqualTo(((double?)null, (bool?)null, (string?)null, (string?)null)));
        Assert.That(line.Fields.Keys, Is.EquivalentTo(new[] { "n", "b", "w" }), "the envelope is not a field");
        Assert.That(At("s", 1, "e", run: "r").Fields, Is.Empty, "nor the version, the session's clock or the run");
        foreach ((string from, string to) in new[]
                 {
                     ("\"seq\":3,", ""), ("\"seq\":3", "\"seq\":1.5"), ("\"t\":\"2027-02-01T10:00:00.000Z\",", ""), ("2027-02-01T10:00:00.000Z", "today"),
                     ("\"t\":\"2027-02-01T10:00:00.000Z\"", "\"t\":5"), ("\"session\":\"s\",", ""), ("\"session\":\"s\"", "\"session\":7"),
                     ("\"event\":\"e\",", ""), ("\"event\":\"e\"", "\"event\":null")
                 })
        {
            string bad = good.Replace(from, to);
            Assert.That(bad, Is.Not.EqualTo(good));
            Assert.That(TelemetryReader.Parse(bad), Is.Null, bad);
        }
        Assert.That(TelemetryReader.Parse("[]"), Is.Null);
    }

    [TestCase("device-20270203-120000", "2027-02-03")]
    [TestCase("device-20270203-120000 + device-20270301-120000", "2027-03-01")]
    [TestCase("device-20270301-120000 + device-20270203-120000", "2027-03-01")]
    [TestCase("device-20271340-120000", null)]
    [TestCase("phone-a", null)]
    public void APullsDayIsItsFoldersLatest(string name, string? day) =>
        Assert.That(TelemetryReader.PullDay(name)?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Is.EqualTo(day));

    // A folder that holds a phone's lines itself is a phone, and its subfolders are others.
    [Test]
    public void TheFoldersOwnLinesAreAPhone()
    {
        string root = Path.Combine(Path.GetTempPath(), "cryptforge-report-root-" + Guid.NewGuid().ToString("N"));
        try
        {
            static string Start(string session) => "{\"seq\":1,\"t\":\"2027-02-01T10:00:00.000Z\",\"session\":\"" + session + "\",\"event\":\"session_start\"}\n";
            Directory.CreateDirectory(Path.Combine(root, "b"));
            File.WriteAllText(Path.Combine(root, "events.jsonl"), Start("own"));
            File.WriteAllText(Path.Combine(root, "b", "events.jsonl"), Start("other"));
            Assert.That(TelemetryReader.ReadAll(root).Select(p => string.Join(",", p.Lines.Select(l => l.Session))), Is.EqualTo(new[] { "own", "other" }));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // Two pulls of one phone: every line once, the later date, what broke and the frame windows of both; and the windows are
    // read from the log's own lines.
    [Test]
    public void TwoPullsAddUpToOnePhone()
    {
        string root = Path.Combine(Path.GetTempPath(), "cryptforge-report-edges-" + Guid.NewGuid().ToString("N"));
        try
        {
            const string first = "{\"seq\":1,\"t\":\"2027-02-01T10:00:00.000Z\",\"st\":0,\"session\":\"s\",\"event\":\"session_start\"}";
            const string later = "{\"seq\":2,\"t\":\"2027-02-01T10:00:05.000Z\",\"st\":5,\"session\":\"s\",\"event\":\"first_open\"}";
            const string stranger = "{\"seq\":1,\"t\":\"2027-02-01T10:00:00.000Z\",\"st\":0,\"session\":\"other\",\"event\":\"session_start\"}";
            void Pull(string name, string lines, string? log)
            {
                Directory.CreateDirectory(Path.Combine(root, name, "telemetry"));
                File.WriteAllText(Path.Combine(root, name, "telemetry", "events.jsonl"), lines);
                if (log != null)
                    File.WriteAllText(Path.Combine(root, name, "logcat.txt"), log);
            }

            static string Window(int frames, string p95, int over) =>
                $"I Unity: [Perf] window 1: {frames} frames in 10.0 s (60 fps), p50 16.6, p95 {p95}, p99 30.0, max 41.0 ms, over 20 ms 9, over 35 ms {over}; x\n";
            Pull("device-20270202-100000", first + "\n\ncut\n", "noise\n" + Window(600, "18.5", 2));
            Pull("device-20270204-100000", later + "\n" + first + "\n" + later + "\nbad\n", Window(400, "22.5", 1) + Window(100, "33.0", 1));
            Pull("empty", "", null);
            Pull("other", stranger + "\n", null);
            List<Phone> phones = TelemetryReader.ReadAll(root);
            Assert.That(phones.Select(p => p.Name), Is.EqualTo(new[] { "device-20270202-100000 + device-20270204-100000", "other" }));
            Phone phone = phones[0];
            Assert.That(phone.Lines.Select(l => l.Seq), Is.EqualTo(new[] { 1L, 2L }));
            Assert.That((phone.Doubled, phone.Broken, phone.Pulled), Is.EqualTo((2, 2, (DateOnly?)new DateOnly(2027, 2, 4))));
            Assert.That((phone.Frames, phone.FramesOver35), Is.EqualTo((1100, 4)));
            Assert.That(phone.FrameP95, Is.EqualTo(new[] { 18.5, 22.5, 33.0 }));
            string page = ClosedTestReport.Build(phones);
            Assert.That(page, Does.Contain("| 3 | 22.5 / 33.0 | 4 of 1100 (0 %) |"));
            Assert.That(page, Does.Contain("| other | none | - | - |"));
            Assert.That(page, Does.Contain("cut off at the last day read (2027-02-01): 1 of 2 (50 %)"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}
