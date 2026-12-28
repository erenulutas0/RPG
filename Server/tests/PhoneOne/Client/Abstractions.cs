// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace PhoneOne.Client
{
    // One HTTP exchange, without any HTTP library's types: the game can implement it with UnityWebRequest, the tests
    // with HttpClient.
    public sealed class TransportRequest
    {
        public string Method = "GET";
        // The path and query, starting with "/v1/...".
        public string Path = "";
        public Dictionary<string, string> Headers = new Dictionary<string, string>();
        // JSON, or null for no body.
        public string Body;
        // How long this exchange may take in whole seconds, the body's sending included; 0 for the transport's own limit. A save
        // on a slow link takes minutes (LIST-7 task 112): a transport with one limit for every call never gets it there.
        public int TimeoutSeconds;
    }

    public sealed class TransportResponse
    {
        public int Status;
        public string Body = "";
        // The answer's Retry-After in whole seconds (a 429 or 503 says how long to wait); 0 when it has none.
        public int RetryAfterSeconds;
    }

    // The network. Throws TransportException when nothing came back (no connection, a timeout, a dropped answer).
    public interface ITransport
    {
        Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation);
    }

    // Nothing came back: the request may or may not have reached the server.
    public sealed class TransportException : Exception
    {
        public TransportException(string message, Exception inner = null) : base(message, inner)
        {
        }
    }

    // JSON for the wire objects (Unity's JsonUtility on the phone).
    public interface IJson
    {
        string Write<T>(T value);
        T Read<T>(string json);
    }

    // The clock (UTC) and waiting, so tests run backoff instantly and the game uses its own.
    public interface IClock
    {
        DateTimeOffset UtcNow { get; }
        Task Delay(TimeSpan delay, CancellationToken cancellation);
    }

    // What the game keeps between sessions: the account's credentials, and fights sent but not yet answered.
    public interface IClientStore
    {
        // null when there is no account yet.
        StoredAccount LoadAccount();
        void SaveAccount(StoredAccount account);

        // A fight whose request went out without an answer: resent with the same Idempotency-Key until answered.
        PendingFight LoadPendingFight();
        void SavePendingFight(PendingFight pending);
        void ClearPendingFight();
    }

    [Serializable]
    public sealed class StoredAccount
    {
        public string playerId = "";
        public string secret = "";
        // A new secret sent to the server whose answer has not come back yet: tried when the old one is refused.
        public string pendingSecret = "";
        // Signed in with Play Games, not a secret (task 24): an account found on a new phone, or one whose secret was
        // replaced on another phone. Each new token takes a fresh code from the game (ClientOptions.PlayGamesCode).
        public bool playGames;
        // The account this phone held before UsePlayGamesAccount replaced it with another (task 42b): kept, so the player
        // can go back to it (ArenaClient.UsePreviousAccount). Empty when nothing was replaced.
        public string previousPlayerId = "";
        public string previousSecret = "";
        // The replaced account's pendingSecret, kept with it: a renewal whose answer was lost still signs in after the
        // player goes back.
        public string previousPendingSecret = "";
    }

    [Serializable]
    public sealed class PendingFight
    {
        public string key = "";
        // The FightRequest as JSON, exactly as first sent.
        public string request = "";
    }

    public sealed class SystemClock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

        public Task Delay(TimeSpan delay, CancellationToken cancellation) => Task.Delay(delay, cancellation);
    }
}
