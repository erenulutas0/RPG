using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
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
        Remember();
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
            foreach (string file in new[] { step.Output, step.RefInt })
                _changed.Add(file);
            if (!Compile(step))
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

    // Every project again, in order: what a run killed in the middle of a mutant left behind it.
    public bool BuildAll()
    {
        foreach (Step step in _steps)
        {
            if (!Compile(step))
                return false;
            File.Copy(step.Output, InBin(step), true);
            if (File.Exists(step.RefInt))
                File.Copy(step.RefInt, step.Ref, true);
        }
        Remember();
        return true;
    }

    private bool Compile(Step step)
    {
        string response = Path.Combine(Path.GetDirectoryName(step.Output)!, "mutant.rsp");
        File.WriteAllText(response, step.Arguments);
        return Run.Process(step.Csc, $"/noconfig /shared:{_pipe} /keepalive:3600 @\"{response}\"", step.Folder, TimeSpan.FromMinutes(30)) == 0;
    }

    private void Remember()
    {
        foreach (string file in _steps.SelectMany(s => new[] { s.Output, s.RefInt, s.Ref, InBin(s) }).Where(File.Exists))
            _built[file] = File.ReadAllBytes(file);
    }

    // The projects' assembly files: what a mutant may change.
    public IEnumerable<string> Assemblies => _steps.Select(s => Path.GetFileNameWithoutExtension(s.Output));
}

// The tests of an assembly by NUnit itself, in a process that sees what the test DLL sees: the tool's own DLL is copied
// beside it and started with the test DLL's runtime and dependency files. The same filter words as `dotnet test`. The
// process stays for the next mutant with the framework warm, and only the projects' own assemblies are read again, in a
// load context of their own (a process a mutant spent two processor-seconds where the tests themselves take tenths).
public static class TestRun
{
    public const string Command = "--run-tests";
    public const int Failed = 1;
    public const int NoTests = 5;
    private const string Done = "##done ";
    // A context may be held by what the framework caches: a new process now and then keeps the memory down.
    private const int RunsPerProcess = 60;

    private static Process? _process;
    private static int _runs;
    private static readonly StringBuilder Output = new();
    private static readonly System.Collections.Concurrent.BlockingCollection<int> Codes = new();

    public static int Start(string testDll, IEnumerable<string> own, string filter, bool stopOnFailure, TimeSpan limit, double processorSeconds = double.PositiveInfinity)
    {
        if (_process == null || _process.HasExited || _runs >= RunsPerProcess)
            Open(testDll, own);
        _runs++;
        lock (Output)
            Output.Clear();
        double before = _process!.TotalProcessorTime.TotalSeconds;
        var clock = Stopwatch.StartNew();
        _process.StandardInput.WriteLine((stopOnFailure ? "stop " : "all ") + filter);
        _process.StandardInput.Flush();
        while (true)
        {
            if (Codes.TryTake(out int code, 500))
            {
                Run.Report(Text(), _process.TotalProcessorTime.TotalSeconds - before);
                return code;
            }
            _process.Refresh();
            // A mutant may bring the whole process down (an overflowed stack): that is a failed test.
            bool died = _process.HasExited;
            double burnt = died ? 0 : _process.TotalProcessorTime.TotalSeconds - before;
            // An idle process may be given next to nothing for minutes: a loop without an end is told by the processor time
            // it burns, and the clock on the wall only stops what waits for ever.
            if (!died && clock.Elapsed <= limit && burnt <= processorSeconds)
                continue;
            Run.Report(Text(), burnt);
            Close();
            return died ? Failed : Run.TimedOut;
        }
    }

    public static void Close()
    {
        if (_process == null)
            return;
        try
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit();
        }
        catch (InvalidOperationException)
        {
            // already gone
        }
        _process = null;
        while (Codes.TryTake(out _))
        {
        }
    }

    private static string Text()
    {
        lock (Output)
            return Output.ToString();
    }

    private static void Open(string testDll, IEnumerable<string> own)
    {
        Close();
        _runs = 0;
        string bin = Path.GetDirectoryName(testDll)!, name = Path.GetFileNameWithoutExtension(testDll);
        string self = Path.Combine(bin, Path.GetFileName(typeof(TestRun).Assembly.Location));
        if (!File.Exists(self) || !File.ReadAllBytes(self).AsSpan().SequenceEqual(File.ReadAllBytes(typeof(TestRun).Assembly.Location)))
            File.Copy(typeof(TestRun).Assembly.Location, self, true);
        ProcessStartInfo info = Run.Info("dotnet", $"exec --runtimeconfig \"{Path.Combine(bin, name + ".runtimeconfig.json")}\" " +
                                                   $"--depsfile \"{Path.Combine(bin, name + ".deps.json")}\" \"{self}\" {Command} \"{testDll}\" {string.Join(";", own)}", bin);
        info.RedirectStandardInput = true;
        _process = Process.Start(info)!;
        void Keep(string? line, bool codes)
        {
            if (line == null)
                return;
            int done = codes ? line.IndexOf(Done, StringComparison.Ordinal) : -1;
            if (done >= 0)
            {
                Codes.Add(int.Parse(line.AsSpan(done + Done.Length), NumberStyles.Integer, CultureInfo.InvariantCulture));
                return;
            }
            lock (Output)
                Output.AppendLine(line);
        }
        _process.OutputDataReceived += (_, e) => Keep(e.Data, true);
        _process.ErrorDataReceived += (_, e) => Keep(e.Data, false);
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
    }

    // The projects' assemblies as they stand now, everything else from the process's own. They are read from a copy in a
    // folder of the run's own: the runtime keeps a file it has read by its path, and a second context would be given the
    // assembly of the mutant before (the first version of this did, and every mutant after the baseline survived).
    private sealed class Own : AssemblyLoadContext
    {
        private readonly string _folder;
        private readonly HashSet<string> _names;

        public Own(string bin, HashSet<string> names) : base(isCollectible: true)
        {
            _names = names;
            string runs = Path.Combine(bin, "runs");
            if (Directory.Exists(runs))
            {
                foreach (string old in Directory.GetDirectories(runs))
                    TryDelete(old);
            }
            _folder = Path.Combine(runs, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            foreach (string name in names)
            {
                string file = Path.Combine(bin, name + ".dll");
                if (File.Exists(file))
                    File.Copy(file, Path.Combine(_folder, name + ".dll"));
            }
        }

        public Assembly Tests(string name) => LoadFromAssemblyPath(Path.Combine(_folder, name + ".dll"));

        protected override Assembly? Load(AssemblyName name) =>
            name.Name != null && _names.Contains(name.Name) ? LoadFromAssemblyPath(Path.Combine(_folder, name.Name + ".dll")) : null;

        private static void TryDelete(string folder)
        {
            try
            {
                Directory.Delete(folder, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // an assembly still held: the next time
            }
        }
    }

    // The started process: a line a run, `stop` or `all` and the filter; it answers with the code, 0 when all pass.
    public static int Inside(string testDll, string own)
    {
        var names = new HashSet<string>(own.Split(';'), StringComparer.OrdinalIgnoreCase);
        TextWriter output = Console.Out;
        while (Console.In.ReadLine() is { } line)
        {
            int space = line.IndexOf(' ');
            int code = Once(testDll, names, line[(space + 1)..], line[..space] == "stop", output);
            Console.SetOut(output);
            GC.Collect();
            GC.WaitForPendingFinalizers();
            output.WriteLine();
            output.WriteLine(Done + code.ToString(CultureInfo.InvariantCulture));
            output.Flush();
        }
        return 0;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Once(string testDll, HashSet<string> names, string filter, bool stopOnFailure, TextWriter output)
    {
        var context = new Own(Path.GetDirectoryName(testDll)!, names);
        try
        {
            var runner = new NUnitTestAssemblyRunner(new DefaultTestAssemblyBuilder());
            runner.Load(context.Tests(Path.GetFileNameWithoutExtension(testDll)), new Dictionary<string, object> { ["StopOnError"] = stopOnFailure });
            ITestResult result = runner.Run(TestListener.NULL, TestFilter.FromXml(Filter.ToXml(filter)));
            foreach (ITestResult failure in Failures(result))
                output.WriteLine($"Failed {failure.FullName}: {failure.Message}");
            output.WriteLine($"Passed: {result.PassCount}, Failed: {result.FailCount}");
            return result.FailCount > 0 || result.ResultState.Status == TestStatus.Failed ? Failed : result.PassCount == 0 ? NoTests : 0;
        }
        finally
        {
            context.Unload();
        }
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

    // The processor-seconds of the last tests run.
    public static double Seconds { get; private set; }

    // How many tests the last run says passed.
    public static int Passed => Regex.Match(All, @"Passed: (\d+)") is { Success: true } m ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;

    // What the tests' process said and burnt, as a run's.
    public static void Report(string text, double seconds)
    {
        lock (Output)
            Output.Clear().Append(text);
        Seconds = seconds;
    }

    public static ProcessStartInfo Info(string program, string arguments, string folder)
    {
        var info = new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = folder, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        // No instrumentation for a second compile that a mutant's short run never repays.
        info.Environment["DOTNET_TieredPGO"] = "0";
        return info;
    }

    public static int Process(string program, string arguments, string folder, TimeSpan limit)
    {
        ProcessStartInfo info = Info(program, arguments, folder);
        lock (Output)
            Output.Clear();
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(info)!;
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
