namespace Cryptforge.TelemetryReport;

// The dashboard's numbers (docs/73 task 65), apart from how they are drawn, so a test can read them.
public sealed class DashboardNumbers
{
    // One step of the first session: the phones that reached it in the session of their first launch, and the seconds it
    // took each from that launch.
    public sealed record Step(string Name, int Phones, List<double> Seconds);

    public sealed record HeroRow(string Id, int Runs, int Phones, int Ended, int Won, int Extracted);

    // Over runs: those that were offered the weapon's card at least once, those of them that took it, and the ended runs
    // that carried it (the hero's own weapon too) with their victories.
    public sealed record WeaponRow(string Id, int Offered, int Taken, int Carried, int Won);

    public sealed record BuildRow(string Version, int Sessions, int CutShort, int Runs, int NeverClosed);

    public int Phones;
    // The phones whose first launch is in their files (first_open): the only ones whose first session can be read. The phone
    // keeps about three files of 256 KB, so a long-played phone pulled late has lost its own.
    public int FirstSeen;
    // Phones' own errors: lines cut or broken, and lines the phone could not hold or write (telemetry_dropped's count).
    public int Broken;
    public long Dropped;
    public int Lines;
    public int Sessions;
    public int RunsStarted;
    public DateOnly From, To;
    public List<ClosedTestReport.Cohort> Cohorts = new();
    public List<Step> Funnel = new();
    // The ended runs' active minutes, sorted.
    public List<double> RunMinutes = new();
    public List<(string Floor, string Killer)> Deaths = new();
    public List<HeroRow> Heroes = new();
    public List<WeaponRow> Weapons = new();
    public List<AchievementsReport.PhoneAchievements> Achievements = new();
    public List<BuildRow> Builds = new();
    public int Ended, Won;

    // The minutes a column of the run lengths holds, and the last column's start ("40 and more").
    public const int BucketMinutes = 5, LastBucket = 8;

    public int[] LengthBuckets()
    {
        var buckets = new int[LastBucket + 1];
        foreach (double minutes in RunMinutes)
            buckets[Math.Clamp((int)(minutes / BucketMinutes), 0, LastBucket)]++;
        return buckets;
    }

    public (int Retained, int Mature) Back(int index) => (Cohorts.Sum(c => c.Retained[index]), Cohorts.Sum(c => c.Mature[index]));

    public static DashboardNumbers Read(List<Phone> read)
    {
        List<Phone> phones = read.Where(p => p.Lines.Count > 0).ToList();
        var n = new DashboardNumbers { Phones = phones.Count, Broken = read.Sum(p => p.Broken) };
        if (phones.Count == 0)
            return n;
        var all = phones.SelectMany(p => p.Lines).ToList();
        DateOnly lastDay = ClosedTestReport.LastDay(phones);
        n.Lines = all.Count;
        n.Dropped = all.Where(l => l.Event == "telemetry_dropped").Sum(l => (long)Math.Clamp(l.Number("count") ?? 0, 0, 1e9));
        n.From = phones.Min(p => ClosedTestReport.FirstOpen(p).day);
        n.To = lastDay;
        n.Cohorts = ClosedTestReport.Retention(phones, lastDay);
        n.Deaths = ClosedTestReport.Deaths(phones);
        n.Achievements = phones.Select(p => AchievementsReport.Read(p, lastDay)).ToList();

        var ends = all.Where(l => l.Event == "run_end").ToList();
        n.RunsStarted = all.Count(l => l.Event == "run_start");
        n.Ended = ends.Count;
        n.Won = ends.Count(Victory);
        n.RunMinutes = ends.Select(e => e.Number("active_sec")).Where(s => s is >= 0).Select(s => s!.Value / 60).OrderBy(m => m).ToList();
        List<Phone> firstSeen = phones.Where(p => ClosedTestReport.FirstOpen(p).seen).ToList();
        n.FirstSeen = firstSeen.Count;
        n.ReadFunnel(firstSeen);
        n.ReadHeroes(phones);
        n.ReadWeapons(phones);
        n.ReadBuilds(phones);
        return n;
    }

    private static bool Victory(TelemetryLine end) => end.Text("result") == "victory";

    // The first session is the first launch's (first_open's), whatever trips away it holds. Each step is counted by itself: a hero can die
    // before the first gate.
    private void ReadFunnel(List<Phone> phones)
    {
        var steps = new (string Name, Func<List<TelemetryLine>, TelemetryLine?> Find)[]
        {
            ("Oyunu açtı", s => s[0]),
            ("İlk düşmanını yendi", s => s.Find(l => l.Event == "first_kill")),
            ("İlk kapıya vardı", s => s.Find(l => l.Event == "floor_complete")),
            ("İlk kez tırmandı", s => s.Find(l => l.Event == "extract_choice" && l.Text("choice") == "descend")),
            ("İlk kez öldü", s => s.Find(l => l.Event == "run_end" && l.Text("result") == "defeat")),
            ("İkinci sefere başladı", s => s.Where(l => l.Event == "run_start").Skip(1).FirstOrDefault())
        };
        var sessions = phones.Select(p => p.Lines.Where(l => l.Session == p.Lines.Find(f => f.Event == "first_open")!.Session).ToList()).ToList();
        foreach ((string name, Func<List<TelemetryLine>, TelemetryLine?> find) in steps)
        {
            var found = sessions.Select(s => (Start: s[0], Line: find(s))).Where(x => x.Line != null).ToList();
            Funnel.Add(new Step(name, found.Count, found.Select(x => x.Line!.SessionSeconds - x.Start.SessionSeconds).Where(s => s >= 0).OrderBy(s => s).ToList()));
        }
    }

    private void ReadHeroes(List<Phone> phones)
    {
        var runs = phones.SelectMany(p => p.Lines.Where(l => l.Event == "run_start" && l.Run != null).Select(l => (Phone: p, l.Run, Hero: l.Text("hero_id") ?? "",
            End: p.Lines.Find(e => e.Event == "run_end" && e.Run == l.Run)))).ToList();
        Heroes = runs.GroupBy(r => r.Hero, StringComparer.Ordinal).Select(g => new HeroRow(g.Key, g.Count(), g.Select(r => r.Phone).Distinct().Count(),
            g.Count(r => r.End != null), g.Count(r => r.End != null && Victory(r.End)), g.Count(r => r.End?.Text("result") == "extracted")))
            .OrderByDescending(h => h.Runs).ThenBy(h => h.Id, StringComparer.Ordinal).ToList();
    }

    private static IEnumerable<string> Ids(string? list) =>
        (list ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(id => id.StartsWith("weapon_", StringComparison.Ordinal)).Distinct();

    private void ReadWeapons(List<Phone> phones)
    {
        var tally = new Dictionary<string, int[]>(StringComparer.Ordinal);
        void Add(string id, int column)
        {
            if (!tally.TryGetValue(id, out int[]? row))
                tally[id] = row = new int[4];
            row[column]++;
        }
        foreach (var run in phones.SelectMany(p => p.Lines.Where(l => l.Run != null).GroupBy(l => l.Run)))
        {
            // A new weapon's card carries the weapon's own id (WeaponCard.Acquire); its lines and evolution carry theirs.
            var offered = run.Where(l => l.Event == "upgrade_offered").SelectMany(l => Ids(l.Text("choice_ids"))).ToHashSet(StringComparer.Ordinal);
            var taken = run.Where(l => l.Event == "weapon_acquired").SelectMany(l => Ids(l.Text("weapon_id"))).ToHashSet(StringComparer.Ordinal);
            foreach (string id in offered)
                Add(id, 0);
            // Against the offers only: a run whose offer rotated away or was dropped is no share of them.
            foreach (string id in taken.Intersect(offered))
                Add(id, 1);
            if (run.FirstOrDefault(l => l.Event == "run_end") is not TelemetryLine end)
                continue;
            foreach (string id in Ids(end.Text("weapon_ids")))
            {
                Add(id, 2);
                if (Victory(end))
                    Add(id, 3);
            }
        }
        Weapons = tally.Select(t => new WeaponRow(t.Key, t.Value[0], t.Value[1], t.Value[2], t.Value[3])).OrderBy(w => w.Id, StringComparer.Ordinal).ToList();
    }

    // The telemetry names no crash. A session cut short is the nearest it tells: one that is not the phone's last and ends in
    // neither the background nor a run closed as its scene was left. A run never closed has no run_end, no closing
    // run_interrupted and no later resume, and is not the phone's last.
    private void ReadBuilds(List<Phone> phones)
    {
        var rows = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
        foreach (Phone phone in phones)
        {
            var sessions = phone.Lines.GroupBy(l => l.Session).Select(g => g.ToList()).ToList();
            string? lastRun = phone.Lines.LastOrDefault(l => l.Event == "run_start")?.Run;
            for (int i = 0; i < sessions.Count; i++)
            {
                List<TelemetryLine> session = sessions[i];
                string version = session.Find(l => l.Event == "session_start")?.Text("app_version") ?? "?";
                if (!rows.TryGetValue(version, out int[]? row))
                    rows[version] = row = new int[4];
                row[0]++;
                int left = session.FindLastIndex(l => l.Event == "app_background"), back = session.FindLastIndex(l => l.Event == "app_foreground");
                if (i < sessions.Count - 1 && left <= back && session[^1].Event != "run_interrupted")
                    row[1]++;
                foreach (TelemetryLine start in session.Where(l => l.Event == "run_start"))
                {
                    row[2]++;
                    if (start.Run != lastRun && phone.Lines.Last(l => l.Run == start.Run && l.Event is "run_start" or "run_resume" or "run_interrupted" or "run_end")
                            .Event is "run_start" or "run_resume")
                        row[3]++;
                }
            }
        }
        Sessions = rows.Values.Sum(r => r[0]);
        Builds = rows.Select(r => new BuildRow(r.Key, r.Value[0], r.Value[1], r.Value[2], r.Value[3])).ToList();
    }
}
