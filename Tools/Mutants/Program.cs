using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Cryptforge.Mutants;

// Mutation testing of our own (docs/73 task 39). On a COPY of the repository under a work folder (never the worktree): change
// one operator, constant or boolean in a pure rule's file, build Tools/CombatChecks (or the server's tests, --project), run the tests that cover the folder,
// and report what still passes - the mutants no test kills.
//
//   dotnet run --project Tools/Mutants -c Release -- --source E:/Cryptforge-server --work E:/server-tmp/mutants
//       --folder Assets/_Project/Scripts/Arena --filter "FullyQualifiedName~Arena|FullyQualifiedName~Duel" [--max 60] [--seed 39]
//       [--out E:/server-tmp/mutants-arena.md] [--skip "FootworkRule.cs;*Pilot.cs"] [--fresh]
//       [--project Server/tests/Cryptforge.Server.Tests.csproj] [--shard 1/4] [--first "FullyQualifiedName~RatingTests"] [--again report.md]
//
// Options come in any order, `--name value` or `--name=value`; --fresh deletes the work copy first. Without it the copy is
// still checked against the source by hash every run (Copy.Prepare). --skip leaves the folder's files it names out.
Dictionary<string, string> options;
Suite suite;
Shard shard;
try
{
    options = Options.Parse(args);
    suite = Suite.Of(options.GetValueOrDefault("project", Suite.CombatChecks));
    shard = Shard.Parse(options.GetValueOrDefault("shard"));
}
catch (ArgumentException e)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine("Options: --source --work --folder --filter --max --seed --out --skip --project --shard --first --again (each with a value), --fresh.");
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
string project = Path.GetFullPath(Path.Combine(work, suite.Project));
string tests = Suite.TestDll(Path.Combine(source, suite.Project)).Replace(source, work);
string? first = options.GetValueOrDefault("first");
List<string> inPath = Filter.WordsInPath(first == null ? filter : filter + "|" + first, tests);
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

Copy.Sync sync = Copy.Prepare(source, work, options.ContainsKey("fresh"), suite.Parts);
Console.WriteLine($"work copy checked by hash: {sync.Files} files, {sync.Copied} copied, {sync.Deleted} deleted");
// A stopped run puts the mutated file back before it goes (a run killed outright: the next run's hash check does).
Console.CancelKeyPress += (_, _) => Guard.Restore();
AppDomain.CurrentDomain.ProcessExit += (_, _) => Guard.Restore();
// The machine is shared: the run's builds and tests give way to everything else, on a compiler server of their own and in
// one process, so that no other build is served by an idle one (four copies with a node a core each starved one another). A mutant may leave code unreachable: a warning, not a
// broken build, or it would never be measured.
if (OperatingSystem.IsWindows())
    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle;
string build = $"build \"{project}\" -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=false -nodeReuse:false -m:1 " +
               $"-p:SharedCompilationId=mutants-{Environment.ProcessId}";
// One failure kills a mutant: the rest of its tests need not run.
string Test(string tests, bool all) =>
    $"test \"{project}\" -c Release --no-build --filter \"{tests}\"" + (all ? "" : " -- NUnit.StopOnError=true");
Console.WriteLine($"work copy at {work}; baseline build and tests ({filter}) ...");
var clock = new Stopwatch();
if (Run.Dotnet(build, work, TimeSpan.FromMinutes(15)) != 0 || Timed(() => Run.Dotnet(Test(filter, true), work, TimeSpan.FromMinutes(20))) != 0 ||
    first != null && Run.Dotnet(Test(first, true), work, TimeSpan.FromMinutes(20)) != 0)
{
    Console.Error.WriteLine("The baseline does not build or its tests fail: nothing to measure.");
    Console.Error.WriteLine(Run.Tail);
    return 3;
}
// A filter that selects nothing passes too, and every mutant would read as a survivor.
if (!Run.Passed(out int passed))
{
    Console.Error.WriteLine("The filter selects no test: nothing to measure.");
    return 3;
}
// A mutant that loops for ever is stopped at five times the baseline's time, never under two minutes.
var limit = TimeSpan.FromSeconds(Math.Clamp(clock.Elapsed.TotalSeconds * 5, 120, 600));
Console.WriteLine($"baseline: {passed} tests pass in {clock.Elapsed.TotalSeconds:0} s; a mutant's tests are stopped after {limit.TotalSeconds:0} s");

// Only the files the test project compiles: a change to a file it never builds breaks nothing and would read as a survivor.
var compiled = Compiled.Files(project);
var all = Directory.GetFiles(Path.Combine(work, folder), "*.cs", SearchOption.AllDirectories)
    .Where(f => !f.Replace('\\', '/').Contains("/Unity/", StringComparison.Ordinal))
    .Where(f => compiled.Contains(Path.GetFullPath(f)))
    .Where(f => !Skip.Matches(f, skip))
    .OrderBy(f => f, StringComparer.Ordinal)
    .SelectMany(Mutator.Of).ToList();
var random = new Random(seed);
if (options.TryGetValue("again", out string? earlier))
{
    HashSet<string> survivors = Again.Survivors(File.ReadAllText(earlier));
    all = all.Where(m => survivors.Contains(Again.Line(m, "SURVIVED", work))).ToList();
}
List<Mutant> chosen = shard.Of(all.OrderBy(_ => random.Next()).Take(max).OrderBy(m => m.File, StringComparer.Ordinal).ThenBy(m => m.Line)).ToList();
Console.WriteLine($"{all.Count} mutants in {folder}'s compiled files; trying {chosen.Count} (shard {shard.Index}/{shard.Count})");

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
        if (Run.Dotnet(build + " --no-restore", work, TimeSpan.FromMinutes(10)) != 0)
            verdict = "no build";
        else
        {
            // --first: the quick tests; only a mutant that passes them is put to the whole filter.
            int code = first == null ? 0 : Run.Dotnet(Test(first, false), work, limit);
            if (code == 0)
                code = Run.Dotnet(Test(filter, false), work, limit);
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
Run.Dotnet(build + " --no-restore", work, TimeSpan.FromMinutes(10));

var md = new StringBuilder();
int built = results.Count(r => r.Verdict != "no build");
int survived = results.Count(r => r.Verdict == "SURVIVED");
md.AppendLine($"# Mutants in `{folder}` ({DateTime.UtcNow:yyyy-MM-dd})").AppendLine();
md.AppendLine($"{chosen.Count} of {all.Count} mutants (seed {seed}{(skip != null ? $", files `{skip}` left out" : "")}{(shard.Count > 1 ? $", shard {shard.Index}/{shard.Count}" : "")}), tests `{filter}`: {built} built, **{survived} survived**, " +
              $"{results.Count(r => r.Verdict.StartsWith("killed", StringComparison.Ordinal) || r.Verdict.StartsWith("timed", StringComparison.Ordinal))} killed; " +
              $"{watch.Elapsed.TotalMinutes:0} minutes.").AppendLine();
md.AppendLine("| Verdict | Place | Change |").AppendLine("|---|---|---|");
foreach ((Mutant m, string verdict) in results.OrderBy(r => r.Verdict == "SURVIVED" ? 0 : 1))
    md.AppendLine(Again.Line(m, verdict, work));
string page = md.ToString();
if (report != null)
    File.WriteAllText(report, page);
Console.WriteLine(page);
return 0;

int Timed(Func<int> run)
{
    clock.Restart();
    int code = run();
    clock.Stop();
    return code;
}

static class Run
{
    public const int TimedOut = -999;
    private static readonly StringBuilder Output = new();

    // The last run's output, its end only: what a baseline that fails has to say.
    public static string Tail
    {
        get
        {
            lock (Output)
                return Output.ToString(Math.Max(0, Output.Length - 3000), Math.Min(3000, Output.Length));
        }
    }

    // How many tests the last `dotnet test` says passed ("Passed:    18"); false for none.
    public static bool Passed(out int count)
    {
        count = 0;
        lock (Output)
        {
            foreach (Match m in Regex.Matches(Output.ToString(), @"Passed:\s*(\d+)"))
                count += int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }
        return count > 0;
    }

    public static int Dotnet(string arguments, string folder, TimeSpan limit)
    {
        var info = new ProcessStartInfo("dotnet", arguments)
        {
            WorkingDirectory = folder, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        using Process process = Process.Start(info)!;
        lock (Output)
            Output.Clear();
        process.OutputDataReceived += (_, e) => Keep(e.Data);
        process.ErrorDataReceived += (_, e) => Keep(e.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(limit))
        {
            process.Kill(entireProcessTree: true);
            return TimedOut;
        }
        // The parameterless wait drains the redirected output.
        process.WaitForExit();
        return process.ExitCode;
    }

    private static void Keep(string? line)
    {
        if (line == null)
            return;
        lock (Output)
            Output.AppendLine(line);
    }
}
