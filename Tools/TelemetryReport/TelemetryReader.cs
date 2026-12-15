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
    public Dictionary<string, JsonElement> Fields = new(StringComparer.Ordinal);

    public string? Text(string key) => Fields.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    public double? Number(string key) => Fields.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Number ? e.GetDouble() : null;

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
}

public static class TelemetryReader
{
    private static readonly string[] Envelope = { "v", "seq", "t", "st", "session", "run", "event" };

    private static readonly Regex PerfWindow = new(
        @"\[Perf\] window \d+: (?<frames>\d+) frames in (?<seconds>[\d.]+) s\b.*?\bp95 (?<p95>[\d.]+),.*?\bmax (?<max>[\d.]+) ms, over 20 ms (?<over20>\d+), over 35 ms (?<over35>\d+);",
        RegexOptions.CultureInvariant);

    // Each subfolder of root is a phone (a pull folder, or a phone's telemetry folder); root itself when it holds lines.
    public static List<Phone> ReadAll(string root)
    {
        var folders = Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal).ToList();
        if (Directory.GetFiles(root, "*.jsonl").Length > 0)
            folders.Insert(0, root);
        return folders.Select(ReadPhone).Where(p => p.Lines.Count > 0 || p.Broken > 0).ToList();
    }

    public static Phone ReadPhone(string folder)
    {
        var phone = new Phone { Name = Path.GetFileName(folder.TrimEnd('/', '\\')) };
        var seen = new HashSet<(string, long)>();
        foreach (string file in Directory.GetFiles(folder, "*.jsonl", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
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
                Version = root.TryGetProperty("v", out JsonElement v) && v.TryGetInt32(out int version) ? version : 1,
                Seq = sequence, Time = time, Session = session.GetString()!, Event = name.GetString()!,
                SessionSeconds = root.TryGetProperty("st", out JsonElement st) && st.ValueKind == JsonValueKind.Number ? st.GetDouble() : double.NaN,
                Run = root.TryGetProperty("run", out JsonElement run) && run.ValueKind == JsonValueKind.String ? run.GetString() : null,
            };
            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (Array.IndexOf(Envelope, property.Name) < 0)
                    line.Fields[property.Name] = property.Value.Clone();
            }
            return line;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
