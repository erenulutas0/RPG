using System.Globalization;
using System.Text;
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
        "admin backup <file> | restore <file> [--create] [--delete-again] | retention | replay <fightId> | find-player <name or part of it> | " +
        "show-player <playerId> | delete-player <playerId> | abuse-report [days] | season | stats";

    private const int MostFound = 20;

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
                case "restore" when args.Length >= 2 && args.Skip(2).All(a => a is "--create" or "--delete-again"):
                    return Restore(args[1], databasePath, output, args.Contains("--create"), args.Contains("--delete-again"));
                case "retention" when args.Length == 1:
                {
                    Retention.Result result = new Retention(Open(databasePath), clock).Run();
                    output.WriteLine($"retention: {result.Fights} fights and {result.Accounts} accounts removed");
                    return 0;
                }
                case "replay" when args.Length == 2:
                    return Replay(Open(databasePath), args[1], output);
                // An option in the name's place is a mistyped command, and a blank name would list everyone.
                case "find-player" when args.Length == 2 && !args[1].StartsWith("--", StringComparison.Ordinal) &&
                                        DisplayNames.Folded(args[1]).Trim().Length > 0:
                    return FindPlayer(OpenToRead(databasePath), args[1].Trim(), output);
                case "show-player" when args.Length == 2 && !args[1].StartsWith("--", StringComparison.Ordinal):
                    return ShowPlayer(OpenToRead(databasePath), args[1], output);
                case "delete-player" when args.Length == 2:
                {
                    bool deleted = Open(databasePath).Write(s => s.DeletePlayer(args[1]));
                    output.WriteLine(deleted ? "deleted" : "no such player");
                    return deleted ? 0 : 1;
                }
                case "abuse-report" when args.Length <= 2:
                {
                    int days = args.Length > 1 ? int.Parse(args[1], NumberStyles.None, CultureInfo.InvariantCulture) : 7;
                    IReadOnlyList<AbuseSignals.Fight> fights =
                        Open(databasePath).Read(s => s.PlayerFightsSince(clock.GetUtcNow().AddDays(-days)));
                    IReadOnlyList<AbuseSignals.Signal> report = AbuseSignals.Report(fights);
                    output.WriteLine($"abuse report: {fights.Count} fights over {days} days, {report.Count} signals (leads, not verdicts)");
                    foreach (AbuseSignals.Signal signal in report)
                        output.WriteLine($"{signal.Kind}\t{signal.PlayerA}\t{signal.PlayerB}\t{signal.Count}\t{signal.Detail}");
                    return 0;
                }
                case "season" when args.Length == 1:
                {
                    var leagues = new LeagueService(Open(databasePath), clock);
                    int closed = leagues.CloseDue();
                    DateTimeOffset week = Leagues.WeekStart(clock.GetUtcNow());
                    output.WriteLine($"season {Leagues.SeasonOf(week)}, week {Leagues.WeekOfSeason(week)} of {Leagues.WeeksPerSeason} " +
                                     $"(began {Leagues.WeekKey(week)}); {closed} ended week(s) closed now. Seasons open by the calendar.");
                    return 0;
                }
                case "stats" when args.Length == 1:
                {
                    SqliteStore store = Open(databasePath);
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
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException
                                   or StoreStartException)
        {
            output.WriteLine("failed: " + e.Message);
            return 1;
        }
    }

    // The support path (PRIVACY.md section 3; README, "A player asks for deletion and cannot sign in").
    private static int FindPlayer(SqliteStore store, string part, TextWriter output)
    {
        IReadOnlyList<PlayerFacts> found = store.Read(s => s.FindPlayersByName(part, MostFound + 1));
        if (found.Count == 0)
        {
            output.WriteLine("no such player");
            return 1;
        }
        output.WriteLine("player id\tname\tcreated\tlast sign-in\tPlay Games\tsaves\tfights (times are UTC)");
        foreach (PlayerFacts p in found.Take(MostFound))
            output.WriteLine($"{Printable(p.PlayerId)}\t{Printable(p.DisplayName)}\t{Minute(p.CreatedAt)}\t{Minute(p.LastSignIn)}\t" +
                             $"{(p.PlayGamesLinked ? "yes" : "no")}\t{p.Saves}\t{p.Fights}");
        if (found.Count > MostFound)
            output.WriteLine($"there are more than {MostFound}: give more of the name");
        return 0;
    }

    private static int ShowPlayer(SqliteStore store, string playerId, TextWriter output)
    {
        if (store.Read(s => s.FactsOf(playerId)) is not { } p)
        {
            output.WriteLine("no such player");
            return 1;
        }
        output.WriteLine("player             " + Printable(p.PlayerId));
        output.WriteLine("name               " + Printable(p.DisplayName));
        output.WriteLine("created            " + Minute(p.CreatedAt));
        output.WriteLine("last sign-in       " + Minute(p.LastSignIn));
        output.WriteLine("Play Games linked  " + (p.PlayGamesLinked ? "yes" : "no"));
        output.WriteLine($"saves              {p.Saves}, the last uploaded {Minute(p.LastUpload)}");
        output.WriteLine($"fights             {p.Fights}, the last it began {Minute(p.LastFightBegun)}");
        output.WriteLine("times are UTC");
        return 0;
    }

    private static string Minute(DateTimeOffset? time) =>
        time is { } t ? t.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "never";

    // Stored text for the terminal: what could begin a line, move the cursor, turn the text around or not be seen is
    // written as its code.
    private static string Printable(string text)
    {
        var printable = new StringBuilder();
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator or UnicodeCategory.PrivateUse or UnicodeCategory.OtherNotAssigned)
                printable.Append("\\u{").Append(rune.Value.ToString("X", CultureInfo.InvariantCulture)).Append('}');
            else
                printable.Append(rune.ToString());
        }
        return printable.ToString();
    }

    // A consistent copy while the server runs (SQLite's online backup), checked before it is called done.
    private static int Backup(string databasePath, string file, TextWriter output)
    {
        if (SameFile(file, databasePath))
        {
            output.WriteLine($"failed: {file} is the database itself");
            return 1;
        }
        // As it is, at whatever schema (never migrated here: CheckSchema says why).
        string? refused = SqliteStore.Understands(databasePath);
        if (refused is not null)
        {
            output.WriteLine("failed: " + refused);
            return 1;
        }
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

    // Puts a backup in place of the database, with the server stopped. The backup is checked first; the current database is
    // kept beside it as <name>.before-restore, or -2, -3 and so on when that is taken: no kept copy is ever replaced, since
    // it may be the only one of the original. A target with no database is refused unless --create says a new one is meant
    // (task 42e): a mistyped --db must not become a second, silent database.
    private static int Restore(string file, string databasePath, TextWriter output, bool create, bool deleteAgain)
    {
        bool replaces = File.Exists(databasePath);
        if (!create && !replaces)
        {
            output.WriteLine($"failed: no database at {databasePath}; to restore into a new one there, add --create");
            return 1;
        }
        if (!File.Exists(file))
        {
            output.WriteLine("failed: no such backup");
            return 1;
        }
        if (SameFile(file, databasePath))
        {
            output.WriteLine($"failed: {file} is the database itself");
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
        string? kept = null;
        if (replaces)
        {
            if (InUse(databasePath))
            {
                output.WriteLine($"failed: {databasePath} is open in another process; stop the server first");
                return 1;
            }
            // The replaced database is kept whole: read through SQLite, so rows still in its -wal file (after a crash)
            // come along (task 17). If SQLite cannot read it, its files are kept as they are.
            kept = databasePath + ".before-restore";
            for (int n = 2; File.Exists(kept); n++)
                kept = databasePath + ".before-restore-" + n.ToString(CultureInfo.InvariantCulture);
            try
            {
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
        string? folder = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);
        // The whole new file first, then the old one's WAL goes and the new one moves into place: a restore cut off in the
        // middle never leaves half a database under the server's name.
        string partial = databasePath + ".restoring";
        if (File.Exists(partial))
            File.Delete(partial);
        Copy(file, partial);
        foreach (string side in new[] { "-wal", "-shm" })
        {
            if (File.Exists(databasePath + side))
                File.Delete(databasePath + side);
        }
        File.Move(partial, databasePath, overwrite: true);
        SqliteStore store = SqliteStore.OpenAndMigrate(databasePath);
        output.WriteLine($"restored: schema {store.SchemaVersion}, {store.Read(s => s.CountPlayers())} players");
        if (kept is not null)
        {
            output.WriteLine($"the replaced database is kept as {kept}; it holds players' data, delete it once this one is known good");
            DeletedSince(store, databasePath, kept, output, deleteAgain);
        }
        return 0;
    }

    // The accounts a backup brings back that the database it replaced no longer had: players who deleted theirs since, and
    // whom the backup must not bring back - or players that database had lost, who may be the reason for the restore. Only
    // the operator knows which, so they are deleted again only on --delete-again.
    private static void DeletedSince(SqliteStore restored, string databasePath, string kept, TextWriter output, bool deleteAgain)
    {
        var gone = new List<string>();
        try
        {
            HashSet<string> had = PlayerIds(kept);
            gone.AddRange(PlayerIds(databasePath).Where(id => !had.Contains(id)).Order(StringComparer.Ordinal));
        }
        catch (SqliteException)
        {
            output.WriteLine("the replaced database cannot be read: accounts deleted since the backup cannot be told apart and are back");
            return;
        }
        if (gone.Count == 0)
            return;
        if (deleteAgain)
        {
            foreach (string id in gone)
                restored.Write(s => s.DeletePlayer(id));
            output.WriteLine($"{gone.Count} account(s) not in the replaced database deleted again");
            return;
        }
        output.WriteLine($"{gone.Count} account(s) of the backup were not in the replaced database. If that database was whole, their players deleted them " +
                         "since the backup: restore again with --delete-again");
    }

    private static HashSet<string> PlayerIds(string database)
    {
        using var connection = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT player_id FROM players;";
        using SqliteDataReader reader = command.ExecuteReader();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        while (reader.Read())
            ids.Add(reader.GetString(0));
        return ids;
    }

    // Whether another process has the database open: under WAL every connection holds a shared lock on the file for as long
    // as it lives, and an exclusive one cannot be had beside it. Changes nothing. A file SQLite cannot read is not in use.
    private static bool InUse(string databasePath)
    {
        using var connection = new SqliteConnection($"Data Source={databasePath};Pooling=False;Default Timeout=1");
        try
        {
            connection.Open();
            // One command each: the driver swallows an error in a statement that follows one with a row (the pragma's).
            foreach (string sql in new[] { "PRAGMA locking_mode=EXCLUSIVE;", "SELECT COUNT(*) FROM sqlite_master;" })
            {
                using SqliteCommand command = connection.CreateCommand();
                command.CommandText = sql;
                command.ExecuteScalar();
            }
            return false;
        }
        catch (SqliteException e)
        {
            return e.SqliteErrorCode is 5 or 6;
        }
    }

    private static bool SameFile(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b),
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    private static SqliteStore Open(string databasePath)
    {
        CheckSchema(databasePath);
        return new SqliteStore(databasePath);
    }

    private static SqliteStore OpenToRead(string databasePath)
    {
        CheckSchema(databasePath);
        return SqliteStore.OpenReadOnly(databasePath);
    }

    // An admin command works on a database at this build's own schema. An older one is not migrated here - the running
    // server may be the older build, and the runbook's backup before an update must be one it can go back to.
    private static void CheckSchema(string databasePath)
    {
        string? refused = SqliteStore.Understands(databasePath, whole: false);
        if (refused is not null)
            throw new DatabaseNotUnderstoodException(refused);
        int version = SqliteStore.VersionOf(databasePath);
        if (version < Migrations.Latest)
        {
            throw new DatabaseNotUnderstoodException($"the database is at schema {version}, this build's is {Migrations.Latest}: run the command with the " +
                                                     "build the server runs, or start this build's server once (it migrates)");
        }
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
