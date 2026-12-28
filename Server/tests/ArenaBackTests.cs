using System.Diagnostics;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Server/deploy/arena-back.sh (docs/265): from nothing to a running server with yesterday's players. Its own words, run in bash in a folder that
// stands for the machine's root, with a made-up dotnet, systemctl and the rest: what it does, in which order, and what it leaves alone.
// The real thing - a release built, a database put back, the server answering - is the run with --here that docs/265 times.
public sealed class ArenaBackTests
{
    private string _folder = "";
    private string _bash = "";

    private string Root => Path.Combine(_folder, "root");
    private string Backups => Path.Combine(_folder, "backups");
    private string Log => File.Exists(Path.Combine(_folder, "log")) ? File.ReadAllText(Path.Combine(_folder, "log")) : "";

    [SetUp]
    public void AMachine()
    {
        string? bash = new[] { "/bin/bash", "/usr/bin/bash", @"C:\Program Files\Git\bin\bash.exe" }.FirstOrDefault(File.Exists);
        if (bash is null)
            Assert.Ignore("no bash here");
        _bash = bash!;
        _folder = Directory.CreateTempSubdirectory("arena-back").FullName;
        Directory.CreateDirectory(Path.Combine(_folder, "stubs"));
        Directory.CreateDirectory(Backups);
        // A release as publish.sh packs it, with a server that is only a name.
        string release = Path.Combine(_folder, "arena-abc12345");
        Directory.CreateDirectory(Path.Combine(release, "machine"));
        File.WriteAllText(Path.Combine(release, "Cryptforge.Server.Host.dll"), "");
        File.WriteAllText(Path.Combine(release, "COMMIT"), "abc12345\n");
        foreach (string file in Directory.GetFiles(DeployFilesTests.Deploy()))
        {
            string name = Path.GetFileName(file);
            if (name.EndsWith(".sh", StringComparison.Ordinal))
                File.Copy(file, Path.Combine(release, name));
            else if (name is not "README.md" and not ".gitattributes")
                File.Copy(file, Path.Combine(release, "machine", name));
        }

        Stub("dotnet", """
            case "$1" in
              --list-runtimes) [ -n "${NO_RUNTIME:-}" ] || echo 'Microsoft.AspNetCore.App 10.0.1 [/usr/share/dotnet]'; exit 0;;
              --list-sdks) exit 0;;
            esac
            shift
            if [ "$1 $2" = "admin restore" ]; then
              file=$3; create=; shift 3
              while [ $# -gt 0 ]; do case $1 in --create) create=create; shift;; --db) db=$2; shift 2;; *) shift;; esac; done
              echo "restore $(cat "$file") ${create:-over}" >> "$LOG"
              if grep -q torn "$file"; then echo "failed: the backup's integrity is not ok"; exit 1; fi
              if [ -z "$create" ] && [ ! -f "$db" ]; then echo "failed: no database"; exit 1; fi
              cp "$file" "$db"; echo "restored: schema 12, 3 players"
            fi
            """);
        Stub("systemctl", """
            echo "systemctl $*" >> "$LOG"
            case "$1" in is-active) [ -f "$UP" ];; enable|start) touch "$UP";; stop) case "$*" in *"cryptforge-arena") rm -f "$UP";; esac;; esac
            """);
        Stub("curl", "case \"$*\" in *healthz*|*readyz*) [ -f \"$UP\" ] && echo '{\"status\":\"ok\"}';; esac");
        Stub("sudo", "[ \"$1\" = -u ] && shift 2; exec env \"$@\"");
        Stub("id", "[ \"$1\" = -u ] && { echo 0; exit; }; exit 1");
        Stub("useradd", "echo \"useradd ${*: -1}\" >> \"$LOG\"");
        Stub("chown", "exit 0");
        Stub("journalctl", "exit 0");
        // install without the owners and modes, which only a real root (and no Windows folder) can give.
        Stub("install", """
            args=(); while [ $# -gt 0 ]; do case $1 in -o|-g|-m) shift 2;; *) args+=("$1"); shift;; esac; done
            exec /usr/bin/install "${args[@]}"
            """);
    }

    [TearDown]
    public void Gone()
    {
        if (_folder.Length > 0)
            Directory.Delete(_folder, true);
    }

    private void Stub(string name, string body)
    {
        string file = Path.Combine(_folder, "stubs", name);
        File.WriteAllText(file, ("#!/usr/bin/env bash\n" + body + "\n").ReplaceLineEndings("\n"));
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private void Backup(string name, string holds) => File.WriteAllText(Path.Combine(Backups, name), holds);

    private (int exit, string said) Back(string more = "")
    {
        static string U(string path) => path.Replace('\\', '/');
        var run = new ProcessStartInfo(_bash) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        run.ArgumentList.Add("-c");
        run.ArgumentList.Add($"cd '{U(_folder)}'; export PATH=\"$PWD/stubs:$PATH\" LOG=\"$PWD/log\" UP=\"$PWD/up\" ARENA_ROOT=\"$PWD/root\"; {more} " +
                             $"bash '{U(Path.Combine(DeployFilesTests.Deploy(), "arena-back.sh"))}' arena-abc12345 backups 2>&1");
        using Process process = Process.Start(run)!;
        string said = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, said);
    }

    [Test]
    public void FromNothingTheNewestBackupThatIsWholeIsPutBackAndTheServerStarted()
    {
        Backup("arena-2026-12-26.db", "the day before");
        Backup("arena-2026-12-27.db", "yesterday");
        Backup("arena-2026-12-28.db", "torn");
        (int exit, string said) = Back();
        Assert.That(exit, Is.Zero, said);
        string database = Path.Combine(Root, "var", "lib", "cryptforge", "arena.db");
        Assert.That(File.ReadAllText(database), Is.EqualTo("yesterday"), said);
        Assert.That(said, Does.Contain("not this one: arena-2026-12-28.db"));
        Assert.That(Directory.GetFiles(Path.GetDirectoryName(database)!), Has.Length.EqualTo(1), "no copy of a backup is left in the data");
        foreach (string file in new[] { "etc/cryptforge/arena.env", "opt/cryptforge/bin/arena-backup.sh", "opt/cryptforge/bin/arena-watch.sh", "opt/cryptforge/bin/arena-alarm.sh",
                                        "etc/systemd/system/cryptforge-arena.service", "etc/systemd/system/cryptforge-arena-backup.timer", "etc/systemd/system/cryptforge-alarm@.service",
                                        "etc/systemd/journald.conf.d/cryptforge.conf" })
            Assert.That(File.Exists(Path.Combine(Root, file)), file);
        string log = Log;
        Assert.That(log, Does.Contain("useradd cryptforge"));
        Assert.That(log.IndexOf("systemctl stop", StringComparison.Ordinal), Is.LessThan(log.IndexOf("restore", StringComparison.Ordinal)), log);
        Assert.That(log.IndexOf("restore yesterday create", StringComparison.Ordinal), Is.GreaterThan(0).And.LessThan(log.IndexOf("systemctl enable", StringComparison.Ordinal)), log);
    }

    [Test]
    public void ARunningServersSettingsStayAndItsDatabaseIsReplaced()
    {
        string data = Path.Combine(Root, "var", "lib", "cryptforge"), etc = Path.Combine(Root, "etc", "cryptforge");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(etc);
        File.WriteAllText(Path.Combine(data, "arena.db"), "today, spoilt");
        File.WriteAllText(Path.Combine(etc, "arena.env"), "Server__Mine=1\n");
        File.WriteAllText(Path.Combine(_folder, "up"), "");
        Backup("arena-2026-12-27.db", "yesterday");
        (int exit, string said) = Back();
        Assert.That(exit, Is.Zero, said);
        Assert.That(File.ReadAllText(Path.Combine(data, "arena.db")), Is.EqualTo("yesterday"));
        Assert.That(File.ReadAllText(Path.Combine(etc, "arena.env")), Is.EqualTo("Server__Mine=1\n"));
        Assert.That(Log, Does.Contain("restore yesterday over"), "restore keeps the old one beside it only when it is told that there is one");
    }

    [Test]
    public void NoWholeBackupLeavesTheServerThatRanRunning()
    {
        string data = Path.Combine(Root, "var", "lib", "cryptforge");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "arena.db"), "today");
        File.WriteAllText(Path.Combine(_folder, "up"), "");
        Backup("arena-2026-12-26.db", "torn");
        Backup("arena-2026-12-27.db", "torn");
        (int exit, string said) = Back();
        Assert.That(exit, Is.EqualTo(1), said);
        Assert.That(File.ReadAllText(Path.Combine(data, "arena.db")), Is.EqualTo("today"));
        Assert.That(File.Exists(Path.Combine(_folder, "up")), "started again: " + said);
        Assert.That(said, Does.Contain("the server that ran before is started again"));
    }

    // The disk is full while the backup is copied, say: not one of the script's own words, and the server comes up all the same.
    [Test]
    public void AFaultInTheMiddleLeavesTheServerThatRanRunning()
    {
        File.WriteAllText(Path.Combine(_folder, "up"), "");
        Backup("arena-2026-12-27.db", "yesterday");
        Stub("chown", "exit 1");
        (int exit, string said) = Back();
        Assert.That(exit, Is.Not.Zero, said);
        Assert.That(Log, Does.Contain("systemctl stop"));
        Assert.That(File.Exists(Path.Combine(_folder, "up")), "started again: " + said);
    }

    [Test]
    public void WhatIsMissingIsSaidAtOnceAndNothingIsTouched()
    {
        (int exit, string said) = Back("export NO_RUNTIME=yes; rm -rf backups;");
        Assert.That(exit, Is.EqualTo(1), said);
        Assert.That(said, Does.Contain("ASP.NET Core 10").And.Contain("the backup backups"));
        Assert.That(Directory.Exists(Root), Is.False);
        Assert.That(Log, Is.Empty);
    }

    // The daily backup's names and those of the copies before an update: by the day in the name, not by the file's own time, which a copy loses.
    [Test]
    public void TheNewestIsTheOneWithTheNewestDayInItsName()
    {
        Backup("arena-2026-12-27.db", "the day's");
        Backup("before-1f2e3d4c-20261228T101500.db", "the newest");
        Backup("arena-2026-12-28.db", "this morning's");
        File.SetLastWriteTimeUtc(Path.Combine(Backups, "arena-2026-12-27.db"), DateTime.UtcNow.AddDays(1));
        (int exit, string said) = Back();
        Assert.That(exit, Is.Zero, said);
        Assert.That(File.ReadAllText(Path.Combine(Root, "var", "lib", "cryptforge", "arena.db")), Is.EqualTo("the newest"), said);
    }
}
