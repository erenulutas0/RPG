using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// An evening of the server's bad luck (LIST-7 task 114): the disk fills, the store's file is cut, the clock jumps an hour, the
// process is killed in the middle of a season's end, two copies start at once, the backup runs while the arena writes. After each
// no fight is lost, no one is paid twice, and a start that cannot go on says what is wrong.
public sealed class BadLuckTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    // The first moment after season 1's last week.
    private static readonly DateTimeOffset SeasonOver = new(2027, 1, 12, 0, 0, 0, TimeSpan.Zero);

    // Season 1 played by so many players, its four weeks still open.
    private static List<string> PlayedSeason(IStore store, int players)
    {
        List<string> ids = Enumerable.Range(0, players).Select(i => "p" + i.ToString("x32")).ToList();
        var random = new Random(114);
        store.Write(s =>
        {
            foreach (string id in ids)
                s.InsertPlayer(new PlayerRecord(id, "Player " + id[^4..], new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero)));
            for (int week = 0; week < Leagues.WeeksPerSeason; week++)
            {
                string key = Leagues.WeekKey(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero).AddDays(7 * week));
                foreach (string id in ids)
                {
                    // One in five rests, the last week too.
                    if (random.Next(5) == 0)
                        continue;
                    s.JoinGroup(id, key, 0, Leagues.GroupSize);
                    s.AddResult(id, key, random.Next(40), random.Next(20), random.Next(20), 0);
                }
            }
            return 0;
        });
        return ids;
    }

    // Everything a season's end gives: each player's league and claims.
    private static List<string> Paid(IStore store, IEnumerable<string> players) => store.Read(s => players.Select(id =>
        $"{id} {s.FindLeague(id)} " + string.Join(" ", s.ListClaims(id, uncollectedOnly: false).Select(c => $"{c.Period}={c.Items}").Order())).ToList());

    private static void Copy(string from, string to)
    {
        SqliteConnection.ClearAllPools();
        File.Copy(from, to);
    }

    private static async Task<(HttpStatusCode status, string body)> Send(HttpClient http, HttpMethod method, string path, string token, object? body = null,
        string? key = null)
    {
        using HttpRequestMessage request = AccountTests.Authorized(method, path, token);
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body, body.GetType(), Json), Encoding.UTF8, "application/json");
        if (key is not null)
            request.Headers.Add("Idempotency-Key", key);
        using HttpResponseMessage response = await http.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task<string> PlayerWithDefence(TestHost host)
    {
        string token = (await AccountTests.SignIn(host.Client, await AccountTests.CreateAccount(host.Client))).token;
        Assert.That((await Send(host.Client, HttpMethod.Put, "/v1/arena/defence", token, new DefenceRequest { build = DefenceTicketTests.Vanguard() })).status,
            Is.EqualTo(HttpStatusCode.OK));
        return token;
    }

    // --- the disk fills

    [Test]
    public async Task AFightOnAFullDiskIsNotLostAndIsPaidOnce()
    {
        await using TestHost host = await LeagueTests.Host();
        var store = (SqliteStore)host.App.Services.GetRequiredService<IStore>();
        LeagueTests.PlayADay(host, LeagueTests.Players(host, 40));
        string token;
        FightRequest request;
        HttpStatusCode full;
        string said;
        // Two hundred fights packed tight: one more needs a page, but for the few whose random id falls into a table's last page, which has
        // room (seen once on GitHub). Such a fight is kept, as it should be, and another player tries.
        for (int attempt = 0; ; attempt++)
        {
            token = await PlayerWithDefence(host);
            var offer = JsonSerializer.Deserialize<OpponentsReply>((await Send(host.Client, HttpMethod.Get, "/v1/arena/opponents", token)).body, Json)!;
            request = new FightRequest
            {
                offerId = offer.offerId, opponentId = offer.opponents[0].opponentId, build = DefenceTicketTests.Vanguard(),
                rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
            };
            using (var packing = new SqliteConnection($"Data Source={host.Database.Path};Pooling=False"))
            {
                packing.Open();
                using SqliteCommand vacuum = packing.CreateCommand();
                vacuum.CommandText = "VACUUM;";
                vacuum.ExecuteNonQuery();
            }
            store.NoRoomToGrow = true;
            (full, said) = await Send(host.Client, HttpMethod.Post, "/v1/arena/fights", token, request, "the-same-key");
            if (full != HttpStatusCode.OK || attempt == 5)
                break;
            store.NoRoomToGrow = false;
        }
        Assert.That((full, JsonSerializer.Deserialize<ErrorReply>(said, Json)!.code), Is.EqualTo((HttpStatusCode.ServiceUnavailable, ErrorCodes.StorageFull)));
        var tickets = JsonSerializer.Deserialize<TicketsReply>((await Send(host.Client, HttpMethod.Get, "/v1/arena/tickets", token)).body, Json)!;
        Assert.That(tickets.ticketsLeft, Is.EqualTo(Tickets.PerDay), "a fight that could not be kept takes no ticket");

        store.NoRoomToGrow = false;
        (HttpStatusCode fought, string first) = await Send(host.Client, HttpMethod.Post, "/v1/arena/fights", token, request, "the-same-key");
        Assert.That(fought, Is.EqualTo(HttpStatusCode.OK), first);
        (_, string again) = await Send(host.Client, HttpMethod.Post, "/v1/arena/fights", token, request, "the-same-key");
        Assert.That(JsonSerializer.Deserialize<FightReply>(again, Json)!.fightId, Is.EqualTo(JsonSerializer.Deserialize<FightReply>(first, Json)!.fightId));
        tickets = JsonSerializer.Deserialize<TicketsReply>((await Send(host.Client, HttpMethod.Get, "/v1/arena/tickets", token)).body, Json)!;
        Assert.That(tickets.ticketsLeft, Is.EqualTo(Tickets.PerDay - 1));
    }

    [Test]
    public void ASeasonsEndOnAFullDiskWaitsWholeForRoom()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        List<string> players = PlayedSeason(store, 200);
        var leagues = new LeagueService(store, new FakeClock(SeasonOver));
        store.Fold();
        using var spared = new TempDatabase();
        Copy(db.Path, spared.Path);

        store.NoRoomToGrow = true;
        Assert.That(() => leagues.CloseDue(), Throws.InstanceOf<StoreFullException>());
        int closed = store.Read(s => Leagues.WeeksPerSeason - s.OpenWeeks("9999").Count);
        // What was closed was closed whole: a copy whose clock stood after just as many weeks paid the same.
        SqliteStore same = SqliteStore.OpenAndMigrate(spared.Path);
        Assert.That(new LeagueService(same, new FakeClock(SeasonOver.AddDays(-7 * (Leagues.WeeksPerSeason - closed)))).CloseDue(), Is.EqualTo(closed));
        Assert.That(Paid(store, players), Is.EqualTo(Paid(same, players)), "half a week's end");

        store.NoRoomToGrow = false;
        Assert.That(leagues.CloseDue(), Is.EqualTo(Leagues.WeeksPerSeason - closed));
        Assert.That(store.Read(s => players.Sum(p => s.ListClaims(p, false).Count(c => c.Kind == "season"))),
            Is.EqualTo(store.Read(s => s.PlayersOfWeeks("0000", "9999").Count)));
    }

    // SQLite says a full disk in two ways: while a page is written (13), and while the log's shared index grows (10, of the kind 4874).
    [TestCase(13, 13, true)]
    [TestCase(10, 4874, true)]
    [TestCase(10, 266, false)]
    [TestCase(11, 11, false)]
    public void AFullDiskIsKnownInBothItsWords(int code, int extended, bool full) =>
        Assert.That(SqliteStore.IsFull(new SqliteException("", code, extended)), Is.EqualTo(full));

    // --- the store's file is cut

    [TestCase("empty")]
    [TestCase("half")]
    [TestCase("a page short")]
    [TestCase("a hole in the middle")]
    public void AStartOnACutFileSaysWhatIsWrongAndTouchesNothing(string how)
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        PlayedSeason(store, 200);
        Assert.That(store.Fold());
        SqliteConnection.ClearAllPools();
        byte[] whole = File.ReadAllBytes(db.Path);
        byte[] cut = how switch
        {
            "empty" => [],
            "half" => whole[..(whole.Length / 2)],
            "a page short" => whole[..^4096],
            _ => [.. whole[..(whole.Length / 2)], .. new byte[4096], .. whole[(whole.Length / 2 + 4096)..]],
        };
        File.WriteAllBytes(db.Path, cut);

        var refusal = Assert.Throws<DatabaseNotUnderstoodException>(() => SqliteStore.OpenAndMigrate(db.Path))!;
        Assert.That(refusal.Message, Does.Contain(how == "empty" ? "empty" : "damaged"));
        Assert.That(refusal.Message, Does.Contain("restore"));
        SqliteConnection.ClearAllPools();
        Assert.That(File.ReadAllBytes(db.Path), Is.EqualTo(cut), "the file is left as it was found");
    }

    // The words reach the operator: one line, not a stack, and a code that is not 0.
    [Test]
    public async Task ARefusedStartIsOneLineOnTheConsole()
    {
        using var db = new TempDatabase();
        File.WriteAllBytes(db.Path, []);
        string host = typeof(ServerApp).Assembly.Location;
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string arg in new[] { "exec", "--runtimeconfig", Path.ChangeExtension(typeof(BadLuckTests).Assembly.Location, ".runtimeconfig.json"),
                     "--depsfile", Path.ChangeExtension(typeof(BadLuckTests).Assembly.Location, ".deps.json"), host, "--urls", "http://127.0.0.1:0" })
            start.ArgumentList.Add(arg);
        start.Environment["Server__Database"] = db.Path;
        using Process process = Process.Start(start)!;
        Task<string> errors = process.StandardError.ReadToEndAsync(), output = process.StandardOutput.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(60)).Token);
        }
        finally
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        string said = (await errors).Trim();
        Assert.That(process.ExitCode, Is.Not.Zero, await output);
        Assert.That(said, Does.StartWith("error: ").And.Contain("empty"));
        Assert.That(said, Does.Not.Contain("   at "));
    }

    // --- the clock jumps an hour

    // Sunday 23:40: the clock jumps an hour on and the week is closed; the clock is set right, and the week goes on for twenty minutes.
    // A fight of those minutes was put into the closed week, where nothing ever pays it. It counts for the week that comes.
    [TestCase(1)]
    [TestCase(4)]
    public async Task AFightAfterTheClockCameBackCountsForTheNextWeek(int week)
    {
        await using TestHost host = await LeagueTests.Host();
        LeagueService leagues = host.App.Services.GetRequiredService<LeagueService>();
        IStore store = host.App.Services.GetRequiredService<IStore>();
        List<string> players = LeagueTests.Players(host, 4);
        DateTimeOffset monday = Leagues.WeekStart(host.Clock.GetUtcNow()).AddDays(7 * week);
        host.Clock.Set(monday.AddMinutes(-90));
        LeagueTests.PlayADay(host, players.Take(2));

        host.Clock.Set(monday.AddMinutes(40));
        Assert.That(leagues.CloseDue(), Is.EqualTo(1));
        List<string> paid = Paid(store, players);
        host.Clock.Set(monday.AddMinutes(-20));
        LeagueTests.PlayADay(host, players.Skip(2));

        string next = Leagues.WeekKey(monday);
        foreach (string late in players.Skip(2))
        {
            LeagueMemberRecord? member = store.Read(s => s.FindMember(late, next));
            Assert.That(member, Is.Not.Null, "the fight counts for the week that comes");
            Assert.That(member!.Wins + member.Losses + member.Draws, Is.GreaterThanOrEqualTo(Tickets.PerDay));
            LeagueReply page = leagues.View(late);
            Assert.That(page.standings.Single(r => r.isMe).points, Is.EqualTo(member.Points), "and the page shows it");
            Assert.That(page.weekEndsAt, Is.EqualTo(WireTime.Format(monday.AddDays(7))));
        }
        Assert.That(Paid(store, players), Is.EqualTo(paid), "the closed week pays no one again");

        host.Clock.Set(monday.AddDays(7).AddMinutes(1));
        Assert.That(leagues.CloseDue(), Is.EqualTo(1), "one week, once");
        Assert.That(leagues.CloseDue(), Is.Zero);
    }

    // A machine that wakes in the wrong year would delete every account as unused.
    [Test]
    public void ADeletionByAgeWaitsADayWhenTheClockHasJumped()
    {
        using var db = new TempDatabase();
        var clock = new JumpingClock(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero));
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        store.Write(s => { s.InsertPlayer(new PlayerRecord("p1", "One", clock.GetUtcNow())); return 0; });
        var watch = new ClockWatch(clock);
        Assert.That(watch.MayDelete(), Is.True);

        clock.Pass(TimeSpan.FromDays(1));
        Assert.That(watch.MayDelete(), Is.True, "a day is a day");
        clock.Jump(TimeSpan.FromDays(500));
        Assert.That(watch.MayDelete(), Is.False);
        clock.Pass(TimeSpan.FromHours(20));
        Assert.That(watch.MayDelete(), Is.False);
        clock.Jump(TimeSpan.FromDays(-500));
        Assert.That(watch.MayDelete(), Is.False, "set right: a jump too");
        clock.Pass(TimeSpan.FromHours(25));
        Assert.That(watch.MayDelete(), Is.True);
    }

    private sealed class JumpingClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        private long _passed;

        public override DateTimeOffset GetUtcNow() => _now;
        public override long GetTimestamp() => _passed;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public void Jump(TimeSpan by) => _now += by;
        public void Pass(TimeSpan by)
        {
            _now += by;
            _passed += by.Ticks;
        }
    }

    // --- the process is killed in the middle of a season's end

    [Test]
    public async Task ASeasonsEndKilledAgainAndAgainPaysEveryoneOnce()
    {
        using var db = new TempDatabase();
        using var spared = new TempDatabase();
        List<string> players = PlayedSeason(SqliteStore.OpenAndMigrate(db.Path), 1500);
        Copy(db.Path, spared.Path);
        SqliteStore quiet = SqliteStore.OpenAndMigrate(spared.Path);
        var watch = Stopwatch.StartNew();
        Assert.That(new LeagueService(quiet, new FakeClock(SeasonOver)).CloseDue(), Is.EqualTo(4));
        int whole = (int)watch.ElapsedMilliseconds;

        // One kill at least must fall inside the season's end, or nothing is proved: the moment is searched for, each time on a fresh copy.
        using var original = new TempDatabase();
        Copy(db.Path, original.Path);
        int early = 0, late = whole * 3, inside = 0;
        for (int tries = 0; tries < 12 && inside == 0; tries++)
        {
            using var copy = new TempDatabase();
            Copy(original.Path, copy.Path);
            int at = (early + late) / 2;
            await StoreTests.RunAndKill(copy.Path, "season-end", Math.Max(1, at));
            int left = SqliteStore.OpenAndMigrate(copy.Path).Read(s => s.OpenWeeks("9999").Count);
            if (left == Leagues.WeeksPerSeason)
                early = at;
            else if (left == 0)
                late = at;
            else
            {
                inside = left;
                SqliteStore half = SqliteStore.OpenAndMigrate(copy.Path);
                Assert.That(new LeagueService(half, new FakeClock(SeasonOver)).CloseDue(), Is.EqualTo(left));
                Assert.That(Paid(half, players), Is.EqualTo(Paid(quiet, players)));
            }
        }
        Assert.That(inside, Is.GreaterThan(0), "no kill fell inside the season's end");

        // Each kill falls at another part of a week's end; a week that was closed stays closed.
        var open = new List<int>();
        for (int kill = 1; kill <= 6; kill++)
        {
            await StoreTests.RunAndKill(db.Path, "season-end", Math.Max(1, whole * kill / 8));
            open.Add(SqliteStore.OpenAndMigrate(db.Path).Read(s => s.OpenWeeks("9999").Count));
        }
        TestContext.Out.WriteLine($"a season's end of {players.Count} players: {whole} ms; weeks still open after each kill: {string.Join(", ", open)}");
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        Assert.That(open, Is.Ordered.Descending);
        Assert.That(new LeagueService(store, new FakeClock(SeasonOver)).CloseDue(), Is.EqualTo(open[^1]));
        Assert.That(Paid(store, players), Is.EqualTo(Paid(quiet, players)));
    }

    // --- two copies start at once

    [Test]
    public void ManyCopiesStartedAtOnceOnANewFileAllStart()
    {
        for (int round = 0; round < 20; round++)
        {
            using var db = new TempDatabase();
            string path = db.Path;
            using var go = new Barrier(4);
            Task[] copies = Enumerable.Range(0, 4).Select(_ => Task.Factory.StartNew(() =>
            {
                go.SignalAndWait();
                SqliteStore.OpenAndMigrate(path).Read(s => s.FindPlayer(""));
            }, TaskCreationOptions.LongRunning)).ToArray();
            Assert.That(() => Task.WaitAll(copies), Throws.Nothing, $"round {round}");
        }
    }

    [Test]
    public void TwoCopiesClosingTheSameSeasonPayItOnce()
    {
        using var db = new TempDatabase();
        using var spared = new TempDatabase();
        List<string> players = PlayedSeason(SqliteStore.OpenAndMigrate(db.Path), 300);
        Copy(db.Path, spared.Path);
        SqliteStore quiet = SqliteStore.OpenAndMigrate(spared.Path);
        new LeagueService(quiet, new FakeClock(SeasonOver)).CloseDue();

        using var go = new Barrier(2);
        Task<int>[] copies = Enumerable.Range(0, 2).Select(_ => Task.Factory.StartNew(() =>
        {
            var leagues = new LeagueService(SqliteStore.OpenAndMigrate(db.Path), new FakeClock(SeasonOver));
            go.SignalAndWait();
            return leagues.CloseDue();
        }, TaskCreationOptions.LongRunning)).ToArray();
        Assert.That(copies.Sum(c => c.Result), Is.EqualTo(4), "each week closed by one of them");
        Assert.That(Paid(SqliteStore.OpenAndMigrate(db.Path), players), Is.EqualTo(Paid(quiet, players)));
    }

    // --- the backup runs during writes

    [Test]
    public void ABackupInTheMiddleOfASeasonsEndHoldsWholeWeeks()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        List<string> players = PlayedSeason(store, 1000);
        Task closing = Task.Run(() => new LeagueService(store, new FakeClock(SeasonOver)).CloseDue());
        var backups = new List<string>();
        do
        {
            string file = db.Path + ".backup" + backups.Count;
            var said = new StringWriter();
            Assert.That(Admin.Run(["backup", file], said, db.Path), Is.Zero, said.ToString());
            backups.Add(file);
        } while (!closing.IsCompleted && backups.Count < 12);
        closing.Wait();
        List<string> whole = Paid(store, players);
        int middle = 0;
        foreach (string file in backups)
        {
            // Restored, it goes on from where it was, and ends where the server did.
            SqliteStore restored = SqliteStore.OpenAndMigrate(file);
            middle += restored.Read(s => s.OpenWeeks("9999").Count) is > 0 and < Leagues.WeeksPerSeason ? 1 : 0;
            new LeagueService(restored, new FakeClock(SeasonOver)).CloseDue();
            Assert.That(Paid(restored, players), Is.EqualTo(whole), Path.GetFileName(file));
        }
        TestContext.Out.WriteLine($"{backups.Count} backups, {middle} of them between two weeks' ends");
    }
}
