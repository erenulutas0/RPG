using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Accounts and sessions (docs/73 task 04).
public sealed class AccountTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    internal static async Task<CreateAccountReply> CreateAccount(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsync("/v1/accounts", null);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        return (await response.Content.ReadFromJsonAsync<CreateAccountReply>(Json))!;
    }

    internal static async Task<SessionReply> SignIn(HttpClient client, CreateAccountReply account)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/v1/sessions",
            new SessionRequest { playerId = account.playerId, secret = account.secret }, Json);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        return (await response.Content.ReadFromJsonAsync<SessionReply>(Json))!;
    }

    internal static HttpRequestMessage Authorized(HttpMethod method, string path, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        return request;
    }

    internal static HttpRequestMessage Deletion(CreateAccountReply account, string token) =>
        Authorized(HttpMethod.Delete, "/v1/account", token, new DeleteAccountRequest { secret = account.secret });

    internal static LinkPlayGamesRequest Link(CreateAccountReply account, PlayGamesRequest code) =>
        new() { authCode = code.authCode, secret = account.secret };

    private static async Task<HttpStatusCode> AccountStatus(HttpClient client, string token)
    {
        HttpResponseMessage response = await client.SendAsync(Authorized(HttpMethod.Get, "/v1/account", token));
        return response.StatusCode;
    }

    [Test]
    public async Task AnAccountSignsInAndReadsItself()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await CreateAccount(host.Client);
        Assert.That(Credentials.IsPlayerId(account.playerId), Is.True, account.playerId);
        Assert.That(Credentials.IsSecretOrToken(account.secret), Is.True);
        Assert.That(DisplayNames.IsDrawable(account.displayName), Is.True, account.displayName);

        SessionReply session = await SignIn(host.Client, account);
        Assert.That(Credentials.IsSecretOrToken(session.token), Is.True);
        Assert.That(session.expiresAt, Is.EqualTo(WireTime.Format(host.Clock.GetUtcNow() + TimeSpan.FromHours(24))));

        HttpResponseMessage me = await host.Client.SendAsync(Authorized(HttpMethod.Get, "/v1/account", session.token));
        Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        AccountReply? reply = await me.Content.ReadFromJsonAsync<AccountReply>(Json);
        Assert.That(reply!.playerId, Is.EqualTo(account.playerId));
        Assert.That(reply.displayName, Is.EqualTo(account.displayName));
        Assert.That(reply.playGamesLinked, Is.False);
    }

    [Test]
    public async Task AWrongSecretOrUnknownPlayerIsTheSame401()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await CreateAccount(host.Client);
        var attempts = new[]
        {
            new SessionRequest { playerId = account.playerId, secret = Credentials.NewSecret() },
            new SessionRequest { playerId = Credentials.NewPlayerId(), secret = account.secret },
            new SessionRequest { playerId = account.playerId, secret = account.secret.ToUpperInvariant() },
            new SessionRequest { playerId = account.playerId, secret = "" },
            new SessionRequest { playerId = "", secret = "" },
        };
        var bodies = new HashSet<string>();
        foreach (SessionRequest attempt in attempts)
        {
            HttpResponseMessage response = await host.Client.PostAsJsonAsync("/v1/sessions", attempt, Json);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            bodies.Add(await response.Content.ReadAsStringAsync());
        }
        Assert.That(bodies, Has.Count.EqualTo(1), "every refusal reads the same");
    }

    // A wrong, malformed, expired or revoked token never passes.
    [Test]
    public async Task ABadTokenNeverPasses()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await CreateAccount(host.Client);
        SessionReply session = await SignIn(host.Client, account);

        Assert.That(await AccountStatus(host.Client, Credentials.NewToken()), Is.EqualTo(HttpStatusCode.Unauthorized), "wrong");
        Assert.That(await AccountStatus(host.Client, session.token.ToUpperInvariant()), Is.EqualTo(HttpStatusCode.Unauthorized), "case");
        Assert.That(await AccountStatus(host.Client, session.token[..63]), Is.EqualTo(HttpStatusCode.Unauthorized), "short");
        Assert.That(await AccountStatus(host.Client, session.token + "0"), Is.EqualTo(HttpStatusCode.Unauthorized), "long");
        HttpResponseMessage none = await host.Client.GetAsync("/v1/account");
        Assert.That(none.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "none");
        var basic = new HttpRequestMessage(HttpMethod.Get, "/v1/account");
        basic.Headers.Authorization = new AuthenticationHeaderValue("Basic", session.token);
        Assert.That((await host.Client.SendAsync(basic)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "scheme");

        // Expiry: valid a second before 24 hours, refused at 24 hours.
        host.Clock.Advance(TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1));
        Assert.That(await AccountStatus(host.Client, session.token), Is.EqualTo(HttpStatusCode.OK), "just before expiry");
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.That(await AccountStatus(host.Client, session.token), Is.EqualTo(HttpStatusCode.Unauthorized), "expired");

        // Revocation: sign out, and the token is dead while another session lives.
        SessionReply second = await SignIn(host.Client, account);
        SessionReply third = await SignIn(host.Client, account);
        HttpResponseMessage signOut = await host.Client.SendAsync(Authorized(HttpMethod.Delete, "/v1/sessions", second.token));
        Assert.That(signOut.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(await AccountStatus(host.Client, second.token), Is.EqualTo(HttpStatusCode.Unauthorized), "revoked");
        Assert.That(await AccountStatus(host.Client, third.token), Is.EqualTo(HttpStatusCode.OK), "other session");
    }

    [Test]
    public async Task ANameIsRedrawnFromTheWordList()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await CreateAccount(host.Client);
        SessionReply session = await SignIn(host.Client, account);
        var names = new HashSet<string> { account.displayName };
        for (int i = 0; i < 5; i++)
        {
            HttpResponseMessage response = await host.Client.SendAsync(Authorized(HttpMethod.Post, "/v1/account/name", session.token));
            AccountReply? reply = await response.Content.ReadFromJsonAsync<AccountReply>(Json);
            Assert.That(DisplayNames.IsDrawable(reply!.displayName), Is.True, reply.displayName);
            names.Add(reply.displayName);
        }
        Assert.That(names.Count, Is.GreaterThan(1), "a redraw changes the name (16 million names)");
        Assert.That(DisplayNames.AdjectiveCount * DisplayNames.NounCount * 10_000, Is.GreaterThan(10_000_000));
    }

    [Test]
    public async Task PlayGamesLinksOnePlayerAndSignsItIn()
    {
        await using TestHost host = await TestHost.Start("Production",
            builder => builder.Configuration["Server:FakePlayGames"] = "true");
        CreateAccountReply first = await CreateAccount(host.Client);
        CreateAccountReply second = await CreateAccount(host.Client);
        SessionReply firstSession = await SignIn(host.Client, first);
        SessionReply secondSession = await SignIn(host.Client, second);
        var code = new PlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "g-12345" };

        HttpResponseMessage linked = await host.Client.SendAsync(Authorized(HttpMethod.Post, "/v1/account/play-games", firstSession.token, Link(first, code)));
        Assert.That(linked.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await linked.Content.ReadFromJsonAsync<AccountReply>(Json))!.playGamesLinked, Is.True);

        HttpResponseMessage taken = await host.Client.SendAsync(Authorized(HttpMethod.Post, "/v1/account/play-games", secondSession.token, Link(second, code)));
        Assert.That(taken.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await taken.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.PlayGamesTaken));

        HttpResponseMessage signedIn = await host.Client.PostAsJsonAsync("/v1/sessions/play-games", code, Json);
        Assert.That(signedIn.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        SessionReply? session = await signedIn.Content.ReadFromJsonAsync<SessionReply>(Json);
        HttpResponseMessage me = await host.Client.SendAsync(Authorized(HttpMethod.Get, "/v1/account", session!.token));
        Assert.That((await me.Content.ReadFromJsonAsync<AccountReply>(Json))!.playerId, Is.EqualTo(first.playerId));

        HttpResponseMessage unknown = await host.Client.PostAsJsonAsync("/v1/sessions/play-games",
            new PlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "nobody" }, Json);
        Assert.That(unknown.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await unknown.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.PlayGamesUnlinked), "said to nobody but the holder of that Play Games account");
        HttpResponseMessage forged = await host.Client.PostAsJsonAsync("/v1/sessions/play-games",
            new PlayGamesRequest { authCode = "g-12345" }, Json);
        Assert.That(forged.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "not a code the verifier accepts");
        Assert.That((await forged.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.Unauthorized));
    }

    [Test]
    public async Task WithoutTheFakePlayGamesAcceptsNothing()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await CreateAccount(host.Client);
        SessionReply session = await SignIn(host.Client, account);
        HttpResponseMessage response = await host.Client.SendAsync(Authorized(HttpMethod.Post, "/v1/account/play-games", session.token,
            new LinkPlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "g-1", secret = account.secret }));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    // The store keeps hashes only: no secret, token or Play Games id in any column of any table.
    [Test]
    public async Task OnlyHashesAreStored()
    {
        await using TestHost host = await TestHost.Start("Production",
            builder => builder.Configuration["Server:FakePlayGames"] = "true");
        CreateAccountReply account = await CreateAccount(host.Client);
        SessionReply session = await SignIn(host.Client, account);
        await host.Client.SendAsync(Authorized(HttpMethod.Post, "/v1/account/play-games", session.token,
            new LinkPlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "g-secret-id", secret = account.secret }));
        string everything = DumpAllText(host.Database.Path);
        Assert.That(everything, Does.Contain(account.playerId));
        Assert.That(everything, Does.Contain(Credentials.Hash(account.secret)));
        Assert.That(everything, Does.Not.Contain(account.secret));
        Assert.That(everything, Does.Not.Contain(session.token));
        Assert.That(everything, Does.Not.Contain("g-secret-id"));
    }

    // Nothing the server logs - at any level, from any category - carries a secret or a token.
    [Test]
    public async Task SecretsAreInNoLogLine()
    {
        var lines = new LogCapture();
        await using TestHost host = await TestHost.Start("Production", builder =>
        {
            builder.Configuration["Server:FakePlayGames"] = "true";
            builder.Logging.SetMinimumLevel(LogLevel.Trace);
            builder.Logging.AddProvider(lines);
        });
        CreateAccountReply account = await CreateAccount(host.Client);
        SessionReply session = await SignIn(host.Client, account);
        await AccountStatus(host.Client, session.token);
        await host.Client.SendAsync(Authorized(HttpMethod.Post, "/v1/account/name", session.token));
        await host.Client.SendAsync(Authorized(HttpMethod.Post, "/v1/account/play-games", session.token,
            new LinkPlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "g-log-id", secret = account.secret }));
        await host.Client.SendAsync(Authorized(HttpMethod.Delete, "/v1/sessions", session.token));
        await AccountStatus(host.Client, session.token);
        string all = lines.Text;
        Assert.That(all, Is.Not.Empty, "the capture saw the host's own logging");
        Assert.That(all, Does.Not.Contain(account.secret));
        Assert.That(all, Does.Not.Contain(session.token));
        Assert.That(all, Does.Not.Contain("g-log-id"));
    }

    [Test]
    public void SecretsMatchInConstantTimeAndOnlyThemselves()
    {
        string secret = Credentials.NewSecret();
        string hash = Credentials.Hash(secret);
        Assert.That(Credentials.Matches(secret, hash), Is.True);
        Assert.That(Credentials.Matches(Credentials.NewSecret(), hash), Is.False);
        Assert.That(Credentials.Matches(secret, ""), Is.False);
        Assert.That(Credentials.Matches(secret, hash.ToUpperInvariant()), Is.False);
        Assert.That(Enumerable.Range(0, 100).Select(_ => Credentials.NewSecret()), Is.Unique);
    }

    internal static string DumpAllText(string path)
    {
        SqliteConnection.ClearAllPools();
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        var tables = new List<string>();
        using (SqliteCommand list = connection.CreateCommand())
        {
            list.CommandText = "SELECT name FROM sqlite_schema WHERE type = 'table' AND name NOT LIKE 'sqlite_%';";
            using SqliteDataReader reader = list.ExecuteReader();
            while (reader.Read())
                tables.Add(reader.GetString(0));
        }
        var all = new System.Text.StringBuilder();
        foreach (string table in tables)
        {
            using SqliteCommand select = connection.CreateCommand();
            select.CommandText = $"SELECT * FROM \"{table}\";";
            using SqliteDataReader rows = select.ExecuteReader();
            while (rows.Read())
            {
                for (int i = 0; i < rows.FieldCount; i++)
                    all.Append(table).Append('.').Append(rows.GetName(i)).Append('=').Append(rows.IsDBNull(i) ? "" : Convert.ToString(rows.GetValue(i))).Append('\n');
            }
        }
        return all.ToString();
    }

    private sealed class LogCapture : ILoggerProvider
    {
        private readonly List<string> _lines = new();

        public string Text
        {
            get
            {
                lock (_lines)
                    return string.Join("\n", _lines);
            }
        }

        public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

        public void Dispose()
        {
        }

        private sealed class Logger : ILogger
        {
            private readonly LogCapture _owner;
            private readonly string _category;

            public Logger(LogCapture owner, string category)
            {
                _owner = owner;
                _category = category;
            }

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                lock (_owner._lines)
                    _owner._lines.Add($"{logLevel} {_category}: {formatter(state, exception)} {exception}");
            }
        }
    }
}
