using System.Globalization;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// Builds the host. Program.Main runs it; the tests build it on a free local port and talk to it over HTTP.
public static class ServerApp
{
    // The oldest app version allowed to talk arena; configuration "Server:MinAppVersion".
    public const string DefaultMinAppVersion = "0.1";

    // The message of /v1/dev/fail's exception: a stand-in for data no log may hold.
    public const string DevFailureData = "player p0123 secret 4242";

    public static string DatabasePath(IConfiguration configuration, IHostEnvironment environment) =>
        configuration["Server:Database"] ?? System.IO.Path.Combine(environment.ContentRootPath, ".data", "arena.db");

    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(args);
        // The wire objects are plain classes with public fields (Unity's JsonUtility reads them on the phone), so the
        // serializer must include fields; their names are already camelCase.
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.IncludeFields = true);
        // Time comes from TimeProvider everywhere (docs/73 section 2); tests replace it with a fake clock.
        builder.Services.AddSingleton(TimeProvider.System);
        // The store: one SQLite file, migrated at start (configuration "Server:Database"; default .data/arena.db under
        // the content root, which Server/.gitignore keeps out of git).
        builder.Services.AddSingleton(services =>
        {
            IConfiguration configuration = services.GetRequiredService<IConfiguration>();
            IHostEnvironment environment = services.GetRequiredService<IHostEnvironment>();
            return new StorageGuard(DatabasePath(configuration, environment), Limits.Settings.From(configuration).MaxDatabaseMb);
        });
        builder.Services.AddSingleton<IStore>(services =>
        {
            IConfiguration configuration = services.GetRequiredService<IConfiguration>();
            IHostEnvironment environment = services.GetRequiredService<IHostEnvironment>();
            string path = DatabasePath(configuration, environment);
            // How long a request waits for the write lock before it answers 503 "busy" ("Server:StorePatienceMs").
            TimeSpan patience = TimeSpan.FromMilliseconds(
                int.TryParse(configuration["Server:StorePatienceMs"], out int ms) && ms > 0 ? ms : 10_000);
            return SqliteStore.OpenAndMigrate(path, patience);
        });
        // The Play Games link: the fake in Development runs or when "Server:FakePlayGames" is "true" (tests), otherwise
        // a verifier that accepts nothing - no real one exists until the owner sets up a Google project (task 04).
        builder.Services.AddSingleton<IPlayGamesVerifier>(services =>
        {
            IHostEnvironment environment = services.GetRequiredService<IHostEnvironment>();
            bool fake = environment.IsDevelopment() ||
                        string.Equals(services.GetRequiredService<IConfiguration>()["Server:FakePlayGames"], "true", StringComparison.OrdinalIgnoreCase);
            return fake ? new FakePlayGamesVerifier() : new DisabledPlayGamesVerifier();
        });
        // Ranked fights; generated rivals are drawn from "Server:RivalSeed" (2026 by default).
        // The arena table the server fights under (task 23d): "Server:Rules", "current" (today's) by default, "six" or "shared".
        builder.Services.AddSingleton(services => new FightService(services.GetRequiredService<IStore>(),
            services.GetRequiredService<TimeProvider>(),
            int.TryParse(services.GetRequiredService<IConfiguration>()["Server:RivalSeed"], out int rivalSeed) ? rivalSeed : 2026,
            ServerRules.Named(services.GetRequiredService<IConfiguration>()["Server:Rules"])));
        // Leagues and seasons: the service, and the minute tick that closes ended weeks ("Server:LeagueCloser" false
        // turns the tick off; requests still close weeks).
        builder.Services.AddSingleton<LeagueService>();
        if (!string.Equals(builder.Configuration["Server:LeagueCloser"], "false", StringComparison.OrdinalIgnoreCase))
            builder.Services.AddHostedService<LeagueCloser>();
        // Rate, size and time limits (task 12).
        builder.AddArenaLimits();
        // Retention (task 13): the daily job, off with "Server:RetentionJob" false; "admin retention" runs it by hand.
        builder.Services.AddSingleton(services => new Retention(services.GetRequiredService<IStore>(), services.GetRequiredService<TimeProvider>(),
            int.TryParse(services.GetRequiredService<IConfiguration>()["Server:RetentionBatch"], NumberStyles.None, CultureInfo.InvariantCulture, out int batch) && batch > 0
                ? batch : Retention.DefaultBatch));
        if (!string.Equals(builder.Configuration["Server:RetentionJob"], "false", StringComparison.OrdinalIgnoreCase))
            builder.Services.AddHostedService<RetentionJob>();
        // Logging: none by default; "Server:Logging" = "json" writes one JSON line per request to the console (task 13:
        // the route's template, status and time - nothing personal) and the framework's warnings.
        builder.Logging.ClearProviders();
        // The framework's own request lines carry raw paths (with ids in them): only its warnings pass, for any provider.
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Logging.AddFilter("System", LogLevel.Warning);
        if (string.Equals(builder.Configuration["Server:Logging"], "json", StringComparison.OrdinalIgnoreCase))
            builder.Logging.AddJsonConsole();
        // A graceful stop (task 21; Ctrl+C, SIGTERM or a service stop): the listener closes, the requests in flight finish
        // within "Server:StopSeconds" (30 by default), the jobs end, then the WAL is folded into the database.
        int stopSeconds = int.TryParse(builder.Configuration["Server:StopSeconds"], NumberStyles.None, CultureInfo.InvariantCulture, out int ss) && ss > 0 ? ss : 30;
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(stopSeconds));
        configure?.Invoke(builder);
        // The proxies whose X-Forwarded-For is read (task 19): none unless listed.
        builder.Services.AddSingleton(TrustedProxies.Parse(builder.Configuration["Server:TrustedProxies"]));
        // /metricz's own loopback port (task 19, T38): off unless Server:MetricsPort names one. It is added beside the
        // public addresses, never instead of them.
        int metricsPort = int.TryParse(builder.Configuration["Server:MetricsPort"], NumberStyles.None, CultureInfo.InvariantCulture, out int mp) ? mp : 0;
        if (metricsPort > 0)
        {
            // The public addresses as the host would have them: urls, then http_ports (the .NET container images set
            // ASPNETCORE_HTTP_PORTS; task 25), then Kestrel's default.
            string? ports = builder.WebHost.GetSetting("http_ports") ?? builder.Configuration["http_ports"] ??
                            Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS");
            string urls = builder.WebHost.GetSetting(WebHostDefaults.ServerUrlsKey) ?? builder.Configuration["urls"] ??
                          Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ??
                          (string.IsNullOrWhiteSpace(ports) ? null
                              : string.Join(";", ports.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(p => "http://*:" + p))) ??
                          "http://localhost:5000";
            builder.WebHost.UseUrls(urls + ";http://127.0.0.1:" + metricsPort.ToString(CultureInfo.InvariantCulture));
        }

        WebApplication app = builder.Build();
        // Open and migrate the store now, not on the first request; a database it does not understand stops the start.
        IStore openedStore = app.Services.GetRequiredService<IStore>();
        ILogger lifetime = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Cryptforge.Lifetime");
        app.Lifetime.ApplicationStopping.Register(() => lifetime.LogWarning("stopping: the requests in flight finish, then the WAL is folded"));
        // Runs after the listener has drained and every hosted job has stopped, so nothing writes any more.
        app.Lifetime.ApplicationStopped.Register(() =>
        {
            if (openedStore is SqliteStore sqlite)
            {
                bool folded = sqlite.Fold();
                if (folded)
                    lifetime.LogWarning("stopped: the WAL is folded into the database");
                else
                    lifetime.LogError("stopped: the WAL could not be folded in whole; the next start reads it");
            }
        });
        // The request log is outermost, so it sees the status the errors below turn into: a 503 "busy" and a 500 are
        // logged and counted like any answer (task 17).
        app.UseRequestLog();
        ILogger failures = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Cryptforge.Failures");
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (StoreBusyException) when (!context.Response.HasStarted)
            {
                context.Response.Clear();
                await ApiErrors.Write(context, ErrorCodes.Busy, "The server is busy; try again shortly.");
            }
            catch (Exception e) when (!context.Response.HasStarted)
            {
                // Never an exception page, never internals in the message. The log gets the type and the stack, never
                // the exception's message or the exception itself (a provider would print its message, which may hold data).
                string route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(none)";
                failures.LogError("unhandled {Type} in {Method} {Route}\n{Stack}", e.GetType().FullName, context.Request.Method, route,
                    e.StackTrace ?? "");
                context.Response.Clear();
                await ApiErrors.Write(context, ErrorCodes.Internal, "The server failed to answer this request.");
            }
        });

        app.UseArenaLimits();

        string minAppVersion = app.Configuration["Server:MinAppVersion"] ?? DefaultMinAppVersion;
        if (!VersionGate.TryParseAppVersion(minAppVersion, out _))
            throw new InvalidOperationException("Server:MinAppVersion is not a version.");
        // Read now, so a Server:Rules this build does not know stops the start.
        Cryptforge.Arena.ArenaRules arenaRules = app.Services.GetRequiredService<FightService>().Rules;

        app.MapGet("/healthz", () => new HealthReply
        {
            status = "ok",
            rulesVersion = arenaRules.Version,
            rulesHash = CoreIdentity.Hex(arenaRules.Hash),
        });

        app.MapPost("/v1/handshake", async (HttpContext context, TimeProvider clock) =>
        {
            (HandshakeRequest? request, IResult? error) = await JsonBody.Read<HandshakeRequest>(context);
            if (error is not null)
                return error;
            string? refused = VersionGate.Check(request!, minAppVersion, arenaRules);
            if (refused == ErrorCodes.BadRequest)
                return ApiErrors.Reply(refused, "appVersion must be major.minor[.patch[.build]].");
            if (refused is not null)
                return ApiErrors.Reply(refused, "This app's version or arena rules are not the server's; update the app.");
            return Results.Json(new HandshakeReply
            {
                wireVersion = WireVersion.Current,
                rulesVersion = arenaRules.Version,
                rulesHash = CoreIdentity.Hex(arenaRules.Hash),
                minAppVersion = minAppVersion,
                serverTime = WireTime.Format(clock.GetUtcNow()),
            });
        });

        app.MapMetrics(metricsPort);
        app.MapAccounts();
        app.MapAccountData();
        app.MapSaves();
        app.MapArenaDefence();
        app.MapArenaFights();
        app.MapLeagues();

        if (app.Environment.IsDevelopment())
        {
            app.MapGet("/v1/dev/duel", () =>
            {
                Cryptforge.Arena.DuelMatch match = CoreIdentity.DevDuel();
                return new DevDuelReply
                {
                    rulesVersion = CoreIdentity.RulesVersion,
                    rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
                    seed = CoreIdentity.DevDuelSeed,
                    winner = match.Winner,
                    fingerprint = CoreIdentity.Hex(match.Fingerprint),
                };
            });
        }

        if (app.Environment.IsDevelopment())
        {
            // Takes the write lock and counts the players: shows the store answering through the host (and its 503).
            app.MapPost("/v1/dev/store-probe", (IStore store) => Results.Json(new { players = store.Write(s => s.CountPlayers()) }));
            // Fails on purpose, with data in its message that must never reach a log (task 17).
            app.MapPost("/v1/dev/fail", IResult () => throw new InvalidOperationException(DevFailureData));
            // Waits, then writes: a request still in flight when a stop begins (task 21).
            app.MapPost("/v1/dev/slow", async (IStore store, int ms) =>
            {
                await Task.Delay(Math.Clamp(ms, 0, 10_000));
                return Results.Json(new { players = store.Write(s => s.CountPlayers()) });
            });
        }

        app.MapFallback(() => ApiErrors.Reply(ErrorCodes.NotFound, "No such endpoint."));
        return app;
    }
}

// Times on the wire: ISO 8601, UTC, to the second ("2026-12-14T09:30:00Z").
public static class WireTime
{
    public static string Format(DateTimeOffset time) =>
        time.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
