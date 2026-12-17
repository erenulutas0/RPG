using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Cryptforge.Mutants;

// The command line: `--name value` or `--name=value` for the named options, `--fresh` alone, in any order. An unknown
// name, a value missing or a stray word is refused, never read as something else (docs/73 task 45: `--fresh` once ate
// the token after it).
public static class Options
{
    public static readonly string[] Valued = { "source", "work", "folder", "filter", "max", "seed", "out", "skip" };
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

// The source files a project compiles: its <Compile Include> items (a file, or a pattern with *, ? and **) less their
// Exclude and the <Compile Remove> items that follow them, in the project's order, as MSBuild reads them.
public static class Compiled
{
    private static readonly Regex Item = new(@"<Compile\b([^>]*?)/?>", RegexOptions.CultureInvariant);
    private static readonly Regex Attribute = new(@"\b(Include|Exclude|Remove)\s*=\s*""([^""]*)""", RegexOptions.CultureInvariant);

    public static HashSet<string> Files(string project)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string folder = Path.GetDirectoryName(Path.GetFullPath(project))!;
        foreach (Match item in Item.Matches(File.ReadAllText(project)))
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
