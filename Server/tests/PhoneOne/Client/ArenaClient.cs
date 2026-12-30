// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using PhoneOne.Contracts;

namespace PhoneOne.Client
{
    // How a call ended. Offline is a normal state, never an exception: the game shows "no connection" and goes on.
    public enum CallOutcome
    {
        Ok,
        // Nothing came back after every retry.
        Offline,
        // The server answered an error; ErrorCode says which (ErrorCodes).
        Refused,
        // The app or its rules are not the server's: the player must update.
        UpdateRequired,
        // No account, or its credentials were refused: the game must create or link an account.
        SignedOut,
    }

    public sealed class CallResult<T>
    {
        public CallOutcome Outcome;
        public T Value;
        public string ErrorCode = "";
        public string Message = "";
        public int Status;
        // A save upload's 409: both headers.
        public SaveConflictReply Conflict;
        // When the server asked to wait (a 429's Retry-After) longer than the client retries for: how long.
        public TimeSpan RetryAfter;

        public bool IsOk => Outcome == CallOutcome.Ok;

        // DeleteAccount's own: the deletion itself left the phone, and not only the sign-in before it.
        internal bool Sent;
        // With SignedOut: the server itself refused the account's secret, so the phone's key opens nothing.
        internal bool Gone;

        internal CallResult<TOther> As<TOther>() => new CallResult<TOther>
        {
            Outcome = Outcome, ErrorCode = ErrorCode, Message = Message, Status = Status, RetryAfter = RetryAfter, Gone = Gone,
        };

        internal static CallResult<T> Of(CallOutcome outcome, int status = 0, string code = "", string message = "") =>
            new CallResult<T> { Outcome = outcome, Status = status, ErrorCode = code ?? "", Message = message ?? "" };
    }

    public sealed class ClientOptions
    {
        // Tries a call at most this many times when nothing came back or the server was busy.
        public int MaxAttempts = 4;
        public TimeSpan FirstDelay = TimeSpan.FromMilliseconds(500);
        public TimeSpan MaxDelay = TimeSpan.FromSeconds(8);
        // A token is renewed when it has less than this left.
        public TimeSpan RenewBefore = TimeSpan.FromMinutes(5);
        // A save's own time (LIST-7 task 112): ten seconds and its size at this rate - below 32 kbit/s, which is 4,000 bytes a
        // second - and never past the server's own limit for it (Server:Limits:SaveSeconds, 240).
        public int SaveBytesPerSecond = 3000;
        public int MostSaveSeconds = 230;
        // A fresh Play Games server auth code, from the game's Play Games plugin: asked for each new token of an account
        // signed in with Play Games (StoredAccount.playGames). Null: such an account is SignedOut until the game gives one.
        public Func<CancellationToken, Task<string>> PlayGamesCode;
    }

    // What CheckAccount found (task 24).
    public enum AccountState
    {
        // This phone's account signs in (by its secret, or by Play Games when it is the same account).
        SignedIn,
        // This phone's account is refused and Play Games knows no account: gone (deleted, or removed unused), or its secret
        // replaced on a phone with no Play Games link. The game offers a new account.
        Lost,
        // Play Games is linked to another account than this phone's: the game asks which to keep (UsePlayGamesAccount).
        OtherAccount,
        // No account on this phone, and Play Games is linked to one: the game offers to continue it (UsePlayGamesAccount).
        PlayGamesAccountFound,
        // No account on this phone, none linked to Play Games: the first visit (CreateAccount).
        NoAccount,
        Offline,
        UpdateRequired,
        // This phone's account signs in by Play Games, and the game gave no code (the plugin is signed out, or gave none):
        // nothing is known about the account yet. The game signs Play Games in and checks again (task 42a).
        PlayGamesNeeded,
    }

    public sealed class AccountCheck
    {
        public AccountState State;
        public string StoredPlayerId = "";
        // The account Play Games is linked to; empty when none, or no code was given.
        public string PlayGamesPlayerId = "";
        // SignedIn by Play Games: this phone's secret was refused, and the phone now signs in with Play Games.
        public bool ViaPlayGames;
        internal SessionReply PlayGamesSession;
    }

    // The arena server's client (docs/73 task 11). Every call retries with exponential backoff and jitter when nothing
    // came back, when the database was busy (503) or rate-limited (429 rate_limited), and only when a retry cannot do a
    // thing twice: reads, PUTs, and POSTs the server makes idempotent (a fight's Idempotency-Key, a claim's collect, a
    // save on its base revision). A fight's key is stored before the request leaves and cleared only by an answer, so
    // a fight sent before the app closed is resent with the same key and never fought twice. The token is renewed
    // before it expires and once more when the server says it is not valid.
    public sealed class ArenaClient
    {
        private readonly ITransport _transport;
        private readonly IJson _json;
        private readonly IClock _clock;
        private readonly IClientStore _store;
        private readonly ClientOptions _options;
        private readonly Random _jitter = new Random();
        private readonly SemaphoreSlim _signIn = new SemaphoreSlim(1, 1);
        private string _token;
        private DateTimeOffset _tokenExpires;

        public ArenaClient(ITransport transport, IJson json, IClock clock, IClientStore store, ClientOptions options = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _json = json ?? throw new ArgumentNullException(nameof(json));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _options = options ?? new ClientOptions();
        }

        public bool HasAccount => _store.LoadAccount() != null;

        // ---- Handshake and account ----

        public Task<CallResult<HandshakeReply>> Handshake(string appVersion, int rulesVersion, string rulesHash, CancellationToken cancellation = default) =>
            Call<HandshakeReply>("POST", "/v1/handshake", new HandshakeRequest
            {
                appVersion = appVersion, wireVersion = WireVersion.Current, rulesVersion = rulesVersion, rulesHash = rulesHash,
            }, authed: false, retry: true, cancellation);

        // Creates the account and keeps its credentials. A lost answer can leave an unused account behind on the server;
        // the retention job removes accounts that never played.
        public async Task<CallResult<CreateAccountReply>> CreateAccount(CancellationToken cancellation = default)
        {
            // Never over a stored account: its secret would be lost for good (task 17). A game that really means to start
            // over deletes the account first (DeleteAccount), or clears its own store.
            if (_store.LoadAccount() != null)
            {
                return CallResult<CreateAccountReply>.Of(CallOutcome.Refused, 0, AccountExistsCode,
                    "An account is already stored on this phone.");
            }
            CallResult<CreateAccountReply> created = await Call<CreateAccountReply>("POST", "/v1/accounts", null, authed: false, retry: true, cancellation);
            if (created.IsOk)
                _store.SaveAccount(new StoredAccount { playerId = created.Value.playerId, secret = created.Value.secret });
            return created;
        }

        public Task<CallResult<AccountReply>> Account(CancellationToken cancellation = default) =>
            Call<AccountReply>("GET", "/v1/account", null, authed: true, retry: true, cancellation);

        public Task<CallResult<AccountReply>> RedrawName(CancellationToken cancellation = default) =>
            // Not retried: a resend would draw twice (task 17; the README always said so).
            Call<AccountReply>("POST", "/v1/account/name", null, authed: true, retry: false, cancellation);

        // Signs out every session of this player, on every phone (this one signs in again on its next call).
        public async Task<CallResult<Empty>> SignOutEverywhere(CancellationToken cancellation = default)
        {
            CallResult<Empty> result = await Call<Empty>("DELETE", "/v1/sessions/all", null, authed: true, retry: true, cancellation);
            if (result.IsOk)
                _token = null;
            return result;
        }

        // Replaces the account's secret with a new one made here: the old secret and every session stop working. The new
        // secret is stored before it is sent, so a lost answer is recovered by the next sign-in (task 16).
        public async Task<CallResult<Empty>> RenewSecret(CancellationToken cancellation = default)
        {
            StoredAccount account = _store.LoadAccount();
            if (account == null)
                return CallResult<Empty>.Of(CallOutcome.SignedOut);
            if (string.IsNullOrEmpty(account.pendingSecret))
            {
                account.pendingSecret = NewSecret();
                _store.SaveAccount(account);
            }
            var request = new RenewSecretRequest { secret = account.secret, newSecret = account.pendingSecret };
            string playerId = account.playerId;
            CallResult<Empty> result = await Call<Empty>("POST", "/v1/account/secret", request, authed: true, retry: true, cancellation);
            account = _store.LoadAccount();
            // The account may have been replaced while the renewal was out (UsePlayGamesAccount, UsePreviousAccount): its
            // secret is not this renewal's to write.
            if (account == null || account.playerId != playerId)
                return result;
            if (result.IsOk)
            {
                account.secret = request.newSecret;
                account.pendingSecret = "";
                _store.SaveAccount(account);
                _token = null;
            }
            else if (result.Outcome == CallOutcome.Refused && result.Status == 400)
            {
                // A definite no: the old secret stands. Any other refusal keeps the pending secret - after a 401 the server
                // may already hold it (the renewal revokes the token its own resend carries), and keeping it costs
                // nothing: a sign-in tries the old secret first.
                account.pendingSecret = "";
                _store.SaveAccount(account);
            }
            return result;
        }

        private static string NewSecret()
        {
            var bytes = new byte[32];
            using (var random = System.Security.Cryptography.RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            var text = new System.Text.StringBuilder(64);
            foreach (byte b in bytes)
                text.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return text.ToString();
        }

        public Task<CallResult<AccountExport>> Export(CancellationToken cancellation = default) =>
            Call<AccountExport>("GET", "/v1/account/export", null, authed: true, retry: true, cancellation);

        // Deletes the account, with its secret or, on a phone signed in by Play Games, a fresh code from the game
        // (ClientOptions.PlayGamesCode; PlayGamesNeededCode when it gives none, and nothing is sent). Not retried: once it is
        // gone, a retry could only be refused.
        public async Task<CallResult<Empty>> DeleteAccount(CancellationToken cancellation = default)
        {
            (StoredAccount account, SignIn signIn) = await Settled(cancellation);
            if (signIn.NoPlayGamesCode)
                return PlayGamesNeeded<Empty>();
            if (signIn.Outcome != null)
                return signIn.As<Empty>();
            var request = new DeleteAccountRequest { secret = account.secret ?? "" };
            if (account.playGames)
            {
                // Its own code, after the sign-in: a code works once, and the sign-in may have used the last one.
                string code = _options.PlayGamesCode == null ? null : await _options.PlayGamesCode(cancellation);
                if (string.IsNullOrEmpty(code))
                    return PlayGamesNeeded<Empty>();
                request.secret = "";
                request.authCode = code;
            }
            return Sent(await Call<Empty>("DELETE", "/v1/account", request, authed: true, retry: false, cancellation));
        }

        // What "Delete my data" asks before it erases a thing on the phone (task 178). Deletes every account this phone holds a
        // key to: its own, and the one put aside when another was taken from Play Games (StoredAccount.previous*). Ok means that
        // no key stored here opens an account any more - deleted now, gone before, or replaced on another phone - and only then
        // may the game throw them away; on every other answer they must stay, for a key thrown away leaves an account nobody can
        // delete. Takes nothing out of the store, so asking again goes on where this ended. An answer lost on the way is asked
        // for again by a sign-in, which finds the account there or gone.
        // SignedOut with ErrorCodes.PlayGamesUnlinked is the one answer the client cannot settle: the stored account signs in by
        // Play Games, and no account is linked to who is signed in there now. Either it is gone (deleted elsewhere, or an answer
        // lost on an earlier try), or that is somebody else, and it lives. The game asks the player.
        public async Task<CallResult<Empty>> DeleteEveryAccount(CancellationToken cancellation = default)
        {
            StoredAccount stored = _store.LoadAccount();
            if (stored == null)
                return CallResult<Empty>.Of(CallOutcome.Ok);
            CallResult<Empty> own = await UntilGone(() => DeleteAccount(cancellation), cancellation);
            // Where Play Games stands in the way of the one, the other goes all the same; where nobody answers, or a wait is asked
            // for, it is not tried.
            bool goesOn = own.IsOk || own.Outcome == CallOutcome.SignedOut || own.ErrorCode == PlayGamesNeededCode;
            if (!goesOn || string.IsNullOrEmpty(stored.previousPlayerId))
                return own;
            CallResult<Empty> aside = await UntilGone(() => DeletePrevious(stored, cancellation), cancellation);
            return own.IsOk ? aside : own;
        }

        private async Task<CallResult<Empty>> UntilGone(Func<Task<CallResult<Empty>>> delete, CancellationToken cancellation)
        {
            bool lost = false;
            for (int attempt = 1; ; attempt++)
            {
                CallResult<Empty> result = await delete();
                // "No account is linked" to the very sign-in that opened it a moment ago: the deletion whose answer was lost arrived.
                if (result.IsOk || result.Gone || lost && result.ErrorCode == ErrorCodes.PlayGamesUnlinked)
                    return CallResult<Empty>.Of(CallOutcome.Ok, result.Status);
                // Sent, and no answer; or the token died between the sign-in and the deletion. A sign-in finds out.
                lost |= result.Sent && result.Outcome == CallOutcome.Offline;
                bool unknown = result.Sent && (result.Outcome == CallOutcome.Offline || result.Status == 401);
                if (!unknown || attempt >= _options.MaxAttempts)
                    return result;
                _token = null;
            }
        }

        // The account put aside signs in by its secret, or by the one whose renewal was never answered; its token is no other
        // call's.
        private async Task<CallResult<Empty>> DeletePrevious(StoredAccount stored, CancellationToken cancellation)
        {
            foreach (string secret in new[] { stored.previousSecret, stored.previousPendingSecret })
            {
                if (string.IsNullOrEmpty(secret))
                    continue;
                CallResult<SessionReply> session = await Call<SessionReply>("POST", "/v1/sessions",
                    new SessionRequest { playerId = stored.previousPlayerId, secret = secret }, authed: false, retry: true, cancellation);
                if (RefusedByTheServer(session))
                    continue;
                return session.IsOk
                    ? Sent(await Call<Empty>("DELETE", "/v1/account", new DeleteAccountRequest { secret = secret }, authed: true, retry: false,
                        cancellation, token: session.Value.token))
                    : Unanswered(session).As<Empty>();
            }
            return new CallResult<Empty> { Outcome = CallOutcome.SignedOut, Gone = true };
        }

        private static CallResult<Empty> Sent(CallResult<Empty> result)
        {
            result.Sent = true;
            return result;
        }

        // The stored account, signed in and with the secret that stands: a renewal whose answer was lost leaves two, and a
        // sign-in finds out which one the server holds.
        private async Task<(StoredAccount account, SignIn signIn)> Settled(CancellationToken cancellation)
        {
            if (!string.IsNullOrEmpty(_store.LoadAccount()?.pendingSecret))
                _token = null;
            SignIn signIn = await SignInIfNeeded(cancellation);
            return (_store.LoadAccount(), signIn);
        }

        private static CallResult<T> PlayGamesNeeded<T>() =>
            CallResult<T>.Of(CallOutcome.Refused, 0, PlayGamesNeededCode, "This account signs in by Play Games, which gave no code.");

        // ---- Save backup ----

        // A 409 answers Refused with ErrorCode "save_conflict" and Conflict set; retrying the same bytes on the same base
        // after a lost answer is safe (the server stores them once). The save goes packed where that makes it smaller; a server
        // that does not know packed answers 400 (its data is empty) and gets the plain bytes.
        public async Task<CallResult<SaveUploadReply>> UploadSave(long baseRevision, byte[] save, CancellationToken cancellation = default)
        {
            byte[] packed = Pack(save);
            if (packed != null)
            {
                CallResult<SaveUploadReply> sent = await Upload(new SaveUploadRequest
                {
                    baseRevision = baseRevision, packed = Convert.ToBase64String(packed), size = save.Length,
                }, packed.Length, cancellation);
                if (sent.Outcome != CallOutcome.Refused || sent.ErrorCode != ErrorCodes.BadRequest)
                    return sent;
            }
            return await Upload(new SaveUploadRequest { baseRevision = baseRevision, data = Convert.ToBase64String(save) }, save.Length, cancellation);
        }

        private Task<CallResult<SaveUploadReply>> Upload(SaveUploadRequest request, int bytes, CancellationToken cancellation) =>
            Call<SaveUploadReply>("PUT", "/v1/save", request, authed: true, retry: true, cancellation, seconds: SaveSeconds(bytes));

        // The save's gzip, or null where it is no smaller, or the phone's runtime cannot make one.
        private static byte[] Pack(byte[] save)
        {
            try
            {
                using var packed = new MemoryStream();
                using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true))
                    gzip.Write(save, 0, save.Length);
                return packed.Length < save.Length ? packed.ToArray() : null;
            }
            catch (Exception e) when (e is NotSupportedException || e is NotImplementedException || e is IOException || e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                return null;
            }
        }

        // The time a save of this many bytes may take, in base64 on the wire.
        private int SaveSeconds(int bytes) =>
            (int)Math.Min(_options.MostSaveSeconds, 10 + (bytes / 3 + 1) * 4L / Math.Max(1, _options.SaveBytesPerSecond));

        // The newest save. The headers come first, a small call: they say how large it is, so a link that stalls is told in
        // the time this save needs and not in the largest's. With no save yet the server's own answer (not_found) comes back.
        public async Task<CallResult<SaveDownloadReply>> DownloadSave(CancellationToken cancellation = default)
        {
            CallResult<SaveHistoryReply> headers = await SaveHistory(cancellation);
            if (!headers.IsOk)
                return CallResult<SaveDownloadReply>.Of(headers.Outcome, headers.Status, headers.ErrorCode, headers.Message);
            int bytes = headers.Value.revisions == null || headers.Value.revisions.Length == 0 ? 0 : headers.Value.revisions[0].size;
            return await Call<SaveDownloadReply>("GET", "/v1/save", null, authed: true, retry: true, cancellation, seconds: SaveSeconds(bytes));
        }

        public Task<CallResult<SaveHistoryReply>> SaveHistory(CancellationToken cancellation = default) =>
            Call<SaveHistoryReply>("GET", "/v1/save/history", null, authed: true, retry: true, cancellation);

        // ---- Arena ----

        public Task<CallResult<DefenceReply>> SetDefence(BuildData build, CancellationToken cancellation = default) =>
            Call<DefenceReply>("PUT", "/v1/arena/defence", new DefenceRequest { build = build }, authed: true, retry: true, cancellation);

        public Task<CallResult<TicketsReply>> Tickets(CancellationToken cancellation = default) =>
            Call<TicketsReply>("GET", "/v1/arena/tickets", null, authed: true, retry: true, cancellation);

        public Task<CallResult<OpponentsReply>> Opponents(bool refresh = false, CancellationToken cancellation = default) =>
            refresh
                // A refresh is not retried: two refreshes would spend two of today's foes.
                ? Call<OpponentsReply>("POST", "/v1/arena/opponents/refresh", null, authed: true, retry: false, cancellation)
                : Call<OpponentsReply>("GET", "/v1/arena/opponents", null, authed: true, retry: true, cancellation);

        public bool HasPendingFight => _store.LoadPendingFight() != null;

        // Gives up the pending fight, for a game that cannot get it answered (a server that keeps failing it, or an app
        // update that changed the rules). A fight the server made under it is never shown; its ticket stays spent.
        public void DiscardPendingFight() => _store.ClearPendingFight();

        // What Fight answers while an earlier fight is still pending: resume that one first.
        public const string FightPendingCode = "fight_pending";

        // What CreateAccount answers when an account is already stored.
        public const string AccountExistsCode = "account_exists";

        // DeleteAccount on an account that signs in by Play Games, when the game gave no code: nothing was sent.
        public const string PlayGamesNeededCode = "play_games_needed";

        // With SignedOut: the phone's Play Games is signed in as somebody whose account is not the stored one (task 178).
        public const string OtherPlayGamesCode = "play_games_other";

        // A new fight. Its key and request are stored before anything is sent; only an answer clears them. Refused while
        // an earlier fight is pending, so its key is never overwritten (task 16).
        public Task<CallResult<FightReply>> Fight(FightRequest request, CancellationToken cancellation = default)
        {
            if (HasPendingFight)
            {
                return Task.FromResult(CallResult<FightReply>.Of(CallOutcome.Refused, 0, FightPendingCode,
                    "An earlier fight has no answer yet; resume it first."));
            }
            var pending = new PendingFight { key = Guid.NewGuid().ToString("N"), request = _json.Write(request) };
            _store.SavePendingFight(pending);
            return Send(pending, cancellation);
        }

        // Resends the fight that went out without an answer, with its own key: the server answers the fight it made, or
        // makes it now - never two. Null when nothing is pending.
        public Task<CallResult<FightReply>> ResumePendingFight(CancellationToken cancellation = default)
        {
            PendingFight pending = _store.LoadPendingFight();
            return pending == null ? Task.FromResult<CallResult<FightReply>>(null) : Send(pending, cancellation);
        }

        private async Task<CallResult<FightReply>> Send(PendingFight pending, CancellationToken cancellation)
        {
            FightRequest request = _json.Read<FightRequest>(pending.request);
            CallResult<FightReply> result = await Call<FightReply>("POST", "/v1/arena/fights", request, authed: true, retry: true,
                cancellation, idempotencyKey: pending.key);
            // Forgotten only on an answer about the fight itself: a success, or a refusal that will not change on a
            // resend. Kept while the server may never have seen it - offline, busy (5xx, 429), or a sign-in that failed
            // before the fight was sent (status 0) - since a fight made under that key must still be shown (task 16).
            // SignedOut too: the sign-in before the fight was refused, so the fight was never sent (the account may come
            // back, e.g. by a pending secret). DiscardPendingFight is the game's way out of a fight never answered.
            // A 429 is kept only when it is the rate limit's: ticket_empty is the server's answer about this fight - kept,
            // it was resent until the day turned and then fought with yesterday's request (task 42h, the soak's herd).
            bool unanswered = result.Outcome == CallOutcome.Offline || result.Outcome == CallOutcome.SignedOut ||
                              result.Outcome == CallOutcome.Refused && (result.Status == 0 || result.Status >= 500 ||
                                                                         result.Status == 429 && result.ErrorCode != ErrorCodes.TicketEmpty);
            if (!unanswered)
                _store.ClearPendingFight();
            return result;
        }

        public Task<CallResult<FightReply>> FightById(string fightId, CancellationToken cancellation = default) =>
            Call<FightReply>("GET", "/v1/arena/fights/" + Uri.EscapeDataString(fightId), null, authed: true, retry: true, cancellation);

        // A page of 50, newest first; pass the last page's nextCursor for the next ("" when there is none).
        public Task<CallResult<FightHistoryReply>> FightHistory(string cursor = "", CancellationToken cancellation = default) =>
            Call<FightHistoryReply>("GET", "/v1/arena/fights" + (string.IsNullOrEmpty(cursor) ? "" : "?cursor=" + Uri.EscapeDataString(cursor)),
                null, authed: true, retry: true, cancellation);

        public Task<CallResult<LeagueReply>> League(CancellationToken cancellation = default) =>
            Call<LeagueReply>("GET", "/v1/arena/league", null, authed: true, retry: true, cancellation);

        public Task<CallResult<ClaimsReply>> Claims(CancellationToken cancellation = default) =>
            Call<ClaimsReply>("GET", "/v1/arena/claims", null, authed: true, retry: true, cancellation);

        // Idempotent on the server: collecting again answers the same claim. The game grants a claim once per claimId.
        public Task<CallResult<ClaimView>> Collect(string claimId, CancellationToken cancellation = default) =>
            Call<ClaimView>("POST", "/v1/arena/claims/" + Uri.EscapeDataString(claimId) + "/collect", null, authed: true, retry: true, cancellation);

        // ---- Play Games (task 24) ----

        // Links Play Games to the signed-in account. Linking the same one again is the same link; another player's Play
        // Games, or another Play Games for an account already linked, is Refused with ErrorCodes.PlayGamesTaken. Not
        // retried: the code works once (task 42c), so a lost answer reads Offline and the game asks the plugin for a new
        // code (linking again is the same link).
        public async Task<CallResult<AccountReply>> LinkPlayGames(string authCode, CancellationToken cancellation = default)
        {
            (StoredAccount account, SignIn signIn) = await Settled(cancellation);
            if (signIn.Outcome != null)
                return signIn.As<AccountReply>();
            return await Call<AccountReply>("POST", "/v1/account/play-games",
                new LinkPlayGamesRequest { authCode = authCode ?? "", secret = account.secret ?? "" }, authed: true, retry: false, cancellation);
        }

        // A Play Games code works once (task 25): its sign-in is never resent with it - a lost answer reads Offline, and the
        // game asks the plugin for a new code.
        // Tells this phone's account apart from the one Play Games is linked to (playGamesAuthCode: a fresh code, or null
        // when the player has no Play Games): signed in, lost, another account, one found for a new phone, or none. Never
        // switches account by itself, except to sign in by Play Games when it is this very account whose secret was refused.
        public async Task<AccountCheck> CheckAccount(string playGamesAuthCode = null, CancellationToken cancellation = default)
        {
            var check = new AccountCheck();
            StoredAccount stored = _store.LoadAccount();
            check.StoredPlayerId = stored?.playerId ?? "";
            bool storedSignsIn = false;
            if (stored != null)
            {
                _token = null;
                SignIn signIn = await SignInIfNeeded(cancellation);
                CallOutcome? outcome = signIn.Outcome;
                if (outcome == CallOutcome.Offline || outcome == CallOutcome.UpdateRequired)
                    return new AccountCheck { State = outcome == CallOutcome.Offline ? AccountState.Offline : AccountState.UpdateRequired, StoredPlayerId = check.StoredPlayerId };
                storedSignsIn = outcome == null;
                if (outcome != null && outcome != CallOutcome.SignedOut)
                    return new AccountCheck { State = AccountState.Offline, StoredPlayerId = check.StoredPlayerId };
                // A Play Games account the game gave no good code for: unknown, never Lost - Lost takes the server's word that no
                // account is linked (tasks 42a and 178). With a code passed here, the Play Games look below decides.
                if (outcome == CallOutcome.SignedOut && stored.playGames && string.IsNullOrEmpty(playGamesAuthCode))
                {
                    if (signIn.NoPlayGamesCode)
                        return new AccountCheck { State = AccountState.PlayGamesNeeded, StoredPlayerId = check.StoredPlayerId };
                    if (signIn.Said?.ErrorCode == OtherPlayGamesCode)
                        return new AccountCheck
                        {
                            State = AccountState.OtherAccount, StoredPlayerId = check.StoredPlayerId, PlayGamesPlayerId = signIn.Said.Value.playerId,
                            PlayGamesSession = signIn.Said.Value,
                        };
                }
            }
            if (!string.IsNullOrEmpty(playGamesAuthCode))
            {
                CallResult<SessionReply> session = await Call<SessionReply>("POST", "/v1/sessions/play-games",
                    new PlayGamesRequest { authCode = playGamesAuthCode }, authed: false, retry: false, cancellation);
                if (session.IsOk)
                {
                    CallResult<AccountReply> account = await Call<AccountReply>("GET", "/v1/account", null, authed: true, retry: true, cancellation,
                        token: session.Value.token);
                    if (!account.IsOk)
                        return new AccountCheck { State = account.Outcome == CallOutcome.UpdateRequired ? AccountState.UpdateRequired : AccountState.Offline, StoredPlayerId = check.StoredPlayerId };
                    check.PlayGamesPlayerId = account.Value.playerId;
                    check.PlayGamesSession = session.Value;
                }
                else if (session.Outcome == CallOutcome.Offline || session.Outcome == CallOutcome.Refused && session.ErrorCode != ErrorCodes.PlayGamesUnlinked)
                {
                    // Play Games could not be asked, or did not take the code: what the stored account alone says.
                    if (storedSignsIn)
                        check.State = AccountState.SignedIn;
                    else
                        check.State = AccountState.Offline;
                    return check;
                }
                else if (session.Outcome == CallOutcome.UpdateRequired)
                {
                    check.State = AccountState.UpdateRequired;
                    return check;
                }
            }
            bool found = check.PlayGamesPlayerId.Length > 0;
            if (stored == null)
                check.State = found ? AccountState.PlayGamesAccountFound : AccountState.NoAccount;
            else if (found && check.PlayGamesPlayerId != stored.playerId)
                check.State = AccountState.OtherAccount;
            else if (storedSignsIn)
                check.State = AccountState.SignedIn;
            else if (found)
            {
                // This very account, its secret refused here (replaced on another phone): sign in by Play Games from now on.
                Adopt(check, stored.previousPlayerId, stored.previousSecret, stored.previousPendingSecret);
                check.State = AccountState.SignedIn;
                check.ViaPlayGames = true;
            }
            else
                check.State = AccountState.Lost;
            return check;
        }

        // Makes the account Play Games is linked to this phone's (after PlayGamesAccountFound or OtherAccount, on the
        // player's word). A fight still pending for another account is given up: it was that account's. The account it
        // replaces is kept in the stored account's previous slot (task 42b), so the player can go back to it
        // (UsePreviousAccount); a slot already holding one keeps the older, the phone's own.
        public void UsePlayGamesAccount(AccountCheck check)
        {
            if (check == null || check.PlayGamesSession == null || string.IsNullOrEmpty(check.PlayGamesPlayerId))
                throw new ArgumentException("Only an account CheckAccount found through Play Games can be used.", nameof(check));
            StoredAccount stored = _store.LoadAccount();
            string previousPlayerId = stored?.previousPlayerId ?? "", previousSecret = stored?.previousSecret ?? "";
            string previousPendingSecret = stored?.previousPendingSecret ?? "";
            if (stored != null && stored.playerId != check.PlayGamesPlayerId)
            {
                _store.ClearPendingFight();
                // Only an account with a secret can be kept: one signed in by Play Games is found again through Play Games.
                if (previousPlayerId.Length == 0 && !stored.playGames && !string.IsNullOrEmpty(stored.secret))
                {
                    previousPlayerId = stored.playerId;
                    previousSecret = stored.secret;
                    // A renewal whose answer was lost: the server may already hold the new secret (task 16).
                    previousPendingSecret = stored.pendingSecret ?? "";
                }
            }
            if (previousPlayerId == check.PlayGamesPlayerId)
                previousPlayerId = previousSecret = previousPendingSecret = "";
            Adopt(check, previousPlayerId, previousSecret, previousPendingSecret);
        }

        // Goes back to the account UsePlayGamesAccount replaced on this phone (task 42b): it signs in by its secret again,
        // and the Play Games account is left to Play Games (CheckAccount finds it as OtherAccount). A fight pending for the
        // Play Games account is given up. False when there is none to go back to.
        public bool UsePreviousAccount()
        {
            StoredAccount stored = _store.LoadAccount();
            if (stored == null || string.IsNullOrEmpty(stored.previousPlayerId) || string.IsNullOrEmpty(stored.previousSecret))
                return false;
            _store.ClearPendingFight();
            _store.SaveAccount(new StoredAccount
            {
                playerId = stored.previousPlayerId, secret = stored.previousSecret, pendingSecret = stored.previousPendingSecret ?? "",
            });
            _token = null;
            return true;
        }

        private void Adopt(AccountCheck check, string previousPlayerId = "", string previousSecret = "", string previousPendingSecret = "")
        {
            _store.SaveAccount(new StoredAccount
            {
                playerId = check.PlayGamesPlayerId, playGames = true, previousPlayerId = previousPlayerId ?? "", previousSecret = previousSecret ?? "",
                previousPendingSecret = previousPendingSecret ?? "",
            });
            TakeToken(check.PlayGamesSession);
        }

        private void TakeToken(SessionReply session)
        {
            _token = session.token;
            // Timed by the phone's own clock from now: the server's expiresAt read against a phone clock set days off would
            // expire every token at once, or never (task 16).
            _tokenExpires = session.expiresInSeconds > 0
                ? _clock.UtcNow.AddSeconds(session.expiresInSeconds)
                : DateTimeOffset.Parse(session.expiresAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        }

        // ---- The call ----

        // token: a session's token to send instead of the account's (CheckAccount's look at a Play Games account).
        private async Task<CallResult<T>> Call<T>(string method, string path, object body, bool authed, bool retry,
            CancellationToken cancellation, string idempotencyKey = null, string token = null, int seconds = 0)
        {
            bool renewed = false;
            int attempts = 0;
            while (true)
            {
                cancellation.ThrowIfCancellationRequested();
                attempts++;
                var request = new TransportRequest { Method = method, Path = path, Body = body == null ? null : WriteBody(body), TimeoutSeconds = seconds };
                if (idempotencyKey != null)
                    request.Headers["Idempotency-Key"] = idempotencyKey;
                if (authed && token != null)
                {
                    request.Headers["Authorization"] = "Bearer " + token;
                }
                else if (authed)
                {
                    SignIn signedIn = await SignInIfNeeded(cancellation);
                    if (signedIn.Outcome != null)
                        return signedIn.As<T>();
                    request.Headers["Authorization"] = "Bearer " + _token;
                }

                TransportResponse response;
                try
                {
                    response = await _transport.Send(request, cancellation);
                }
                catch (TransportException)
                {
                    if (retry && attempts < _options.MaxAttempts)
                    {
                        await Backoff(attempts, cancellation);
                        continue;
                    }
                    return CallResult<T>.Of(CallOutcome.Offline);
                }

                if (response.Status >= 200 && response.Status < 300)
                {
                    var ok = CallResult<T>.Of(CallOutcome.Ok, response.Status);
                    ok.Value = typeof(T) == typeof(Empty) || string.IsNullOrEmpty(response.Body) ? default : _json.Read<T>(response.Body);
                    return ok;
                }
                ErrorReply error = ReadError(response.Body);
                if (response.Status == 401 && authed && token == null && !retry)
                    // A call that is never resent (a one-time code, task 42c) is not resent after a sign-in either: the
                    // dead token is dropped so the next call signs in, and this one reads Refused (the review of task 42).
                    _token = null;
                else if (response.Status == 401 && authed && token == null && !renewed)
                {
                    // The token died early (signed out elsewhere, revoked): sign in again once and retry.
                    renewed = true;
                    _token = null;
                    attempts--;
                    continue;
                }
                if (response.Status == 426 || error.code == ErrorCodes.UpdateRequired)
                    return CallResult<T>.Of(CallOutcome.UpdateRequired, response.Status, error.code, error.message);
                // A full server (storage_full) is not busy: a retry only finds it full again (task 20).
                bool busy = (response.Status == 503 || response.Status >= 500 && response.Status != 501) && error.code != ErrorCodes.StorageFull ||
                            response.Status == 429 && error.code == ErrorCodes.RateLimited;
                // The server said how long to wait: wait exactly that when it is within the client's longest delay, and
                // otherwise give the wait back at once - a try inside the window is only refused again (task 16).
                TimeSpan retryAfter = TimeSpan.FromSeconds(Math.Max(0, response.RetryAfterSeconds));
                bool waitTooLong = busy && retryAfter > _options.MaxDelay;
                if (busy && retry && !waitTooLong && attempts < _options.MaxAttempts)
                {
                    if (retryAfter > TimeSpan.Zero)
                        await _clock.Delay(retryAfter, cancellation);
                    else
                        await Backoff(attempts, cancellation);
                    continue;
                }
                var refused = CallResult<T>.Of(CallOutcome.Refused, response.Status, error.code, error.message);
                if (busy)
                    refused.RetryAfter = retryAfter;
                if (error.code == ErrorCodes.SaveConflict)
                    refused.Conflict = SafeRead<SaveConflictReply>(response.Body);
                return refused;
            }
        }

        // How a sign-in ended: Outcome null when a token is ready; NoPlayGamesCode when it was a Play Games account's and
        // the game gave no code (ClientOptions.PlayGamesCode gave none) or one Play Games did not take, so its SignedOut says
        // nothing about the account (tasks 42a and 178). A result of the call's own, never a field another call could overwrite
        // before it is read.
        private struct SignIn
        {
            public CallOutcome? Outcome;
            public bool NoPlayGamesCode;
            // What the server said to the sign-in itself (a rate limit and its wait, whose key it refused, whose account it opened).
            public CallResult<SessionReply> Said;

            public static implicit operator SignIn(CallOutcome? outcome) => new SignIn { Outcome = outcome };

            public CallResult<T> As<T>() => Said != null ? Said.As<T>() : CallResult<T>.Of(Outcome.Value, 0, NoPlayGamesCode ? PlayGamesNeededCode : "");
        }

        private static SignIn Out(string code, bool gone, SessionReply others = null) => new SignIn
        {
            Outcome = CallOutcome.SignedOut,
            Said = new CallResult<SessionReply> { Outcome = CallOutcome.SignedOut, Status = 401, ErrorCode = code, Gone = gone, Value = others },
        };

        // The arena's own 401 says so in its body. One without it is somebody's on the way (a hotel's network, a proxy), and no word
        // about any account (task 178).
        private static bool RefusedByTheServer(CallResult<SessionReply> session) =>
            session.Outcome == CallOutcome.Refused && session.Status == 401 && session.ErrorCode == ErrorCodes.Unauthorized;

        private static CallResult<SessionReply> Unanswered(CallResult<SessionReply> session) =>
            session.Outcome == CallOutcome.Refused && session.Status == 401 ? CallResult<SessionReply>.Of(CallOutcome.Offline, 401) : session;

        private async Task<SignIn> SignInIfNeeded(CancellationToken cancellation)
        {
            if (_token != null && _clock.UtcNow < _tokenExpires - _options.RenewBefore)
                return (CallOutcome?)null;
            await _signIn.WaitAsync(cancellation);
            try
            {
                if (_token != null && _clock.UtcNow < _tokenExpires - _options.RenewBefore)
                    return (CallOutcome?)null;
                StoredAccount account = _store.LoadAccount();
                if (account == null)
                    return CallOutcome.SignedOut;
                if (account.playGames)
                {
                    // An account signed in by Play Games: a fresh code from the game for each token.
                    string code = _options.PlayGamesCode == null ? null : await _options.PlayGamesCode(cancellation);
                    if (string.IsNullOrEmpty(code))
                        return new SignIn { Outcome = CallOutcome.SignedOut, NoPlayGamesCode = true };
                    CallResult<SessionReply> byPlayGames = await Call<SessionReply>("POST", "/v1/sessions/play-games",
                        new PlayGamesRequest { authCode = code }, authed: false, retry: false, cancellation);
                    if (RefusedByTheServer(byPlayGames))
                        return new SignIn { Outcome = CallOutcome.SignedOut, NoPlayGamesCode = true };
                    if (byPlayGames.Outcome == CallOutcome.Refused && byPlayGames.ErrorCode == ErrorCodes.PlayGamesUnlinked)
                        return Out(ErrorCodes.PlayGamesUnlinked, false);
                    if (!byPlayGames.IsOk)
                    {
                        byPlayGames = Unanswered(byPlayGames);
                        return new SignIn { Outcome = byPlayGames.Outcome, Said = byPlayGames };
                    }
                    // Play Games names somebody else on this phone now: their account is not to be read, written or deleted for
                    // this one. CheckAccount reads OtherAccount, and the game asks which to keep.
                    if (!string.IsNullOrEmpty(byPlayGames.Value.playerId) && byPlayGames.Value.playerId != account.playerId)
                        return Out(OtherPlayGamesCode, false, byPlayGames.Value);
                    TakeToken(byPlayGames.Value);
                    return (CallOutcome?)null;
                }
                CallResult<SessionReply> session = await Call<SessionReply>("POST", "/v1/sessions",
                    new SessionRequest { playerId = account.playerId, secret = account.secret }, authed: false, retry: true, cancellation);
                if (RefusedByTheServer(session) && !string.IsNullOrEmpty(account.pendingSecret))
                {
                    // The old secret is refused and a new one was sent: the server took it, only its answer was lost.
                    session = await Call<SessionReply>("POST", "/v1/sessions",
                        new SessionRequest { playerId = account.playerId, secret = account.pendingSecret }, authed: false, retry: true, cancellation);
                    if (session.IsOk)
                    {
                        account.secret = account.pendingSecret;
                        account.pendingSecret = "";
                        _store.SaveAccount(account);
                    }
                }
                if (RefusedByTheServer(session))
                    return Out(session.ErrorCode, true);
                if (!session.IsOk)
                {
                    session = Unanswered(session);
                    return new SignIn { Outcome = session.Outcome, Said = session };
                }
                TakeToken(session.Value);
                return (CallOutcome?)null;
            }
            finally
            {
                _signIn.Release();
            }
        }

        private Task Backoff(int attempt, CancellationToken cancellation)
        {
            double ceiling = Math.Min(_options.MaxDelay.TotalMilliseconds, _options.FirstDelay.TotalMilliseconds * Math.Pow(2, attempt - 1));
            double wait;
            lock (_jitter)
                wait = ceiling / 2 + _jitter.NextDouble() * ceiling / 2;
            return _clock.Delay(TimeSpan.FromMilliseconds(wait), cancellation);
        }

        private string WriteBody(object body) => body switch
        {
            HandshakeRequest b => _json.Write(b),
            SessionRequest b => _json.Write(b),
            PlayGamesRequest b => _json.Write(b),
            RenewSecretRequest b => _json.Write(b),
            LinkPlayGamesRequest b => _json.Write(b),
            DeleteAccountRequest b => _json.Write(b),
            SaveUploadRequest b => _json.Write(b),
            DefenceRequest b => _json.Write(b),
            FightRequest b => _json.Write(b),
            _ => throw new ArgumentException("Not a request object.", nameof(body)),
        };

        private ErrorReply ReadError(string body) => SafeRead<ErrorReply>(body) ?? new ErrorReply();

        private TReply SafeRead<TReply>(string body) where TReply : class
        {
            if (string.IsNullOrEmpty(body))
                return null;
            try
            {
                return _json.Read<TReply>(body);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    // A call with no body in its answer.
    public sealed class Empty
    {
    }
}
