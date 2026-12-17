using System.Globalization;
using Cryptforge.Arena;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;

namespace Cryptforge.Server.Host;

// The operator's commands (docs/73 task 13), run against the database without starting the server:
//   dotnet run --project Server/src/Host -- admin <command> [arguments] [--db <path>]
// The runbook in Server/README.md shows each one.
public static class Admin
{
    public const string Usage =
        "admin backup <file> | restore <file> [--create] | retention | replay <fightId> | delete-player <playerId> | abuse-report [days] | season | stats";

    public static int Run(string[] args, TextWriter output, string databasePath, TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;
        if (args.Length == 0)
        {
            output.WriteLine(Usage);
            return 2;
        }
        // Every command but restore works on a database that exists: a mistyped path must not make an empty one and
        // report success (task 17).
        if (args[0] != "restore" && !File.Exists(databasePath))
        {
            output.WriteLine("failed: no database at " + databasePath);
            return 1;
        }
        try
        {
            switch (args[0])
            {
                case "backup" when args.Length == 2:
                    return Backup(databasePath, args[1], output);
                case "restore" when args.Length == 2:
                    return Restore(args[1], databasePath, output, create: false);
                case "restore" when args.Length == 3 && args[2] == "--create":
                    return Restore(args[1], databasePath, output, create: true);
                case "retention":
                {
                    Retention.Result result = new Retention(SqliteStore.OpenAndMigrate(databasePath), clock).Run();
                    output.WriteLine($"retention: {result.Fights} fights and {result.Accounts} accounts removed");
                    return 0;
                }
                case "replay" when args.Length == 2:
                    return Replay(SqliteStore.OpenAndMigrate(databasePath), args[1], output);
                case "delete-player" when args.Length == 2:
                {
                    bool deleted = SqliteStore.OpenAndMigrate(databasePath).Write(s => s.DeletePlayer(args[1]));
                    output.WriteLine(deleted ? "deleted" : "no such player");
                    return deleted ? 0 : 1;
                }
                case "abuse-report":
                {
                    int days = args.Length > 1 ? int.Parse(args[1], NumberStyles.None, CultureInfo.InvariantCulture) : 7;
                    IReadOnlyList<AbuseSignals.Fight> fights =
                        SqliteStore.OpenAndMigrate(databasePath).Read(s => s.PlayerFightsSince(clock.GetUtcNow().AddDays(-days)));
                    IReadOnlyList<AbuseSignals.Signal> report = AbuseSignals.Report(fights);
                    output.WriteLine($"abuse report: {fights.Count} fights over {days} days, {report.Count} signals (leads, not verdicts)");
                    foreach (AbuseSignals.Signal signal in report)
                        output.WriteLine($"{signal.Kind}\t{signal.PlayerA}\t{signal.PlayerB}\t{signal.Count}\t{signal.Detail}");
                    return 0;
                }
                case "season":
                {
                    var leagues = new LeagueService(SqliteStore.OpenAndMigrate(databasePath), clock);
                    int closed = leagues.CloseDue();
                    DateTimeOffset week = Leagues.WeekStart(clock.GetUtcNow());
                    output.WriteLine($"season {Leagues.SeasonOf(week)}, week {Leagues.WeekOfSeason(week)} of {Leagues.WeeksPerSeason} " +
                                     $"(began {Leagues.WeekKey(week)}); {closed} ended week(s) closed now. Seasons open by the calendar.");
                    return 0;
                }
                case "stats":
                {
                    SqliteStore store = SqliteStore.OpenAndMigrate(databasePath);
                    (long players, long fights) = store.Read(s => (s.CountPlayers(), s.CountFights()));
                    output.WriteLine($"schema {store.SchemaVersion}, {players} players, {fights} fights, " +
                                     $"{new FileInfo(databasePath).Length / 1024} KB (plus the -wal file)");
                    return 0;
                }
                default:
                    output.WriteLine(Usage);
                    return 2;
            }
        }
        catch (Exception e) when (e is SqliteException or IOException or InvalidOperationException or FormatException)
        {
            output.WriteLine("failed: " + e.Message);
            return 1;
        }
    }

    // A consistent copy while the server runs (SQLite's online backup), checked before it is called done.
    private static int Backup(string databasePath, string file, TextWriter output)
    {
        SqliteStore.OpenAndMigrate(databasePath);
        string? folder = Path.GetDirectoryName(Path.GetFullPath(file));
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);
        // Written beside the target and moved into place only once it checks good: an older backup there stays until
        // the new one is known good (task 17).
        string partial = file + ".partial";
        if (File.Exists(partial))
            File.Delete(partial);
        Copy(databasePath, partial);
        // One self-contained file (task 35: the soak found the partial copy's -wal and -shm left beside the backup): the
        // copy leaves WAL mode before it is checked, so the check opens no WAL beside it.
        using (var connection = new SqliteConnection($"Data Source={partial};Pooling=False"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode=DELETE;";
            command.ExecuteNonQuery();
        }
        string check = Check(partial);
        if (check != "ok")
        {
            File.Delete(partial);
            output.WriteLine($"failed: the new backup's integrity is {check}; {file} is unchanged");
            return 1;
        }
        File.Move(partial, file, overwrite: true);
        output.WriteLine($"backup: {file}, {new FileInfo(file).Length / 1024} KB, integrity {check}");
        return 0;
    }

    // Puts a backup in place of the database. The server must be stopped. The backup is checked first; the current
    // database is kept beside it as <name>.before-restore. A target with no database is refused unless --create says a
    // new one is meant (task 42e): a mistyped --db must not become a second, silent database.
    private static int Restore(string file, string databasePath, TextWriter output, bool create)
    {
        if (!create && !File.Exists(databasePath))
        {
            output.WriteLine($"failed: no database at {databasePath}; to restore into a new one there, add --create");
            return 1;
        }
        if (!File.Exists(file))
        {
            output.WriteLine("failed: no such backup");
            return 1;
        }
        string check = Check(file);
        if (check != "ok")
        {
            output.WriteLine("failed: the backup's integrity is " + check);
            return 1;
        }
        // Task 25: a backup the server could not start on replaces nothing.
        string? refused = SqliteStore.Understands(file);
        if (refused is not null)
        {
            output.WriteLine("failed: the backup is not one this server understands: " + refused);
            return 1;
        }
        SqliteConnection.ClearAllPools();
        if (File.Exists(databasePath))
        {
            // The replaced database is kept whole: read through SQLite, so rows still in its -wal file (after a crash)
            // come along (task 17). If SQLite cannot read it, its files are kept as they are.
            string kept = databasePath + ".before-restore";
            try
            {
                if (File.Exists(kept))
                    File.Delete(kept);
                Copy(databasePath, kept);
            }
            catch (SqliteException)
            {
                foreach (string side in new[] { "", "-wal", "-shm" })
                {
                    if (File.Exists(databasePath + side))
                        File.Copy(databasePath + side, kept + side, overwrite: true);
                }
            }
            SqliteConnection.ClearAllPools();
        }
        foreach (string side in new[] { "-wal", "-shm" })
        {
            if (File.Exists(databasePath + side))
                File.Delete(databasePath + side);
        }
        string? folder = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);
        File.Copy(file, databasePath, overwrite: true);
        SqliteStore store = SqliteStore.OpenAndMigrate(databasePath);
        output.WriteLine($"restored: schema {store.SchemaVersion}, {store.Read(s => s.CountPlayers())} players");
        return 0;
    }

    // SQLite's online backup of one database into a new file: consistent, and with whatever the -wal file holds.
    private static void Copy(string from, string to)
    {
        using var source = new SqliteConnection($"Data Source={from};Pooling=False");
        using var target = new SqliteConnection($"Data Source={to};Pooling=False");
        source.Open();
        target.Open();
        source.BackupDatabase(target);
    }

    // Re-runs a stored fight from its sides and seed under the current rules and compares the fingerprint.
    private static int Replay(SqliteStore store, string fightId, TextWriter output)
    {
        (MatchRecord? match, IReadOnlyList<FightSideRecord> sides) = store.Read(s => (s.FindMatch(fightId), s.FightSides(fightId)));
        if (match is null || sides.Count != 2)
        {
            output.WriteLine("no such fight");
            return 1;
        }
        // Re-run under the table the match was fought under (task 23d), whichever this server runs now.
        ArenaRules? rules = ServerRules.ForMatch(match.RulesVersion, match.RulesHash);
        if (rules is null)
        {
            output.WriteLine($"fight {fightId} was fought under rules {match.RulesVersion} ({match.RulesHash}), which this build does not " +
                             "hold: its stored log is the record, a re-run cannot match");
            return 1;
        }
        ArenaBuild? a = RankedBuilds.Check(RankedBuilds.FromJson(sides[0].BuildJson), rules).build;
        ArenaBuild? b = RankedBuilds.Check(RankedBuilds.FromJson(sides[1].BuildJson), rules).build;
        if (a is null || b is null)
        {
            output.WriteLine("a stored side is not a valid build under the current rules");
            return 1;
        }
        DuelMatch rerun = DuelCore.BestOfThree(ArenaResolver.Resolve(a, rules), ArenaResolver.Resolve(b, rules), match.Seed);
        bool same = CoreIdentity.Hex(rerun.Fingerprint) == match.Fingerprint;
        output.WriteLine($"fight {fightId}: seed {match.Seed}, rounds {match.AttackerRounds}-{match.DefenderRounds}, stored {match.Fingerprint}, " +
                         $"re-run {CoreIdentity.Hex(rerun.Fingerprint)}: {(same ? "same" : "DIFFERENT")}");
        return same ? 0 : 1;
    }

    private static string Check(string file)
    {
        using var connection = new SqliteConnection($"Data Source={file};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA integrity_check;";
        return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture) ?? "unknown";
    }
}
