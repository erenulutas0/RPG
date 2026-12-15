using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using Cryptforge.Arena;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Load;
using Cryptforge.Server.Rules;

// Task 20: a database the size README predicts for 10,000 players (a day of five fights each, kept 90 days: 4.5 million
// fights), one more day of 50,000 past the 90 so retention has a day to delete; then what retention's batches hold the
// write lock for, and the fight's latency on it (the load generator's day against it).
//   usage: dotnet run --project Server/tools/BigDb -c Release -- <folder> [players] [fights a day] [days]
string folder = args.Length > 0 ? args[0] : Path.Combine(Path.GetTempPath(), "cryptforge-bigdb");
int players = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 10_000;
int perDay = args.Length > 2 ? int.Parse(args[2], CultureInfo.InvariantCulture) : 50_000;
int days = args.Length > 3 ? int.Parse(args[3], CultureInfo.InvariantCulture) : 91;
// "measure" as the fifth argument: the database in the folder is kept (migrated to the latest) and only measured.
bool measureOnly = args.Length > 4 && args[4] == "measure";
Directory.CreateDirectory(folder);
string path = Path.Combine(folder, "load.db");
if (!measureOnly)
    foreach (string f in new[] { path, path + "-wal", path + "-shm" })
        if (File.Exists(f))
            File.Delete(f);

var migrateWatch = Stopwatch.StartNew();
var store = SqliteStore.OpenAndMigrate(path, TimeSpan.FromSeconds(30));
Console.WriteLine($"opened and migrated to {store.SchemaVersion} in {migrateWatch.Elapsed.TotalSeconds:0.0} s");
// The load generator's clock starts at 2026-12-14 06:00; the fights end the day before, the oldest day 91 days back.
DateTimeOffset end = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
var watch = Stopwatch.StartNew();
string[] ids = Enumerable.Range(0, players).Select(i => "p" + i.ToString("x32", CultureInfo.InvariantCulture)).ToArray();
ArenaRules rules = ArenaRules.Current;
if (!measureOnly)
store.Write(s =>
{
    for (int i = 0; i < players; i++)
    {
        s.InsertPlayer(new PlayerRecord(ids[i], "Player " + i, end.AddDays(-days - 1), Credentials.Hash("secret " + i)));
        s.SetDefence(new DefenceRecord(ids[i], RankedBuilds.ToJson(RankedBuilds.Data(ArenaRivals.Ranked(20, i))), "0", rules.Version, end.AddDays(-days)));
    }
    return 0;
});
// One real fight's stored parts, written for every fight (the sizes are a real fight's).
ArenaFighter a = ArenaResolver.Resolve(ArenaRivals.Ranked(20, 1), rules), b = ArenaResolver.Resolve(ArenaRivals.Ranked(20, 2), rules);
var log = new DuelLog();
DuelMatch match = DuelCore.BestOfThree(a, b, 12345, log);
byte[] eventLog = EventLogCodec.Encode(log);
string sideA = RankedBuilds.ToJson(RankedBuilds.Data(ArenaRivals.Ranked(20, 1))), sideB = RankedBuilds.ToJson(RankedBuilds.Data(ArenaRivals.Ranked(20, 2)));
var random = new Random(20);
long total = (long)perDay * days;
const int Batch = 20_000;
for (long done = 0; done < (measureOnly ? 0 : total); done += Batch)
{
    long from = done;
    store.Write(s =>
    {
        for (long n = from; n < Math.Min(total, from + Batch); n++)
        {
            int day = (int)(n / perDay);
            DateTimeOffset at = end.AddDays(-days + day).AddSeconds(n % perDay * 86400.0 / perDay);
            string fightId = "f" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            string attacker = ids[random.Next(players)];
            bool rival = random.Next(3) == 0;
            string? defender = rival ? null : ids[random.Next(players)];
            s.InsertFight(new FightRecord(fightId, attacker, defender == attacker ? null : defender, at, rival || defender == attacker, random.Next(2)));
            s.InsertFightSide(new FightSideRecord(fightId, 0, sideA));
            s.InsertFightSide(new FightSideRecord(fightId, 1, sideB));
            s.InsertMatch(new MatchRecord(fightId, random.Next(), match.RulesVersion, CoreIdentity.Hex(match.RulesHash), CoreIdentity.Hex(match.Fingerprint),
                match.WinsA, match.WinsB, "weapon", EventLogCodec.Current, eventLog, rival ? "Rival" : null));
            s.InsertFightKey(new FightKeyRecord(attacker, "k" + n.ToString(CultureInfo.InvariantCulture), "h", fightId, at));
        }
        return 0;
    });
    if (done % 500_000 == 0)
        Console.WriteLine($"{done:N0} fights, {watch.Elapsed.TotalMinutes:0.0} min, {new FileInfo(path).Length / 1048576:N0} MB");
}
Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
long Size(string file) => File.Exists(file) ? new FileInfo(file).Length : 0;
Console.WriteLine($"built: {total:N0} fights, {players:N0} players in {watch.Elapsed.TotalMinutes:0.0} min; file {Size(path) / 1048576.0:N0} MB, WAL {Size(path + "-wal") / 1048576.0:N0} MB");

// Retention on the day past 90 days (the clock at the day's end + 90 days + a little): its batches' longest hold.
// A sixth argument moves retention's clock on that many days (a measured database has its oldest days deleted already).
int skip = args.Length > 5 ? int.Parse(args[5], CultureInfo.InvariantCulture) : 0;
var clock = new FixedClock(end.AddHours(1).AddDays(skip));
foreach (int batch in new[] { Retention.DefaultBatch, Retention.DefaultBatch })
{
    var reopened = SqliteStore.OpenAndMigrate(path, TimeSpan.FromSeconds(30));
    var retention = new Retention(reopened, clock, batch);
    var run = Stopwatch.StartNew();
    Retention.Result removed = retention.Run();
    Console.WriteLine($"retention, batch {batch} adapting: {removed.Fights:N0} fights in {retention.Batches} batches, the longest {retention.LongestBatchMs:0.0} ms, all {run.Elapsed.TotalSeconds:0.0} s");
    clock = new FixedClock(clock.GetUtcNow().AddDays(1));
}
Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
Console.WriteLine($"after retention: file {Size(path) / 1048576.0:N0} MB");

// The fight's latency on this database: the load generator's day (2,000 new players, 8 at once) against it.
LoadRun.Report report = await LoadRun.Run(new LoadRun.Options(2000, 1, 8, folder, KeepDatabase: true), TextWriter.Null);
Console.WriteLine(LoadRun.Markdown(new[] { report }));

sealed class FixedClock : TimeProvider
{
    private readonly DateTimeOffset _now;
    public FixedClock(DateTimeOffset now) => _now = now;
    public override DateTimeOffset GetUtcNow() => _now;
}
