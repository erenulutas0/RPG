using System.Text.RegularExpressions;
using System.Xml.Linq;
using Cryptforge.TelemetryReport;
using NUnit.Framework;

namespace Cryptforge.TelemetryReport.Tests;

// docs/73 task 65: what phones earn by the game's own adapter, against docs/76 section 4, and the owner's dashboard, on
// generated phones with known answers.
public sealed class AchievementsAndDashboardTests
{
    private static readonly DateTimeOffset Day1 = new(2027, 2, 1, 10, 0, 0, TimeSpan.Zero);
    private const string One = "\"floor_index\":1,\"floor_id\":\"floor_ember_halls\",\"room_index\":1";
    private const string Two = "\"floor_index\":2,\"floor_id\":\"floor_quicksilver_vaults\",\"room_index\":1";

    private string _root = "";

    [SetUp]
    public void Folder()
    {
        _root = Path.Combine(Path.GetTempPath(), "cryptforge-dashboard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TearDown]
    public void Remove() => Directory.Delete(_root, true);

    private static void Start(ClosedTestReportTests.PhoneWriter p, string hero)
    {
        p.BeginRun();
        p.Write("run_start", $"\"hero_id\":\"{hero}\",\"relic_id\":null", 20);
    }

    // The Vanguard's phone, pulled on day 21: day 1, 40 minutes on the Foundry (both altars, the Forge, a chest) and dead;
    // day 3, the Vaults reached 15 minutes in, after 50 more in the background; day 10, the Warden felled past the hour.
    // Ilya's, pulled on day 3: one short run, her first death on floor 1, and a second begun and left open.
    private List<Phone> TwoPhones()
    {
        var v = new ClosedTestReportTests.PhoneWriter();
        v.Launch(Day1, first: true);
        Start(v, "hero_vanguard");
        v.Write("room_start", One);
        v.Write("first_kill", "\"enemy_id\":\"enemy_grunt\"," + One, 9);
        v.Write("upgrade_offered", "\"choice_ids\":\"weapon_forge_bow,upgrade_armor,weapon_cinder_saw\"");
        v.Write("weapon_acquired", "\"weapon_id\":\"weapon_forge_bow\",\"slot\":1");
        v.Write("altar_taken", "\"altar\":0," + One);
        v.Write("altar_taken", "\"altar\":1," + One);
        v.Write("chest_opened", One);
        v.Write("forge_selected", "\"option_id\":\"forge_mend\"," + One);
        v.Write("floor_complete", One + ",\"active_sec\":300.000", 2384);
        v.Write("run_end", "\"result\":\"defeat\",\"cause\":\"killed_by:enemy_grunt\",\"active_sec\":400.000,\"weapon_ids\":\"weapon_sword,weapon_forge_bow\",\"evolutions\":0");
        v.Run = null;
        v.Write("app_background", "\"run_active\":false");
        v.Launch(Day1.AddDays(2));
        Start(v, "hero_vanguard");
        v.Write("room_start", One);
        v.Write("app_background", "\"run_active\":true");
        v.Write("app_foreground", "\"background_sec\":3000.000", 3000);
        v.Write("altar_taken", "\"altar\":0," + One);
        v.Write("floor_complete", One + ",\"active_sec\":300.000", 890);
        v.Write("extract_choice", "\"choice\":\"descend\",\"floor_index\":1");
        v.Write("room_start", Two);
        v.Write("run_end", "\"result\":\"defeat\",\"cause\":\"killed_by:bell_toll\",\"active_sec\":1300.000,\"weapon_ids\":\"weapon_sword\"");
        v.Run = null;
        v.Launch(Day1.AddDays(9));
        Start(v, "hero_vanguard");
        v.Write("room_start", One);
        v.Write("altar_taken", "\"altar\":0," + One);
        v.Write("chest_opened", One);
        v.Write("boss_end", One + ",\"enemy_id\":\"enemy_forge_warden\",\"result\":\"defeated\"", 900);
        v.Write("floor_complete", One + ",\"active_sec\":900.000");
        v.Write("run_end", "\"result\":\"victory\",\"cause\":\"cleared\",\"active_sec\":3000.000,\"weapon_ids\":\"weapon_sword,weapon_forge_bow\"");
        v.Run = null;
        v.Save(Path.Combine(_root, "device-20270221-120000", "telemetry"));

        var i = new ClosedTestReportTests.PhoneWriter();
        i.Launch(Day1.AddDays(1), first: true);
        Start(i, "hero_cinder_arcanist");
        i.Write("room_start", One);
        i.Write("run_end", "\"result\":\"defeat\",\"cause\":\"killed_by:<b>x</b>\",\"active_sec\":30.000,\"weapon_ids\":\"weapon_staff\"", 30);
        i.Run = null;
        Start(i, "hero_cinder_arcanist");
        i.Write("room_start", One);
        i.Save(Path.Combine(_root, "device-20270203-120000", "telemetry"), tail: "cut\n");
        return TelemetryReader.ReadAll(_root);
    }

    private static List<AchievementsReport.PhoneAchievements> Read(List<Phone> phones) =>
        phones.Select(p => AchievementsReport.Read(p, ClosedTestReport.LastDay(phones))).ToList();

    [Test]
    public void WhatPhonesEarnedByDay1D7AndTheFirstHour()
    {
        List<AchievementsReport.PhoneAchievements> phones = Read(TwoPhones());
        (int, int, int, int, int, int, int, int) Of(string id)
        {
            AchievementsReport.Row r = AchievementsReport.Count(id, phones);
            return (r.Day1, r.Phones, r.ByD7, r.MatureD7, r.FirstHour, r.PlayedAnHour, r.RunsGranting, r.Runs);
        }
        // Four whole runs (Ilya's second is open), three of them the Vanguard's.
        Assert.That(Of("ach_first_footstep"), Is.EqualTo((2, 2, 1, 1, 1, 1, 4, 4)));
        Assert.That(Of("ach_what_could_go_wrong"), Is.EqualTo((1, 2, 1, 1, 1, 1, 1, 4)));
        Assert.That(Of("ach_open_for_business"), Is.EqualTo((1, 2, 1, 1, 1, 1, 1, 4)));
        Assert.That(Of("ach_vanguard_first_shift"), Is.EqualTo((1, 1, 1, 1, 1, 1, 3, 3)), "the Vanguard's own: the phone that played him");
        Assert.That(Of("ach_upward_bound"), Is.EqualTo((0, 2, 1, 1, 1, 1, 1, 4)), "day 3; in the first hour, the 50 minutes away left out");
        Assert.That(Of("ach_no_more_waiting"), Is.EqualTo((0, 2, 0, 1, 0, 1, 1, 4)), "day 10, past the first hour");
        Assert.That(Of("ach_the_unpaid_debt"), Is.EqualTo((0, 2, 0, 1, 0, 1, 0, 4)));
        Assert.That(phones.Single(p => p.MatureD7).PlaySeconds, Is.EqualTo(2400 + 895 + 904).Within(5));

        string page = ClosedTestReport.Build(TelemetryReader.ReadAll(_root));
        StringAssert.Contains("| ach_upward_bound | 0 of 2 (0 %) | 1 of 1 (100 %) | 1 of 1 (100 %) | 1 of 4 (25 %) |", page);
        StringAssert.Contains("| 2027-02-02 | ach_first_footstep | 1 of 1 (100 %) | not yet | not yet |", page);
        StringAssert.Contains("the first day left there: 0 of 2 (0 %).", page);
    }

    // docs/76 section 4 is read from the page itself: 17 rows, a cell as written, and every name docs/83 gives.
    [Test]
    public void TheSimulatedTableIsDocs76s()
    {
        Assert.That(Sources.Simulated, Has.Count.EqualTo(17));
        Assert.That(Sources.Simulated["ach_found_not_bought"], Does.Contain(new SimulatedCell("hero_vanguard", "careful", 40, 40, 3, 42, 21.9)));
        Assert.That(Sources.Simulated["ach_a_quiet_bell"], Does.Contain(new SimulatedCell("hero_cinder_arcanist", "clumsy", 0, 40, null, null, 0)));
        Assert.That(Sources.Simulated.Keys.Select(Sources.Name), Has.None.Match("^[a-z]"), "a Turkish name each");
        Assert.That((Sources.Name("enemy_grunt_fast"), Sources.Name("pit_eruption"), Sources.Name("<b>")), Is.EqualTo(("Piyade (hızlı)", "Çukur püskürmesi", "Bilinmeyen")));
    }

    [Test]
    public void TheShareOfRunsIsSetAgainstTheSimulated()
    {
        string Against(int granting, int runs) =>
            AchievementsReport.Against(new AchievementsReport.Row { Id = "ach_found_not_bought", Runs = runs, RunsGranting = granting });
        // Simulated 9.7-21.9 %.
        Assert.That(new[] { Against(0, 3), Against(15, 100), Against(60, 100), Against(1, 100), Against(0, 0) },
            Is.EqualTo(new[] { "within reach", "within reach", "more often", "less often", "no runs" }));
    }

    // The sample pulls (docs/76 section 3.1's adapter test earns the same from them): one phone, its four whole runs.
    [Test]
    public void TheSamplePullsEarnTheSameHere()
    {
        DirectoryInfo? repo = new(TestContext.CurrentContext.TestDirectory);
        while (repo != null && !Directory.Exists(Path.Combine(repo.FullName, "Tools", "CombatChecks", "DeviceSamples")))
            repo = repo.Parent;
        AchievementsReport.PhoneAchievements phone = Read(TelemetryReader.ReadAll(Path.Combine(repo!.FullName, "Tools", "CombatChecks", "DeviceSamples"))).Single();
        Assert.That(phone.Earned.Keys, Is.EquivalentTo(new[]
        {
            "ach_first_footstep", "ach_vanguard_first_shift", "ach_vanguard_no_easy_debt", "ach_a_quiet_bell", "ach_upward_bound",
            "ach_no_more_waiting", "ach_found_not_bought"
        }));
        Assert.That(phone.Runs, Has.Count.EqualTo(4));
    }

    [Test]
    public void TheDashboardsNumbersAreTheKnownOnes()
    {
        DashboardNumbers n = DashboardNumbers.Read(TwoPhones());
        Assert.That(n.Funnel.Select(s => s.Phones), Is.EqualTo(new[] { 2, 1, 1, 0, 2, 1 }), "launch, kill, gate, climb, death, second run");
        Assert.That(n.Funnel[1].Seconds, Is.EqualTo(new[] { 31.0 }).Within(.01));
        Assert.That(n.RunMinutes.Select(m => Math.Round(m, 1)), Is.EqualTo(new[] { .5, 6.7, 21.7, 50 }));
        Assert.That(n.LengthBuckets(), Is.EqualTo(new[] { 1, 1, 0, 0, 1, 0, 0, 0, 1 }));
        Assert.That(n.Deaths.Select(d => d.Floor), Is.EquivalentTo(new[] { "1", "2", "1" }));
        Assert.That(n.Heroes, Is.EqualTo(new[] { new DashboardNumbers.HeroRow("hero_vanguard", 3, 1, 3, 1, 0), new DashboardNumbers.HeroRow("hero_cinder_arcanist", 2, 1, 1, 0, 0) }));
        Assert.That(n.Weapons, Is.EqualTo(new[]
        {
            new DashboardNumbers.WeaponRow("weapon_cinder_saw", 1, 0, 0, 0), new DashboardNumbers.WeaponRow("weapon_forge_bow", 1, 1, 2, 1),
            new DashboardNumbers.WeaponRow("weapon_staff", 0, 0, 1, 0), new DashboardNumbers.WeaponRow("weapon_sword", 0, 0, 3, 1)
        }));
        // The Vanguard's second session ends in play, its third is the phone's last; Ilya's open run is her last.
        Assert.That(n.Builds, Is.EqualTo(new[] { new DashboardNumbers.BuildRow("0.1.0", 4, 1, 5, 0) }));
        Assert.That((n.Broken, n.Dropped, n.FirstSeen), Is.EqualTo((1, 0L, 2)));
    }

    // A phone whose first launch rotated away has no first session to read: it is out of the funnel, and the page says so.
    [Test]
    public void APhoneWithoutItsFirstLaunchIsOutOfTheFunnel()
    {
        var p = new ClosedTestReportTests.PhoneWriter();
        p.Launch(Day1);
        p.PlayRun(1, "enemy_grunt");
        p.Save(Path.Combine(_root, "old"));
        List<Phone> phones = TelemetryReader.ReadAll(_root);
        Assert.That(DashboardNumbers.Read(phones).Funnel.Select(s => s.Phones), Is.All.Zero);
        StringAssert.Contains("dosyalarında kalmamış telefon: 1/1", Dashboard.Build(phones));
    }

    // One file, nothing fetched, nobody named: no pull folder, session or run id, nor a phone's own text; its drawings are
    // well-formed and every share carries its count.
    [Test]
    public void TheDashboardIsOneFileThatNamesNobody()
    {
        TwoPhones();
        SamplePhones.Write(_root, 8, 3, Day1);
        List<Phone> phones = TelemetryReader.ReadAll(_root);
        string page = Dashboard.Build(phones);
        Assert.That(Regex.Match(page, @"(?i)https?:|\bsrc=|\bhref=|@import|\burl\(").Value, Is.Empty);
        foreach (string never in new[] { "device-20", "<b>", "NaN" })
            Assert.That(page.Contains(never, StringComparison.Ordinal), Is.False, never);
        foreach (string session in phones.SelectMany(p => p.Lines).Select(l => l.Session).Distinct())
            Assert.That(page.Contains(session, StringComparison.Ordinal), Is.False, "a session's id");
        MatchCollection drawings = Regex.Matches(page, "<svg.*?</svg>", RegexOptions.Singleline);
        Assert.That(drawings, Has.Count.GreaterThanOrEqualTo(8));
        foreach (Match drawing in drawings)
            Assert.DoesNotThrow(() => XElement.Parse(drawing.Value));
        // Targets and simulated ranges ("%30-35") aside, a table's or a bar's share is "%25 · 1/4".
        string body = Regex.Replace(page[page.IndexOf("<div class=\"grid\">", StringComparison.Ordinal)..], "<script>.*", "", RegexOptions.Singleline);
        foreach (Match share in Regex.Matches(body, @"%\d+(?:,\d+)?(?<after>.{0,16})", RegexOptions.Singleline))
            Assert.That(share.Groups["after"].Value, Does.Match(@"^( · \d+(/| seferde|$)|-\d)"), share.Value);
        Assert.That(Dashboard.Build(new List<Phone>()), Does.Contain("Hiç telemetri satırı okunmadı."));
    }

    // Writes the sample page to TELEMETRY_SAMPLE_OUT (a folder): 16 made-up phones, and the phones themselves.
    [Test]
    public void TheSamplePage()
    {
        string? folder = Environment.GetEnvironmentVariable("TELEMETRY_SAMPLE_OUT");
        if (string.IsNullOrEmpty(folder))
            Assert.Ignore("TELEMETRY_SAMPLE_OUT names the folder to write the sample page to.");
        SamplePhones.Write(Path.Combine(folder!, "phones"), 16, 7, Day1);
        List<Phone> phones = TelemetryReader.ReadAll(Path.Combine(folder!, "phones"));
        File.WriteAllText(Path.Combine(folder!, "sample.html"), Dashboard.Build(phones, "ÖRNEK SAYFA: 16 telefonun hepsi uydurma, sayılar rastgele üretildi. Gerçek oyuncu yok."));
        File.WriteAllText(Path.Combine(folder!, "sample.md"), ClosedTestReport.Build(phones));
    }
}
