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

    // The port of a listening address ("http://*:5000", "http://[::1]:80"), the scheme's default without one; -1 when it
    // does not parse.
    private static int PortOf(string url)
    {
        try
        {
            return BindingAddress.Parse(url).Port;
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            return -1;
        }
    }

    // The words for a start that cannot go on, when its trouble is the operator's (the store, a setting, a port in use); null for a
    // fault of the program, whose stack is wanted.
    public static string? StartTrouble(Exception e) => e switch
    {
        DatabaseNotUnderstoodException or StoreStartException => e.Message,
        InvalidOperationException or ArgumentException when e.Message.StartsWith("Server:", StringComparison.Ordinal) => e.Message,
        IOException when e.InnerException is Microsoft.AspNetCore.Connections.AddressInUseException => e.Message + " Another copy of the server may be running.",
        _ => null,
    };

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
            // Every page is read before the first request (SqliteStore.Understands): of a large file that is minutes on a slow disk, and a start
            // that says nothing meanwhile looks like one that hangs.
            var file = new FileInfo(path);
            if (file.Exists && file.Length > 200L << 20)
            {
                services.GetRequiredService<ILoggerFactory>().CreateLogger("Cryptforge.Store")
                    .LogInformation("reading the whole database once before the start: {Mb} MB", file.Length >> 20);
            }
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
        // The arena table the server fights under (task 23d): "Server:Rules", "current" by default, "release", "six" or "shared".
        builder.Services.AddSingleton(services => new FightService(services.GetRequiredService<IStore>(),
            services.GetRequiredService<TimeProvider>(),
            int.TryParse(services.GetRequiredService<IConfiguration>()["Server:RivalSeed"], out int rivalSeed) ? rivalSeed : 2026,
            ServerRules.Named(services.GetRequiredService<IConfiguration>()["Server:Rules"])));
        // Leagues and seasons: the service, and the minute tick that closes ended weeks ("Server:LeagueCloser" false
        // turns the tick off; requests still close weeks).
        builder.Services.AddSingleton<LeagueService>();
        // Rate, size and time limits (task 12).
        builder.AddArenaLimits();
        // Retention (task 13): the daily job, off with "Server:RetentionJob" false; "admin retention" runs it by hand.
        builder.Services.AddSingleton(services => new Retention(services.GetRequiredService<IStore>(), services.GetRequiredService<TimeProvider>(),
            int.TryParse(services.GetRequiredService<IConfiguration>()["Server:RetentionBatch"], NumberStyles.None, CultureInfo.InvariantCulture, out int batch) && batch > 0
                ? batch : Retention.DefaultBatch));
        // Logging: none by default; "Server:Logging" = "json" writes one JSON line per request to the console (task 13:
        // the route's template, status and time - nothing personal) and the framework's warnings.
        builder.Logging.ClearProviders();
        // The framework's own request lines carry raw paths (with ids in them): only its warnings pass, for any provider.
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.Logging.AddFilter("System", LogLevel.Warning);
        configure?.Invoke(builder);
        // The configuration is whole only now: a setting read above this line would miss one the caller made (the tests turned
        // both jobs off, and both ran).
        IReadOnlyList<string> unknownSettings = ServerSettings.Check(builder.Configuration);
        if (!string.Equals(builder.Configuration["Server:LeagueCloser"], "false", StringComparison.OrdinalIgnoreCase))
            builder.Services.AddHostedService<LeagueCloser>();
        if (!string.Equals(builder.Configuration["Server:RetentionJob"], "false", StringComparison.OrdinalIgnoreCase))
            builder.Services.AddHostedService<RetentionJob>();
        if (string.Equals(builder.Configuration["Server:Logging"], "json", StringComparison.OrdinalIgnoreCase))
            builder.Logging.AddJsonConsole();
        // A graceful stop (task 21; Ctrl+C, SIGTERM or a service stop): the listener closes, the requests in flight finish
        // within "Server:StopSeconds" (30 by default), the jobs end, then the WAL is folded into the database.
        int stopSeconds = int.TryParse(builder.Configuration["Server:StopSeconds"], NumberStyles.None, CultureInfo.InvariantCulture, out int ss) && ss > 0 ? ss : 30;
        builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(stopSeconds));
        // The proxies whose X-Forwarded-For is read (task 19): none unless listed.
        builder.Services.AddSingleton(TrustedProxies.Parse(builder.Configuration["Server:TrustedProxies"]));
        // /metricz's own loopback port (task 19, T38): off unless Server:MetricsPort names one. It is added beside the
        // public addresses, never instead of them. A setting that is not a port leaves it off with a warning (task 42d).
        var startWarnings = unknownSettings.Select(name => $"{name} is not a setting of this server: it does nothing").ToList();
        if (!builder.Environment.IsDevelopment() && string.Equals(builder.Configuration["Server:FakePlayGames"], "true", StringComparison.OrdinalIgnoreCase))
            startWarnings.Add("Server:FakePlayGames is on: anyone can sign in to any account linked to Play Games");
        string? metricsSetting = builder.Configuration["Server:MetricsPort"];
        int metricsPort = 0;
        if (!string.IsNullOrWhiteSpace(metricsSetting))
        {
            if (int.TryParse(metricsSetting, NumberStyles.None, CultureInfo.InvariantCulture, out int mp) && mp <= 65535)
                metricsPort = mp;
            else
                startWarnings.Add($"Server:MetricsPort \"{metricsSetting}\" is not a port: /metricz is off");
        }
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
            // Task 42d: a metrics port that is also a public one would answer /metricz on the public address (or fail to
            // bind): the start refuses it. Kestrel's own endpoints from configuration are public addresses too.
            IEnumerable<string> publicUrls = urls.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Concat(builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Select(e => e["Url"] ?? ""));
            foreach (string url in publicUrls)
            {
                if (PortOf(url) == metricsPort)
                {
                    throw new InvalidOperationException(
                        $"Server:MetricsPort {metricsPort} is also a public port ({url}): /metricz would answer on the public address. Pick another port.");
                }
            }
            builder.WebHost.UseUrls(urls + ";http://127.0.0.1:" + metricsPort.ToString(CultureInfo.InvariantCulture));
        }

        WebApplication app = builder.Build();
        // Open and migrate the store now, not on the first request; a database it does not understand stops the start. A path where
        // there is none is a new server's, or a mistyped setting's: the operator is told.
        string databasePath = System.IO.Path.GetFullPath(DatabasePath(app.Configuration, app.Environment));
        if (!File.Exists(databasePath))
            startWarnings.Add($"there was no database at {databasePath}: a new, empty one was made");
        IStore openedStore = app.Services.GetRequiredService<IStore>();
        ILogger lifetime = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Cryptforge.Lifetime");
        app.Lifetime.ApplicationStopping.Register(() =>
        {
            lifetime.LogWarning("stopping: the requests in flight finish, then the WAL is folded");
            // LIST-7 task 112: but not a save that needs minutes. One on its way for ten seconds is cut, and the phone sends it again.
            SaveSlots saves = app.Services.GetRequiredService<SaveSlots>();
            _ = Task.Run(async () =>
            {
                for (int i = 0; i < stopSeconds * 4 && saves.InUse > 0; i++)
                {
                    saves.DropOlderThan(TimeSpan.FromSeconds(10));
                    await Task.Delay(250);
                }
            });
        });
        // The start's warnings (task 42d): in the log, and on the console's error stream when the log is off (the default).
        bool jsonLog = string.Equals(app.Configuration["Server:Logging"], "json", StringComparison.OrdinalIgnoreCase);
        app.Lifetime.ApplicationStarted.Register(() =>
        {
            var warnings = new List<string>(startWarnings);
            if (metricsPort > 0)
            {
                // Asked for but not bound: an endpoint of Kestrel's own (configuration or code) replaces the urls the port
                // was added to, and Kestrel binds only those.
                ICollection<string>? bound = app.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>()
                    .Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()?.Addresses;
                if (bound is not null && !bound.Any(a => PortOf(a) == metricsPort))
                    warnings.Add($"Server:MetricsPort {metricsPort} was asked for but is not bound (Kestrel's own endpoints replace the urls): /metricz is off");
            }
            foreach (string warning in warnings)
            {
                lifetime.LogWarning("start: {Warning}", warning);
                if (!jsonLog)
                    Console.Error.WriteLine("warning: " + warning);
            }
        });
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
            catch (StoreFullException) when (!context.Response.HasStarted)
            {
                Operations.CountStorageFull();
                context.Response.Clear();
                await ApiErrors.Write(context, ErrorCodes.StorageFull, Operations.StorageFullMessage);
            }
            catch (Exception e) when (context.RequestAborted.IsCancellationRequested &&
                                      e is OperationCanceledException or Microsoft.AspNetCore.Connections.ConnectionResetException)
            {
                // The client hung up while its request was read: no one to answer, and nothing failed here. The request log
                // has it as a 499.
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

        // Whether the server can answer now, for whatever sends it traffic: the store reads, and no stop has begun. /healthz says
        // only that the process lives, and stays "ok" beside a store that fails.
        app.MapGet("/readyz", (IStore store, IHostApplicationLifetime life) =>
        {
            try
            {
                if (!life.ApplicationStopping.IsCancellationRequested)
                {
                    store.Read(s => s.FindPlayer(""));
                    return Results.Json(new HealthReply { status = "ready", rulesVersion = arenaRules.Version, rulesHash = CoreIdentity.Hex(arenaRules.Hash) });
                }
            }
            catch (Exception)
            {
                // Whatever the store's trouble is, the answer is the same; the requests that meet it log it.
            }
            return ApiErrors.Reply(ErrorCodes.Busy, "Not ready.");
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

        // "{*path}", not the default pattern, which leaves out every path that looks like a file.
        app.MapFallback("{*path}", () => ApiErrors.Reply(ErrorCodes.NotFound, "No such endpoint."));
        return app;
    }
}

// Times on the wire: ISO 8601, UTC, to the second ("2026-12-14T09:30:00Z").
public static class WireTime
{
    public static string Format(DateTimeOffset time) =>
        time.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
