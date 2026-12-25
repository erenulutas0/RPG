using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;

// usage: CrashWriter <database> <mode>
//   open:      writes a fight and one of its two sides, prints "ready" and waits inside the open transaction.
//   committed: writes a whole fight, commits, prints "ready" and waits.
//   loop:      writes whole fights, one transaction each, without end; prints "ready" after the first.
//   fight-open:   a ranked fight with Idempotency-Key "k1" through FightService, waiting inside its transaction.
//   fight-commit: the same fight, committed; prints "ready <fight id>" and waits.
//   season-end:   prints "ready", then closes every week that has ended by 12 January 2027 and waits.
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
    case "season-end":
        Console.Out.WriteLine("ready");
        Console.Out.Flush();
        new LeagueService(store, new StoppedClock(new DateTimeOffset(2027, 1, 12, 0, 0, 0, TimeSpan.Zero))).CloseDue();
        Thread.Sleep(Timeout.Infinite);
        break;
    case "fight-open":
    case "fight-commit":
    {
        var fights = new FightService(store, TimeProvider.System, 2026);
        var vanguard = new BuildData
        {
            heroId = "hero_vanguard", weaponId = "weapon_sword", policy = "bold",
            skillIds = new[] { "ability_shield_rush", "ability_forge_burst", "ability_iron_resolve" },
            lineTypes = new[] { "CritChance", "Damage", "Armour" },
        };
        store.Write(s =>
        {
            if (s.FindPlayer("crash-defender") is null)
                s.InsertPlayer(new PlayerRecord("crash-defender", "Defender", at));
            foreach (string id in new[] { "crash-attacker", "crash-defender" })
                s.SetDefence(new DefenceRecord(id, RankedBuilds.ToJson(vanguard), "0", 2, at));
            return 0;
        });
        string offerId = fights.Offer("crash-attacker", refresh: false).offer!.OfferId;
        var request = new FightRequest
        {
            offerId = offerId, opponentId = "crash-defender", build = vanguard, rulesVersion = CoreIdentity.RulesVersion,
            rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
        };
        bool open = args[1] == "fight-open";
        FightService.Outcome outcome = fights.Fight("crash-attacker", request, "k1", open ? () =>
        {
            Console.Out.WriteLine("ready");
            Console.Out.Flush();
            Thread.Sleep(Timeout.Infinite);
        } : null);
        Console.Out.WriteLine("ready " + outcome.Reply!.fightId);
        Console.Out.Flush();
        Thread.Sleep(Timeout.Infinite);
        break;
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

internal sealed class StoppedClock(DateTimeOffset at) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => at;
}
