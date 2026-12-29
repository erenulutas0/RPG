using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Cryptforge.Server.Rules;

// Accounts (docs/73 task 04): a random player id and a 256-bit secret the phone keeps; the server keeps only the
// secret's SHA-256. A session is an opaque 256-bit token for 24 hours, also kept only as its SHA-256. Nothing personal.
public static class Credentials
{
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(24);

    // "p" and 32 hex digits: 128 random bits, nothing derived from the player.
    public static string NewPlayerId() => "p" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    // 64 hex digits: 256 random bits. Shown to the phone once.
    public static string NewSecret() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    // 64 hex digits: 256 random bits, sent as "Authorization: Bearer <token>".
    public static string NewToken() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    // SHA-256 of the text's UTF-8 bytes, 64 lower-case hex digits. What the store keeps in place of a secret or token.
    public static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // Compares a presented secret with a stored hash in constant time.
    public static bool Matches(string presented, string storedHash)
    {
        byte[] a = Encoding.ASCII.GetBytes(Hash(presented));
        byte[] b = Encoding.ASCII.GetBytes(storedHash);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    public static bool IsPlayerId(string? text) => text is { Length: 33 } && text[0] == 'p' && IsLowerHex(text.AsSpan(1));

    public static bool IsSecretOrToken(string? text) => text is { Length: 64 } && IsLowerHex(text);

    private static bool IsLowerHex(ReadOnlySpan<char> text)
    {
        foreach (char c in text)
        {
            if (!char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f'))
                return false;
        }
        return true;
    }
}

// Display names drawn by the server (docs/73 section 2): no free text from players, nothing to moderate. An adjective,
// a noun and a number up to 9999 - 40 x 40 x 10,000 names. Not unique, and not meant to be: the player id is the key.
public static class DisplayNames
{
    // How often a player may draw another name on a UTC day (LIST-9 task 170, docs/311; Server:Limits:NamesPerDay). A wanted pair
    // of words is one draw in 1,600.
    public const int DrawsPerDay = 3;

    private static readonly string[] Adjectives =
    {
        "Ashen", "Bold", "Brass", "Bright", "Cinder", "Copper", "Crimson", "Deep", "Ember", "Gilded",
        "Glass", "Gloom", "Gold", "Grey", "Hollow", "Iron", "Keen", "Lantern", "Lone", "Molten",
        "Night", "Oaken", "Pale", "Quick", "Quiet", "Rune", "Rust", "Silent", "Silver", "Slate",
        "Smoke", "Steady", "Steel", "Stone", "Storm", "Swift", "Tall", "True", "Wild", "Woven",
    };

    private static readonly string[] Nouns =
    {
        "Anvil", "Arrow", "Bell", "Blade", "Bolt", "Brand", "Coil", "Crow", "Dagger", "Drake",
        "Falcon", "Flame", "Forge", "Fox", "Gear", "Hammer", "Hawk", "Hound", "Lance", "Lynx",
        "Mantle", "Moth", "Oath", "Owl", "Quill", "Raven", "Saw", "Shard", "Shield", "Spark",
        "Spear", "Star", "Torch", "Vane", "Ward", "Warden", "Wing", "Wolf", "Wren", "Wyrm",
    };

    public static int AdjectiveCount => Adjectives.Length;
    public static int NounCount => Nouns.Length;

    public static string Draw()
    {
        int adjective = RandomNumberGenerator.GetInt32(Adjectives.Length);
        int noun = RandomNumberGenerator.GetInt32(Nouns.Length);
        int number = RandomNumberGenerator.GetInt32(10_000);
        return Adjectives[adjective] + " " + Nouns[noun] + " " + number.ToString(CultureInfo.InvariantCulture);
    }

    // A name as a search compares it: without case, and with i, İ, I and ı as one letter. The names are English and the
    // players Turkish, so "Iron" is looked for as iron, ıron and İRON. U+0307 is the dot of an İ written as two characters.
    public static string Folded(string text) =>
        text.Replace('İ', 'i').Replace('ı', 'i').Replace("\u0307", "", StringComparison.Ordinal).ToLowerInvariant();

    // True when the text is a name this list can draw.
    public static bool IsDrawable(string text)
    {
        string[] parts = text.Split(' ');
        return parts.Length == 3 && Adjectives.Contains(parts[0]) && Nouns.Contains(parts[1]) &&
               int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n < 10_000 &&
               parts[2] == n.ToString(CultureInfo.InvariantCulture);
    }
}

// The Google Play Games link (docs/73 task 04): behind an interface, with a fake only. A real verifier exchanges the
// phone's server auth code with Google for the player's opaque Play Games id; it needs a Google project and keys, which
// are the owner's decision (docs/55 section 9), so none is written here.
public interface IPlayGamesVerifier
{
    // The opaque Play Games player id the code belongs to, or null when the code is not valid.
    string? Verify(string authCode);
}

// The fake: a code "fake-play-games:<id>" verifies as <id> (1-64 letters, digits, '-' or '_'). Tests and development
// runs only; the host refuses to start with it outside Development unless the configuration says so explicitly.
public sealed class FakePlayGamesVerifier : IPlayGamesVerifier
{
    public const string Prefix = "fake-play-games:";

    public string? Verify(string authCode)
    {
        if (authCode is null || !authCode.StartsWith(Prefix, StringComparison.Ordinal))
            return null;
        string id = authCode[Prefix.Length..];
        return id.Length is >= 1 and <= 64 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') ? id : null;
    }
}

// No Play Games verifier configured: every code is refused. The host's default outside Development.
public sealed class DisabledPlayGamesVerifier : IPlayGamesVerifier
{
    public string? Verify(string authCode) => null;
}
