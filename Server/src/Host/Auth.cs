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
        Caller? caller = store.Read(s =>
        {
            SessionRecord? session = s.FindSession(tokenHash);
            if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now)
                return null;
            return s.FindPlayer(session.PlayerId) is null ? null : new Caller(session.PlayerId, tokenHash);
        });
        return caller is null ? (null, Refused()) : (caller, null);
    }

    public static IResult Refused() => ApiErrors.Reply(ErrorCodes.Unauthorized, "Sign in again.");
}
