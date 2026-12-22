using System.Security.Cryptography;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The support path of Server/PRIVACY.md section 3: a player with neither secret nor Play Games link writes in, and the
// operator finds the account with "admin find-player" and "admin show-player".
public sealed class SupportTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    private static readonly string SecretHash = Credentials.Hash("a secret"), TokenHash = Credentials.Hash("a token"),
        GamesHash = Credentials.Hash("a Play Games id");

    private static void Fill(string database, Action<IStoreSession> rows)
    {
        SqliteStore.OpenAndMigrate(database).Write(s =>
        {
            rows(s);
            return 0;
        });
        SqliteConnection.ClearAllPools();
    }

    private static void Names(string database, params string[] names) => Fill(database, s =>
    {
        for (int i = 0; i < names.Length; i++)
            s.InsertPlayer(new PlayerRecord("p" + i, names[i], At));
    });

    // One account with something in every place the commands count, and an opponent.
    private static void OneOfEverything(string database) => Fill(database, s =>
    {
        s.InsertPlayer(new PlayerRecord("p1", "True Fox 12", At.AddDays(-50), SecretHash, GamesHash));
        s.InsertPlayer(new PlayerRecord("p2", "Pale Owl 7", At.AddDays(-9)));
        s.InsertSession(new SessionRecord(TokenHash, "p1", At.AddDays(-20), At.AddDays(-19)));
        s.InsertSession(new SessionRecord(Credentials.Hash("another"), "p1", At.AddDays(-30), At.AddDays(-29)));
        s.InsertSave(new SaveRecord("p1", 1, 3, "aa", At.AddDays(-21), new byte[] { 1, 2, 3 }));
        s.InsertSave(new SaveRecord("p1", 2, 3, "bb", At.AddDays(-18), new byte[] { 1, 2, 3 }));
        s.InsertFight(new FightRecord("f1", "p1", "p2", At.AddDays(-17)));
        s.InsertFight(new FightRecord("f2", "p1", null, At.AddDays(-25), DefenderIsRival: true));
        s.InsertFight(new FightRecord("f3", "p2", "p1", At.AddDays(-2)));
    });

    private static string Command(int expected, string database, params string[] args)
    {
        var output = new StringWriter();
        Assert.That(Admin.Run(args, output, database, new FakeClock(At)), Is.EqualTo(expected), string.Join(" ", args) + ": " + output);
        SqliteConnection.ClearAllPools();
        return output.ToString();
    }

    private static string[] Lines(string output) => output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();

    // Without the heading, "player id ...".
    private static string[] Rows(string output) => Lines(output).Where(l => l.StartsWith('p') && l.Contains('\t') && !l.StartsWith("player id")).ToArray();

    private static string[] Found(string database, string part) => Rows(Command(0, database, "find-player", part)).Select(r => r.Split('\t')[1]).ToArray();

    [Test]
    public void AFoundPlayerIsOneRowOfWhatTheOperatorNeeds()
    {
        using var db = new TempDatabase();
        OneOfEverything(db.Path);
        Assert.That(Rows(Command(0, db.Path, "find-player", "fox")), Is.EqualTo(new[]
        {
            "p1\tTrue Fox 12\t2026-10-25 09:30\t2026-11-24 09:30\tyes\t2\t3",
        }));
        Assert.That(Rows(Command(0, db.Path, "find-player", "Pale Owl 7")), Is.EqualTo(new[]
        {
            "p2\tPale Owl 7\t2026-12-05 09:30\tnever\tno\t0\t2",
        }));
        Assert.That(Command(1, db.Path, "find-player", "wolf"), Does.Contain("no such player"));
    }

    [Test]
    public void AShownPlayerHasTheDatesThatSayWhetherItIsStillPlayed()
    {
        using var db = new TempDatabase();
        OneOfEverything(db.Path);
        string shown = Command(0, db.Path, "show-player", "p1");
        Assert.That(Lines(shown).Select(l => string.Join(' ', l.Split(' ', StringSplitOptions.RemoveEmptyEntries))), Is.EqualTo(new[]
        {
            "player p1", "name True Fox 12", "created 2026-10-25 09:30", "last sign-in 2026-11-24 09:30", "Play Games linked yes",
            "saves 2, the last uploaded 2026-11-26 09:30",
            // Being attacked (two days ago) is no sign of its owner.
            "fights 3, the last it began 2026-11-27 09:30", "times are UTC",
        }));
        Assert.That(Command(0, db.Path, "show-player", "p2"), Does.Contain("never").And.Contain("the last it began 2026-12-12 09:30"));
        Assert.That(Command(1, db.Path, "show-player", "p"), Does.Contain("no such player"), "an id is whole");
    }

    // The two commands' output is what may end up in a mail or a screenshot.
    [Test]
    public void NoSecretTokenOrHashIsShown()
    {
        using var db = new TempDatabase();
        OneOfEverything(db.Path);
        string said = Command(0, db.Path, "find-player", "o") + Command(0, db.Path, "show-player", "p1");
        Assert.That(said, Does.Contain("p1"));
        foreach (string hidden in new[] { SecretHash, TokenHash, GamesHash })
            Assert.That(said, Does.Not.Contain(hidden[..8]));
        Assert.That(said, Does.Not.Match("[0-9a-f]{16}"));
    }

    [Test]
    public void AtMostTwentyAreListedAndTheRestIsSaid()
    {
        using var db = new TempDatabase();
        Names(db.Path, Enumerable.Range(0, 21).Select(i => "True Fox 1" + i).Append("True Fox 1").Append("Pale Owl 5").ToArray());
        string many = Command(0, db.Path, "find-player", "true fox 1");
        Assert.That(Rows(many), Has.Length.EqualTo(20));
        Assert.That(many, Does.Contain("more than 20"));
        Assert.That(Rows(many)[0].Split('\t')[1], Is.EqualTo("True Fox 1"), "the whole name comes before the names that hold it");
        Assert.That(Command(0, db.Path, "find-player", "owl"), Does.Not.Contain("more than"));

        using var twenty = new TempDatabase();
        Names(twenty.Path, Enumerable.Range(0, 20).Select(i => "Fox " + i).ToArray());
        string all = Command(0, twenty.Path, "find-player", "fox");
        Assert.That(Rows(all), Has.Length.EqualTo(20));
        Assert.That(all, Does.Not.Contain("more than"));
    }

    [Test]
    public void AWildcardIsOnlyItself()
    {
        using var db = new TempDatabase();
        Names(db.Path, "True Fox 12", "100% Owl", "Under_score", "Back\\slash", "It's");
        Assert.That(Found(db.Path, "%"), Is.EqualTo(new[] { "100% Owl" }));
        Assert.That(Found(db.Path, "_"), Is.EqualTo(new[] { "Under_score" }));
        Assert.That(Found(db.Path, "\\"), Is.EqualTo(new[] { "Back\\slash" }));
        Assert.That(Found(db.Path, "'"), Is.EqualTo(new[] { "It's" }));
        Command(1, db.Path, "find-player", "T%x");
        Command(1, db.Path, "find-player", "' OR 1=1 --");
    }

    // The names are English words and the players Turkish: "Iron" is written iron, ıron or İRON, so the four i are one.
    [TestCase("iron", "Iron Wolf 1")]
    [TestCase("ıron", "Iron Wolf 1")]
    [TestCase("İRON", "Iron Wolf 1")]
    [TestCase("i\u0307ron", "Iron Wolf 1")]
    [TestCase("ışık", "IŞIK")]
    [TestCase("IŞIK", "ışık 2")]
    [TestCase("istanbul", "İstanbul")]
    [TestCase("İSTANBUL", "istanbul 2")]
    [TestCase("çöğüş", "ÇÖĞÜŞ")]
    [TestCase("  Wolf ", "Iron Wolf 1")]
    public void TurkishLettersMatchWithoutCase(string part, string name)
    {
        using var db = new TempDatabase();
        Names(db.Path, "Iron Wolf 1", "IŞIK", "ışık 2", "İstanbul", "istanbul 2", "ÇÖĞÜŞ");
        Assert.That(Found(db.Path, part), Does.Contain(name));
    }

    // Names are drawn by the server today. If one ever is not, it must not write a second row, move the cursor or turn the
    // line around.
    [Test]
    public void AStoredNameCannotForgeALine()
    {
        using var db = new TempDatabase();
        const string forged = "Fox\r\np9\tTrue Owl\u001b[2J\u009b\u0085\u2028\u202e\u200b\U000E0041";
        Names(db.Path, forged);
        foreach (string said in new[] { Command(0, db.Path, "find-player", "fox"), Command(0, db.Path, "show-player", "p0") })
        {
            Assert.That(said.Replace("\r\n", "").Replace("\n", "").Where(c => char.IsControl(c) && c != '\t'), Is.Empty);
            Assert.That(said.IndexOfAny(new[] { '\u2028', '\u202e', '\u200b', '\udb40' }), Is.EqualTo(-1));
            Assert.That(Lines(said).Where(l => l.StartsWith("p9")), Is.Empty);
            Assert.That(said, Does.Contain("Fox\\u{D}\\u{A}p9\\u{9}True Owl\\u{1B}[2J"));
        }
        Assert.That(Rows(Command(0, db.Path, "find-player", "fox")).Single().Split('\t'), Has.Length.EqualTo(7));
    }

    // Neither command writes: not a migration, and not the WAL mode a store's own opening puts a backup file into.
    [Test]
    public void LookingChangesNothing()
    {
        using var db = new TempDatabase();
        OneOfEverything(db.Path);
        string backup = db.Path + ".backup";
        Command(0, db.Path, "backup", backup);
        foreach (string file in new[] { db.Path, backup })
        {
            byte[] before = SHA256.HashData(File.ReadAllBytes(file));
            Command(0, file, "find-player", "fox");
            Command(0, file, "show-player", "p1");
            Assert.That(SHA256.HashData(File.ReadAllBytes(file)), Is.EqualTo(before), file);
        }
        Assert.That(File.Exists(backup + "-wal"), Is.False);

        using var older = new TempDatabase();
        new SqliteStore(older.Path).MigrateTo(9);
        SqliteConnection.ClearAllPools();
        Assert.That(Command(1, older.Path, "find-player", "fox"), Does.Contain("schema 9"));
        Assert.That(Command(1, older.Path, "show-player", "p1"), Does.Contain("schema 9"));
        Assert.That(SqliteStore.VersionOf(older.Path), Is.EqualTo(9));

        string missing = db.Path + ".nowhere";
        Command(1, missing, "find-player", "fox");
        Assert.That(File.Exists(missing), Is.False);
    }

    [Test]
    public void ItSeesWhatTheRunningServerHasJustWritten()
    {
        using var db = new TempDatabase();
        SqliteStore server = SqliteStore.OpenAndMigrate(db.Path);
        server.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p1", "True Fox 12", At));
            return 0;
        });
        var output = new StringWriter();
        Assert.That(Admin.Run(new[] { "find-player", "fox" }, output, db.Path), Is.EqualTo(0));
        Assert.That(Rows(output.ToString()), Has.Length.EqualTo(1));
    }

    // Nothing to look for would list everyone; an unquoted name or a mistyped option is not a search.
    [Test]
    public void ASearchForNothingOrAMistypedOneRunsNothing()
    {
        using var db = new TempDatabase();
        Names(db.Path, "True Fox 12");
        foreach (string[] args in new[]
                 {
                     new[] { "find-player" }, new[] { "find-player", "" }, new[] { "find-player", "  " }, new[] { "find-player", "\u0307" },
                     new[] { "find-player", "True", "Fox" }, new[] { "find-player", "--db" }, new[] { "show-player" }, new[] { "show-player", "--db" },
                     new[] { "show-player", "p0", "x" }, new[] { "delete-player", "p0", "--after", "14d" },
                 })
            Assert.That(Command(2, db.Path, args), Does.Contain("admin backup").And.Not.Contain("True Fox"), string.Join(" ", args));
    }
}
