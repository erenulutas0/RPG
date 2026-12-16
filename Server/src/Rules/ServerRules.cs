using Cryptforge.Arena;

namespace Cryptforge.Server.Rules;

// Task 23d (docs/74): the arena table a server runs (Server:Rules: "current", today's and the default, or "six", the six
// heroes' sealed table), and the known tables a stored match can be replayed under - by the version and hash it stored.
public static class ServerRules
{
    public static ArenaRules Named(string? name) => (name ?? "current").Trim().ToLowerInvariant() switch
    {
        "" or "current" => ArenaRules.Current,
        "six" => ArenaRules.SixHeroes,
        _ => throw new ArgumentException("Server:Rules is \"current\" or \"six\": " + name, nameof(name))
    };

    public static IReadOnlyList<ArenaRules> Known { get; } = new[] { ArenaRules.Current, ArenaRules.SixHeroes };

    // The table a match was fought under, or null when none of this build's tables is it (the stored log is then the only
    // record: a re-run cannot match).
    public static ArenaRules? ForMatch(int version, string hash) =>
        Known.FirstOrDefault(r => r.Version == version && string.Equals(CoreIdentity.Hex(r.Hash), hash, StringComparison.OrdinalIgnoreCase));
}
