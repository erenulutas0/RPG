using System.Globalization;
using System.Text.RegularExpressions;

namespace Cryptforge.TelemetryReport;

// One hero's players of one simulated cohort (docs/76 section 4's cell, "40/40, run 1, 14 min, 99.8 %"): how many of the
// 40 earned it in their 60 runs, the median run and minutes it came at (null when nobody earned it), and the share of single
// runs whose own events grant it.
public sealed record SimulatedCell(string Hero, string Cohort, int Earned, int Players, int? Run, int? Minutes, double RunPercent);

// What the report reads that is not telemetry: docs/76 section 4's simulated table, docs/83's draft Turkish names of the
// achievements and the game's string table, embedded at the build from their one source.
public static class Sources
{
    // docs/76 section 4: each cell is 40 players of 60 runs.
    public const int SimulatedRuns = 2400;
    // docs/76 section 4: a person's time against the simulated one (a floor in 7-9 minutes against 4-5).
    public const double PersonFactor = 1.7;

    public static readonly IReadOnlyDictionary<string, List<SimulatedCell>> Simulated = ReadSimulated();
    private static readonly Dictionary<string, string> AchievementNames = ReadAchievementNames();
    private static readonly Dictionary<string, string> Words = ReadWords();

    private static IEnumerable<string> Lines(string resource)
    {
        using Stream stream = typeof(Sources).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException("Not embedded: " + resource);
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is string line)
            yield return line;
    }

    private static Dictionary<string, List<SimulatedCell>> ReadSimulated()
    {
        string[] cohorts = { "careful", "first-card", "clumsy" };
        var cell = new Regex(@"^(?<hero>[VI]) (?<earned>\d+)/(?<players>\d+), run (?<run>\d+|-), (?<min>\d+|-) min, (?<pct>[\d.]+) %$", RegexOptions.CultureInvariant);
        var table = new Dictionary<string, List<SimulatedCell>>(StringComparer.Ordinal);
        bool inside = false;
        foreach (string line in Lines("achievements.md"))
        {
            if (line.StartsWith("| Achievement | careful | first-card | clumsy |", StringComparison.Ordinal))
                inside = true;
            else if (inside && !line.StartsWith('|'))
                break;
            string[] columns = line.Split('|', StringSplitOptions.TrimEntries);
            if (!inside || columns.Length < 5 || !columns[1].StartsWith("ach_", StringComparison.Ordinal))
                continue;
            var cells = new List<SimulatedCell>();
            for (int c = 0; c < cohorts.Length; c++)
            {
                foreach (string text in columns[c + 2].Split(';', StringSplitOptions.TrimEntries))
                {
                    Match m = cell.Match(text);
                    if (!m.Success)
                        throw new FormatException("docs/76 section 4: a cell this does not read: " + text);
                    int? Whole(string group) => m.Groups[group].Value == "-" ? null : int.Parse(m.Groups[group].Value, CultureInfo.InvariantCulture);
                    cells.Add(new SimulatedCell(m.Groups["hero"].Value == "V" ? "hero_vanguard" : "hero_cinder_arcanist", cohorts[c],
                        Whole("earned")!.Value, Whole("players")!.Value, Whole("run"), Whole("min"),
                        double.Parse(m.Groups["pct"].Value, CultureInfo.InvariantCulture)));
                }
            }
            table[columns[1]] = cells;
        }
        return table;
    }

    private static Dictionary<string, string> ReadAchievementNames()
    {
        var row = new Regex(@"^\| `(?<id>ach_[a-z0-9_]+)` \|[^|]*\| \*\*(?<name>[^*|]+)\*\*", RegexOptions.CultureInvariant);
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in Lines("words.md"))
        {
            Match m = row.Match(line);
            if (m.Success)
                names[m.Groups["id"].Value] = m.Groups["name"].Value;
        }
        return names;
    }

    private static Dictionary<string, string> ReadWords()
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in Lines("strings.txt"))
        {
            string[] columns = line.Split('\t');
            if (columns.Length >= 3 && columns[0].EndsWith(".name", StringComparison.Ordinal))
                words[columns[0][..^".name".Length]] = columns[2];
        }
        // What fells a hero and has no name in the game: the floors' hazards (their services' KillerId).
        words["pit_eruption"] = "Çukur püskürmesi";
        words["bell_toll"] = "Çan vuruşu";
        words["nine_toll"] = "Koro Şefi'nin çanı";
        words["ash_tide"] = "Kül gelgiti";
        return words;
    }

    private static readonly Regex Id = new(@"^[a-z][a-z0-9_]{0,40}$", RegexOptions.CultureInvariant);

    // A game id's Turkish name; an id with none reads as its words. Anything that is not an id (a damaged line) is never
    // printed: the page names nothing a phone wrote but the game's own ids.
    public static string Name(string? id)
    {
        if (id is null || !Id.IsMatch(id))
            return "Bilinmeyen";
        if (Words.TryGetValue(id, out string? name) || AchievementNames.TryGetValue(id, out name))
            return name;
        if (id.EndsWith("_fast", StringComparison.Ordinal) && Words.TryGetValue(id[..^"_fast".Length], out name))
            return name + " (hızlı)";
        foreach (string prefix in new[] { "ach_", "enemy_", "weapon_", "hero_" })
        {
            if (id.StartsWith(prefix, StringComparison.Ordinal))
                return id[prefix.Length..].Replace('_', ' ');
        }
        return id.Replace('_', ' ');
    }
}
