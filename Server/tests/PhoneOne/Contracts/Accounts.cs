// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;

namespace PhoneOne.Contracts
{
    // POST /v1/accounts: a new account. The secret is shown once; only its hash is kept. No name, no e-mail: the display
    // name is drawn by the server from a word list.
    [Serializable]
    public sealed class CreateAccountRequest
    {
        public string appVersion = "";
    }

    [Serializable]
    public sealed class CreateAccountReply
    {
        public string playerId = "";
        // 64 hex digits (256 bits). Kept on the phone; sent only to sign in, renew it, link Play Games or delete the account.
        public string secret = "";
        public string displayName = "";
    }

    // POST /v1/account/secret: the current secret and a new one the phone made (64 hex digits). The old secret and every
    // session stop working. The same request again is answered the same, so a lost answer can be resent.
    [Serializable]
    public sealed class RenewSecretRequest
    {
        public string secret = "";
        public string newSecret = "";
    }

    // POST /v1/sessions: the secret for an opaque token that lasts 24 hours, sent as "Authorization: Bearer <token>".
    [Serializable]
    public sealed class SessionRequest
    {
        public string playerId = "";
        public string secret = "";
    }

    [Serializable]
    public sealed class SessionReply
    {
        public string token = "";
        public string expiresAt = "";
        // The token's life from now, in seconds: what a phone times it by, whatever its own clock says.
        public int expiresInSeconds;
        // Whose session it is: a Play Games code signs in whoever Play Games names, and that need not be the account the phone
        // keeps (task 178).
        public string playerId = "";
    }

    // POST /v1/sessions/play-games (sign in with a linked account): the phone's Play Games server auth code. The server
    // keeps only a hash of the Play Games id it maps to.
    [Serializable]
    public sealed class PlayGamesRequest
    {
        public string authCode = "";
    }

    // POST /v1/account/play-games: links the signed-in account to the Play Games account of the code. A link signs in for
    // good, so the token is not enough: the account's secret too, unless this very link is there already.
    [Serializable]
    public sealed class LinkPlayGamesRequest
    {
        public string authCode = "";
        public string secret = "";
    }

    // DELETE /v1/account, with this body: the account's secret, or a fresh auth code of the Play Games account linked to it
    // (a phone signed in by Play Games holds no secret). One is enough; the other stays "". Any refusal is the same 401.
    [Serializable]
    public sealed class DeleteAccountRequest
    {
        public string secret = "";
        public string authCode = "";
    }

    // GET /v1/account and POST /v1/account/name (a new name drawn from the word list).
    [Serializable]
    public sealed class AccountReply
    {
        public string playerId = "";
        public string displayName = "";
        public string createdAt = "";
        public bool playGamesLinked;
    }

    // GET /v1/account/export: everything the server holds about the player, in one document.
    [Serializable]
    public sealed class AccountExport
    {
        public string exportedAt = "";
        public AccountReply account = new AccountReply();
        public SaveHeader[] saves = new SaveHeader[0];
        public bool hasDefence;
        public BuildData defence = new BuildData();
        public FightSummary[] fights = new FightSummary[0];
        // The weeks the player played in a league, oldest first, and its reward claims (task 16: the export left them out).
        public ExportLeagueWeek[] leagueWeeks = new ExportLeagueWeek[0];
        public ClaimView[] claims = new ClaimView[0];
    }

    // One week of the player's league history, as kept for the table.
    [Serializable]
    public sealed class ExportLeagueWeek
    {
        public string week = "";
        public string league = "";
        public int points;
        public int wins;
        public int losses;
        public int draws;
    }
}
