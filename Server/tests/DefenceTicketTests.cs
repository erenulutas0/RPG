using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Arena;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The ranked defence, the strict build check and the tickets (docs/73 task 07).
public sealed class DefenceTicketTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    private static readonly ArenaRules Rules = ArenaRules.Current;

    internal static BuildData Vanguard() => new()
    {
        heroId = ArenaRules.Vanguard,
        weaponId = ArenaRules.Sword,
        skillIds = new[] { ArenaRules.ShieldRush, ArenaRules.ForgeBurst, ArenaRules.IronResolve },
        policy = "bold",
        lineTypes = new[] { "CritChance", "Damage", "Armour" },
    };

    internal static BuildData Ilya() => new()
    {
        heroId = ArenaRules.Ilya,
        weaponId = ArenaRules.Staff,
        skillIds = new[] { ArenaRules.CrucibleVent, ArenaRules.FlameSigil, ArenaRules.CinderWard },
        policy = "careful",
        lineTypes = new[] { "BurnDamage", "AttackSpeed", "MaxHealth" },
    };

    private static BuildData With(Action<BuildData> change)
    {
        BuildData data = Vanguard();
        change(data);
        return data;
    }

    [Test]
    public void GoodBuildsAreTakenAsTheyAre()
    {
        foreach (BuildData data in new[] { Vanguard(), Ilya() })
        {
            (ArenaBuild? build, string? refused) = RankedBuilds.Check(data, Rules);
            Assert.That(refused, Is.Null);
            BuildData back = RankedBuilds.Data(build!);
            Assert.That(RankedBuilds.ToJson(back), Is.EqualTo(RankedBuilds.ToJson(data)), "ids, order and policy kept exactly");
        }
    }

    // Everything the game's resolver would repair is refused here.
    [Test]
    public void EveryRepairIsARefusal()
    {
        var cases = new Dictionary<string, BuildData?>
        {
            ["no build"] = null,
            ["unknown hero"] = With(d => d.heroId = "hero_nobody"),
            ["empty hero"] = With(d => d.heroId = ""),
            ["unknown weapon"] = With(d => d.weaponId = "weapon_nothing"),
            ["a weapon Ilya cannot carry"] = new BuildData { heroId = ArenaRules.Ilya, weaponId = ArenaRules.Sword,
                skillIds = Ilya().skillIds, policy = "careful", lineTypes = Ilya().lineTypes },
            ["two skills"] = With(d => d.skillIds = new[] { ArenaRules.ShieldRush, ArenaRules.ForgeBurst }),
            ["four skills"] = With(d => d.skillIds = new[] { ArenaRules.ShieldRush, ArenaRules.ForgeBurst, ArenaRules.IronResolve, ArenaRules.FlameSigil }),
            ["a duplicate skill"] = With(d => d.skillIds = new[] { ArenaRules.ShieldRush, ArenaRules.ShieldRush, ArenaRules.IronResolve }),
            ["another hero's skill"] = With(d => d.skillIds = new[] { ArenaRules.ShieldRush, ArenaRules.FlameSigil, ArenaRules.IronResolve }),
            ["an unknown skill"] = With(d => d.skillIds = new[] { ArenaRules.ShieldRush, "ability_nothing", ArenaRules.IronResolve }),
            ["a null skill"] = With(d => d.skillIds = new[] { ArenaRules.ShieldRush, null!, ArenaRules.IronResolve }),
            ["no policy"] = With(d => d.policy = ""),
            ["a policy in capitals"] = With(d => d.policy = "Bold"),
            ["two lines"] = With(d => d.lineTypes = new[] { "Damage", "Armour" }),
            ["four lines"] = With(d => d.lineTypes = new[] { "Damage", "Armour", "CritChance", "MaxHealth" }),
            ["a duplicate line"] = With(d => d.lineTypes = new[] { "Damage", "Damage", "Armour" }),
            ["a numeric line"] = With(d => d.lineTypes = new[] { "0", "Armour", "CritChance" }),
            ["a combined line"] = With(d => d.lineTypes = new[] { "Damage, Armour", "MaxHealth", "CritChance" }),
            ["a lower-case line"] = With(d => d.lineTypes = new[] { "damage", "Armour", "CritChance" }),
            ["a line the arena does not read"] = With(d => d.lineTypes = new[] { "Luck", "Armour", "CritChance" }),
            ["the burn line on a hero that does not burn"] = With(d => d.lineTypes = new[] { "BurnDamage", "Armour", "CritChance" }),
        };
        foreach ((string name, BuildData? data) in cases)
        {
            (ArenaBuild? build, string? refused) = RankedBuilds.Check(data, Rules);
            Assert.That(build, Is.Null, name);
            Assert.That(refused, Is.Not.Null.And.Not.Empty, name);
        }
    }

    // Every ranked rival the core generates is a build the check takes as it is: the check is strict, not wrong.
    [Test]
    public void EveryGeneratedRankedRivalPassesTheCheck()
    {
        for (int i = 0; i < 300; i++)
        {
            ArenaBuild rival = ArenaRivals.Ranked(2026, i, Rules);
            (ArenaBuild? build, string? refused) = RankedBuilds.Check(RankedBuilds.Data(rival), Rules);
            Assert.That(refused, Is.Null, $"rival {i}");
            Assert.That(build!.Hash, Is.EqualTo(rival.Hash), $"rival {i}: the same build");
        }
    }

    [Test]
    public async Task ADefenceIsSetReadAndExported()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        HttpResponseMessage none = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/defence", session.token));
        Assert.That(none.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity));
        Assert.That((await none.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.NoDefence));

        HttpResponseMessage set = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = Ilya() }));
        Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        DefenceReply? reply = await set.Content.ReadFromJsonAsync<DefenceReply>(Json);
        Assert.That(RankedBuilds.ToJson(reply!.build), Is.EqualTo(RankedBuilds.ToJson(Ilya())));
        Assert.That(reply.rulesVersion, Is.EqualTo(Rules.Version));
        Assert.That(reply.buildHash, Is.EqualTo(RankedBuilds.HashOf(RankedBuilds.Check(Ilya(), Rules).build!)));

        HttpResponseMessage replaced = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = Vanguard() }));
        Assert.That(replaced.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        HttpResponseMessage read = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/defence", session.token));
        Assert.That(RankedBuilds.ToJson((await read.Content.ReadFromJsonAsync<DefenceReply>(Json))!.build), Is.EqualTo(RankedBuilds.ToJson(Vanguard())));

        HttpResponseMessage export = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account/export", session.token));
        AccountExport? exported = await export.Content.ReadFromJsonAsync<AccountExport>(Json);
        Assert.That(exported!.hasDefence, Is.True);
        Assert.That(exported.defence.heroId, Is.EqualTo(ArenaRules.Vanguard));

        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Delete, "/v1/account", session.token));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(account.playerId), "the defence goes with the account");
    }

    [Test]
    public async Task ARefusedDefenceIs422AndKeepsTheOldOne()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token, new DefenceRequest { build = Ilya() }));
        HttpResponseMessage refused = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = With(d => d.weaponId = "weapon_nothing") }));
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity));
        Assert.That((await refused.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.InvalidBuild));
        HttpResponseMessage read = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/defence", session.token));
        Assert.That((await read.Content.ReadFromJsonAsync<DefenceReply>(Json))!.build.heroId, Is.EqualTo(ArenaRules.Ilya));
        // A handicap has no field to travel in: an extra JSON member is ignored, never read.
        var handicapped = new HttpRequestMessage(HttpMethod.Put, "/v1/arena/defence")
        {
            Content = new StringContent("{\"build\":{\"heroId\":\"hero_vanguard\",\"weaponId\":\"weapon_sword\",\"skillIds\":[\"ability_shield_rush\",\"ability_forge_burst\",\"ability_iron_resolve\"],\"policy\":\"bold\",\"lineTypes\":[\"CritChance\",\"Damage\",\"Armour\"],\"handicap\":500}}",
                System.Text.Encoding.UTF8, "application/json"),
        };
        handicapped.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", session.token);
        HttpResponseMessage taken = await host.Client.SendAsync(handicapped);
        Assert.That(taken.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await taken.Content.ReadAsStringAsync()), Does.Not.Contain("handicap"));
    }

    [Test]
    public void TicketsTurnAtMidnightUtc()
    {
        var late = new DateTimeOffset(2026, 12, 14, 23, 59, 59, TimeSpan.Zero);
        Assert.That(Tickets.Day(late), Is.EqualTo("2026-12-14"));
        Assert.That(Tickets.Day(late.AddSeconds(1)), Is.EqualTo("2026-12-15"));
        Assert.That(Tickets.ResetsAt(late), Is.EqualTo(new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero)));
        // A local time is read as its UTC instant.
        var istanbul = new DateTimeOffset(2026, 12, 15, 1, 30, 0, TimeSpan.FromHours(3));
        Assert.That(Tickets.Day(istanbul), Is.EqualTo("2026-12-14"));
        Assert.That(Tickets.Left(0), Is.EqualTo(5));
        Assert.That(Tickets.Left(7), Is.EqualTo(0));
    }

    [Test]
    public async Task TheTicketsEndpointCountsTheDay()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        IStore store = (IStore)host.App.Services.GetService(typeof(IStore))!;
        store.Write(s => s.UseTicket(account.playerId, Tickets.Day(host.Clock.GetUtcNow())));
        store.Write(s => s.UseTicket(account.playerId, Tickets.Day(host.Clock.GetUtcNow())));
        HttpResponseMessage response = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/tickets", session.token));
        TicketsReply? tickets = await response.Content.ReadFromJsonAsync<TicketsReply>(Json);
        Assert.That((tickets!.ticketsLeft, tickets.ticketsPerDay, tickets.resetsAt), Is.EqualTo((3, 5, "2026-12-15T00:00:00Z")));
        host.Clock.Advance(TimeSpan.FromHours(15)); // 09:30 -> 00:30 the next day, inside the token's 24 hours
        response = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/tickets", session.token));
        Assert.That((await response.Content.ReadFromJsonAsync<TicketsReply>(Json))!.ticketsLeft, Is.EqualTo(5), "a new day");
    }
}
