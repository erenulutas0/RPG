using System.Reflection;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-6 task 87: yesterday's phone against today's server. Golden/wire-fields.txt holds every wire object's fields as each
// version of the contracts had them (each commit that changed Server/src/Contracts, from git history; the script is in the
// PR). A phone built at any of those versions sends and reads those fields, so today's contracts must still have each one
// with the same type: a field taken away or retyped fails here with the version and the field. New fields are free: JsonUtility
// and System.Text.Json leave a field they do not know alone, and fill one they miss with its default. ContractShapeTests holds
// today's shapes to what JsonUtility reads; HandshakeTests the update gate. And the event logs: one log written in each of
// the codec's versions (1 plain, 2 compact, 3 wide), byte for byte, must still read as the same events.
public sealed class WireHistoryTests
{
    private static string Golden(string name)
    {
        string dir = TestContext.CurrentContext.TestDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "Server", "tests", "Golden", name)))
            dir = Path.GetDirectoryName(dir)!;
        Assert.That(dir, Is.Not.Null, "the repository holding Server/tests/Golden");
        return Path.Combine(dir!, "Server", "tests", "Golden", name);
    }

    // A field's type as the C# source names it.
    private static string Name(Type t)
    {
        if (t.IsArray)
            return Name(t.GetElementType()!) + "[]";
        return t == typeof(string) ? "string" : t == typeof(int) ? "int" : t == typeof(long) ? "long" : t == typeof(bool) ? "bool"
            : t == typeof(float) ? "float" : t == typeof(double) ? "double" : t.Name;
    }

    public static IEnumerable<TestCaseData> Versions()
    {
        string version = "";
        var fields = new List<string>();
        foreach (string line in File.ReadAllLines(Golden("wire-fields.txt")))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                if (version.Length > 0)
                    yield return new TestCaseData(version, fields.ToArray()).SetName("TheWireOfVersion " + version.Split(' ')[0]);
                version = line.Substring(3);
                fields = new List<string>();
            }
            else if (line.Length > 0 && !line.StartsWith('#'))
                fields.Add(line);
        }
        if (version.Length > 0)
            yield return new TestCaseData(version, fields.ToArray()).SetName("TheWireOfVersion " + version.Split(' ')[0]);
    }

    [TestCaseSource(nameof(Versions))]
    public void APhoneOfThisVersionFindsEveryFieldItKnows(string version, string[] fields)
    {
        Dictionary<string, Type> today = typeof(CreateAccountRequest).Assembly.GetExportedTypes()
            .Where(t => t.IsClass && t.Namespace == typeof(CreateAccountRequest).Namespace).ToDictionary(t => t.Name, StringComparer.Ordinal);
        var broken = new List<string>();
        foreach (string line in fields)
        {
            string[] parts = line.Split(' ', 2);
            string type = parts[0].Split('.')[0], field = parts[0].Split('.')[1], was = parts[1];
            if (!today.TryGetValue(type, out Type? now))
            {
                broken.Add($"{type} is gone");
                continue;
            }
            FieldInfo? f = now.GetField(field, BindingFlags.Public | BindingFlags.Instance);
            if (f == null)
                broken.Add($"{type}.{field} ({was}) is gone");
            else if (Name(f.FieldType) != was)
                broken.Add($"{type}.{field} was {was}, is {Name(f.FieldType)}");
        }
        Assert.That(broken.Distinct(), Is.Empty, $"a phone built at {version} sends or reads these, and today's contracts broke them");
    }

    [Test]
    public void TheHistoryHoldsEveryVersionAndTodaysWireIsItsLast()
    {
        List<TestCaseData> versions = Versions().ToList();
        Assert.That(versions.Count, Is.GreaterThanOrEqualTo(11), "one section a contracts commit");
        // Today's every public field is in the last version (a contract changed without a new golden section fails here: run the
        // script and append it).
        var last = new HashSet<string>((string[])versions[^1].Arguments[1]!, StringComparer.Ordinal);
        var missing = typeof(CreateAccountRequest).Assembly.GetExportedTypes()
            .Where(t => t.IsClass && t.Namespace == typeof(CreateAccountRequest).Namespace)
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => $"{t.Name}.{f.Name} {Name(f.FieldType)}"))
            .Where(f => !last.Contains(f)).OrderBy(f => f, StringComparer.Ordinal).ToList();
        Assert.That(missing, Is.Empty, "today's contracts hold fields no golden version has: append a section to Golden/wire-fields.txt");
    }

    // One event as a line: its eight fields, as the codec carries them.
    internal static string Text(Cryptforge.Arena.DuelEvent e) =>
        $"{e.Round} {e.Tick} {(int)e.Kind} {e.Side} {(int)e.Effect} {e.Value} {e.Extra} {e.Aux}";

    // The golden duel: the first of EventLogTests' generated rivals at today's rules, best of three, seed 5000.
    internal static Cryptforge.Arena.DuelLog GoldenDuel()
    {
        Cryptforge.Arena.ArenaRules rules = Cryptforge.Arena.ArenaRules.Current;
        var log = new Cryptforge.Arena.DuelLog();
        Cryptforge.Arena.DuelCore.BestOfThree(
            Cryptforge.Arena.ArenaResolver.Resolve(Cryptforge.Arena.ArenaRivals.Ranked(31, 0, rules), rules),
            Cryptforge.Arena.ArenaResolver.Resolve(Cryptforge.Arena.ArenaRivals.Ranked(37, 0, rules), rules), 5000, log);
        return log;
    }

    // The golden files are written once, by name, and then kept: GOLDEN_WRITE=1 to make them anew (only for a new version).
    [Test, Explicit("LIST-6 task 87: writes Golden/event-log-*.; run it by name, once.")]
    public void WriteTheGoldenEventLogs()
    {
        Cryptforge.Arena.DuelLog log = GoldenDuel();
        string dir = Path.GetDirectoryName(Golden("wire-fields.txt"))!;
        File.WriteAllText(Path.Combine(dir, "event-log-v1.hex"), Convert.ToHexString(EventLogCodec.EncodePlain(log)));
        File.WriteAllText(Path.Combine(dir, "event-log-v2.hex"), Convert.ToHexString(EventLogCodec.EncodeCompact(log)));
        File.WriteAllText(Path.Combine(dir, "event-log-v3.hex"), Convert.ToHexString(EventLogCodec.EncodeWide(log)));
        File.WriteAllLines(Path.Combine(dir, "event-log-events.txt"), log.Events.Select(Text));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void AnEventLogOfEachVersionStillReads(int version)
    {
        byte[] bytes = Convert.FromHexString(File.ReadAllText(Golden($"event-log-v{version}.hex")).Trim());
        Assert.That(bytes[3], Is.EqualTo(version), "the golden file's version byte");
        Cryptforge.Arena.DuelLog read = EventLogCodec.Decode(bytes);
        Assert.That(read.Events.Select(Text), Is.EqualTo(File.ReadAllLines(Golden("event-log-events.txt"))),
            $"event log version {version}, as written on 2026-12-24, no longer reads as the same events");
    }
}
