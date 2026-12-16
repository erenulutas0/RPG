using System.Diagnostics;
using System.Globalization;
using System.Text;
using Cryptforge.Mutants;

// Mutation testing of our own (docs/73 task 39). On a COPY of the repository under a work folder (never the worktree): change
// one operator, constant or boolean in a pure rule's file, build Tools/CombatChecks, run the tests that cover the folder,
// and report what still passes - the mutants no test kills.
//
//   dotnet run --project Tools/Mutants -c Release -- --source E:/Cryptforge-server --work E:/server-tmp/mutants
//       --folder Assets/_Project/Scripts/Arena --filter "FullyQualifiedName~Arena|FullyQualifiedName~Duel" [--max 60] [--seed 39]
//       [--out E:/server-tmp/mutants-arena.md] [--fresh]
var options = new Dictionary<string, string>(StringComparer.Ordinal);
for (int i = 0; i + 1 < args.Length; i += 2)
    options[args[i].TrimStart('-')] = args[i + 1];
if (args.Contains("--fresh"))
    options["fresh"] = "1";
string source = Path.GetFullPath(options.GetValueOrDefault("source", "."));
string work = Path.GetFullPath(options.GetValueOrDefault("work", Path.Combine(Path.GetTempPath(), "cryptforge-mutants")));
string folder = options.GetValueOrDefault("folder", "Assets/_Project/Scripts/Arena");
string filter = options.GetValueOrDefault("filter", "FullyQualifiedName~Arena");
int max = int.Parse(options.GetValueOrDefault("max", "60"), CultureInfo.InvariantCulture);
int seed = int.Parse(options.GetValueOrDefault("seed", "39"), CultureInfo.InvariantCulture);
string? report = options.GetValueOrDefault("out");
if (work.StartsWith(source.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
    string.Equals(work, source, StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("The work folder must be outside the source: the tool never changes the worktree.");
    return 2;
}

Copy.Prepare(source, work, options.ContainsKey("fresh"));
string project = Path.Combine(work, "Tools", "CombatChecks", "CombatChecks.csproj");
Console.WriteLine($"work copy at {work}; baseline build and tests ({filter}) ...");
if (Run.Dotnet($"build \"{project}\" -c Release -p:NuGetAudit=false", work, TimeSpan.FromMinutes(15)) != 0 ||
    Run.Dotnet($"test \"{project}\" -c Release --no-build --filter \"{filter}\"", work, TimeSpan.FromMinutes(20)) != 0)
{
    Console.Error.WriteLine("The baseline does not build or its tests fail: nothing to measure.");
    return 3;
}

// Only the files the test project compiles: a change to a file it never builds breaks nothing and would read as a survivor.
var compiled = Compiled.Files(project);
var all = Directory.GetFiles(Path.Combine(work, folder), "*.cs", SearchOption.AllDirectories)
    .Where(f => !f.Replace('\\', '/').Contains("/Unity/", StringComparison.Ordinal))
    .Where(f => compiled.Contains(Path.GetFullPath(f)))
    .OrderBy(f => f, StringComparer.Ordinal)
    .SelectMany(Mutator.Of).ToList();
var random = new Random(seed);
List<Mutant> chosen = all.OrderBy(_ => random.Next()).Take(max).OrderBy(m => m.File, StringComparer.Ordinal).ThenBy(m => m.Line).ToList();
Console.WriteLine($"{all.Count} mutants in {folder}'s compiled files; trying {chosen.Count}");

var results = new List<(Mutant Mutant, string Verdict)>();
var watch = Stopwatch.StartNew();
foreach (Mutant m in chosen)
{
    string original = File.ReadAllText(m.File);
    string verdict;
    try
    {
        File.WriteAllText(m.File, Mutator.Apply(original, m));
        if (Run.Dotnet($"build \"{project}\" -c Release --no-restore -p:NuGetAudit=false", work, TimeSpan.FromMinutes(10)) != 0)
            verdict = "no build";
        else
        {
            int code = Run.Dotnet($"test \"{project}\" -c Release --no-build --filter \"{filter}\"", work, TimeSpan.FromMinutes(10));
            verdict = code == 0 ? "SURVIVED" : code == Run.TimedOut ? "timed out (killed)" : "killed";
        }
    }
    finally
    {
        File.WriteAllText(m.File, original);
    }
    results.Add((m, verdict));
    Console.WriteLine($"{results.Count,3}/{chosen.Count} {verdict,-18} {m}");
}
// The copy built clean again for the next folder.
Run.Dotnet($"build \"{project}\" -c Release --no-restore -p:NuGetAudit=false", work, TimeSpan.FromMinutes(10));

var md = new StringBuilder();
int built = results.Count(r => r.Verdict != "no build");
int survived = results.Count(r => r.Verdict == "SURVIVED");
md.AppendLine($"# Mutants in `{folder}` ({DateTime.UtcNow:yyyy-MM-dd})").AppendLine();
md.AppendLine($"{chosen.Count} of {all.Count} mutants (seed {seed}), tests `{filter}`: {built} built, **{survived} survived**, " +
              $"{results.Count(r => r.Verdict.StartsWith("killed", StringComparison.Ordinal) || r.Verdict.StartsWith("timed", StringComparison.Ordinal))} killed; " +
              $"{watch.Elapsed.TotalMinutes:0} minutes.").AppendLine();
md.AppendLine("| Verdict | Place | Change |").AppendLine("|---|---|---|");
foreach ((Mutant m, string verdict) in results.OrderBy(r => r.Verdict == "SURVIVED" ? 0 : 1))
    md.AppendLine($"| {verdict} | `{Path.GetRelativePath(work, m.File).Replace('\\', '/')}:{m.Line}` | {m.Kind}: `{m.From}` -> `{m.To}` |");
string page = md.ToString();
if (report != null)
    File.WriteAllText(report, page);
Console.WriteLine(page);
return 0;

static class Compiled
{
    // The full paths of every source file a project's <Compile Include> items name (a * in a file name is a pattern).
    public static HashSet<string> Files(string project)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string folder = Path.GetDirectoryName(project)!;
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(project), "<Compile Include=\"([^\"]+)\""))
        {
            string include = m.Groups[1].Value.Replace('\\', '/');
            string dir = Path.GetFullPath(Path.Combine(folder, Path.GetDirectoryName(include) ?? "."));
            string name = Path.GetFileName(include);
            if (!Directory.Exists(dir))
                continue;
            foreach (string file in Directory.GetFiles(dir, name))
                files.Add(Path.GetFullPath(file));
        }
        return files;
    }
}

static class Run
{
    public const int TimedOut = -999;

    public static int Dotnet(string arguments, string folder, TimeSpan limit)
    {
        var info = new ProcessStartInfo("dotnet", arguments)
        {
            WorkingDirectory = folder, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_NOLOGO"] = "1";
        using Process process = Process.Start(info)!;
        process.OutputDataReceived += (_, _) => { };
        process.ErrorDataReceived += (_, _) => { };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(limit))
        {
            process.Kill(entireProcessTree: true);
            return TimedOut;
        }
        return process.ExitCode;
    }
}

static class Copy
{
    // The parts Tools/CombatChecks compiles and reads (the CI workflow's sparse set).
    private static readonly string[] Parts =
    {
        "Assets/_Project/Scripts", "Assets/_Project/Tests", "Assets/_Project/Data", "Assets/_Project/Resources/Localisation",
        "Assets/_Project/Resources/DevelopmentHeroes", "Tools/CombatChecks", "Tools/BalanceRule", "Tools/Release", "docs/research"
    };

    public static void Prepare(string source, string work, bool fresh)
    {
        if (fresh && Directory.Exists(work))
            Directory.Delete(work, true);
        if (Directory.Exists(Path.Combine(work, "Tools", "CombatChecks")))
            return;
        foreach (string part in Parts)
            Tree(Path.Combine(source, part), Path.Combine(work, part));
    }

    private static void Tree(string from, string to)
    {
        if (!Directory.Exists(from))
            return;
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
        {
            if (!file.EndsWith(".meta", StringComparison.Ordinal))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        }
        foreach (string dir in Directory.GetDirectories(from))
        {
            string name = Path.GetFileName(dir);
            if (name is "bin" or "obj" or "TestResults")
                continue;
            Tree(dir, Path.Combine(to, name));
        }
    }
}
