using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;

namespace Cryptforge.Server.Host.Storage;

// The SQLite store (docs/73 task 03): WAL, foreign keys on every connection, one transaction per Read or Write, writes
// begun IMMEDIATE so two writers never deadlock on a lock upgrade, and a busy database answered as StoreBusyException
// after the store's patience instead of an error page.
//
// synchronous=NORMAL under WAL: a killed process never loses or tears a committed transaction; a power cut can lose the
// last few commits but never corrupts the file. FULL would add an fsync to every commit (task 14 measures the cost).
public sealed class DatabaseNotUnderstoodException : InvalidOperationException
{
    public DatabaseNotUnderstoodException(string message) : base(message) { }
}

// The disk (or the file's own limit) is full: SQLite's error 13. The host answers storage_full, which a phone does not retry.
public sealed class StoreFullException : Exception
{
    public StoreFullException(Exception inner) : base("The disk is full.", inner) { }
}

public sealed class SqliteStore : IStore
{
    private readonly string _connectionString;
    private readonly TimeSpan _patience;
    // This process's writers queue here, in order, instead of meeting at SQLite's lock: there a waiting writer polls
    // (the driver sleeps between tries), which task 14 measured as a P99 of 0.6-0.7 s at 32 concurrent players.
    // Another process (the admin commands) still meets them at the lock itself.
    private readonly SemaphoreSlim _writeGate = new(1, 1);

    public string Path { get; }

    public SqliteStore(string path, TimeSpan? patience = null) : this(path, patience, readOnly: false)
    {
    }

    // For looking only: any write fails, and the file keeps its journal mode (a backup is not in WAL mode).
    public static SqliteStore OpenReadOnly(string path) => new(path, null, readOnly: true);

    private SqliteStore(string path, TimeSpan? patience, bool readOnly)
    {
        Path = path;
        _patience = patience ?? TimeSpan.FromSeconds(10);
        string? folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = true,
            // Microsoft.Data.Sqlite retries a busy statement itself until this many seconds pass, then throws
            // SQLITE_BUSY; the store's patience is that wait, rounded up to whole seconds.
            DefaultTimeout = Math.Max(1, (int)Math.Ceiling(_patience.TotalSeconds)),
        }.ToString();
        if (readOnly)
            return;
        using SqliteConnection connection = Open();
        Execute(connection, "PRAGMA journal_mode=WAL;");
    }

    // Opens (or creates) the database and runs every migration it lacks. A file it does not understand is refused before
    // anything is written to it (task 21): not SQLite, a schema newer than this server's, or tables that are not what this
    // server's migrations make at the file's version.
    public static SqliteStore OpenAndMigrate(string path, TimeSpan? patience = null)
    {
        string? refused = Understands(path);
        if (refused is not null)
            throw new DatabaseNotUnderstoodException($"The database at {System.IO.Path.GetFileName(path)} is not one this server understands: {refused}");
        var store = new SqliteStore(path, patience);
        store.MigrateTo(Migrations.Latest);
        return store;
    }

    private static readonly byte[] Header = "SQLite format 3\0"u8.ToArray();

    // Why this server must not open the file, or null when it may (a missing or empty file is a new database). Reads only.
    public static string? Understands(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length == 0)
            return null;
        var head = new byte[Header.Length];
        using (FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            if (stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) < head.Length || !head.AsSpan().SequenceEqual(Header))
                return "it is not a SQLite database";
        }
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ToString());
        connection.Open();
        int version = ReadVersion(connection);
        if (version > Migrations.Latest)
            return $"its schema is {version}, newer than this server's {Migrations.Latest}; run the newer server or restore a backup";
        string actual = Describe(connection);
        string expected;
        using (var blank = new SqliteConnection("Data Source=:memory:"))
        {
            blank.Open();
            foreach (Migrations.Migration migration in Migrations.All.Where(m => m.Version <= version))
                Execute(blank, migration.Sql);
            expected = Describe(blank);
        }
        if (actual == expected)
            return null;
        string[] have = actual.Split('\n'), want = expected.Split('\n');
        string? missing = want.Except(have).FirstOrDefault();
        string? extra = have.Except(want).FirstOrDefault();
        return $"at schema {version} its tables are not this server's" + (missing is null ? "" : $" (missing {missing})") +
               (extra is null ? "" : $" (not ours: {extra})");
    }

    // Tables with their columns, and the indexes, one per line in a fixed order: what a version's migrations make.
    private static string Describe(SqliteConnection connection)
    {
        var lines = new List<string>();
        var tables = new List<string>();
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = "SELECT type, name FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' AND type IN ('table', 'index') ORDER BY type, name;";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (reader.GetString(0) == "table")
                    tables.Add(reader.GetString(1));
                else
                    lines.Add("index " + reader.GetString(1));
            }
        }
        foreach (string table in tables)
        {
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT name, type, \"notnull\", pk FROM pragma_table_info($table) ORDER BY cid;";
            command.Parameters.AddWithValue("$table", table);
            using SqliteDataReader reader = command.ExecuteReader();
            var columns = new List<string>();
            while (reader.Read())
                columns.Add($"{reader.GetString(0)} {reader.GetString(1)}{(reader.GetInt64(2) != 0 ? " not null" : "")}{(reader.GetInt64(3) != 0 ? " key" : "")}");
            lines.Add($"table {table} ({string.Join(", ", columns)})");
        }
        lines.Sort(StringComparer.Ordinal);
        return string.Join('\n', lines);
    }

    // Folds the WAL into the database and empties it (task 21): the last thing a graceful stop does, after every request
    // and job has ended. True when the whole log was folded in (no reader held part of it).
    public bool Fold()
    {
        using SqliteConnection connection = Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
        using SqliteDataReader reader = command.ExecuteReader();
        bool folded = reader.Read() && reader.GetInt64(0) == 0;
        reader.Close();
        SqliteConnection.ClearPool(connection);
        return folded;
    }

    public int SchemaVersion
    {
        get
        {
            using SqliteConnection connection = Open();
            return ReadVersion(connection);
        }
    }

    // Runs the migrations above the database's version up to and including target, each in its own transaction.
    public void MigrateTo(int target)
    {
        if (target < 0 || target > Migrations.Latest)
            throw new ArgumentOutOfRangeException(nameof(target));
        using SqliteConnection connection = Open();
        int current = ReadVersion(connection);
        if (current > Migrations.Latest)
            throw new InvalidOperationException($"The database is at schema {current}, newer than this server's {Migrations.Latest}.");
        foreach (Migrations.Migration migration in Migrations.All)
        {
            if (migration.Version <= current || migration.Version > target)
                continue;
            // A migration that rebuilds a table (SQLite cannot drop NOT NULL or change a key in place) runs with foreign
            // keys off, as SQLite's own procedure says - the pragma cannot change inside a transaction - and checks every
            // foreign key before it commits.
            if (migration.RebuildsTables)
                Execute(connection, "PRAGMA foreign_keys=OFF;");
            try
            {
                using SqliteTransaction transaction = connection.BeginTransaction(deferred: false);
                // Asked again under the write lock: another start may have run this migration while this one waited.
                if (ReadVersion(connection, transaction) >= migration.Version)
                    continue;
                Execute(connection, migration.Sql, transaction);
                if (migration.RebuildsTables && HasRows(connection, "PRAGMA foreign_key_check;", transaction))
                    throw new InvalidOperationException($"Migration {migration.Version} broke a foreign key.");
                Execute(connection, $"PRAGMA user_version = {migration.Version.ToString(CultureInfo.InvariantCulture)};", transaction);
                transaction.Commit();
            }
            finally
            {
                if (migration.RebuildsTables)
                    Execute(connection, "PRAGMA foreign_keys=ON;");
            }
        }
    }

    private static bool HasRows(SqliteConnection connection, string sql, SqliteTransaction transaction)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read();
    }

    public T Read<T>(Func<IStoreSession, T> work) => Run(work, write: false);

    public T Write<T>(Func<IStoreSession, T> work)
    {
        if (!_writeGate.Wait(_patience))
            throw new StoreBusyException(new TimeoutException("This process's writers did not get a turn within the patience."));
        try
        {
            return Run(work, write: true);
        }
        finally
        {
            _writeGate.Release();
        }
    }

    // How long the writer's thread stays for the next write once the queue is empty: starting one a write is dear on a busy
    // machine.
    internal TimeSpan WriterStays { get; init; } = TimeSpan.FromSeconds(5);

    // The host's requests wait here, not in Write: a few hundred blocked in Write held every thread of the pool, and while
    // another process kept the lock not even /healthz was answered. They queue, and one thread runs the queue. It is not the
    // pool's: on a machine of one or two cores one blocked thread is most of the pool (README, "Each endpoint on its own",
    // has the measures). It goes before the others: pushed off its core while it holds the lock, it stops every writer. Not
    // on a single core, which it would take from the requests themselves.
    public Task<T> WriteAsync<T>(Func<IStoreSession, T> work, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested)
            return Task.FromCanceled<T>(cancellation);
        var queued = new Queued<T>(work, cancellation);
        _queue.Enqueue(queued);
        _ready.Release();
        if (Interlocked.CompareExchange(ref _draining, 1, 0) == 0)
            new Thread(Drain)
            {
                IsBackground = true, Name = "Store writer",
                Priority = Environment.ProcessorCount > 1 ? ThreadPriority.AboveNormal : ThreadPriority.Normal,
            }.UnsafeStart();
        return queued.Task;
    }

    private void Drain()
    {
        do
        {
            while (_ready.Wait(WriterStays) && _queue.TryDequeue(out IQueued? next))
            {
                TimeSpan left = _patience - next.Waited;
                if (left <= TimeSpan.Zero || !_writeGate.Wait(left))
                {
                    next.Fail(new StoreBusyException(new TimeoutException("This process's writers did not get a turn within the patience.")));
                    continue;
                }
                try
                {
                    next.Run(this);
                }
                finally
                {
                    _writeGate.Release();
                }
            }
            Volatile.Write(ref _draining, 0);
            // One queued between the last look and the line above would wait for the next writer; look once more.
        } while (!_queue.IsEmpty && Interlocked.CompareExchange(ref _draining, 1, 0) == 0);
    }

    private readonly ConcurrentQueue<IQueued> _queue = new();
    private readonly SemaphoreSlim _ready = new(0); // one for each write in _queue
    private int _draining;

    private interface IQueued
    {
        TimeSpan Waited { get; }
        // Neither throws: whatever happens is the waiting request's to hear.
        void Run(SqliteStore store);
        void Fail(Exception e);
    }

    // A write waiting for its turn. Cancelling answers the waiter at once and the turn is skipped; once begun, it is finished.
    private sealed class Queued<T> : IQueued
    {
        private readonly TaskCompletionSource<T> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly long _since = Stopwatch.GetTimestamp();
        private readonly Func<IStoreSession, T> _work;
        private readonly CancellationTokenRegistration _cancelled;
        private int _taken;

        public Queued(Func<IStoreSession, T> work, CancellationToken cancellation)
        {
            _work = work;
            _cancelled = cancellation.UnsafeRegister((_, token) =>
            {
                if (Take())
                    _answer.TrySetCanceled(token);
            }, null);
        }

        public Task<T> Task => _answer.Task;
        public TimeSpan Waited => Stopwatch.GetElapsedTime(_since);

        public void Run(SqliteStore store)
        {
            if (!Take())
                return;
            _cancelled.Unregister();
            try
            {
                _answer.TrySetResult(store.Run(_work, write: true));
            }
            catch (Exception e)
            {
                _answer.TrySetException(e);
            }
        }

        public void Fail(Exception e)
        {
            if (!Take())
                return;
            _cancelled.Unregister();
            _answer.TrySetException(e);
        }

        private bool Take() => Interlocked.Exchange(ref _taken, 1) == 0;
    }

    private T Run<T>(Func<IStoreSession, T> work, bool write)
    {
        ArgumentNullException.ThrowIfNull(work);
        DateTime giveUpAt = DateTime.UtcNow + _patience;
        int attempt = 0;
        while (true)
        {
            try
            {
                using SqliteConnection connection = Open();
                // A write takes the write lock at BEGIN (IMMEDIATE); a read is a deferred transaction on a WAL snapshot.
                using SqliteTransaction transaction = connection.BeginTransaction(deferred: !write);
                T result = work(new SqliteSession(connection, transaction));
                transaction.Commit();
                return result;
            }
            catch (SqliteException e) when (e.SqliteErrorCode == 13 /* SQLITE_FULL */)
            {
                throw new StoreFullException(e);
            }
            catch (SqliteException e) when (IsBusy(e))
            {
                // The driver already waited its timeout inside the statement; one more short try at most.
                if (DateTime.UtcNow >= giveUpAt || ++attempt > 1)
                    throw new StoreBusyException(e);
                Thread.Sleep(5 + Random.Shared.Next(20));
            }
        }
    }

    private static bool IsBusy(SqliteException e) =>
        e.SqliteErrorCode == 5 /* SQLITE_BUSY */ || e.SqliteErrorCode == 6 /* SQLITE_LOCKED */;

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // Per connection: foreign keys are off by default in SQLite; the busy handler waits briefly inside SQLite
        // before the store's own retry loop takes over. secure_delete: a deleted row's bytes are overwritten with zeros, not
        // left in the page for a backup or a disk image to carry on - a deleted account is gone from the file too.
        Execute(connection, "PRAGMA foreign_keys=ON; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=250; PRAGMA secure_delete=ON;");
        return connection;
    }

    // The schema version of a database file, read without changing it.
    public static int VersionOf(string path)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ToString());
        connection.Open();
        return ReadVersion(connection);
    }

    private static int ReadVersion(SqliteConnection connection, SqliteTransaction? transaction = null)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
