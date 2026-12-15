using System.Globalization;
using Cryptforge.Server.Contracts;

namespace Cryptforge.Server.Rules;

// The version handshake (docs/73 task 02): a phone talks arena only when it carries the server's wire version, the
// server's arena rules (version and content hash) and an app version at least the server's minimum. Anything else is
// ErrorCodes.UpdateRequired; an app version that is not "major.minor[.patch[.build]]" is ErrorCodes.BadRequest.
public static class VersionGate
{
    public static string? Check(HandshakeRequest request, string minAppVersion, Cryptforge.Arena.ArenaRules? rules = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!TryParseAppVersion(request.appVersion, out Version app))
            return ErrorCodes.BadRequest;
        if (request.wireVersion != WireVersion.Current)
            return ErrorCodes.UpdateRequired;
        if (!RulesMatch(request.rulesVersion, request.rulesHash, rules))
            return ErrorCodes.UpdateRequired;
        if (!TryParseAppVersion(minAppVersion, out Version minimum))
            throw new ArgumentException("The server's minimum app version is not a version.", nameof(minAppVersion));
        return app < minimum ? ErrorCodes.UpdateRequired : null;
    }

    // The fight's own check (POST /v1/arena/fights carries the rules it expects), against the server's table (task 23d:
    // Server:Rules; today's when none is given).
    public static bool RulesMatch(int rulesVersion, string? rulesHash, Cryptforge.Arena.ArenaRules? rules = null)
    {
        Cryptforge.Arena.ArenaRules table = rules ?? Cryptforge.Arena.ArenaRules.Current;
        return rulesVersion == table.Version && string.Equals(rulesHash, CoreIdentity.Hex(table.Hash), StringComparison.OrdinalIgnoreCase);
    }

    // "1.4", "1.4.2" or "1.4.2.7"; missing parts count as zero, so "1.4" equals "1.4.0".
    public static bool TryParseAppVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(text) || text.Length > 32)
            return false;
        string[] parts = text.Split('.');
        if (parts.Length < 2 || parts.Length > 4)
            return false;
        int[] numbers = new int[4];
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0 || parts[i].Length > 9 || !parts[i].All(char.IsAsciiDigit))
                return false;
            numbers[i] = int.Parse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture);
        }
        version = new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
        return true;
    }
}
