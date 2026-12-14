using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;

// usage: CrashWriter <database> <mode>
//   open:      writes a fight and one of its two sides, prints "ready" and waits inside the open transaction.
//   committed: writes a whole fight, commits, prints "ready" and waits.
//   loop:      writes whole fights, one transaction each, without end; prints "ready" after the first.
// The test kills the process while it waits or writes.
if (args.Length != 2)
    return 2;
SqliteStore store = SqliteStore.OpenAndMigrate(args[0]);
DateTimeOffset at = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
store.Write(s =>
{
    if (s.FindPlayer("crash-attacker") is null)
        s.InsertPlayer(new PlayerRecord("crash-attacker", "Attacker", at));
    return 0;
});

switch (args[1])
{
    case "open":
        store.Write(s =>
        {
            s.InsertFight(new FightRecord("open-fight", "crash-attacker", null, at));
            s.InsertFightSide(new FightSideRecord("open-fight", 0, "{}"));
            Console.Out.WriteLine("ready");
            Console.Out.Flush();
            Thread.Sleep(Timeout.Infinite);
            return 0;
        });
        break;
    case "committed":
        WholeFight(store, "committed-fight", at);
        Console.Out.WriteLine("ready");
        Console.Out.Flush();
        Thread.Sleep(Timeout.Infinite);
        break;
    case "loop":
        for (long i = 0; ; i++)
        {
            WholeFight(store, "loop-" + i, at);
            if (i == 0)
            {
                Console.Out.WriteLine("ready");
                Console.Out.Flush();
            }
        }
    default:
        return 2;
}
return 0;

static void WholeFight(SqliteStore store, string id, DateTimeOffset at) =>
    store.Write(s =>
    {
        s.InsertFight(new FightRecord(id, "crash-attacker", null, at));
        s.InsertFightSide(new FightSideRecord(id, 0, "{\"side\":0}"));
        s.InsertFightSide(new FightSideRecord(id, 1, "{\"side\":1}"));
        return 0;
    });
