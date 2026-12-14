using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// Accounts and sessions (docs/73 task 04).
public static class AccountEndpoints
{
    public static void MapAccounts(this WebApplication app)
    {
        // A new account: a player id, a secret shown once, a drawn name.
        app.MapPost("/v1/accounts", (IStore store, TimeProvider clock) =>
        {
            string playerId = Credentials.NewPlayerId();
            string secret = Credentials.NewSecret();
            string name = DisplayNames.Draw();
            store.Write(s =>
            {
                s.InsertPlayer(new PlayerRecord(playerId, name, clock.GetUtcNow(), Credentials.Hash(secret)));
                return 0;
            });
            return Results.Json(new CreateAccountReply { playerId = playerId, secret = secret, displayName = name },
                statusCode: StatusCodes.Status201Created);
        });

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
            return Results.Json(Issue(store, clock, player.PlayerId));
        });

        // Signs a Play Games-linked account in.
        app.MapPost("/v1/sessions/play-games", async (HttpContext context, IStore store, TimeProvider clock, IPlayGamesVerifier verifier) =>
        {
            (PlayGamesRequest? request, IResult? error) = await JsonBody.Read<PlayGamesRequest>(context);
            if (error is not null)
                return error;
            string? playGamesId = verifier.Verify(request!.authCode ?? "");
            string? playerId = playGamesId is null ? null : store.Read(s => s.FindPlayerByPlayGames(Credentials.Hash(playGamesId)));
            return playerId is null ? Auth.Refused() : Results.Json(Issue(store, clock, playerId));
        });

        // Signs out: this token is revoked.
        app.MapDelete("/v1/sessions", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            store.Write(s =>
            {
                s.RevokeSession(caller!.TokenHash, clock.GetUtcNow());
                return 0;
            });
            return Results.NoContent();
        });

        app.MapGet("/v1/account", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            PlayerRecord? player = store.Read(s => s.FindPlayer(caller!.PlayerId));
            return player is null ? Auth.Refused() : Results.Json(View(player));
        });

        // A new name, drawn from the word list. The player cannot type one.
        app.MapPost("/v1/account/name", (HttpContext context, IStore store, TimeProvider clock) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            string name = DisplayNames.Draw();
            PlayerRecord? player = store.Write(s =>
            {
                s.SetDisplayName(caller!.PlayerId, name);
                return s.FindPlayer(caller.PlayerId);
            });
            return player is null ? Auth.Refused() : Results.Json(View(player));
        });

        // Links the signed-in account to a Play Games account. One Play Games account links one player.
        app.MapPost("/v1/account/play-games", async (HttpContext context, IStore store, TimeProvider clock, IPlayGamesVerifier verifier) =>
        {
            (Auth.Caller? caller, IResult? error) = Auth.Authenticate(context, store, clock);
            if (error is not null)
                return error;
            (PlayGamesRequest? request, IResult? bodyError) = await JsonBody.Read<PlayGamesRequest>(context);
            if (bodyError is not null)
                return bodyError;
            string? playGamesId = verifier.Verify(request!.authCode ?? "");
            if (playGamesId is null)
                return ApiErrors.Reply(ErrorCodes.Unauthorized, "Play Games did not accept this code.");
            string hash = Credentials.Hash(playGamesId);
            (PlayerRecord? player, bool taken) = store.Write(s =>
            {
                string? owner = s.FindPlayerByPlayGames(hash);
                if (owner is not null && owner != caller!.PlayerId)
                    return ((PlayerRecord?)null, true);
                s.SetPlayGames(caller!.PlayerId, hash);
                return (s.FindPlayer(caller.PlayerId), false);
            });
            if (taken)
                return ApiErrors.Reply(ErrorCodes.PlayGamesTaken, "This Play Games account is linked to another player.");
            return player is null ? Auth.Refused() : Results.Json(View(player));
        });
    }

    private static readonly string DummyHash = Credentials.Hash("no player has this secret");

    private static SessionReply Issue(IStore store, TimeProvider clock, string playerId)
    {
        string token = Credentials.NewToken();
        DateTimeOffset now = clock.GetUtcNow();
        DateTimeOffset expires = now + Credentials.SessionLifetime;
        store.Write(s =>
        {
            s.InsertSession(new SessionRecord(Credentials.Hash(token), playerId, now, expires));
            return 0;
        });
        return new SessionReply { token = token, expiresAt = WireTime.Format(expires) };
    }

    internal static AccountReply View(PlayerRecord player) => new()
    {
        playerId = player.PlayerId,
        displayName = player.DisplayName,
        createdAt = WireTime.Format(player.CreatedAt),
        playGamesLinked = player.PlayGamesIdHash is not null,
    };
}
