using System.Globalization;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// Builds the host. Program.Main runs it; the tests build it on a free local port and talk to it over HTTP.
public static class ServerApp
{
    // The oldest app version allowed to talk arena; configuration "Server:MinAppVersion".
    public const string DefaultMinAppVersion = "0.1";

    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(args);
        // The wire objects are plain classes with public fields (Unity's JsonUtility reads them on the phone), so the
        // serializer must include fields; their names are already camelCase.
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.IncludeFields = true);
        // Time comes from TimeProvider everywhere (docs/73 section 2); tests replace it with a fake clock.
        builder.Services.AddSingleton(TimeProvider.System);
        // No request logging by default: nothing personal ever reaches a log line (docs/73 section 2).
        builder.Logging.ClearProviders();
        configure?.Invoke(builder);

        WebApplication app = builder.Build();
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (Exception) when (!context.Response.HasStarted)
            {
                // Never an exception page, never internals in the message.
                context.Response.Clear();
                await ApiErrors.Write(context, ErrorCodes.Internal, "The server failed to answer this request.");
            }
        });

        string minAppVersion = app.Configuration["Server:MinAppVersion"] ?? DefaultMinAppVersion;
        if (!VersionGate.TryParseAppVersion(minAppVersion, out _))
            throw new InvalidOperationException("Server:MinAppVersion is not a version.");

        app.MapGet("/healthz", () => new HealthReply
        {
            status = "ok",
            rulesVersion = CoreIdentity.RulesVersion,
            rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
        });

        app.MapPost("/v1/handshake", async (HttpContext context, TimeProvider clock) =>
        {
            (HandshakeRequest? request, IResult? error) = await JsonBody.Read<HandshakeRequest>(context);
            if (error is not null)
                return error;
            string? refused = VersionGate.Check(request!, minAppVersion);
            if (refused == ErrorCodes.BadRequest)
                return ApiErrors.Reply(refused, "appVersion must be major.minor[.patch[.build]].");
            if (refused is not null)
                return ApiErrors.Reply(refused, "This app's version or arena rules are not the server's; update the app.");
            return Results.Json(new HandshakeReply
            {
                wireVersion = WireVersion.Current,
                rulesVersion = CoreIdentity.RulesVersion,
                rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
                minAppVersion = minAppVersion,
                serverTime = WireTime.Format(clock.GetUtcNow()),
            });
        });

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
