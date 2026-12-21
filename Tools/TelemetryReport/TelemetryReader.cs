using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Cryptforge.TelemetryReport;

// One telemetry line: the envelope (TelemetryJson: v, seq, t, st, session, run, event) and its flat fields.
public sealed class TelemetryLine
{
    public int Version;
    public long Seq;
    public DateTimeOffset Time;
    public double SessionSeconds;
    public string Session = "";
    public string? Run;
    public string Event = "";
    // The line as written, for the game's own reader (AchievementTelemetry).
    public string Raw = "";
    public Dictionary<string, JsonElement> Fields = new(StringComparer.Ordinal);

    public string? Text(string key) => Fields.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    // Null for a number past a double's range too (task 38): never an exception.
    public double? Number(string key) =>
        Fields.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out double v) && double.IsFinite(v) ? v : null;

    public bool? Flag(string key) => Fields.TryGetValue(key, out JsonElement e) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False)
        ? e.GetBoolean() : null;
}

// A phone's pull: its lines (every *.jsonl under its folder, deduplicated on (session, seq) as DevicePull does), the
// lines that did not parse, and its [Perf] windows from any logcat*.txt (FrameTimeProbe's lines: frame times are not in the
// telemetry).
public sealed class Phone
{
    public string Name = "";
    public List<TelemetryLine> Lines = new();
    public int Broken;
    public int Doubled;
    public List<double> FrameP95 = new();
    public int FramesOver35;
    public int Frames;
    // The pull's date (task 44): the yyyyMMdd of its folder's name (Pull-DeviceEvidence.ps1's device-yyyyMMdd-HHmmss, the PC's
    // clock); a phone pulled twice keeps the later. Null for a folder whose name holds none (a copied telemetry folder).
    public DateOnly? Pulled;
}

public static class TelemetryReader
{
    private static readonly string[] Envelope = { "v", "seq", "t", "st", "session", "run", "event" };

    private static readonly Regex PullStamp = new(@"(?<!\d)(?<day>\d{8})-\d{6}(?!\d)", RegexOptions.CultureInvariant);

    public static DateOnly? PullDay(string name)
    {
        DateOnly? day = null;
        foreach (Match m in PullStamp.Matches(name))
        {
            if (DateOnly.TryParseExact(m.Groups["day"].Value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly d) && (day is null || d > day))
                day = d;
        }
        return day;
    }

    private static readonly Regex PerfWindow = new(
        @"\[Perf\] window \d+: (?<frames>\d+) frames in (?<seconds>[\d.]+) s\b.*?\bp95 (?<p95>[\d.]+),.*?\bmax (?<max>[\d.]+) ms, over 20 ms (?<over20>\d+), over 35 ms (?<over35>\d+);",
        RegexOptions.CultureInvariant);

    // Each subfolder of root is a pull (a pull folder, or a phone's telemetry folder); root's own files when it holds lines
    // (its own only: its subfolders are pulls of their own). Pulls that share a session are one phone pulled more than
    // once (task 38: a tester pulled on day 7 and again on day 30) and are read as one, each line once.
    public static List<Phone> ReadAll(string root)
    {
        var pulls = Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal).Select(d => ReadPhone(d)).ToList();
        if (Directory.GetFiles(root, "*.jsonl").Length > 0)
            pulls.Insert(0, ReadPhone(root, SearchOption.TopDirectoryOnly));
        pulls = pulls.Where(p => p.Lines.Count > 0 || p.Broken > 0).ToList();
        var phones = new List<Phone>();
        foreach (Phone pull in pulls)
        {
            var sessions = new HashSet<string>(pull.Lines.Select(l => l.Session), StringComparer.Ordinal);
            Phone? same = phones.FirstOrDefault(p => p.Lines.Any(l => sessions.Contains(l.Session)));
            if (same is null)
            {
                phones.Add(pull);
                continue;
            }
            var seen = new HashSet<(string, long)>(same.Lines.Select(l => (l.Session, l.Seq)));
            foreach (TelemetryLine line in pull.Lines)
            {
                if (seen.Add((line.Session, line.Seq)))
                    same.Lines.Add(line);
                else
                    same.Doubled++;
            }
            same.Name += " + " + pull.Name;
            same.Broken += pull.Broken;
            same.Doubled += pull.Doubled;
            same.FrameP95.AddRange(pull.FrameP95);
            same.Frames += pull.Frames;
            same.FramesOver35 += pull.FramesOver35;
            if (pull.Pulled is DateOnly pulled && (same.Pulled is null || pulled > same.Pulled))
                same.Pulled = pulled;
            Order(same);
        }
        return phones;
    }

    private static void Order(Phone phone)
    {
        var starts = phone.Lines.GroupBy(l => l.Session).ToDictionary(g => g.Key, g => g.Min(l => l.Time));
        phone.Lines = phone.Lines.OrderBy(l => starts[l.Session]).ThenBy(l => l.Session, StringComparer.Ordinal).ThenBy(l => l.Seq).ToList();
    }

    public static Phone ReadPhone(string folder, SearchOption depth = SearchOption.AllDirectories)
    {
        var phone = new Phone { Name = Path.GetFileName(folder.TrimEnd('/', '\\')) };
        phone.Pulled = PullDay(phone.Name);
        var seen = new HashSet<(string, long)>();
        foreach (string file in Directory.GetFiles(folder, "*.jsonl", depth).OrderBy(f => f, StringComparer.Ordinal))
        {
            foreach (string raw in ReadShared(file))
            {
                if (raw.Length == 0)
                    continue;
                TelemetryLine? line = Parse(raw);
                if (line is null)
                {
                    phone.Broken++;
                    continue;
                }
                if (!seen.Add((line.Session, line.Seq)))
                {
                    phone.Doubled++;
                    continue;
                }
                phone.Lines.Add(line);
            }
        }
        // Sessions in the order they began, each in its own order.
        var starts = phone.Lines.GroupBy(l => l.Session).ToDictionary(g => g.Key, g => g.Min(l => l.Time));
        phone.Lines = phone.Lines.OrderBy(l => starts[l.Session]).ThenBy(l => l.Session, StringComparer.Ordinal).ThenBy(l => l.Seq).ToList();
        foreach (string file in Directory.GetFiles(folder, "logcat*.txt", SearchOption.AllDirectories))
        {
            foreach (string raw in ReadShared(file))
            {
                Match m = PerfWindow.Match(raw);
                if (!m.Success)
                    continue;
                phone.FrameP95.Add(double.Parse(m.Groups["p95"].Value, CultureInfo.InvariantCulture));
                phone.Frames += int.Parse(m.Groups["frames"].Value, CultureInfo.InvariantCulture);
                phone.FramesOver35 += int.Parse(m.Groups["over35"].Value, CultureInfo.InvariantCulture);
            }
        }
        return phone;
    }

    // The writer may hold the file open: read it beside the writer.
    private static IEnumerable<string> ReadShared(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, new System.Text.UTF8Encoding(false));
        string? line;
        while ((line = reader.ReadLine()) != null)
            yield return line;
    }

    // Null for a line cut short or not the game's: it must name a session, an event, a time and a sequence.
    public static TelemetryLine? Parse(string raw)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(raw);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("session", out JsonElement session) || session.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("event", out JsonElement name) || name.ValueKind != JsonValueKind.String ||
                !root.TryGetProperty("seq", out JsonElement seq) || !seq.TryGetInt64(out long sequence) ||
                !root.TryGetProperty("t", out JsonElement t) || t.ValueKind != JsonValueKind.String ||
                !DateTimeOffset.TryParse(t.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset time))
                return null;
            var line = new TelemetryLine
            {
                Raw = raw,
                Version = root.TryGetProperty("v", out JsonElement v) && v.TryGetInt32(out int version) ? version : 1,
                Seq = sequence, Time = time, Session = session.GetString()!, Event = name.GetString()!,
                SessionSeconds = root.TryGetProperty("st", out JsonElement st) && st.ValueKind == JsonValueKind.Number && st.TryGetDouble(out double own) && double.IsFinite(own) ? own : double.NaN,
                Run = root.TryGetProperty("run", out JsonElement run) && run.ValueKind == JsonValueKind.String ? run.GetString() : null,
            };
            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (Array.IndexOf(Envelope, property.Name) < 0)
                    line.Fields[property.Name] = property.Value.Clone();
            }
            return line;
        }
        catch (Exception e) when (e is JsonException or FormatException or OverflowException)
        {
            return null;
        }
    }
}
