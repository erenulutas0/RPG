using System.Diagnostics;
using System.Globalization;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework.Api;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;

namespace Cryptforge.Mutants;

// A mutant is one changed file, and a `dotnet build` and a `dotnet test` each spend most of their time on everything else
// (docs/73 task 67: 8 and 4 processor-seconds a server mutant, on a machine that other work already fills). So the
// baseline build is asked for its compiler lines, and a mutant compiles its own project with that line - and the projects
// after it only when what they see of it changed (a public constant is copied into its callers), which the compiler's
// reference assembly tells, as in MSBuild.
public sealed class Compiler
{
    private sealed record Step(string Folder, string Csc, string Arguments, string Output, string RefInt, string Ref, HashSet<string> Files);

    private static readonly Regex Line = new(@"^\s*(\S.*?csc\.exe) /noconfig (.*)$", RegexOptions.CultureInvariant);

    private readonly List<Step> _steps = new();
    private readonly Dictionary<string, byte[]> _built = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _changed = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _bin;
    private readonly string _pipe;

    // buildLog: what `dotnet build --no-incremental -v:n` of the test project printed, its projects in the order built.
    public Compiler(string project, string buildLog, string bin, string pipe)
    {
        _bin = bin;
        _pipe = pipe;
        var byName = Compiled.Projects(project).ToDictionary(Compiled.AssemblyName, p => p, StringComparer.OrdinalIgnoreCase);
        foreach (string line in buildLog.Split('\n'))
        {
            Match m = Line.Match(line.TrimEnd());
            if (!m.Success)
                continue;
            string arguments = m.Groups[2].Value;
            string output = Value(arguments, "out"), name = Path.GetFileNameWithoutExtension(output);
            if (!byName.TryGetValue(name, out string? owner))
                continue; // built beside the tests, not part of them
            string folder = Path.GetDirectoryName(owner)!;
            string full = Path.GetFullPath(Path.Combine(folder, output));
            string obj = Path.GetDirectoryName(full)!, file = Path.GetFileName(full);
            _steps.Add(new Step(folder, m.Groups[1].Value, arguments, full, Path.Combine(obj, "refint", file), Path.Combine(obj, "ref", file), Compiled.Own(owner)));
        }
        foreach (string file in _steps.SelectMany(s => new[] { s.Output, s.RefInt, s.Ref, InBin(s) }).Where(File.Exists))
            _built[file] = File.ReadAllBytes(file);
    }

    public int Projects => _steps.Count;

    private string InBin(Step step) => Path.Combine(_bin, Path.GetFileName(step.Output));

    private static string Value(string arguments, string option)
    {
        Match m = Regex.Match(arguments, "/" + option + @":(?:""([^""]+)""|(\S+))", RegexOptions.CultureInvariant);
        return m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
    }

    // Compiles the project that holds the changed file, and the others while the change shows; false when one does not build.
    public bool Build(string changedFile)
    {
        int first = _steps.FindIndex(s => s.Files.Contains(Path.GetFullPath(changedFile)));
        if (first < 0)
            throw new InvalidOperationException("No compiled project holds " + changedFile);
        bool shows = true;
        for (int i = first; i < _steps.Count && shows; i++)
        {
            Step step = _steps[i];
            string response = Path.Combine(Path.GetDirectoryName(step.Output)!, "mutant.rsp");
            File.WriteAllText(response, step.Arguments);
            foreach (string file in new[] { step.Output, step.RefInt })
                _changed.Add(file);
            if (Run.Process(step.Csc, $"/noconfig /shared:{_pipe} @\"{response}\"", step.Folder, TimeSpan.FromMinutes(10)) != 0)
                return false;
            File.Copy(step.Output, InBin(step), true);
            _changed.Add(InBin(step));
            // Once a project's public face has moved, all after it are compiled: cheaper than telling who references whom.
            if (i > first)
                continue;
            shows = !File.Exists(step.RefInt) || !_built.TryGetValue(step.Ref, out byte[]? before) || !File.ReadAllBytes(step.RefInt).AsSpan().SequenceEqual(before);
            if (shows && File.Exists(step.RefInt))
            {
                File.Copy(step.RefInt, step.Ref, true);
                _changed.Add(step.Ref);
            }
        }
        return true;
    }

    // The baseline's assemblies put back, those a mutant's build wrote.
    public void Restore()
    {
        foreach (string file in _changed)
        {
            if (_built.TryGetValue(file, out byte[]? bytes))
                File.WriteAllBytes(file, bytes);
        }
        _changed.Clear();
    }
}

// The tests of an assembly by NUnit itself, in a process that sees what the test DLL sees: the tool's own DLL is copied
// beside it and started with the test DLL's runtime and dependency files. The same filter words as `dotnet test`.
public static class TestRun
{
    public const string Command = "--run-tests";
    public const int Failed = 1;
    public const int NoTests = 5;

    public static int Start(string testDll, string filter, bool stopOnFailure, TimeSpan limit, double processorSeconds = double.PositiveInfinity)
    {
        string bin = Path.GetDirectoryName(testDll)!, name = Path.GetFileNameWithoutExtension(testDll);
        string self = Path.Combine(bin, Path.GetFileName(typeof(TestRun).Assembly.Location));
        if (!File.Exists(self) || !File.ReadAllBytes(self).AsSpan().SequenceEqual(File.ReadAllBytes(typeof(TestRun).Assembly.Location)))
            File.Copy(typeof(TestRun).Assembly.Location, self, true);
        return Run.Process("dotnet", $"exec --runtimeconfig \"{Path.Combine(bin, name + ".runtimeconfig.json")}\" " +
                                     $"--depsfile \"{Path.Combine(bin, name + ".deps.json")}\" \"{self}\" {Command} \"{testDll}\" " +
                                     $"\"{filter}\" {(stopOnFailure ? "stop" : "all")}", bin, limit, processorSeconds);
    }

    // The started process: 0 when all pass, else the reason.
    public static int Inside(string testDll, string filter, bool stopOnFailure)
    {
        var runner = new NUnitTestAssemblyRunner(new DefaultTestAssemblyBuilder());
        var settings = new Dictionary<string, object> { ["StopOnError"] = stopOnFailure };
        runner.Load(System.Reflection.Assembly.LoadFrom(testDll), settings);
        ITestResult result = runner.Run(TestListener.NULL, TestFilter.FromXml(Filter.ToXml(filter)));
        foreach (ITestResult failure in Failures(result))
            Console.WriteLine($"Failed {failure.FullName}: {failure.Message}");
        Console.WriteLine($"Passed: {result.PassCount}, Failed: {result.FailCount}");
        return result.FailCount > 0 || result.ResultState.Status == TestStatus.Failed ? Failed : result.PassCount == 0 ? NoTests : 0;
    }

    private static IEnumerable<ITestResult> Failures(ITestResult result) =>
        result.HasChildren ? result.Children.SelectMany(Failures) :
        result.ResultState.Status == TestStatus.Failed ? new[] { result } : Enumerable.Empty<ITestResult>();
}

public static class Run
{
    public const int TimedOut = -999;
    private static readonly StringBuilder Output = new();

    public static string All
    {
        get
        {
            lock (Output)
                return Output.ToString();
        }
    }

    // The last run's output, its end only: what a baseline that fails has to say.
    public static string Tail => All is var all && all.Length > 3000 ? all[^3000..] : all;

    // The processor-seconds of the last program run (its own, not its children's).
    public static double Seconds { get; private set; }

    // How many tests the last run says passed.
    public static int Passed => Regex.Match(All, @"Passed: (\d+)") is { Success: true } m ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;

    public static int Process(string program, string arguments, string folder, TimeSpan limit, double processorSeconds = double.PositiveInfinity)
    {
        Seconds = 0;
        var info = new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = folder, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        lock (Output)
            Output.Clear();
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
        process.OutputDataReceived += (_, e) => Keep(e.Data);
        process.ErrorDataReceived += (_, e) => Keep(e.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        // An idle process may be given next to nothing for minutes: a loop without an end is told by the processor time it
        // burns, and the clock on the wall only stops what waits for ever.
        var clock = Stopwatch.StartNew();
        while (!process.WaitForExit(500))
        {
            Seconds = Burnt(process);
            if (clock.Elapsed > limit || Seconds > processorSeconds)
            {
                process.Kill(entireProcessTree: true);
                return TimedOut;
            }
        }
        // The parameterless wait drains the redirected output.
        process.WaitForExit();
        Seconds = Burnt(process);
        return process.ExitCode;
    }

    private static double Burnt(System.Diagnostics.Process process)
    {
        try
        {
            return process.TotalProcessorTime.TotalSeconds;
        }
        catch (InvalidOperationException)
        {
            return Seconds; // it went between the wait and the question
        }
    }

    private static void Keep(string? line)
    {
        if (line == null)
            return;
        lock (Output)
            Output.AppendLine(line);
    }
}
