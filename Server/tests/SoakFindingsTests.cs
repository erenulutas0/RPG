using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 35: what the three-hour soak found.
public sealed class SoakFindingsTests
{
    // An online backup is one file: its check leaves no -wal or -shm of the partial copy behind, and nothing of it but the
    // backup itself (the soak found soak-backup.db.partial-wal and -shm beside the backup).
    [Test]
    public void ABackupIsOneFileAndLeavesNothingBeside()
    {
        using var live = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(live.Path);
        store.Write(s => s.CountPlayers());
        string folder = Path.Combine(Path.GetTempPath(), "cryptforge-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string backup = Path.Combine(folder, "arena-backup.db");
            Assert.That(Admin.Run(new[] { "backup", backup }, new StringWriter(), live.Path), Is.EqualTo(0));
            SqliteConnection.ClearAllPools();
            Assert.That(Directory.GetFiles(folder).Select(Path.GetFileName).ToArray(), Is.EqualTo(new[] { "arena-backup.db" }));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(folder, true);
        }
    }
}
