using System.Diagnostics;
using System.Globalization;
using System.Text;
using Cryptforge.Mutants;

// Mutation testing of our own (docs/73 task 39). On a COPY of the repository under a work folder (never the worktree): change
// one operator, constant or boolean in a pure rule's file, build Tools/CombatChecks (or the server's tests, --project), run the tests that cover the folder,
// and report what still passes - the mutants no test kills.
//
//   dotnet run --project Tools/Mutants -c Release -- --source E:/Cryptforge-server --work E:/server-tmp/mutants
//       --folder Assets/_Project/Scripts/Arena --filter "FullyQualifiedName~Arena|FullyQualifiedName~Duel" [--max 60] [--seed 39]
//       [--out E:/server-tmp/mutants-arena.md] [--skip "FootworkRule.cs;*Pilot.cs"] [--fresh]
//       [--project Server/tests/Cryptforge.Server.Tests.csproj] [--shard 1/4] [--first "FullyQualifiedName~RatingTests"] [--again report.md]
//       [--new "FullyQualifiedName~MutantsLadder"] [--priority below] [--lines "660-705;789-813"]
//
// Options come in any order, `--name value` or `--name=value`; --fresh deletes the work copy first. Without it the copy is
// still checked against the source by hash every run (Copy.Prepare). --skip leaves the folder's files it names out.
if (args.Length == 3 && args[0] == TestRun.Command)
    return TestRun.Inside(args[1], args[2]);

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
    Console.Error.WriteLine("Options: --source --work --folder --filter --max --seed --out --skip --project --shard --first --new --again --priority --lines (each with a value), --fresh.");
    return 1;
}
const string NewTests = " by the new tests";
string source = Path.GetFullPath(options.GetValueOrDefault("source", "."));
string work = Path.GetFullPath(options.GetValueOrDefault("work", Path.Combine(Path.GetTempPath(), "cryptforge-mutants")));
string folder = options.GetValueOrDefault("folder", "Assets/_Project/Scripts/Arena");
string filter = options.GetValueOrDefault("filter", "FullyQualifiedName~Arena");
int max = int.Parse(options.GetValueOrDefault("max", "60"), CultureInfo.InvariantCulture);
int seed = int.Parse(options.GetValueOrDefault("seed", "39"), CultureInfo.InvariantCulture);
// Idle gives way to everything; on a machine that is busy all night an idle run gets next to nothing (docs/73 task 70).
string priority = options.GetValueOrDefault("priority", "idle");
// --lines "660-705;789-813": only the mutants on those lines (of every file the run takes: name one with --skip).
List<(int From, int To)> lines = options.GetValueOrDefault("lines", "").Split(';', StringSplitOptions.RemoveEmptyEntries)
    .Select(l => l.Split('-')).Select(l => (int.Parse(l[0], CultureInfo.InvariantCulture), int.Parse(l[^1], CultureInfo.InvariantCulture))).ToList();
bool below = priority == "below";
if (!below && priority != "idle")
{
    Console.Error.WriteLine($"--priority is idle or below, not `{priority}`.");
    return 1;
}
string? report = options.GetValueOrDefault("out");
string? skip = options.GetValueOrDefault("skip");
string project = Path.GetFullPath(Path.Combine(work, suite.Project));
string tests = Suite.TestDll(Path.Combine(source, suite.Project)).Replace(source, work);
string? first = options.GetValueOrDefault("first");
string? added = options.GetValueOrDefault("new");
var stages = new[] { first, filter, added }.Where(f => f != null).Select(f => f!).ToList();
List<string> inPath = Filter.WordsInPath(string.Join("|", stages), tests);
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
AppDomain.CurrentDomain.ProcessExit += (_, _) =>
{
    TestRun.Close();
    Guard.Restore();
};
// The machine is shared: the run's builds and tests give way to everything else, on a compiler server of their own and in
// one process, so that no other build is served by an idle one (four copies with a node a core each starved one another).
// A mutant may leave code unreachable: a warning, not a broken build, or it would never be measured.
if (OperatingSystem.IsWindows())
    Process.GetCurrentProcess().PriorityClass = below ? ProcessPriorityClass.BelowNormal : ProcessPriorityClass.Idle;
string pipe = $"mutants-{Environment.ProcessId}";
string build = $"build \"{project}\" -c Release --no-incremental -v:n -m:1 -nodeReuse:false -p:NuGetAudit=false -p:TreatWarningsAsErrors=false " +
               $"-p:SharedCompilationId={pipe}";
// The baseline's build is kept while the copy stays the source's: its log stands beside the copy whenever the assemblies in
// place are the baseline's, and is moved away while a mutant's are.
string log = Path.Combine(work, Path.GetFileNameWithoutExtension(project) + ".baseline.log"), away = log + ".away";
// A run killed inside a mutant: its one source file is back by now, and the compiler's own lines mend the assemblies.
bool cut = !File.Exists(log) && File.Exists(away) && sync.Copied <= 1 && sync.Deleted == 0;
if (!cut && (sync.Copied + sync.Deleted > 0 || !File.Exists(log)))
{
    foreach (string old in Directory.GetFiles(work, "*.baseline.log*"))
        File.Delete(old);
    if (Run.Process("dotnet", build, work, TimeSpan.FromMinutes(120)) != 0)
    {
        Console.Error.WriteLine("The baseline does not build: nothing to measure.");
        Console.Error.WriteLine(Run.Tail);
        return 3;
    }
    File.WriteAllText(log, Run.All);
}
else
    Console.WriteLine("the baseline's build is the last run's");
var compiler = new Compiler(project, File.ReadAllText(cut ? away : log), Path.GetDirectoryName(tests)!, pipe);
if (cut)
{
    if (!compiler.BuildAll())
    {
        File.Delete(away);
        Console.Error.WriteLine("The copy a killed run left does not build; run again for a whole build.");
        return 3;
    }
    File.Move(away, log);
}
var clock = Stopwatch.StartNew();
// The quick tests first, when named; a filter that selects nothing would pass too, and every mutant read as a survivor.
// A mutant that loops for ever is stopped at five times the baseline's processor time, never under a minute.
var limits = new Dictionary<string, (TimeSpan Wall, double Processor)>();
foreach (string stage in stages)
{
    clock.Restart();
    if (TestRun.Start(tests, compiler.Assemblies, stage, false, TimeSpan.FromMinutes(120)) != 0)
    {
        Console.Error.WriteLine($"The baseline's tests fail, or `{stage}` selects none: nothing to measure.");
        Console.Error.WriteLine(Run.Tail);
        return 3;
    }
    limits[stage] = (TimeSpan.FromSeconds(Math.Max(clock.Elapsed.TotalSeconds * 10, 600)), Math.Max(Run.Seconds * 5, 60));
    Console.WriteLine($"baseline: {Run.Passed} tests pass in {clock.Elapsed.TotalSeconds:0} s ({Run.Seconds:0.0} of the processor's)");
}

// Only the files the test project compiles: a change to a file it never builds breaks nothing and would read as a survivor.
var compiled = Compiled.Files(project);
var all = Directory.GetFiles(Path.Combine(work, folder), "*.cs", SearchOption.AllDirectories)
    .Where(f => !f.Replace('\\', '/').Contains("/Unity/", StringComparison.Ordinal))
    .Where(f => compiled.Contains(Path.GetFullPath(f)))
    .Where(f => !Skip.Matches(f, skip))
    .OrderBy(f => f, StringComparer.Ordinal)
    .SelectMany(Mutator.Of).Where(m => lines.Count == 0 || lines.Any(l => m.Line >= l.From && m.Line <= l.To)).ToList();
var random = new Random(seed);
if (options.TryGetValue("again", out string? earlier))
{
    HashSet<string> survivors = Again.Survivors(File.ReadAllText(earlier));
    all = all.Where(m => survivors.Contains(Again.Line(m, "SURVIVED", work))).ToList();
}
// Tried in the order drawn, so a run cut short has measured a sample too.
List<Mutant> chosen = shard.Of(all.OrderBy(_ => random.Next()).Take(max)).ToList();
Console.WriteLine($"{all.Count} mutants in {folder}'s compiled files; trying {chosen.Count} (shard {shard.Index}/{shard.Count})");

var results = new List<(Mutant Mutant, string Verdict)>();
var watch = Stopwatch.StartNew();
foreach (Mutant m in chosen)
{
    byte[] bytes = File.ReadAllBytes(m.File);
    string original = File.ReadAllText(m.File);
    string verdict;
    Guard.Hold(m.File, bytes);
    File.Move(log, away, true);
    try
    {
        File.WriteAllText(m.File, Mutator.Apply(original, m));
        if (!compiler.Build(m.File))
            verdict = "no build";
        else
        {
            // --first: the quick tests; only a mutant that passes them is put to the whole filter. --new: the tests written
            // since, put to what the filter leaves, so one run says both how many survived and how many still do.
            verdict = "SURVIVED";
            foreach (string stage in stages)
            {
                int code = TestRun.Start(tests, compiler.Assemblies, stage, true, limits[stage].Wall, limits[stage].Processor);
                if (code == 0)
                    continue;
                verdict = (code == Run.TimedOut ? "timed out (killed)" : "killed") + (stage == added ? NewTests : "");
                break;
            }
        }
    }
    finally
    {
        Guard.Restore();
        compiler.Restore();
        File.Move(away, log, true);
    }
    results.Add((m, verdict));
    Console.WriteLine($"{results.Count,3}/{chosen.Count} {verdict,-23} {m}");
    if (report != null)
        File.WriteAllText(report, Page());
}
Console.WriteLine(Page());
TestRun.Close();
return 0;

string Page()
{
    var md = new StringBuilder();
    int built = results.Count(r => r.Verdict != "no build");
    int survived = results.Count(r => r.Verdict == "SURVIVED");
    int byNew = results.Count(r => r.Verdict.EndsWith(NewTests, StringComparison.Ordinal));
    md.AppendLine($"# Mutants in `{folder}` ({DateTime.UtcNow:yyyy-MM-dd})").AppendLine();
    md.AppendLine($"{results.Count} of {all.Count} mutants (seed {seed}{(skip != null ? $", files `{skip}` left out" : "")}{(shard.Count > 1 ? $", shard {shard.Index}/{shard.Count}" : "")}), tests `{filter}`: {built} built, **{survived} survived**, " +
                  $"{results.Count(r => r.Verdict.StartsWith("killed", StringComparison.Ordinal) || r.Verdict.StartsWith("timed", StringComparison.Ordinal))} killed" +
                  $"{(added == null ? "" : $" ({byNew} of them only by the new tests `{added}`: **{survived + byNew} survived before them**)")}; " +
                  $"{watch.Elapsed.TotalMinutes:0} minutes.").AppendLine();
    md.AppendLine("| Verdict | Place | Change |").AppendLine("|---|---|---|");
    foreach ((Mutant m, string verdict) in results.OrderBy(r => r.Verdict == "SURVIVED" ? 0 : r.Verdict.EndsWith(NewTests, StringComparison.Ordinal) ? 1 : 2)
                 .ThenBy(r => r.Mutant.File, StringComparer.Ordinal).ThenBy(r => r.Mutant.Line))
        md.AppendLine(Again.Line(m, verdict, work));
    return md.ToString();
}
