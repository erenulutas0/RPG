using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cryptforge.Arena;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using PhoneOne.Client;
using PhoneOne.Contracts;

namespace Cryptforge.Server.Tests;

// LIST-8 task 144 (docs/273): the first phone against today's server. PhoneOne/ is the phone's whole side of the wire as it goes out, contracts
// and client, copied and renamed; it plays its days here, and what it can no longer do fails with the thing it could do. GoldenMessagesTests
// names the message that changed; this says what a player loses by it.
public sealed class FrozenPhoneTests
{
    private static readonly string[] Sources = { "Contracts", "Client" };
    private const string Head = "// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.\n#nullable disable\n#pragma warning disable\n";

    // SHA-256 over the copy, file by file. It changes with FreezeThePhone alone, and never again once a build with the arena is out.
    private const string Frozen = "C71762533BADA8182F45FC0F2A0C6D34A47D9148C91FB50C6588B43ED711D062";

    private static string Folder(params string[] parts)
    {
        string dir = TestContext.CurrentContext.TestDirectory;
        while (!File.Exists(Path.Combine(dir, "Server", "Cryptforge.Server.sln")))
            dir = Path.GetDirectoryName(dir) ?? throw new DirectoryNotFoundException("Server/");
        return Path.Combine(new[] { dir, "Server" }.Concat(parts).ToArray());
    }

    private static string Lines(string text) => text.Replace("\r\n", "\n");

    private static string Copy(string source) => Head + Regex.Replace(Lines(File.ReadAllText(source)), @"\bCryptforge\.Server\.(Contracts|Client)\b", "PhoneOne.$1");

    private static IEnumerable<(string From, string To)> Files() => Sources.SelectMany(s =>
        Directory.GetFiles(Folder("src", s), "*.cs").OrderBy(f => f, StringComparer.Ordinal).Select(f => (f, Folder("tests", "PhoneOne", s, Path.GetFileName(f)))));

    private static string HashOfTheCopy()
    {
        var all = new StringBuilder();
        foreach (string folder in Sources)
            foreach (string file in Directory.GetFiles(Folder("tests", "PhoneOne", folder), "*.cs").OrderBy(Path.GetFileName, StringComparer.Ordinal))
                all.Append(folder).Append('/').Append(Path.GetFileName(file)).Append('\n').Append(Lines(File.ReadAllText(file)));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(all.ToString())));
    }

    [Test, Explicit("docs/273: copies today's contracts and client into PhoneOne/, and prints the hash to pin; only while no build with the arena is out.")]
    public void FreezeThePhone()
    {
        foreach ((string from, string to) in Files())
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.WriteAllText(to, Copy(from));
        }
        TestContext.Progress.WriteLine("Frozen = " + HashOfTheCopy());
    }

    [Test]
    public void NobodyHasEditedTheFrozenPhone()
    {
        Assert.That(HashOfTheCopy(), Is.EqualTo(Frozen),
            "Server/tests/PhoneOne is what is already in players' hands: an edit there changes no phone and hides what breaks on them. Put it back, and mend the server.");
    }

    // Turned to true with the last FreezeThePhone, on the day the first build with the arena leaves the house. Until then a phone frozen earlier
    // than the sources would be guarded here and never have been in anybody's hands.
    private static readonly bool Shipped = false;

    [Test]
    public void UntilItShipsTheFrozenPhoneIsTodays()
    {
        if (Shipped)
            Assert.Pass("the first phone is out: its copy stays as it went, whatever becomes of the sources");
        foreach ((string from, string to) in Files())
            Assert.That(File.Exists(to) && Lines(File.ReadAllText(to)) == Copy(from), Is.True,
                Path.GetFileName(from) + " has changed since the phone was frozen, and no phone is out yet: run FreezeThePhone by name, pin its hash, commit");
    }

    // ---- What the phone needs of its game: a network, JSON, a clock, a store. ----

    private sealed class Net : ITransport
    {
        private readonly HttpClientTransport _inner;
        public int LoseAnswers;
        public readonly List<(string Call, int Status)> Seen = new();

        public Net(HttpClient http) => _inner = new HttpClientTransport(http);

        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            TransportResponse response = await _inner.Send(request, cancellation);
            Seen.Add((request.Method + " " + request.Path, response.Status));
            if (LoseAnswers > 0)
            {
                LoseAnswers--;
                throw new TransportException("the answer was lost");
            }
            return response;
        }
    }

    // As Unity's JsonUtility reads: fields it does not know are left alone, those it misses keep their first value.
    private sealed class TextJson : IJson
    {
        private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
        public T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;
    }

    private sealed class HostClock : IClock
    {
        private readonly FakeClock _clock;
        public HostClock(FakeClock clock) => _clock = clock;
        public DateTimeOffset UtcNow => _clock.GetUtcNow();

        public Task Delay(TimeSpan delay, CancellationToken cancellation)
        {
            _clock.Advance(delay);
            return Task.CompletedTask;
        }
    }

    private sealed class Store : IClientStore
    {
        private StoredAccount? _account;
        private PendingFight? _pending;
        public StoredAccount LoadAccount() => _account!;
        public void SaveAccount(StoredAccount account) => _account = account;
        public PendingFight LoadPendingFight() => _pending!;
        public void SavePendingFight(PendingFight pending) => _pending = pending;
        public void ClearPendingFight() => _pending = null;
    }

    private sealed record Phone(ArenaClient Client, Net Net, Store Store);

    private static Phone New(TestHost host, ClientOptions? options = null)
    {
        var net = new Net(host.Client);
        var store = new Store();
        return new Phone(new ArenaClient(net, new TextJson(), new HostClock(host.Clock), store, options!), net, store);
    }

    private static T Got<T>(CallResult<T> result, string what)
    {
        Assert.That(result.IsOk, Is.True, $"the first phone can no longer {what}: {result.Outcome} {result.Status} {result.ErrorCode} {result.Message}");
        return result.Value;
    }

    // A build of today's table in the first phone's words. The table itself may change: the gate (426) then asks for an update.
    private static BuildData Build()
    {
        Contracts.BuildData today = DefenceTicketTests.Vanguard();
        return new BuildData { heroId = today.heroId, weaponId = today.weaponId, skillIds = today.skillIds, policy = today.policy, lineTypes = today.lineTypes };
    }

    private static FightRequest Against(OpponentsReply offer, int card) => new()
    {
        offerId = offer.offerId, opponentId = offer.opponents[card].opponentId, build = Build(),
        rulesVersion = CoreIdentity.PinnedRulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.PinnedRulesHash),
    };

    [Test]
    public async Task TheFirstPhoneStillPlaysItsWeek()
    {
        await using TestHost host = await TestHost.Start();
        Phone phone = New(host);
        HandshakeReply hello = Got(await phone.Client.Handshake("1.0", CoreIdentity.PinnedRulesVersion, CoreIdentity.Hex(CoreIdentity.PinnedRulesHash)), "say hello");
        Assert.That(hello.wireVersion, Is.EqualTo(WireVersion.Current), "the wire's version is raised only when every older phone is to be shut out");
        Assert.That(DateTimeOffset.Parse(hello.serverTime, System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(host.Clock.GetUtcNow()));

        CreateAccountReply made = Got(await phone.Client.CreateAccount(), "make an account");
        AccountReply me = Got(await phone.Client.Account(), "read its account");
        Assert.That((me.playerId, me.displayName), Is.EqualTo((made.playerId, made.displayName)));
        Assert.That(Got(await phone.Client.RedrawName(), "draw another name").displayName, Is.Not.Empty);
        Got(await phone.Client.RenewSecret(), "renew its secret");
        Got(await phone.Client.Account(), "sign in with the new secret");

        Assert.That((await phone.Client.Opponents()).ErrorCode, Is.EqualTo(ErrorCodes.NoDefence), "it asks for a defence first, by this code");
        DefenceReply defence = Got(await phone.Client.SetDefence(Build()), "set its defence");
        Assert.That(defence.build.heroId, Is.EqualTo(Build().heroId));
        TicketsReply tickets = Got(await phone.Client.Tickets(), "read its tickets");
        Assert.That(tickets.ticketsLeft, Is.EqualTo(tickets.ticketsPerDay));

        OpponentsReply offer = Got(await phone.Client.Opponents(), "be offered opponents");
        Assert.That(offer.opponents, Has.Length.GreaterThanOrEqualTo(1));
        // An answer lost on the way: the same fight comes back, once.
        phone.Net.LoseAnswers = 1;
        FightReply fight = Got(await phone.Client.Fight(Against(offer, 0)), "fight, its first answer lost");
        Assert.That(fight.ticketsLeft, Is.EqualTo(tickets.ticketsPerDay - 1), "one ticket for one fight");
        Assert.That(new[] { "attacker", "defender", "draw" }, Does.Contain(fight.winner));
        Assert.That(Cryptforge.Server.Rules.EventLogCodec.Decode(Convert.FromBase64String(fight.eventLog)).Events, Is.Not.Empty);
        Assert.That(fight.eventLogVersion, Is.InRange(1, 3), "the first phone reads event logs of versions 1 to 3 and no later one");
        Assert.That(Got(await phone.Client.FightById(fight.fightId), "read a fight again").fingerprint, Is.EqualTo(fight.fingerprint));
        FightHistoryReply history = Got(await phone.Client.FightHistory(), "read its fights");
        Assert.That(history.fights.Single().fightId, Is.EqualTo(fight.fightId));
        while ((await phone.Client.Tickets()).Value.ticketsLeft > 0)
            Got(await phone.Client.Fight(Against(Got(await phone.Client.Opponents(refresh: true), "ask for others"), 0)), "fight on");
        CallResult<FightReply> sixth = await phone.Client.Fight(Against(Got(await phone.Client.Opponents(), "read its offer"), 0));
        Assert.That((sixth.Outcome, sixth.ErrorCode), Is.EqualTo((CallOutcome.Refused, ErrorCodes.TicketEmpty)), "the day is spent, by this code");
        Assert.That(phone.Client.HasPendingFight, Is.False, "and the phone lets go of the fight");
        LeagueReply league = Got(await phone.Client.League(), "read its league");
        Assert.That(league.standings.Count(row => row.isMe), Is.EqualTo(1));

        // Its save, and a second phone that was faster.
        byte[] save = Encoding.UTF8.GetBytes(new string('{', 3000));
        Assert.That((await phone.Client.DownloadSave()).ErrorCode, Is.EqualTo(ErrorCodes.NotFound), "no save yet, by this code");
        Assert.That(Got(await phone.Client.UploadSave(0, save), "back up its save").header.revision, Is.EqualTo(1));
        CallResult<SaveUploadReply> stale = await phone.Client.UploadSave(0, Encoding.UTF8.GetBytes("another"));
        Assert.That((stale.ErrorCode, stale.Conflict?.server.revision), Is.EqualTo((ErrorCodes.SaveConflict, 1L)), "both sides of a conflict come back");
        Assert.That(Convert.FromBase64String(Got(await phone.Client.DownloadSave(), "fetch its save").data), Is.EqualTo(save));

        // The week turns; the token has died long since.
        host.Clock.Advance(TimeSpan.FromDays(8));
        Got(await phone.Client.Claims(), "read its rewards a week later");
        Assert.That(Got(await phone.Client.Export(), "export what is held of it").fights, Has.Length.EqualTo(tickets.ticketsPerDay));
        Got(await phone.Client.SignOutEverywhere(), "sign out everywhere");
        Got(await phone.Client.DeleteAccount(), "delete its account");
        Assert.That((await phone.Client.Account()).Outcome, Is.EqualTo(CallOutcome.SignedOut), "a deleted account reads as signed out, not as an error");
    }

    // Twenty phones fill a group, so no made-up rival stands in it, and whoever won it is paid - by the server's own closing of the week.
    [Test]
    public async Task TheFirstPhoneStillGetsTheRewardOfAWeekItWon()
    {
        await using TestHost host = await TestHost.Start();
        var phones = new List<Phone>();
        for (int i = 0; i < Leagues.FillTo; i++)
        {
            Phone phone = New(host);
            Got(await phone.Client.CreateAccount(), "make an account");
            Got(await phone.Client.SetDefence(Build()), "set its defence");
            phones.Add(phone);
        }
        foreach (Phone phone in phones)
            Got(await phone.Client.Fight(Against(Got(await phone.Client.Opponents(), "be offered opponents"), 0)), "fight");
        Phone? first = null;
        foreach (Phone phone in phones)
        {
            LeagueReply league = Got(await phone.Client.League(), "read its league");
            Assert.That(league.standings, Has.Length.EqualTo(Leagues.FillTo));
            Assert.That(league.standings.Select(row => row.points), Is.Ordered.Descending, "the first phone shows the table as it comes: the first moveCount rise, the last fall");
            if (league.standings[0].isMe)
                first = phone;
        }
        Assert.That(first, Is.Not.Null, "one of the twenty stands first, and each finds itself by isMe");
        host.Clock.Advance(TimeSpan.FromDays(8));
        ClaimsReply claims = Got(await first!.Client.Claims(), "read its rewards a week later");
        Assert.That(claims.claims, Is.Not.Empty, "who won the lowest league's week is paid");
        ClaimView paid = Got(await first.Client.Collect(claims.claims[0].claimId), "collect a reward");
        Assert.That(paid.collected, Is.True);
        Assert.That(paid.items.Select(i => i.id), Is.SubsetOf(new[] { "forge_seal", "efsun_scroll" }), "the two rewards of a week the first phone knows");
        Assert.That(paid.items.Sum(i => i.count), Is.Positive);
    }

    // Who won is told by the rounds in the same answer; each side must have won once, or a changed word would pass by luck (it did, by one fight in two).
    [Test]
    public async Task ItKnowsWhoWonWhicheverSideThatIs()
    {
        await using TestHost host = await TestHost.Start();
        Phone phone = New(host);
        Got(await phone.Client.CreateAccount(), "make an account");
        Got(await phone.Client.SetDefence(Build()), "set its defence");
        var seen = new HashSet<string>();
        for (int day = 0; day < 40 && !(seen.Contains("attacker") && seen.Contains("defender")); day++)
        {
            for (int ticket = 0; ticket < Tickets.PerDay; ticket++)
            {
                FightReply fight = Got(await phone.Client.Fight(Against(Got(await phone.Client.Opponents(refresh: true), "ask for others"), 0)), "fight");
                Assert.That(fight.winner, Is.EqualTo(fight.attackerRounds > fight.defenderRounds ? "attacker" : fight.attackerRounds < fight.defenderRounds ? "defender" : "draw"));
                seen.Add(fight.winner);
            }
            host.Clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.That(seen, Is.SupersetOf(new[] { "attacker", "defender" }), "two hundred fights and one side never won: is the word still the same?");
    }

    // A fight is kept ninety days and stays whole as long: the first phone cannot show one without its events.
    [Test]
    public async Task AFightOfLongAgoStillPlays()
    {
        await using TestHost host = await TestHost.Start();
        Phone phone = New(host);
        Got(await phone.Client.CreateAccount(), "make an account");
        Got(await phone.Client.SetDefence(Build()), "set its defence");
        FightReply fight = Got(await phone.Client.Fight(Against(Got(await phone.Client.Opponents(), "be offered opponents"), 0)), "fight");
        host.Clock.Advance(Cryptforge.Server.Host.Retention.FightsKept - TimeSpan.FromDays(1));
        host.App.Services.GetRequiredService<Cryptforge.Server.Host.Retention>().Run();
        FightReply again = Got(await phone.Client.FightById(fight.fightId), "read a fight of three months ago");
        again.ticketsLeft = fight.ticketsLeft;
        Assert.That(new TextJson().Write(again), Is.EqualTo(new TextJson().Write(fight)));
    }

    // Every answer to a fight was lost, and the phone is opened again two days later: the fight was fought, the ticket spent, and it is shown.
    [Test]
    public async Task AFightWhoseAnswersWereLostIsShownDaysLater()
    {
        await using TestHost host = await TestHost.Start();
        Phone phone = New(host);
        Got(await phone.Client.CreateAccount(), "make an account");
        Got(await phone.Client.SetDefence(Build()), "set its defence");
        FightRequest request = Against(Got(await phone.Client.Opponents(), "be offered opponents"), 0);
        phone.Net.LoseAnswers = new ClientOptions().MaxAttempts;
        Assert.That((await phone.Client.Fight(request)).IsOk, Is.False);
        Assert.That(phone.Client.HasPendingFight, Is.True);
        host.Clock.Advance(TimeSpan.FromDays(2));
        FightReply shown = Got(await phone.Client.ResumePendingFight(), "be shown a fight whose answer was lost two days ago");
        Assert.That(shown.defender.playerId.Length > 0 || shown.defender.isRival, Is.True);
        Assert.That(phone.Client.HasPendingFight, Is.False);
        Assert.That(Got(await phone.Client.FightHistory(), "read its fights").fights, Has.Length.EqualTo(1), "asked five times, fought once");
    }

    [Test]
    public async Task TheFirstPhoneStillFindsItsAccountByPlayGames()
    {
        await using TestHost host = await TestHost.Start(configure: b => b.Services.AddSingleton<IPlayGamesVerifier>(new FakePlayGamesVerifier()));
        Phone old = New(host);
        string player = Got(await old.Client.CreateAccount(), "make an account").playerId;
        Assert.That(Got(await old.Client.LinkPlayGames("fake-play-games:one"), "link Play Games").playGamesLinked, Is.True);
        Phone fresh = New(host, new ClientOptions { PlayGamesCode = _ => Task.FromResult("fake-play-games:one") });
        AccountCheck found = await fresh.Client.CheckAccount("fake-play-games:one");
        Assert.That((found.State, found.PlayGamesPlayerId), Is.EqualTo((AccountState.PlayGamesAccountFound, player)));
        fresh.Client.UsePlayGamesAccount(found);
        Assert.That(Got(await fresh.Client.Account(), "go on on a new phone").playerId, Is.EqualTo(player));
    }

    // The table of the arena changes with every balance; the phone of yesterday must then be told to update, and lose the arena only.
    // The way round it (docs/273 section 4), with nothing new on the wire: an app that carries the coming table next to today's asks with the one, and if
    // that is refused, with the other. Then the server's table can change on a day when most phones already know both.
    [TestCase("current")]
    [TestCase("release")]
    public async Task APhoneThatCarriesTwoTablesPlaysOnEitherSideOfTheChange(string server)
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:Rules"] = server);
        Phone phone = New(host);
        ArenaRules? agreed = null;
        foreach (ArenaRules table in new[] { ArenaRules.FirstRelease, ArenaRules.Current })
            if (agreed is null && (await phone.Client.Handshake("1.1", table.Version, CoreIdentity.Hex(table.Hash))).Outcome == CallOutcome.Ok)
                agreed = table;
        Assert.That(agreed, Is.SameAs(ServerRules.Named(server)));
        Got(await phone.Client.CreateAccount(), "make an account");
        Got(await phone.Client.SetDefence(Build()), "set its defence");
        FightRequest fight = Against(Got(await phone.Client.Opponents(), "be offered opponents"), 0);
        (fight.rulesVersion, fight.rulesHash) = (agreed!.Version, CoreIdentity.Hex(agreed.Hash));
        Assert.That(Got(await phone.Client.Fight(fight), "fight under the server's table").rulesVersion, Is.EqualTo(agreed.Version));
    }

    [Test]
    public async Task APhoneWithYesterdaysTableLosesTheArenaAndNothingElse()
    {
        await using TestHost host = await TestHost.Start();
        Phone phone = New(host);
        Assert.That((await phone.Client.Handshake("1.0", CoreIdentity.PinnedRulesVersion - 1, "0000000000000000")).Outcome, Is.EqualTo(CallOutcome.UpdateRequired));
        Got(await phone.Client.CreateAccount(), "make an account though its table is old");
        Got(await phone.Client.SetDefence(Build()), "set a defence");
        FightRequest old = Against(Got(await phone.Client.Opponents(), "be offered opponents"), 0);
        old.rulesHash = "0000000000000000";
        Assert.That((await phone.Client.Fight(old)).Outcome, Is.EqualTo(CallOutcome.UpdateRequired));
        Assert.That(phone.Client.HasPendingFight, Is.False);
        Assert.That(Got(await phone.Client.UploadSave(0, new byte[] { 1, 2, 3 }), "back up its save, though its table is old").header.revision, Is.EqualTo(1));
        Got(await phone.Client.DeleteAccount(), "delete its account, though its table is old");
    }

    // The whole wire of a phone that is older or newer than anything known: whatever it says of itself, the answer is the one that asks for an update.
    [TestCase("{\"appVersion\":\"1.0\",\"wireVersion\":0,\"rulesVersion\":0,\"rulesHash\":\"\"}")]
    [TestCase("{\"appVersion\":\"1.0\",\"wireVersion\":2,\"rulesVersion\":99,\"rulesHash\":\"FFFFFFFFFFFFFFFF\",\"somethingNew\":{\"a\":[1]}}")]
    [TestCase("{\"appVersion\":\"99.0\"}")]
    public async Task WhoeverKnocksIsToldToUpdateInWordsTheFirstPhoneReads(string body)
    {
        await using TestHost host = await TestHost.Start();
        HttpResponseMessage answer = await host.Client.PostAsync("/v1/handshake", new StringContent(body, Encoding.UTF8, "application/json"));
        ErrorReply error = new TextJson().Read<ErrorReply>(await answer.Content.ReadAsStringAsync());
        Assert.That(((int)answer.StatusCode, error.code), Is.EqualTo((426, ErrorCodes.UpdateRequired)));
    }
}
