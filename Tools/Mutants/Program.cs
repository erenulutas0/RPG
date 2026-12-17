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
//       [--out E:/server-tmp/mutants-arena.md] [--skip "FootworkRule.cs;*Pilot.cs"] [--fresh]
//
// Options come in any order, `--name value` or `--name=value`; --fresh deletes the work copy first. Without it the copy is
// still checked against the source by hash every run (Copy.Prepare). --skip leaves the folder's files it names out.
Dictionary<string, string> options;
try
{
    options = Options.Parse(args);
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine("Options: --source --work --folder --filter --max --seed --out --skip (each with a value), --fresh.");
    return 1;
}
string source = Path.GetFullPath(options.GetValueOrDefault("source", "."));
string work = Path.GetFullPath(options.GetValueOrDefault("work", Path.Combine(Path.GetTempPath(), "cryptforge-mutants")));
string folder = options.GetValueOrDefault("folder", "Assets/_Project/Scripts/Arena");
string filter = options.GetValueOrDefault("filter", "FullyQualifiedName~Arena");
int max = int.Parse(options.GetValueOrDefault("max", "60"), CultureInfo.InvariantCulture);
int seed = int.Parse(options.GetValueOrDefault("seed", "39"), CultureInfo.InvariantCulture);
string? report = options.GetValueOrDefault("out");
string? skip = options.GetValueOrDefault("skip");
string tests = Path.Combine(work, "Tools", "CombatChecks", "bin", "Release", "net9.0", "CombatChecks.dll");
List<string> inPath = Filter.WordsInPath(filter, tests);
if (inPath.Count > 0)
{
    Console.Error.WriteLine($"The filter's {string.Join(", ", inPath.Select(w => "`" + w + "`"))} stand(s) in the test DLL's path " +
                            $"({tests}): NUnit matches the assembly's suite by that path, so the word would select (or with !~ drop) " +
                            "every test. Name the work folder otherwise.");
    return 2;
}
if (work.StartsWith(source.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
    string.Equals(work, source, StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("The work folder must be outside the source: the tool never changes the worktree.");
    return 2;
}

Copy.Sync sync = Copy.Prepare(source, work, options.ContainsKey("fresh"));
Console.WriteLine($"work copy checked by hash: {sync.Files} files, {sync.Copied} copied, {sync.Deleted} deleted");
// A stopped run puts the mutated file back before it goes (a run killed outright: the next run's hash check does).
Console.CancelKeyPress += (_, _) => Guard.Restore();
AppDomain.CurrentDomain.ProcessExit += (_, _) => Guard.Restore();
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
    .Where(f => !Skip.Matches(f, skip))
    .OrderBy(f => f, StringComparer.Ordinal)
    .SelectMany(Mutator.Of).ToList();
var random = new Random(seed);
List<Mutant> chosen = all.OrderBy(_ => random.Next()).Take(max).OrderBy(m => m.File, StringComparer.Ordinal).ThenBy(m => m.Line).ToList();
Console.WriteLine($"{all.Count} mutants in {folder}'s compiled files; trying {chosen.Count}");

var results = new List<(Mutant Mutant, string Verdict)>();
var watch = Stopwatch.StartNew();
foreach (Mutant m in chosen)
{
    byte[] bytes = File.ReadAllBytes(m.File);
    string original = File.ReadAllText(m.File);
    string verdict;
    Guard.Hold(m.File, bytes);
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
        Guard.Restore();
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
md.AppendLine($"{chosen.Count} of {all.Count} mutants (seed {seed}{(skip != null ? $", files `{skip}` left out" : "")}), tests `{filter}`: {built} built, **{survived} survived**, " +
              $"{results.Count(r => r.Verdict.StartsWith("killed", StringComparison.Ordinal) || r.Verdict.StartsWith("timed", StringComparison.Ordinal))} killed; " +
              $"{watch.Elapsed.TotalMinutes:0} minutes.").AppendLine();
md.AppendLine("| Verdict | Place | Change |").AppendLine("|---|---|---|");
foreach ((Mutant m, string verdict) in results.OrderBy(r => r.Verdict == "SURVIVED" ? 0 : 1))
    md.AppendLine($"| {verdict} | `{Path.GetRelativePath(work, m.File).Replace('\\', '/')}:{m.Line}:{m.Column + 1}` | {m.Kind}: `{m.From}` -> `{m.To}` |");
string page = md.ToString();
if (report != null)
    File.WriteAllText(report, page);
Console.WriteLine(page);
return 0;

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
