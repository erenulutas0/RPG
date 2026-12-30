using System.Globalization;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// Accounts and sessions (docs/73 task 04).
public static class AccountEndpoints
{
    public static void MapAccounts(this WebApplication app)
    {
        // A new account: a player id, a secret shown once, a drawn name.
        app.MapPost("/v1/accounts", async (HttpContext context, IStore store, TimeProvider clock, StorageGuard storage) =>
        {
            // At 90 % of the ceiling (task 42g): the rest is kept for the uploads of the players already here.
            if (storage.AccountsFull)
                return Operations.StorageFull();
            string playerId = Credentials.NewPlayerId();
            string secret = Credentials.NewSecret();
            string name = DisplayNames.Draw();
            await store.WriteAsync(s =>
            {
                s.InsertPlayer(new PlayerRecord(playerId, name, clock.GetUtcNow(), Credentials.Hash(secret)));
                return 0;
            }, context.RequestAborted);
            Operations.CountAccount();
            return Results.Json(new CreateAccountReply { playerId = playerId, secret = secret, displayName = name },
                statusCode: StatusCodes.Status201Created);
        }).RequireRateLimiting(Limits.Accounts);

        // The secret for a 24-hour token. An unknown player and a wrong secret are the same 401, after the same work.
        app.MapPost("/v1/sessions", async (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (SessionRequest? request, IResult? error) = await JsonBody.Read<SessionRequest>(context);
            if (error is not null)
                return error;
            PlayerRecord? player = Credentials.IsPlayerId(request!.playerId)
                ? store.Read(s => s.FindPlayer(request.playerId))
                : null;
            // Compare against a dummy hash when there is no player, so both paths cost the same.
            bool matches = Credentials.Matches(request.secret ?? "", player?.SecretHash ?? DummyHash);
            if (player is null || !matches || player.SecretHash.Length == 0)
                return Auth.Refused();
            // Asked again where the session is written: a secret replaced meanwhile starts no session.
            SessionReply? session = await Issue(store, clock, player.PlayerId, s => s.FindPlayer(player.PlayerId)?.SecretHash == player.SecretHash,
                context.RequestAborted);
            return session is null ? Auth.Refused() : Results.Json(session);
        }).RequireRateLimiting(Limits.Sessions);

        // Signs a Play Games-linked account in.
        app.MapPost("/v1/sessions/play-games", async (HttpContext context, IStore store, TimeProvider clock, IPlayGamesVerifier verifier) =>
        {
            (PlayGamesRequest? request, IResult? error) = await JsonBody.Read<PlayGamesRequest>(context);
            if (error is not null)
                return error;
            string? playGamesId = verifier.Verify(request!.authCode ?? "");
            string? hash = playGamesId is null ? null : Credentials.Hash(playGamesId);
            string? playerId = hash is null ? null : store.Read(s => s.FindPlayerByPlayGames(hash));
            SessionReply? session = playerId is null
                ? null
                : await Issue(store, clock, playerId, s => s.FindPlayerByPlayGames(hash!) == playerId, context.RequestAborted);
            if (session is not null)
                return Results.Json(session);
            // Told only to whoever holds a good code of that Play Games account, and about no other: a phone that asked for a
            // deletion and lost the answer learns here that it is done (task 178).
            return hash is null ? Auth.Refused() : ApiErrors.Reply(ErrorCodes.PlayGamesUnlinked, "No account is linked to this Play Games account.");
        }).RequireRateLimiting(Limits.Sessions);

        // Signs out: this token is revoked.
        app.MapDelete("/v1/sessions", async (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            await store.WriteAsync(s =>
            {
                s.RevokeSession(caller!.TokenHash, clock.GetUtcNow());
                return 0;
            }, context.RequestAborted);
            return Results.NoContent();
        });

        // Signs out every session of the player, this one too: the answer to a token that may have been stolen (task 16).
        app.MapDelete("/v1/sessions/all", async (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            await store.WriteAsync(s =>
            {
                s.RevokeSessions(caller!.PlayerId, clock.GetUtcNow());
                return 0;
            }, context.RequestAborted);
            return Results.NoContent();
        });

        // A new secret the phone made, for the current one: the old secret and every session stop working at once - the
        // answer to a secret or token that may have been stolen (task 16). The current secret is required, so a stolen
        // token alone cannot lock the owner out; the same request again is answered OK, so a lost answer can be resent.
        app.MapPost("/v1/account/secret", async (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            (RenewSecretRequest? request, IResult? bodyError) = await JsonBody.Read<RenewSecretRequest>(context);
            if (bodyError is not null)
                return bodyError;
            if (!Credentials.IsSecretOrToken(request!.newSecret))
                return ApiErrors.Reply(ErrorCodes.BadRequest, "newSecret must be 64 lowercase hex digits.");
            bool renewed = await store.WriteAsync(s =>
            {
                PlayerRecord? player = s.FindPlayer(caller!.PlayerId);
                if (player is null)
                    return false;
                if (Credentials.Matches(request.newSecret, player.SecretHash))
                    return true;
                if (!Credentials.Matches(request.secret ?? "", player.SecretHash))
                    return false;
                s.SetSecretHash(caller.PlayerId, Credentials.Hash(request.newSecret));
                s.RevokeSessions(caller.PlayerId, clock.GetUtcNow());
                return true;
            }, context.RequestAborted);
            return renewed ? Results.NoContent() : Auth.Refused();
        }).RequireRateLimiting(Limits.Sessions);

        app.MapGet("/v1/account", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            PlayerRecord? player = store.Read(s => s.FindPlayer(caller!.PlayerId));
            return player is null ? Auth.Refused() : Results.Json(View(player));
        });

        // A new name, drawn from the word list. The player cannot type one, nor draw until a wanted one comes: a few a UTC day
        // (DisplayNames.DrawsPerDay). A phone reads the refusal as it reads any limit's, with the seconds until the next day.
        app.MapPost("/v1/account/name", async (HttpContext context, IStore store, TimeProvider clock, IConfiguration configuration) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            int perDay = Limits.Settings.From(configuration).NamesPerDay;
            DateTimeOffset now = clock.GetUtcNow();
            string day = Tickets.Day(now), name = DisplayNames.Draw();
            // Asked and counted in one write: many calls at once draw no more than one after another.
            (PlayerRecord? player, IResult? signedOut) = await Auth.Write(store, clock, caller!, s =>
            {
                if (s.NamesDrawnOn(caller!.PlayerId, day) >= perDay)
                    return null;
                s.CountNameDrawn(caller.PlayerId, day);
                s.SetDisplayName(caller.PlayerId, name);
                return s.FindPlayer(caller.PlayerId);
            }, context.RequestAborted);
            if (signedOut is not null)
                return signedOut;
            if (player is not null)
                return Results.Json(View(player));
            context.Response.Headers.RetryAfter = ((int)Math.Ceiling((Tickets.ResetsAt(now) - now).TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            return ApiErrors.Reply(ErrorCodes.RateLimited, $"{perDay} names a day; the next one tomorrow (UTC).");
        });

        // Links the signed-in account to a Play Games account. One Play Games account links one player. A link is a sign-in
        // for good and a way to delete the account, so a token alone, which may be stolen, makes none (THREATS.md T58).
        app.MapPost("/v1/account/play-games", async (HttpContext context, IStore store, TimeProvider clock, IPlayGamesVerifier verifier) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            (LinkPlayGamesRequest? request, IResult? bodyError) = await JsonBody.Read<LinkPlayGamesRequest>(context);
            if (bodyError is not null)
                return bodyError;
            string? playGamesId = verifier.Verify(request!.authCode ?? "");
            if (playGamesId is null)
                return ApiErrors.Reply(ErrorCodes.Unauthorized, "Play Games did not accept this code.");
            string hash = Credentials.Hash(playGamesId);
            ((PlayerRecord? player, bool taken), IResult? signedOut) = await Auth.Write(store, clock, caller!, s =>
            {
                string? owner = s.FindPlayerByPlayGames(hash);
                if (owner is not null && owner != caller!.PlayerId)
                    return ((PlayerRecord?)null, true);
                // A link is never replaced (task 16). The same one again needs no secret: a phone signed in by it has none.
                PlayerRecord me = s.FindPlayer(caller!.PlayerId)!;
                if (me.PlayGamesIdHash is not null)
                    return me.PlayGamesIdHash == hash ? (me, false) : (null, true);
                if (!Credentials.Matches(request.secret ?? "", me.SecretHash))
                    return (null, false);
                s.SetPlayGames(caller!.PlayerId, hash);
                return (s.FindPlayer(caller.PlayerId), false);
            }, context.RequestAborted);
            if (signedOut is not null)
                return signedOut;
            if (taken)
                return ApiErrors.Reply(ErrorCodes.PlayGamesTaken, "This Play Games account is linked to another player, or this player to another Play Games account.");
            return player is null ? Auth.Refused() : Results.Json(View(player));
        }).RequireRateLimiting(Limits.Sessions);
    }

    // Deleting and exporting (docs/73 task 05).
    public static void MapAccountData(this WebApplication app)
    {
        // Everything of the player goes, in one transaction; the token dies with the account. It cannot be undone, so it asks
        // for what a sign-in asks for (the secret, or a code of the linked Play Games account) beside the token, and is
        // limited as sign-ins are. A dead token, a wrong secret and a wrong code are one refusal (THREATS.md T58).
        app.MapDelete("/v1/account", async (HttpContext context, IStore store, TimeProvider clock, IPlayGamesVerifier verifier) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            (DeleteAccountRequest? request, IResult? bodyError) = await JsonBody.Read<DeleteAccountRequest>(context);
            if (bodyError is not null)
                return bodyError;
            string? playGamesId = string.IsNullOrEmpty(request!.authCode) ? null : verifier.Verify(request.authCode);
            string? hash = playGamesId is null ? null : Credentials.Hash(playGamesId);
            (bool deleted, _) = await Auth.Write(store, clock, caller!, s =>
            {
                PlayerRecord player = s.FindPlayer(caller!.PlayerId)!;
                bool owner = Credentials.Matches(request.secret ?? "", player.SecretHash) || hash is not null && hash == player.PlayGamesIdHash;
                return owner && s.DeletePlayer(caller.PlayerId);
            }, context.RequestAborted);
            return deleted ? Results.NoContent() : Auth.Refused();
        }).RequireRateLimiting(Limits.Sessions);

        // Everything the server holds about the player, in one document.
        app.MapGet("/v1/account/export", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            (PlayerRecord? player, IReadOnlyList<FightListItem> fights, IReadOnlyList<SaveRecord> saves, DefenceRecord? defence,
                IReadOnlyList<LeagueMemberRecord> weeks, IReadOnlyList<ClaimRecord> claims) =
                store.Read(s => (s.FindPlayer(caller!.PlayerId), s.ListFights(caller.PlayerId), s.ListSaves(caller.PlayerId),
                    s.FindDefence(caller.PlayerId), s.PlayerWeeks(caller.PlayerId), s.ListClaims(caller.PlayerId, uncollectedOnly: false)));
            if (player is null)
                return Auth.Refused();
            return Results.Json(new AccountExport
            {
                exportedAt = WireTime.Format(clock.GetUtcNow()),
                account = View(player),
                saves = saves.Select(SaveEndpoints.Header).ToArray(),
                hasDefence = defence is not null,
                defence = defence is null ? new BuildData() : RankedBuilds.FromJson(defence.BuildJson),
                fights = fights.Select(Summary).ToArray(),
                leagueWeeks = weeks.Select(w => new ExportLeagueWeek
                {
                    week = w.Week, league = Leagues.LeagueId(w.League), points = w.Points, wins = w.Wins, losses = w.Losses, draws = w.Draws,
                }).ToArray(),
                claims = claims.Select(LeagueService.ClaimView).ToArray(),
            });
        });
    }

    internal static FightSummary Summary(FightListItem fight) => new()
    {
        fightId = fight.FightId,
        foughtAt = WireTime.Format(fight.FoughtAt),
        side = fight.Side == 0 ? "attacker" : "defender",
        result = fight.Draw ? "draw" : fight.Won ? "win" : "loss",
        opponentName = fight.OpponentName ?? "",
        opponentIsRival = fight.OpponentIsRival,
    };

    private static readonly string DummyHash = Credentials.Hash("no player has this secret");

    // A new session, or null when `still` - the credential the caller showed is the account's - no longer holds inside the
    // write that makes it.
    private static async Task<SessionReply?> Issue(IStore store, TimeProvider clock, string playerId, Func<IStoreSession, bool> still,
        CancellationToken cancellation)
    {
        string token = Credentials.NewToken();
        DateTimeOffset now = clock.GetUtcNow();
        DateTimeOffset expires = now + Credentials.SessionLifetime;
        bool made = await store.WriteAsync(s =>
        {
            if (!still(s))
                return false;
            s.InsertSession(new SessionRecord(Credentials.Hash(token), playerId, now, expires));
            return true;
        }, cancellation);
        return !made ? null : new SessionReply
        {
            token = token, expiresAt = WireTime.Format(expires), expiresInSeconds = (int)Credentials.SessionLifetime.TotalSeconds, playerId = playerId,
        };
    }

    internal static AccountReply View(PlayerRecord player) => new()
    {
        playerId = player.PlayerId,
        displayName = player.DisplayName,
        createdAt = WireTime.Format(player.CreatedAt),
        playGamesLinked = player.PlayGamesIdHash is not null,
    };
}
