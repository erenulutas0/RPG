using System.Diagnostics;
using System.Text.RegularExpressions;
using Cryptforge.Server.Host;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-6 task 88: from an empty Linux machine to a running server, on paper. Server/deploy holds what the machine needs
// (Server/deploy/README.md); these tests read those files against the server they will run: the settings are ones it reads,
// the ports and paths agree from file to file, the stop waits longer than the server's own, the backup runs daily and is
// restored weekly, every alarm is checked, the log has limits, and every script the units call ships with the release.
public sealed class DeployFilesTests
{
    internal static string Deploy()
    {
        string? dir = TestContext.CurrentContext.TestDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "Server", "deploy")))
            dir = Path.GetDirectoryName(dir);
        Assert.That(dir, Is.Not.Null, "the repository holding Server/deploy");
        return Path.Combine(dir!, "Server", "deploy");
    }

    private static string Text(string name) => File.ReadAllText(Path.Combine(Deploy(), name));

    // KEY=VALUE lines, comments and blanks skipped.
    private static Dictionary<string, string> Env()
    {
        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string raw in File.ReadAllLines(Path.Combine(Deploy(), "arena.env")))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;
            int eq = line.IndexOf('=');
            Assert.That(eq, Is.GreaterThan(0), "arena.env: not KEY=VALUE: " + line);
            env.Add(line[..eq], line[(eq + 1)..]);
        }
        return env;
    }

    // The table the released app fights under (docs/74, section 15). Left out of the file, the server ran its default, and every phone of
    // the closed test would have been told to update.
    [Test]
    public void TheMachineFightsUnderTheReleasesRules() =>
        Assert.That(Cryptforge.Server.Rules.ServerRules.Named(Env()["Server__Rules"]), Is.SameAs(Cryptforge.Arena.ArenaRules.FirstRelease));

    // A systemd unit: "Section.Key" to its values (a key may repeat).
    private static ILookup<string, string> Unit(string name)
    {
        var pairs = new List<(string key, string value)>();
        string section = "";
        foreach (string raw in File.ReadAllLines(Path.Combine(Deploy(), name)))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
                continue;
            if (line.StartsWith('['))
            {
                section = line.Trim('[', ']');
                continue;
            }
            int eq = line.IndexOf('=');
            Assert.That(eq, Is.GreaterThan(0), $"{name}: not Key=Value: {line}");
            pairs.Add(($"{section}.{line[..eq]}", line[(eq + 1)..]));
        }
        return pairs.ToLookup(p => p.key, p => p.value, StringComparer.Ordinal);
    }

    private static string One(ILookup<string, string> unit, string key)
    {
        Assert.That(unit[key].Count(), Is.EqualTo(1), key);
        return unit[key].Single();
    }

    private static int AppPort() => new Uri(Env()["ASPNETCORE_URLS"]).Port;

    // LIST-7 task 111: the release is framework-dependent, so the machine starts it only with the major version the host was
    // built for. Every project of the server, the runtime the steps install and the one the workflow tests on are the same.
    [Test]
    public void TheMachinesRuntimeIsTheOneTheServerTargets()
    {
        string server = Path.GetDirectoryName(Deploy())!;
        string[] targets = Directory.EnumerateFiles(server, "*.csproj", SearchOption.AllDirectories)
            .Select(file => Regex.Match(File.ReadAllText(file), "<TargetFramework>(net[0-9.]+)</TargetFramework>").Groups[1].Value)
            .Where(target => target.Length > 0).Distinct().ToArray();
        Assert.That(targets, Has.Length.EqualTo(1), "one framework for the host, its tests and its tools");
        Assert.That(Directory.EnumerateFiles(server, "*.csproj", SearchOption.AllDirectories).Where(file => File.ReadAllText(file).Contains("<TargetFrameworks>")),
            Is.Empty, "a list of frameworks would pass by unread");
        string version = targets[0]["net".Length..];
        Assert.That(typeof(Cryptforge.Server.Host.ServerSettings).Assembly
            .GetCustomAttributes(typeof(System.Runtime.Versioning.TargetFrameworkAttribute), false)
            .Cast<System.Runtime.Versioning.TargetFrameworkAttribute>().Single().FrameworkName, Is.EqualTo(".NETCoreApp,Version=v" + version));
        Assert.That(Regex.Matches(Text("README.md"), "aspnetcore-runtime-([0-9.]+[0-9])").Select(m => m.Groups[1].Value).Distinct(),
            Is.EqualTo(new[] { version }), "the steps' runtime");
        // The workflow's own sparse checkout leaves the workflows out.
        string workflow = Path.Combine(Path.GetDirectoryName(server)!, ".github", "workflows", "server.yml");
        if (File.Exists(workflow))
            Assert.That(File.ReadAllText(workflow), Does.Contain($"dotnet-version: \"{version}.x\""));
    }

    private static int Seconds(string systemd)
    {
        Match m = Regex.Match(systemd, @"^(\d+)(s|min)?$");
        Assert.That(m.Success, "a systemd time: " + systemd);
        return int.Parse(m.Groups[1].Value) * (m.Groups[2].Value == "min" ? 60 : 1);
    }

    [Test]
    public void TheSettingsAreOnesTheServerReads()
    {
        Dictionary<string, string> env = Env();
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(env.Where(e => e.Key.StartsWith("Server__", StringComparison.Ordinal))
                .Select(e => new KeyValuePair<string, string?>(e.Key.Replace("__", ":"), e.Value)))
            .Build();
        Assert.That(ServerSettings.Check(configuration), Is.Empty, "names the server does not read");
        Assert.That(env["ASPNETCORE_ENVIRONMENT"], Is.EqualTo("Production"));
        Assert.That(env.Keys, Has.None.Contains("FakePlayGames"));
        Assert.That(env["Server__Logging"], Is.EqualTo("json"));

        var urls = env["ASPNETCORE_URLS"].Split(';').Select(u => new Uri(u)).ToList();
        Assert.That(urls.Select(u => u.Host), Is.All.EqualTo("127.0.0.1"), "only the proxy on the machine talks to the server");
        Assert.That(int.Parse(env["Server__MetricsPort"]), Is.Not.EqualTo(AppPort()), "/metricz never on the public port");
        Assert.That(TrustedProxies.Parse(env["Server__TrustedProxies"]).Contains(System.Net.IPAddress.Loopback), "the proxy's address");
        Assert.That(env["Server__Database"], Does.StartWith("/var/lib/cryptforge/"));
    }

    [Test]
    public void TheServiceRunsTheBuildAsItsOwnUserAndStopsAfterTheServer()
    {
        ILookup<string, string> unit = Unit("cryptforge-arena.service");
        Assert.That(One(unit, "Service.User"), Is.Not.EqualTo("root"));
        Assert.That(One(unit, "Service.EnvironmentFile"), Is.EqualTo("/etc/cryptforge/arena.env"));
        string dll = typeof(ServerApp).Assembly.GetName().Name + ".dll";
        Assert.That(One(unit, "Service.ExecStart"), Does.EndWith("/opt/cryptforge/current/" + dll));
        Assert.That(One(unit, "Service.WorkingDirectory"), Is.EqualTo("/opt/cryptforge/current"));
        Assert.That(One(unit, "Service.Restart"), Is.EqualTo("on-failure"));
        Assert.That(One(unit, "Service.KillSignal"), Is.EqualTo("SIGTERM"));
        int stop = int.Parse(Env()["Server__StopSeconds"]);
        Assert.That(Seconds(One(unit, "Service.TimeoutStopSec")), Is.GreaterThanOrEqualTo(stop + 15),
            "the service manager waits for the requests in flight and the WAL's folding before it kills");
        Assert.That(One(unit, "Service.ProtectSystem"), Is.EqualTo("strict"));
        Assert.That(One(unit, "Service.NoNewPrivileges"), Is.EqualTo("yes"));
        string dataDir = Env()["Server__Database"][..Env()["Server__Database"].LastIndexOf('/')];
        Assert.That(unit["Service.ReadWritePaths"].SelectMany(v => v.Split(' ')), Does.Contain(dataDir),
            "the database's folder is writable: the WAL and the shared memory file sit beside it");
        Assert.That(unit["Unit.After"].Single(), Does.Contain("time-sync.target"), "the arena's days read the clock");
    }

    [Test]
    public void TheProxyServesTheServersPortAndNeverItsMetrics()
    {
        string caddy = Text("Caddyfile");
        Assert.That(Regex.Matches(caddy, @"reverse_proxy\s+(\S+)").Select(m => m.Groups[1].Value),
            Is.EqualTo(new[] { "127.0.0.1:" + AppPort() }));
        Assert.That(caddy, Does.Not.Contain(":" + Env()["Server__MetricsPort"]));
        Match size = Regex.Match(caddy, @"max_size\s+(\d+)MB");
        Assert.That(size.Success && long.Parse(size.Groups[1].Value) * 1024 * 1024 > 1024 * 1024,
            "the proxy's body limit is above the server's Server:Limits:MaxBodyBytes (1 MB), so the server answers a large body");
        Assert.That(caddy, Does.Not.Match(@"(?m)^\s*log\b"), "no access log: it would hold the players' addresses");
    }

    [Test]
    public void TheBackupRunsDailyAndIsRestoredWeekly()
    {
        ILookup<string, string> timer = Unit("cryptforge-arena-backup.timer");
        Assert.That(One(timer, "Timer.OnCalendar"), Does.StartWith("*-*-* "));
        Assert.That(One(timer, "Timer.Persistent"), Is.EqualTo("true"), "a machine off at the hour backs up when it comes back");
        ILookup<string, string> service = Unit("cryptforge-arena-backup.service");
        Assert.That(One(service, "Service.User"), Is.EqualTo(One(Unit("cryptforge-arena.service"), "Service.User")));
        Assert.That(service["Service.EnvironmentFile"], Does.Contain("/etc/cryptforge/arena.env"));
        Assert.That(One(service, "Service.ReadWritePaths"), Is.EqualTo("/var/lib/cryptforge"));
        string script = Text("arena-backup.sh");
        Assert.That(script, Does.Contain("BACKUPS=${BACKUPS:-/var/lib/cryptforge/"));
        Assert.That(script, Does.Contain("admin backup"));
        Assert.That(script, Does.Contain("admin restore \"$file\" --create --db"), "the newest backup is restored into a scratch database");
        Assert.That(script, Does.Contain("admin stats --db"));
        Assert.That(script, Does.Contain("-mtime +\"$KEEP_DAYS\" -delete"), "old backups rotate");
    }

    [Test]
    public void TheWatchChecksEveryAlarm()
    {
        Assert.That(Seconds(One(Unit("cryptforge-arena-watch.timer"), "Timer.OnUnitActiveSec")), Is.LessThanOrEqualTo(300));
        string watch = Text("arena-watch.sh");
        foreach (string check in new[] { "/healthz", "/readyz", "df --output=pcent", "/metricz", "database_mb", "storage_full",
                     "job_failures", "MAX_BACKUP_HOURS", "NTPSynchronized", "openssl s_client" })
            Assert.That(watch, Does.Contain(check), "the watch checks " + check);
        Assert.That(watch, Does.Contain("${Server__MetricsPort:-" + Env()["Server__MetricsPort"] + "}"));
        Assert.That(watch, Does.Contain("http://127.0.0.1:" + AppPort()));
        foreach (string unit in new[] { "cryptforge-arena.service", "cryptforge-arena-backup.service", "cryptforge-arena-watch.service" })
            Assert.That(One(Unit(unit), "Unit.OnFailure"), Is.EqualTo("cryptforge-alarm@%n.service"), unit + " raises the alarm");
        Assert.That(One(Unit("cryptforge-alarm@.service"), "Service.ExecStart"), Is.EqualTo("/opt/cryptforge/bin/arena-alarm.sh %i"));
    }

    [Test]
    public void TheLogHasLimits()
    {
        ILookup<string, string> journal = Unit("journald-cryptforge.conf");
        Assert.That(One(journal, "Journal.SystemMaxUse"), Does.Match(@"^\d+[MG]$"));
        Assert.That(One(journal, "Journal.MaxRetentionSec"), Does.Match(@"^\d+day$"));
    }

    [Test]
    public void EveryScriptTheUnitsCallShipsAndEveryAdminCommandExists()
    {
        string deploy = Deploy();
        var called = Directory.GetFiles(deploy, "*.service")
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"/opt/cryptforge/bin/([\w.-]+\.sh)").Select(m => m.Groups[1].Value))
            .Distinct().ToList();
        Assert.That(called, Is.Not.Empty);
        foreach (string script in called)
            Assert.That(File.Exists(Path.Combine(deploy, script)), script + " is in Server/deploy (publish.sh ships every .sh)");

        foreach (string file in Directory.GetFiles(deploy, "*.sh"))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"admin (\w[\w-]*)"))
                Assert.That(Admin.Usage, Does.Match(@"(^admin |\| )" + m.Groups[1].Value + @"\b"), $"{Path.GetFileName(file)}: admin {m.Groups[1].Value}");
    }

    [Test]
    public void EveryFileIsLinuxsAndEveryScriptStrict()
    {
        string deploy = Deploy();
        foreach (string file in Directory.GetFiles(deploy))
            Assert.That(File.ReadAllText(file), Does.Not.Contain("\r"), Path.GetFileName(file) + ": LF line endings");
        string? bash = new[] { "/bin/bash", "/usr/bin/bash", @"C:\Program Files\Git\bin\bash.exe" }.FirstOrDefault(File.Exists);
        foreach (string file in Directory.GetFiles(deploy, "*.sh"))
        {
            string text = File.ReadAllText(file);
            Assert.That(text, Does.StartWith("#!/usr/bin/env bash\n"), Path.GetFileName(file));
            Assert.That(text, Does.Contain("\nset -euo pipefail\n"), Path.GetFileName(file));
            if (bash == null)
                continue;
            using var check = Process.Start(new ProcessStartInfo(bash, $"-n \"{file.Replace('\\', '/')}\"") { RedirectStandardError = true, UseShellExecute = false })!;
            string errors = check.StandardError.ReadToEnd();
            check.WaitForExit();
            Assert.That(check.ExitCode, Is.Zero, $"{Path.GetFileName(file)}: {errors}");
        }
    }

    [Test]
    public void TheReadmeNamesEveryFileAndSQLitesLinuxLibraryShips()
    {
        string readme = Text("README.md");
        foreach (string file in Directory.GetFiles(Deploy()).Select(f => Path.GetFileName(f)).Where(f => f != "README.md"))
            Assert.That(readme, Does.Contain(file), "Server/deploy/README.md names " + file);
        Assert.That(File.Exists(Path.Combine(TestContext.CurrentContext.TestDirectory, "runtimes", "linux-x64", "native", "libe_sqlite3.so")),
            "the SQLite package carries its linux-x64 library, so a portable publish runs on the machine");
    }
}
