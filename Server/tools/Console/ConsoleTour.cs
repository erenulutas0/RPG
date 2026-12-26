using System.Globalization;
using System.Text.Json;
using Cryptforge.Arena;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Cryptforge.Server.Console;

// The arena console (docs/73 task 24): every screen of Server/INTEGRATION.md played through the game's own ArenaClient,
// as text. Against a server of its own (in this process, Development: the fake Play Games) or one already running (--url;
// its Play Games steps need the fake, so they are skipped on a server without it). Each step prints its call's outcome;
// the exit code is the number of steps that did not end as the page says they should.
public static class ConsoleTour
{
    private sealed class TextJson : IJson
    {
        private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
        public T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, Options)!;
    }

    // The phone's save of the server's things (INTEGRATION.md, "what the game keeps").
    private sealed class PhoneStore : IClientStore
    {
        private StoredAccount? _account;
        private PendingFight? _pending;
        public StoredAccount LoadAccount() => _account!;
        public void SaveAccount(StoredAccount account) => _account = account;
        public PendingFight LoadPendingFight() => _pending!;
        public void SavePendingFight(PendingFight pending) => _pending = pending;
        public void ClearPendingFight() => _pending = null;
    }

    private sealed class SystemClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public Task Delay(TimeSpan delay, CancellationToken cancellation) => Task.Delay(delay, cancellation);
    }

    private static async Task<ArenaRules> RulesOf(HttpClient http, TextWriter output)
    {
        using var health = JsonDocument.Parse(await http.GetStringAsync("/healthz"));
        int version = health.RootElement.GetProperty("rulesVersion").GetInt32();
        string hash = health.RootElement.GetProperty("rulesHash").GetString()!;
        ArenaRules? named = ServerRules.ForMatch(version, hash);
        output.WriteLine($"the server's rules: {version} ({hash}){(named is null ? ", which this tool does not know: its fights will be refused" : "")}");
        return named ?? ArenaRules.Current;
    }

    public static async Task<int> Run(Uri? url, TextWriter output, string? folder = null)
    {
        WebApplication? server = null;
        bool ownServer = url is null;
        string database = Path.Combine(folder ?? Path.Combine(Path.GetTempPath(), "cryptforge-console"), "console.db");
        if (url is null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(database)!);
            foreach (string f in new[] { database, database + "-wal", database + "-shm" })
            {
                if (File.Exists(f))
                    File.Delete(f);
            }
            server = ServerApp.Build(Array.Empty<string>(), builder =>
            {
                builder.Environment.EnvironmentName = "Development";
                builder.WebHost.UseUrls("http://127.0.0.1:0");
                builder.Configuration["Server:Database"] = database;
                builder.Configuration["Server:RetentionJob"] = "false";
                builder.Configuration["Server:FakePlayGames"] = "true";
            });
            await server.StartAsync();
            url = new Uri(server.Urls.First());
            output.WriteLine($"a server of its own at {url} (Development: Play Games is the fake)");
        }
        int failures = 0;
        void Step(string screen, string call, bool ok, string shown)
        {
            if (!ok)
                failures++;
            output.WriteLine($"{(ok ? "ok  " : "FAIL")} [{screen}] {call}: {shown}");
        }
        string Of<T>(CallResult<T> r) => r.IsOk ? "Ok" : $"{r.Outcome} {r.Status} {r.ErrorCode}".Trim();
        try
        {
            using var http = new HttpClient { BaseAddress = url, Timeout = TimeSpan.FromSeconds(30) };
            // The table the server fights under, not this build's newest: "Server:Rules" may name an older one.
            ArenaRules rules = await RulesOf(http, output);
            var transport = new HttpClientTransport(http);
            var json = new TextJson();
            var phone = new PhoneStore();
            string playGames = FakePlayGamesVerifier.Prefix + "console-" + Guid.NewGuid().ToString("N")[..12];
            var client = new ArenaClient(transport, json, new SystemClock(), phone, new ClientOptions { PlayGamesCode = _ => Task.FromResult(playGames) });

            // The first visit.
            CallResult<HandshakeReply> hello = await client.Handshake("0.1", rules.Version, CoreIdentity.Hex(rules.Hash));
            Step("first visit", "Handshake", hello.IsOk || hello.Outcome == CallOutcome.UpdateRequired,
                hello.IsOk ? $"rules {hello.Value.rulesVersion} ({hello.Value.rulesHash})" : Of(hello) + ": the game shows \"update the app\"");
            AccountCheck check = await client.CheckAccount();
            Step("first visit", "CheckAccount", check.State == AccountState.NoAccount, check.State.ToString());
            CallResult<CreateAccountReply> created = await client.CreateAccount();
            Step("first visit", "CreateAccount", created.IsOk, created.IsOk ? $"{created.Value.displayName} ({created.Value.playerId})" : Of(created));
            CallResult<AccountReply> renamed = await client.RedrawName();
            Step("first visit", "RedrawName", renamed.IsOk, renamed.IsOk ? renamed.Value.displayName : Of(renamed));
            CallResult<AccountReply> linked = await client.LinkPlayGames(playGames);
            Step("first visit", "LinkPlayGames", linked.IsOk || !ownServer, linked.IsOk ? "linked" : Of(linked) + (ownServer ? "" : " (no fake Play Games on that server)"));

            // The defence.
            BuildData build = RankedBuilds.Data(ArenaRivals.Ranked(24, 1, rules));
            CallResult<DefenceReply> defence = await client.SetDefence(build);
            Step("defence", "SetDefence", defence.IsOk, defence.IsOk ? $"{build.heroId}, {build.weaponId}, {string.Join("/", build.skillIds)}" : Of(defence));
            CallResult<DefenceReply> refused = await client.SetDefence(new BuildData { heroId = "hero_nobody" });
            Step("defence", "SetDefence (a bad build)", refused.Outcome == CallOutcome.Refused && refused.ErrorCode == ErrorCodes.InvalidBuild,
                Of(refused) + ": the game shows the message, keeps the old defence");

            // The offers.
            CallResult<TicketsReply> tickets = await client.Tickets();
            Step("offers", "Tickets", tickets.IsOk, tickets.IsOk ? $"{tickets.Value.ticketsLeft} of {tickets.Value.ticketsPerDay}, new at {tickets.Value.resetsAt}" : Of(tickets));
            CallResult<OpponentsReply> offer = await client.Opponents();
            Step("offers", "Opponents", offer.IsOk && offer.Value.opponents.Length > 0,
                offer.IsOk ? string.Join(", ", offer.Value.opponents.Select(o => o.displayName + (o.isRival ? " (rival)" : ""))) : Of(offer));

            // The fight and its replay.
            if (offer.IsOk && offer.Value.opponents.Length > 0)
            {
                CallResult<FightReply> fight = await client.Fight(new FightRequest
                {
                    offerId = offer.Value.offerId, opponentId = offer.Value.opponents[0].opponentId, build = build,
                    rulesVersion = rules.Version, rulesHash = CoreIdentity.Hex(rules.Hash),
                });
                Step("fight", "Fight", fight.IsOk, fight.IsOk
                    ? $"{fight.Value.winner} {fight.Value.attackerRounds}-{fight.Value.defenderRounds}, why {string.Join(", ", fight.Value.why)}, {fight.Value.ticketsLeft} tickets left"
                    : Of(fight));
                Step("fight", "pending fight cleared", !client.HasPendingFight, client.HasPendingFight ? "still pending" : "nothing pending");
                if (fight.IsOk)
                {
                    CallResult<FightReply> again = await client.FightById(fight.Value.fightId);
                    bool same = again.IsOk && again.Value.fingerprint == fight.Value.fingerprint;
                    DuelLog log = EventLogCodec.Decode(Convert.FromBase64String(again.Value.eventLog));
                    Step("replay", "FightById + the event log", same && log.Events.Count > 0,
                        $"{log.Events.Count} events, the first {string.Join(", ", log.Events.Take(3).Select(e => $"r{e.Round} t{e.Tick} {e.Kind}"))}");
                }
                CallResult<FightHistoryReply> history = await client.FightHistory();
                Step("replay", "FightHistory", history.IsOk, history.IsOk ? $"{history.Value.fights.Length} fights, more: {history.Value.nextCursor.Length > 0}" : Of(history));
            }

            // The league and its claims.
            CallResult<LeagueReply> league = await client.League();
            Step("league", "League", league.IsOk, league.IsOk
                ? $"season {league.Value.seasonId} week {league.Value.weekOfSeason}, {league.Value.league}, {league.Value.standings.Length} in the group, ends {league.Value.weekEndsAt}"
                : Of(league));
            CallResult<ClaimsReply> claims = await client.Claims();
            Step("claims", "Claims", claims.IsOk, claims.IsOk ? $"{claims.Value.claims.Length} (a claim comes when a week closes)" : Of(claims));
            foreach (ClaimView claim in claims.IsOk ? claims.Value.claims : Array.Empty<ClaimView>())
            {
                CallResult<ClaimView> collected = await client.Collect(claim.claimId);
                Step("claims", "Collect " + claim.claimId, collected.IsOk, collected.IsOk ? "granted once by its id" : Of(collected));
            }

            // The save backup.
            byte[] save = new byte[1024];
            new Random(24).NextBytes(save);
            CallResult<SaveUploadReply> uploaded = await client.UploadSave(0, save);
            Step("save backup", "UploadSave", uploaded.IsOk, uploaded.IsOk ? $"revision {uploaded.Value.header.revision}" : Of(uploaded));
            byte[] other = (byte[])save.Clone();
            other[0] ^= 1;
            // Another save on the same old base: another phone's, or this one's before it downloaded (the same bytes again
            // would be the same upload, answered as it was).
            CallResult<SaveUploadReply> stale = await client.UploadSave(0, other);
            Step("save backup", "UploadSave (an old base)", stale.ErrorCode == ErrorCodes.SaveConflict,
                Of(stale) + ": the game shows both and lets the player choose");
            CallResult<SaveDownloadReply> downloaded = await client.DownloadSave();
            Step("save backup", "DownloadSave", downloaded.IsOk, downloaded.IsOk ? $"revision {downloaded.Value.header.revision}" : Of(downloaded));

            // A new phone, by Play Games.
            if (linked.IsOk)
            {
                var newPhone = new ArenaClient(transport, json, new SystemClock(), new PhoneStore(), new ClientOptions { PlayGamesCode = _ => Task.FromResult(playGames) });
                AccountCheck found = await newPhone.CheckAccount(playGames);
                Step("first visit", "CheckAccount on a new phone", found.State == AccountState.PlayGamesAccountFound,
                    $"{found.State}: {found.PlayGamesPlayerId}");
                if (found.State == AccountState.PlayGamesAccountFound)
                {
                    newPhone.UsePlayGamesAccount(found);
                    CallResult<AccountReply> mine = await newPhone.Account();
                    Step("first visit", "Account on the new phone", mine.IsOk && mine.Value.playerId == created.Value.playerId, mine.IsOk ? mine.Value.displayName : Of(mine));
                }
            }

            // Delete my account.
            CallResult<AccountExport> export = await client.Export();
            Step("delete my account", "Export", export.IsOk, export.IsOk ? "everything the server holds, one document" : Of(export));
            CallResult<Empty> deleted = await client.DeleteAccount();
            Step("delete my account", "DeleteAccount", deleted.IsOk, Of(deleted));
            AccountCheck gone = await client.CheckAccount();
            Step("delete my account", "CheckAccount afterwards", gone.State == AccountState.Lost || gone.State == AccountState.NoAccount, gone.State.ToString());
        }
        catch (HttpRequestException e)
        {
            failures++;
            output.WriteLine($"FAIL no server at {url}: {e.GetType().Name}");
        }
        finally
        {
            if (server is not null)
            {
                await server.StopAsync();
                await server.DisposeAsync();
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            }
        }
        output.WriteLine(failures == 0 ? "every step as INTEGRATION.md says" : $"{failures} step(s) not as INTEGRATION.md says");
        return failures;
    }
}
