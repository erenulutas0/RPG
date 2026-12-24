using System.Text.RegularExpressions;
using Cryptforge.TelemetryReport;
using NUnit.Framework;

namespace Cryptforge.TelemetryReport.Tests;

// LIST-6 task 90: the survivors that matter of a mutation run on Tools/TelemetryReport (200 of its 657 mutants, seed 90,
// 185 built, 98 survived; E:/server-tmp/mut90-report.md on main fb3e1c234), each killed by a test that states the rule (24,
// each applied by hand). Left alive:
// - the page's look, read by eye on the sample page and not by a rule: the drawings' geometry (bar widths, corner radii,
//   offsets, the scale's 100), colours, CSS, the tooltip's place and the script's passive listeners; the retention bars'
//   colour thresholds; the unit switch at exactly 90 s; "the 8 worst, the rest in the table" at exactly 8 killers; the
//   unknown floor's label; the health list's colour class at a count of 1;
// - equivalent: a quantile below 1 never reaches past the end (ClosedTestReport.Quantile's "- 1"); the cohort's arrays of
//   four for three days; Sources' column counts (docs/76 and Strings.txt rows always hold more columns than the least asked);
//   a dropped-lines line without its count (the game always writes one); Program's usage check and exit code;
// - not killed, small: an achievement's play time starts its time away at 0 (AchievementsReport.Read's "away = 0" -> 1 moves
//   the time to earn by a second; no test reads it to the second) and the simulated range's minutes format.
public sealed class MutantsReport90Tests
{
    private static readonly DateTimeOffset Day1 = new(2027, 2, 1, 10, 0, 0, TimeSpan.Zero);
    private const string Floor1 = "\"floor_index\":1,\"floor_id\":\"floor_ember_halls\",\"room_index\":1";

    private string _root = "";
    private int _phones;

    [SetUp]
    public void Folder()
    {
        _root = Path.Combine(Path.GetTempPath(), "cryptforge-report90-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _phones = 0;
    }

    [TearDown]
    public void Remove() => Directory.Delete(_root, true);

    // Each phone pulled on 10 February, past every first day here, so day 1's cohort is known for all (ClosedTestReport.CutOff).
    private void Save(ClosedTestReportTests.PhoneWriter phone) =>
        phone.Save(Path.Combine(_root, $"device-20270210-1200{++_phones:00}", "telemetry"));

    private static void Run(ClosedTestReportTests.PhoneWriter p, string? result, double activeSeconds = 30)
    {
        p.BeginRun();
        p.Write("run_start", "\"hero_id\":\"hero_vanguard\",\"relic_id\":null", 20);
        p.Write("room_start", Floor1);
        if (result != null)
            p.Write("run_end", $"\"result\":\"{result}\",\"cause\":\"{(result == "victory" ? "cleared" : "killed_by:enemy_grunt")}\"," +
                               $"\"active_sec\":{activeSeconds.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)},\"weapon_ids\":\"weapon_sword\"", activeSeconds);
        p.Run = null;
    }

    // Four phones open on day 1, each with a run ended; phones 0 and 1 play a second run in that first session and come back on
    // day 2.
    private List<Phone> FourPhones()
    {
        for (int i = 0; i < 4; i++)
        {
            var p = new ClosedTestReportTests.PhoneWriter();
            p.Launch(Day1, first: true);
            Run(p, "defeat");
            if (i < 2)
            {
                Run(p, "defeat");
                p.Launch(Day1.AddDays(1));
                Run(p, "victory");
            }
            Save(p);
        }
        return TelemetryReader.ReadAll(_root);
    }

    private static string TileOf(string page, string label)
    {
        Match tile = Regex.Match(page, "<span>" + Regex.Escape(label) + "</span><strong>(?<value>[^<]*)</strong><small>(?<small>[^<]*)</small>");
        Assert.That(tile.Success, label);
        return tile.Groups["value"].Value + " | " + tile.Groups["small"].Value;
    }

    // ---- The tiles: a share is its count over its whole --------------------------------------------------------------------

    [Test]
    public void TheTilesShowTheirSharesAsCountOverWhole()
    {
        string page = Dashboard.Build(FourPhones());
        Assert.That(TileOf(page, "Ertesi gün dönen (D1)"), Is.EqualTo("%50 | 2/4 telefon · hedef %30-35"));
        Assert.That(TileOf(page, "İlk oturumda ikinci sefer"), Is.EqualTo("%50 | 2/4 telefon"));
        Assert.That(TileOf(page, "Başlayan sefer"), Is.EqualTo("8 | telefon başına 2"), "run_start lines, not the others");
        StringAssert.Contains("Tek bir telefon her oranı yaklaşık 25 puan oynatır", page);
    }

    [Test]
    public void OnePhoneIsAWholeNotNoneYet()
    {
        // One phone seen, back the next day, one run in its first session: one of one, and none of one.
        var p = new ClosedTestReportTests.PhoneWriter();
        p.Launch(Day1, first: true);
        Run(p, "defeat");
        p.Launch(Day1.AddDays(1));
        Save(p);
        string page = Dashboard.Build(TelemetryReader.ReadAll(_root));
        Assert.That(TileOf(page, "Ertesi gün dönen (D1)"), Is.EqualTo("%100 | 1/1 telefon · hedef %30-35"));
        Assert.That(TileOf(page, "İlk oturumda ikinci sefer"), Is.EqualTo("%0 | 0/1 telefon"));
        StringAssert.Contains("%100 · 1/1 telefon, hedef", page, "the day-1 bar's share");
    }

    [Test]
    public void TheTypicalRunIsTheMiddleOne()
    {
        var p = new ClosedTestReportTests.PhoneWriter();
        p.Launch(Day1, first: true);
        foreach (double seconds in new[] { 60.0, 600, 120 })
            Run(p, "defeat", seconds);
        Save(p);
        Assert.That(TileOf(Dashboard.Build(TelemetryReader.ReadAll(_root)), "Tipik sefer"), Is.EqualTo("2 dk | 3 biten seferin ortancası"));
    }

    [Test]
    public void APhoneWithNoLineReadIsNoPhone()
    {
        var p = new ClosedTestReportTests.PhoneWriter();
        p.Launch(Day1, first: true);
        Run(p, "defeat");
        Save(p);
        string empty = Path.Combine(_root, "device-20270210-130000", "telemetry");
        Directory.CreateDirectory(empty);
        File.WriteAllText(Path.Combine(empty, "events.jsonl"), "cut\n");
        DashboardNumbers n = DashboardNumbers.Read(TelemetryReader.ReadAll(_root));
        Assert.That((n.Phones, n.Broken, n.FirstSeen), Is.EqualTo((1, 1, 1)));
    }

    [Test]
    public void EndedRunsDrawTheirLengths()
    {
        // The runs' length chart has a column a bucket ("<bucket> dk: %<share> · <n>/<of> sefer"), not the empty mark.
        string page = Dashboard.Build(FourPhones());
        Assert.That(Regex.IsMatch(page, @" dk: %\d+ · \d+/8 sefer"), Is.True);
    }

    // ---- The numbers -------------------------------------------------------------------------------------------------------

    [Test]
    public void EverySessionIsCountedOnce()
    {
        DashboardNumbers n = DashboardNumbers.Read(FourPhones());
        Assert.That(n.Sessions, Is.EqualTo(6), "four first sessions, two second ones");
        Assert.That(n.Builds.Sum(b => b.Sessions), Is.EqualTo(6));
    }

    [Test]
    public void ARunLeftOpenBeforeTheNextIsNeverClosedAndOneInterruptedIsNot()
    {
        // Session 1: a run begun and never ended (the app was killed); session 2: another, interrupted, then one ended.
        var p = new ClosedTestReportTests.PhoneWriter();
        p.Launch(Day1, first: true);
        Run(p, null);
        p.Launch(Day1.AddHours(1));
        p.BeginRun();
        p.Write("run_start", "\"hero_id\":\"hero_vanguard\",\"relic_id\":null", 20);
        p.Write("run_interrupted", "");
        p.Run = null;
        Run(p, "defeat");
        Save(p);
        DashboardNumbers.BuildRow build = DashboardNumbers.Read(TelemetryReader.ReadAll(_root)).Builds.Single();
        Assert.That((build.Sessions, build.Runs, build.NeverClosed), Is.EqualTo((2, 3, 1)));
    }

    [Test]
    public void TheFirstDeathIsADefeatNotAnyEnd()
    {
        var won = new ClosedTestReportTests.PhoneWriter();
        won.Launch(Day1, first: true);
        Run(won, "victory");
        Save(won);
        var lost = new ClosedTestReportTests.PhoneWriter();
        lost.Launch(Day1, first: true);
        Run(lost, "defeat");
        Save(lost);
        DashboardNumbers n = DashboardNumbers.Read(TelemetryReader.ReadAll(_root));
        Assert.That(n.Funnel.Single(s => s.Name == "İlk kez öldü").Phones, Is.EqualTo(1));
        Assert.That(n.Funnel[0].Seconds, Is.EqualTo(new[] { 0.0, 0.0 }), "the launch is the funnel's start: no time from itself");
    }

    [Test]
    public void TheFirstClimbIsADescentNotAnyChoice()
    {
        foreach (string choice in new[] { "extract", "descend" })
        {
            var p = new ClosedTestReportTests.PhoneWriter();
            p.Launch(Day1, first: true);
            p.BeginRun();
            p.Write("run_start", "\"hero_id\":\"hero_vanguard\",\"relic_id\":null", 20);
            p.Write("floor_complete", Floor1 + ",\"active_sec\":300.000", 300);
            p.Write("extract_choice", $"\"choice\":\"{choice}\",\"floor_index\":1");
            p.Run = null;
            Save(p);
        }
        DashboardNumbers n = DashboardNumbers.Read(TelemetryReader.ReadAll(_root));
        Assert.That(n.Funnel.Single(s => s.Name == "İlk kez tırmandı").Phones, Is.EqualTo(1));
    }

    [Test]
    public void ASeventhDayIsKnownOnTheDayOfThePull()
    {
        // First opened on 1 February; one phone pulled on the 8th (its seventh day), one on the 7th.
        foreach (string pulled in new[] { "20270208", "20270207" })
        {
            var p = new ClosedTestReportTests.PhoneWriter();
            p.Launch(Day1, first: true);
            Run(p, "defeat");
            p.Save(Path.Combine(_root, $"device-{pulled}-120000", "telemetry"));
        }
        List<Phone> phones = TelemetryReader.ReadAll(_root);
        var mature = phones.Select(p => AchievementsReport.Read(p, ClosedTestReport.LastDay(phones)))
            .ToDictionary(a => a.Phone.Pulled!.Value.Day, a => a.MatureD7);
        Assert.That(mature, Is.EqualTo(new Dictionary<int, bool> { [8] = true, [7] = false }));
    }

    [Test]
    public void ARunEndedWithNoActiveTimeIsARunOfNoMinutes()
    {
        var p = new ClosedTestReportTests.PhoneWriter();
        p.Launch(Day1, first: true);
        Run(p, "defeat", activeSeconds: 0);
        Run(p, "defeat", activeSeconds: 120);
        Save(p);
        Assert.That(DashboardNumbers.Read(TelemetryReader.ReadAll(_root)).RunMinutes, Is.EqualTo(new[] { 0.0, 2.0 }));
    }

    // ---- The achievements: the whole 90 % Wilson interval outside the simulated range ----------------------------------------

    [Test]
    public void AShareIsOutsideTheSimulatedOnlyWhenItsWholeWilsonIntervalIs()
    {
        // ach_found_not_bought: simulated 9.7-21.9 % (docs/76). By the 90 % Wilson score interval (z 1.6449), 16 runs of 50
        // give 22.3-43.5 %, wholly above; 1 of 40 gives 0.6-10.5 %, which reaches into the range; 8 of 22 gives 21.87-53.85 %,
        // which reaches it by a hair; 4 of 89 gives 2.03-9.64 %, wholly below.
        string Against(int granting, int runs) =>
            AchievementsReport.Against(new AchievementsReport.Row { Id = "ach_found_not_bought", Runs = runs, RunsGranting = granting });
        Assert.That(Against(16, 50), Is.EqualTo("more often"));
        Assert.That(Against(1, 40), Is.EqualTo("within reach"));
        Assert.That(Against(8, 22), Is.EqualTo("within reach"));
        Assert.That(Against(4, 89), Is.EqualTo("less often"));
    }
}
