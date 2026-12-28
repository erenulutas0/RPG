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
              if grep -q later "$file"; then echo "failed: the backup is not one this server understands: its schema is 14, newer than this server's 13; run the newer server or restore a backup"; exit 1; fi
              if [ -z "$create" ] && [ ! -f "$db" ]; then echo "failed: no database"; exit 1; fi
              if [ -f "$db" ]; then cp "$db" "$db.before-restore"; fi
              rm -f "$db"; cp "$file" "$db"
              if grep -q halfway "$file"; then echo "failed: the disk is full"; exit 1; fi
              echo "restored: schema 12, 3 players"
              if [ -f "$db.before-restore" ]; then echo "the replaced database is kept as $db.before-restore; it holds players' data"; fi
            fi
            """);
        Stub("systemctl", """
            word=$1; shift
            state() { case $1 in *.timer) echo "$UP.timers";; *) echo "$UP";; esac; }
            if [ "$word" = is-active ]; then [ -f "$(state "${*: -1}")" ]; exit; fi
            echo "systemctl $word $*" >> "$LOG"
            for unit in "$@"; do
              case "$word $unit" in
                *" --"*) ;;
                "enable cryptforge-arena") [ -n "${DEAD:-}" ] || touch "$UP";;
                enable*|start*) touch "$(state "$unit")";;
                stop*) rm -f "$(state "$unit")";;
              esac
            done
            """);
        Stub("curl", """
            echo "${*: -1}" >> "$LOG.asked"
            case "$*" in *healthz*|*readyz*) { [ -f "$UP" ] || [ -n "${SQUATTER:-}" ]; } && echo '{"status":"ok"}';; esac
            """);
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
        Assert.That(said, Does.Contain("what ran before is started again on its own database: cryptforge-arena"));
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

    // The daily backup's names and those arena-update.sh gives the copies before an update: by the time in the name, not by the file's own, which a copy
    // loses. The commit in such a name may end in four digits; they are no year (found by a reader: an older copy was taken for the newest).
    [Test]
    public void TheNewestIsTheOneWithTheNewestDayInItsName()
    {
        Backup("arena-2026-12-27.db", "the day's");
        Backup("before-arena-1f2e3d4c-20261228T101500Z.db", "the newest");
        Backup("before-arena-a1b25678-20261220T101500Z.db", "a week old, commit 5678");
        Backup("before-arena-abcd1234-20261228T010000Z.db", "before this morning's");
        Backup("arena-2026-12-28.db", "this morning's");
        File.SetLastWriteTimeUtc(Path.Combine(Backups, "arena-2026-12-27.db"), DateTime.UtcNow.AddDays(1));
        (int exit, string said) = Back();
        Assert.That(exit, Is.Zero, said);
        Assert.That(File.ReadAllText(Path.Combine(Root, "var", "lib", "cryptforge", "arena.db")), Is.EqualTo("the newest"), said);
    }

    [Test]
    public void ACopyBeforeAnUpdateAtNightIsOlderThanTheMorningsBackup()
    {
        Backup("before-arena-abcd1234-20261228T010000Z.db", "the night's");
        Backup("arena-2026-12-28.db", "this morning's");
        Backup("some other.db", "without a date");
        (int exit, string said) = Back();
        Assert.That(exit, Is.Zero, said);
        Assert.That(File.ReadAllText(Path.Combine(Root, "var", "lib", "cryptforge", "arena.db")), Is.EqualTo("this morning's"), said);
    }

    // The living machine keeps its database and its port where its own settings say, and the service reads those.
    [Test]
    public void TheDatabaseIsPutWhereTheKeptSettingsSay()
    {
        string etc = Path.Combine(Root, "etc", "cryptforge"), units = Path.Combine(Root, "etc", "systemd", "system");
        Directory.CreateDirectory(etc);
        Directory.CreateDirectory(units);
        Directory.CreateDirectory(Path.Combine(Root, "srv", "arena"));
        File.WriteAllText(Path.Combine(etc, "arena.env"), "ASPNETCORE_URLS=http://127.0.0.1:5999\nServer__Database=\"/srv/arena/players.db\"\n");
        File.WriteAllText(Path.Combine(units, "cryptforge-arena.service"), "changed by hand\n");
        File.WriteAllText(Path.Combine(Root, "srv", "arena", "players.db"), "today, spoilt");
        Backup("arena-2026-12-27.db", "yesterday");
        (int exit, string said) = Back();
        Assert.That(exit, Is.Zero, said);
        Assert.That(File.ReadAllText(Path.Combine(Root, "srv", "arena", "players.db")), Is.EqualTo("yesterday"));
        Assert.That(File.Exists(Path.Combine(Root, "var", "lib", "cryptforge", "arena.db")), Is.False, "no second database nobody reads");
        Assert.That(File.ReadAllLines(Path.Combine(_folder, "log.asked")), Is.All.Contains("127.0.0.1:5999"));
        Assert.That(File.ReadAllText(Path.Combine(units, "cryptforge-arena.service")), Is.EqualTo("changed by hand\n"));
        Assert.That(said, Does.Contain("left as it is, though the release has another").And.Contain("cryptforge-arena.service"));
    }

    [Test]
    public void AReleaseTooOldForTheNewestBackupIsSaidAndNoOlderBackupTaken()
    {
        string data = Path.Combine(Root, "var", "lib", "cryptforge");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "arena.db"), "today");
        File.WriteAllText(Path.Combine(_folder, "up"), "");
        Backup("arena-2026-12-26.db", "the day before");
        Backup("arena-2026-12-27.db", "a later schema");
        (int exit, string said) = Back();
        Assert.That(exit, Is.EqualTo(1), said);
        Assert.That(said, Does.Contain("is older than the newest backup"));
        Assert.That(File.ReadAllText(Path.Combine(data, "arena.db")), Is.EqualTo("today"));
        Assert.That(File.Exists(Path.Combine(_folder, "up")), "started again: " + said);
        Assert.That(Directory.GetFiles(data), Has.Length.EqualTo(1), "nothing left behind");
    }

    // A trial of --here on the service's own port would answer for a service that never came up.
    [Test]
    public void WhatAnswersMustBeTheService()
    {
        Backup("arena-2026-12-27.db", "yesterday");
        (int exit, string said) = Back("export SQUATTER=yes;");
        Assert.That((exit, Directory.Exists(Root)), Is.EqualTo((1, false)), said);
        Assert.That(said, Does.Contain("something that is not cryptforge-arena answers"));
        File.WriteAllText(Path.Combine(_folder, "up"), "");
        (exit, said) = Back("export SQUATTER=yes;");
        Assert.That(exit, Is.EqualTo(1), said);
        Assert.That(said, Does.Contain("the service is stopped and something still answers"));
        Assert.That(Log, Does.Not.Contain("restore"));
        Assert.That(File.Exists(Path.Combine(_folder, "up")), "started again: " + said);
    }

    [Test]
    public void AReleaseThatDoesNotStartSaysTheWayBack()
    {
        string data = Path.Combine(Root, "var", "lib", "cryptforge");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(Path.Combine(Root, "opt", "cryptforge", "current"));
        File.WriteAllText(Path.Combine(data, "arena.db"), "today");
        File.WriteAllText(Path.Combine(_folder, "up"), "");
        Backup("arena-2026-12-27.db", "yesterday");
        (int exit, string said) = Back("export DEAD=yes ARENA_WAIT=1;");
        Assert.That(exit, Is.EqualTo(1), said);
        Assert.That(said, Does.Contain("The way back to what ran before:").And.Contain("does not answer /readyz"));
        Assert.That(said, Does.Match("admin restore .*arena\\.db\\.before-restore --db "));
        Assert.That(File.ReadAllText(Path.Combine(data, "arena.db.before-restore")), Is.EqualTo("today"));
    }

    // The restore stops after the backup has taken the database's place: the old server is not started on it.
    [Test]
    public void NothingIsStartedOnADatabaseHalfPutBack()
    {
        string data = Path.Combine(Root, "var", "lib", "cryptforge");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(data, "arena.db"), "today");
        File.WriteAllText(Path.Combine(_folder, "up"), "");
        Backup("arena-2026-12-27.db", "halfway, and another length");
        (int exit, string said) = Back();
        Assert.That(exit, Is.EqualTo(1), said);
        Assert.That(File.Exists(Path.Combine(_folder, "up")), Is.False, said);
        Assert.That(said, Does.Contain("is no longer the database the server ran on"));
        Assert.That(File.ReadAllText(Path.Combine(data, "arena.db.before-restore")), Is.EqualTo("today"), "and the old one is still there");
    }

    // The server lay still already, its watch and its daily backup did not: they run again after a failure, or nobody hears of it.
    [Test]
    public void TheWatchAndTheDailyBackupAreNotLeftOff()
    {
        File.WriteAllText(Path.Combine(_folder, "up.timers"), "");
        Backup("arena-2026-12-27.db", "torn");
        (int exit, string said) = Back();
        Assert.That(exit, Is.EqualTo(1), said);
        Assert.That(Log, Does.Contain("systemctl stop cryptforge-arena-watch.timer"));
        Assert.That((File.Exists(Path.Combine(_folder, "up.timers")), File.Exists(Path.Combine(_folder, "up"))), Is.EqualTo((true, false)), said);
    }

    [Test]
    public void TooLittleRoomIsSaidBeforeAnythingIsTouched()
    {
        Stub("df", "echo 'Filesystem 1024-blocks Used Available Capacity Mounted on'; echo '/dev/sda1 100000 90000 2000 98% /'");
        Backup("arena-2026-12-27.db", "yesterday");
        (int exit, string said) = Back();
        Assert.That((exit, Directory.Exists(Root)), Is.EqualTo((1, false)), said);
        Assert.That(said, Does.Contain("room on the disk: 64 MB").And.Contain("and 1 are free"));
    }

    // The service's user cannot read root's home, nor /tmp under PrivateTmp: a release given unpacked is brought to where the units look.
    [Test]
    public void AReleaseGivenUnpackedIsBroughtToItsPlace()
    {
        Backup("arena-2026-12-27.db", "yesterday");
        (int exit, string said) = Back();
        Assert.That(exit, Is.Zero, said);
        Assert.That(File.Exists(Path.Combine(Root, "opt", "cryptforge", "releases", "arena-abc12345", "Cryptforge.Server.Host.dll")), said);
    }
}
