using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// Builds the host. Program.Main runs it; the tests build it on a free local port and talk to it over HTTP.
public static class ServerApp
{
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(args);
        // The wire objects are plain classes with public fields (Unity's JsonUtility reads them on the phone), so the
        // serializer must include fields; their names are already camelCase.
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.IncludeFields = true);
        // No request logging by default: nothing personal ever reaches a log line (docs/73 section 2).
        builder.Logging.ClearProviders();
        configure?.Invoke(builder);

        WebApplication app = builder.Build();
        app.MapGet("/healthz", () => new HealthReply
        {
            status = "ok",
            rulesVersion = CoreIdentity.RulesVersion,
            rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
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
        return app;
    }
}
