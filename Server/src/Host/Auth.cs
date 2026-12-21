using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// The token check (docs/73 task 04): "Authorization: Bearer <64 hex digits>". The token's SHA-256 is looked up; a
// session that is unknown, revoked or past its expiry, or whose player is gone, never passes. Every refusal is the
// same 401 with the same message, so a caller learns nothing about which check failed.
public static class Auth
{
    public const string TokenHashItem = "cryptforge.tokenHash";

    public sealed record Caller(string PlayerId, string TokenHash);

    public static (Caller? caller, IResult? error) Authenticate(HttpContext context, IStore store, TimeProvider clock)
    {
        string? header = context.Request.Headers.Authorization;
        const string scheme = "Bearer ";
        if (header is null || !header.StartsWith(scheme, StringComparison.Ordinal) ||
            !Credentials.IsSecretOrToken(header[scheme.Length..]))
            return (null, Refused());
        string tokenHash = Credentials.Hash(header[scheme.Length..]);
        DateTimeOffset now = clock.GetUtcNow();
        Caller? caller = store.Read(s => Find(s, tokenHash, now));
        return caller is null ? (null, Refused()) : (caller, null);
    }

    // A write of a request that carried a body. The token was checked before the body arrived, and the sender decides how
    // long that takes (up to the request's timeout): the session is asked for again inside the write, so nothing a caller
    // held open is written after a sign-out, a new secret or the account's deletion.
    public static async Task<(T? value, IResult? error)> Write<T>(IStore store, TimeProvider clock, Caller caller, Func<IStoreSession, T> work,
        CancellationToken cancellation)
    {
        bool signedIn = false;
        T? value = await store.WriteAsync(s =>
        {
            signedIn = StillSignedIn(s, clock, caller);
            return signedIn ? work(s) : default;
        }, cancellation);
        return signedIn ? (value, null) : (default, Refused());
    }

    public static bool StillSignedIn(IStoreSession s, TimeProvider clock, Caller caller) =>
        Find(s, caller.TokenHash, clock.GetUtcNow())?.PlayerId == caller.PlayerId;

    private static Caller? Find(IStoreSession s, string tokenHash, DateTimeOffset now)
    {
        SessionRecord? session = s.FindSession(tokenHash);
        if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now)
            return null;
        return s.FindPlayer(session.PlayerId) is null ? null : new Caller(session.PlayerId, tokenHash);
    }

    public static IResult Refused() => ApiErrors.Reply(ErrorCodes.Unauthorized, "Sign in again.");
}
