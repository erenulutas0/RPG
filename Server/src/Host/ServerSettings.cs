using System.Globalization;

namespace Cryptforge.Server.Host;

// The "Server:*" configuration, checked once at the start. A value the server cannot read stops it - a limit written "5 GB"
// must not quietly be the default - and a name no one reads is named in a warning, since it does nothing. MetricsPort,
// MinAppVersion, Rules and TrustedProxies are checked where they are read.
public static class ServerSettings
{
    private static readonly string[] CallerLimits =
    {
        "Limits:PerAddress", "Limits:PerToken", "Limits:AccountsPerAddressAtOnce", "Limits:AccountsPerAddressPerHour",
        "Limits:AccountsPerNetworkPerHour",
        "Limits:SessionsPerAddress", "Limits:UploadsPerDay", "Limits:NamesPerDay", "Limits:SavesAtOnce", "Limits:SavesAtOncePerAddress",
    };

    private static readonly string[] PositiveNumbers = CallerLimits.Concat(new[]
    {
        "Limits:RequestSeconds", "Limits:SaveSeconds", "Limits:MaxBodyBytes", "Limits:MaxDatabaseMb",
        "StorePatienceMs", "StopSeconds", "RetentionBatch", "JobRetrySeconds",
    }).ToArray();

    private static readonly string[] Switches = { "RetentionJob", "LeagueCloser", "FakePlayGames" };

    private static readonly string[] Others = { "Database", "Logging", "MetricsPort", "MinAppVersion", "RivalSeed", "Rules", "TrustedProxies" };

    // Throws on a value that cannot be read; returns the names under "Server:" that nothing reads.
    public static IReadOnlyList<string> Check(IConfiguration configuration)
    {
        foreach (string name in PositiveNumbers)
            Require(configuration, name, v => int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0, "a whole number above 0");
        foreach (string name in Switches)
            Require(configuration, name, v => bool.TryParse(v, out _), "\"true\" or \"false\"");
        Require(configuration, "RivalSeed", v => int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _), "a whole number");
        Require(configuration, "Logging", v => v.ToLowerInvariant() is "json" or "none", "\"json\" or \"none\"");

        var known = new HashSet<string>(PositiveNumbers.Concat(Switches).Concat(Others).Select(n => "Server:" + n), StringComparer.OrdinalIgnoreCase);
        return configuration.AsEnumerable()
            .Where(s => s.Value is not null && s.Key.StartsWith("Server:", StringComparison.OrdinalIgnoreCase) && !known.Contains(s.Key))
            .Select(s => s.Key).Order(StringComparer.Ordinal).ToArray();
    }

    // For the tools and tests, whose thousands of players all call from one address. One list, here: each tool had its own, and
    // the limit added last (AccountsPerNetworkPerHour) stopped the load run, the drill and the soak at their 151st player.
    public static void LiftCallerLimits(IConfiguration configuration)
    {
        foreach (string limit in CallerLimits)
            configuration["Server:" + limit] = "100000000";
    }

    // An empty value is no value: the default stands.
    private static void Require(IConfiguration configuration, string name, Func<string, bool> readable, string what)
    {
        string? value = configuration["Server:" + name];
        if (!string.IsNullOrWhiteSpace(value) && !readable(value))
            throw new InvalidOperationException($"Server:{name} is {what}, not \"{value}\".");
    }
}
