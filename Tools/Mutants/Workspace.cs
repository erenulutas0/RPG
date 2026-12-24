using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Cryptforge.Mutants;

// The command line: `--name value` or `--name=value` for the named options, `--fresh` alone, in any order. An unknown
// name, a value missing or a stray word is refused, never read as something else (docs/73 task 45: `--fresh` once ate
// the token after it).
public static class Options
{
    public static readonly string[] Valued = { "source", "work", "folder", "filter", "max", "seed", "out", "skip", "project", "shard", "first", "new", "again", "priority", "lines" };
    public static readonly string[] Switches = { "fresh" };

    public static Dictionary<string, string> Parse(IReadOnlyList<string> args)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Count; i++)
        {
            string arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal) || arg.Length == 2)
                throw new ArgumentException($"`{arg}` is not an option (options start with --).");
            string name = arg.Substring(2);
            string? value = null;
            int equals = name.IndexOf('=');
            if (equals >= 0)
            {
                value = name.Substring(equals + 1);
                name = name.Substring(0, equals);
            }
            if (Switches.Contains(name))
            {
                if (value != null)
                    throw new ArgumentException($"--{name} takes no value.");
                options[name] = "1";
                continue;
            }
            if (!Valued.Contains(name))
                throw new ArgumentException($"--{name} is not an option of the tool.");
            if (value == null)
            {
                if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException($"--{name} needs a value.");
                value = args[++i];
            }
            if (options.ContainsKey(name))
                throw new ArgumentException($"--{name} is given twice.");
            options[name] = value;
        }
        return options;
    }
}

// docs/73 task 55: the test filter against the work copy's path. NUnit's adapter reads `FullyQualifiedName~word` as a match
// on a test's full name or on any suite above it, and the assembly's suite is named by the test DLL's full path: a word
// that stands in that path (case counts) selects every test, and its `!~` drops every test - a run of none passes, so
// every mutant would read as a survivor. Found with a copy at E:/lead-tmp/m55/Localisation and a Localisation filter.
public static class Filter
{
    // The filter's FullyQualifiedName words (`~` and `!~`, a bare `~word` included) that stand in the given path. `Name~`
    // and the other properties hold no path.
    public static List<string> WordsInPath(string filter, string path)
    {
        var words = new List<string>();
        string slashes = path.Replace('\\', '/');
        foreach (string clause in filter.Split('|', '&', '(', ')'))
        {
            int tilde = clause.IndexOf('~');
            if (tilde < 0)
                continue;
            string property = clause.Substring(0, tilde).Trim().TrimEnd('!').Trim();
            if (property.Length > 0 && property != "FullyQualifiedName")
                continue;
            string word = clause.Substring(tilde + 1).Trim();
            if (word.Length > 0 && (path.Contains(word, StringComparison.Ordinal) || slashes.Contains(word, StringComparison.Ordinal)))
                words.Add(word);
        }
        return words;
    }

    // The filter in NUnit's own form, as its adapter for `dotnet test` turns it: `~` and `!~` over FullyQualifiedName or
    // Name, `|` and `&` (which binds closer) and brackets.
    public static string ToXml(string filter)
    {
        int at = 0;
        string xml = Any(filter, ref at);
        if (at != filter.Length)
            throw new ArgumentException($"The filter does not read past `{filter.Substring(0, at)}`.");
        return "<filter>" + xml + "</filter>";
    }

    private static string Any(string text, ref int at) => Joined(text, ref at, '|', "or", All);

    private static string All(string text, ref int at) => Joined(text, ref at, '&', "and", One);

    private delegate string Part(string text, ref int at);

    private static string Joined(string text, ref int at, char by, string name, Part part)
    {
        string xml = part(text, ref at);
        if (at >= text.Length || text[at] != by)
            return xml;
        while (at < text.Length && text[at] == by)
        {
            at++;
            xml += part(text, ref at);
        }
        return $"<{name}>{xml}</{name}>";
    }

    private static string One(string text, ref int at)
    {
        if (at < text.Length && text[at] == '(')
        {
            at++;
            string inner = Any(text, ref at);
            if (at >= text.Length || text[at] != ')')
                throw new ArgumentException("A bracket of the filter is not closed.");
            at++;
            return inner;
        }
        int end = text.IndexOfAny(new[] { '|', '&', ')' }, at);
        string clause = text.Substring(at, (end < 0 ? text.Length : end) - at).Trim();
        at = end < 0 ? text.Length : end;
        Match m = Regex.Match(clause, @"^(FullyQualifiedName|Name)(!?)~(.+)$");
        if (!m.Success)
            throw new ArgumentException($"`{clause}`: write FullyQualifiedName~word, Name~word, or !~ for not.");
        string element = m.Groups[1].Value == "Name" ? "name" : "test";
        string word = System.Security.SecurityElement.Escape(Regex.Escape(m.Groups[3].Value.Trim()));
        string xml = $"<{element} re=\"1\">{word}</{element}>";
        return m.Groups[2].Length > 0 ? $"<not>{xml}</not>" : xml;
    }
}

// --skip: the folder's files a run leaves out, by name, ;-separated, with * and ? (docs/73 task 55: Core/'s development
// autopilot, which only the slow simulations measure, beside its pure rules).
public static class Skip
{
    public static bool Matches(string file, string? patterns)
    {
        if (string.IsNullOrEmpty(patterns))
            return false;
        string name = Path.GetFileName(file);
        foreach (string pattern in patterns.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string regex = "^" + Regex.Escape(pattern).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
            if (Regex.IsMatch(name, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return true;
        }
        return false;
    }
}

// --shard 2/4: the second of four runs side by side, each on its own work copy. The sample is drawn the same in every one
// and dealt out in turn, so the four together try exactly what one run would.
public readonly record struct Shard(int Index, int Count)
{
    public static Shard Parse(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return new Shard(1, 1);
        string[] parts = text.Split('/');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int index) || !int.TryParse(parts[1], out int count) ||
            count < 1 || index < 1 || index > count)
            throw new ArgumentException($"--shard {text}: write it as 1/4 to 4/4.");
        return new Shard(index, count);
    }

    public IEnumerable<T> Of<T>(IEnumerable<T> all)
    {
        Shard shard = this;
        return all.Where((_, i) => i % shard.Count == shard.Index - 1);
    }
}

// --again report.md: only the mutants an earlier run's report says survived, to see which the new tests kill. The report
// names the change as well as the place, so a file that has moved since gives fewer mutants, never others.
public static class Again
{
    public static HashSet<string> Survivors(string report) =>
        new(report.Split('\n').Where(line => line.StartsWith("| SURVIVED |", StringComparison.Ordinal)).Select(line => line.TrimEnd()), StringComparer.Ordinal);

    // The report's line for a mutant.
    public static string Line(Mutant m, string verdict, string work) =>
        $"| {verdict} | `{Path.GetRelativePath(work, m.File).Replace('\\', '/')}:{m.Line}:{m.Column + 1}` | {m.Kind}: `{m.From}` -> `{m.To}` |";
}

// The test project a run builds and what its build and its tests read from the repository (docs/73 task 67: the server's
// tests beside Tools/CombatChecks).
public sealed record Suite(string Project, IReadOnlyList<string> Parts)
{
    public const string CombatChecks = "Tools/CombatChecks/CombatChecks.csproj";
    public const string Server = "Server/tests/Cryptforge.Server.Tests.csproj";

    public const string TelemetryReport = "Tools/TelemetryReport/Tests/TelemetryReport.Tests.csproj";

    public static Suite Of(string project)
    {
        string name = project.Replace('\\', '/');
        return name switch
        {
            CombatChecks => new Suite(name, Copy.Parts),
            Server => new Suite(name, Copy.ServerParts),
            TelemetryReport => new Suite(name, Copy.ReportParts),
            _ => throw new ArgumentException($"--project {project}: the tool knows {CombatChecks}, {Server} and {TelemetryReport}.")
        };
    }

    // The test DLL a Release build leaves, in the folder of the framework the project targets.
    public static string TestDll(string project) =>
        Path.Combine(Path.GetDirectoryName(project)!, "bin", "Release", Compiled.Framework(project), Compiled.AssemblyName(project) + ".dll");
}

// The source files a project compiles: its <Compile Include> items (a file, or a pattern with *, ? and **) less their
// Exclude and the <Compile Remove> items that follow them, in the project's order, as MSBuild reads them. An SDK project
// starts with every .cs file under its own folder unless EnableDefaultCompileItems is off, and brings the files of the
// projects it references: a server test runs against Rules' and the arena's own projects.
public static class Compiled
{
    private static readonly Regex Item = new(@"<Compile\b([^>]*?)/?>", RegexOptions.CultureInvariant);
    private static readonly Regex Attribute = new(@"\b(Include|Exclude|Remove)\s*=\s*""([^""]*)""", RegexOptions.CultureInvariant);
    private static readonly Regex Reference = new(@"<ProjectReference\b[^>]*?\bInclude\s*=\s*""([^""]*)""([^>]*)>", RegexOptions.CultureInvariant);

    public static HashSet<string> Files(string project)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string one in Projects(project))
            files.UnionWith(Own(one));
        return files;
    }

    // The project and those it references, by whatever way, each once.
    public static List<string> Projects(string project)
    {
        var projects = new List<string>();
        var open = new Stack<string>();
        open.Push(Path.GetFullPath(project));
        while (open.Count > 0)
        {
            string next = open.Pop();
            if (projects.Contains(next, StringComparer.OrdinalIgnoreCase))
                continue;
            projects.Add(next);
            foreach (Match reference in Reference.Matches(File.ReadAllText(next)))
            {
                // Built beside the tests but not loaded by them (the server's CrashWriter): its own files are no rule.
                if (!reference.Groups[2].Value.Contains("ReferenceOutputAssembly=\"false\"", StringComparison.Ordinal))
                    open.Push(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(next)!, reference.Groups[1].Value.Replace('\\', '/'))));
            }
        }
        return projects;
    }

    // <AssemblyName>, or else the project file's name.
    public static string AssemblyName(string project)
    {
        Match name = Regex.Match(File.ReadAllText(project), "<AssemblyName>([^<]+)</AssemblyName>");
        return name.Success ? name.Groups[1].Value.Trim() : Path.GetFileNameWithoutExtension(project);
    }

    // The framework a project builds for: the server's projects and the game's checks may differ.
    public static string Framework(string project)
    {
        Match framework = Regex.Match(File.ReadAllText(project), "<TargetFramework>([^<]+)</TargetFramework>");
        return framework.Success ? framework.Groups[1].Value.Trim()
            : throw new ArgumentException($"{project} names no <TargetFramework>.");
    }

    // A project's own files, without its references'.
    public static HashSet<string> Own(string project)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string folder = Path.GetDirectoryName(project)!;
        string text = File.ReadAllText(project);
        if (text.Contains("Sdk=\"Microsoft.NET.Sdk", StringComparison.Ordinal) &&
            !Regex.IsMatch(text, @"<EnableDefaultCompileItems>\s*false", RegexOptions.IgnoreCase))
        {
            files.UnionWith(Expand(folder, "**/*.cs"));
            files.ExceptWith(Expand(folder, "bin/**;obj/**"));
        }
        foreach (Match item in Item.Matches(text))
        {
            string? include = null, exclude = null, remove = null;
            foreach (Match a in Attribute.Matches(item.Groups[1].Value))
            {
                switch (a.Groups[1].Value)
                {
                    case "Include": include = a.Groups[2].Value; break;
                    case "Exclude": exclude = a.Groups[2].Value; break;
                    case "Remove": remove = a.Groups[2].Value; break;
                }
            }
            if (include != null)
            {
                var added = Expand(folder, include);
                if (exclude != null)
                    added.ExceptWith(Expand(folder, exclude));
                files.UnionWith(added);
            }
            if (remove != null)
                files.ExceptWith(Expand(folder, remove));
        }
        return files;
    }

    // The full paths a ;-separated list of files and patterns names, relative to the project's folder.
    public static HashSet<string> Expand(string folder, string list)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string entry in list.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string pattern = Path.GetFullPath(Path.Combine(folder, entry.Replace('\\', '/'))).Replace('\\', '/');
            int wild = pattern.IndexOfAny(new[] { '*', '?' });
            if (wild < 0)
            {
                if (File.Exists(pattern))
                    files.Add(Path.GetFullPath(pattern));
                continue;
            }
            // The fixed folder before the first pattern segment, and the rest matched against each file's path under it.
            int cut = pattern.LastIndexOf('/', wild);
            string root = pattern.Substring(0, cut);
            string rest = pattern.Substring(cut + 1);
            if (!Directory.Exists(root))
                continue;
            var match = new Regex("^" + Glob(rest) + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            SearchOption depth = rest.Contains('/') || rest.Contains("**") ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            foreach (string file in Directory.GetFiles(root, "*", depth))
            {
                string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (match.IsMatch(relative))
                    files.Add(Path.GetFullPath(file));
            }
        }
        return files;
    }

    // A glob as a regular expression over a /-separated relative path: ** any folders (none included), * and ? within one
    // name.
    private static string Glob(string glob)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < glob.Length; i++)
        {
            char c = glob[i];
            if (c == '*' && i + 1 < glob.Length && glob[i + 1] == '*')
            {
                bool folderPart = i + 2 < glob.Length && glob[i + 2] == '/';
                sb.Append(folderPart ? "(?:.*/)?" : ".*");
                i += folderPart ? 2 : 1;
            }
            else if (c == '*')
                sb.Append("[^/]*");
            else if (c == '?')
                sb.Append("[^/]");
            else
                sb.Append(Regex.Escape(c.ToString()));
        }
        return sb.ToString();
    }
}

// The work copy: the parts Tools/CombatChecks compiles and reads (the CI workflow's sparse set). Every run checks it
// against the source by hash, file by file: a file that differs (a mutant left by a run that was killed) is copied
// again, one the source no longer has is deleted, so a run never measures a stale or mutated copy. --fresh deletes it
// first.
public static class Copy
{
    public static readonly string[] Parts =
    {
        "Assets/_Project/Scripts", "Assets/_Project/Tests", "Assets/_Project/Data", "Assets/_Project/Resources/Localisation",
        "Assets/_Project/Resources/DevelopmentHeroes", "Tools/CombatChecks", "Tools/BalanceRule", "Tools/Release", "Tools/Economy",
        "docs/research"
    };

    // What the server's tests build and read: the server, its documents with it, and the arena's core it references.
    public static readonly string[] ServerParts = { "Server", "Tools/UnityCompileCheck/Arena", "Assets/_Project/Scripts/Arena" };

    // What the telemetry report's tests build and read: the report, the game's achievement rules it compiles
    // (AchievementRules.csproj), the pages and strings it embeds, and the phones' sample pulls two tests read (the README's
    // numbers, the achievements earned from them). With its own folder alone the baseline did not build. A part may be one
    // file.
    public static readonly string[] ReportParts =
    {
        "Tools/TelemetryReport", "Assets/_Project/Scripts/Progression/Achievements", "Assets/_Project/Resources/Localisation",
        "docs/76_ACHIEVEMENTS.md", "docs/83_MISSING_WORDS.md", "Tools/CombatChecks/DeviceSamples"
    };

    private static readonly string[] Skipped = { "bin", "obj", "TestResults" };

    public readonly record struct Sync(int Files, int Copied, int Deleted);

    public static Sync Prepare(string source, string work, bool fresh, IReadOnlyList<string>? parts = null)
    {
        if (fresh && Directory.Exists(work))
            Directory.Delete(work, true);
        int files = 0, copied = 0, deleted = 0;
        foreach (string part in parts ?? Parts)
        {
            string from = Path.Combine(source, part), to = Path.Combine(work, part);
            if (File.Exists(from))
            {
                // A one-file part; a folder of that name left in the copy goes first.
                if (Directory.Exists(to))
                {
                    deleted += Directory.GetFiles(to, "*", SearchOption.AllDirectories).Length;
                    Directory.Delete(to, true);
                }
                files++;
                if (!Same(from, to))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    File.Copy(from, to, true);
                    copied++;
                }
                continue;
            }
            if (File.Exists(to))
            {
                // A one-file part the source no longer has, or a folder there now.
                File.Delete(to);
                deleted++;
            }
            var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(from))
            {
                foreach (string file in Tree(from))
                {
                    string relative = Path.GetRelativePath(from, file);
                    wanted.Add(relative);
                    files++;
                    string target = Path.Combine(to, relative);
                    if (Same(file, target))
                        continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(file, target, true);
                    copied++;
                }
            }
            if (!Directory.Exists(to))
                continue;
            foreach (string file in Tree(to))
            {
                if (wanted.Contains(Path.GetRelativePath(to, file)))
                    continue;
                File.Delete(file);
                deleted++;
            }
        }
        return new Sync(files, copied, deleted);
    }

    // The files of a folder the copy holds: no .meta, nothing under a build's own folders.
    private static IEnumerable<string> Tree(string folder)
    {
        foreach (string file in Directory.GetFiles(folder))
        {
            if (!file.EndsWith(".meta", StringComparison.Ordinal))
                yield return file;
        }
        foreach (string dir in Directory.GetDirectories(folder))
        {
            if (Skipped.Contains(Path.GetFileName(dir)))
                continue;
            foreach (string file in Tree(dir))
                yield return file;
        }
    }

    private static bool Same(string a, string b)
    {
        if (!File.Exists(b) || new FileInfo(a).Length != new FileInfo(b).Length)
            return false;
        return Hash(a).AsSpan().SequenceEqual(Hash(b));
    }

    private static byte[] Hash(string file)
    {
        using FileStream stream = File.OpenRead(file);
        return SHA256.HashData(stream);
    }
}

// The one file a mutant has changed, and its text before: put back when the mutant is done, and when the run is stopped
// (Ctrl+C, a closed console, the process asked to end). A run killed outright leaves it changed; the next run's hash
// check (Copy.Prepare) puts it back.
public static class Guard
{
    private static readonly object Gate = new();
    private static string? _file;
    private static byte[]? _original;

    public static void Hold(string file, byte[] original)
    {
        lock (Gate)
        {
            _file = file;
            _original = original;
        }
    }

    // Puts the held file back, if any; true when it wrote.
    public static bool Restore()
    {
        lock (Gate)
        {
            if (_file == null || _original == null)
                return false;
            File.WriteAllBytes(_file, _original);
            _file = null;
            _original = null;
            return true;
        }
    }
}
