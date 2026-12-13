using System.Globalization;
using Cryptforge.Arena;

namespace Cryptforge.Server.Rules;

// Which arena core the server decides fights with: the game's own Cryptforge.Arena, referenced as the phone compiles it.
// The phone and the server must never drift silently, so the server pins the same three values the game's tests pin:
// the rules' version (ArenaRules.ShippedVersion), the rules' content hash (ArenaBuildTests' PinnedHash) and the
// fingerprint of a fixed batch of 50 best-of-three duels (DuelCoreTests' PinnedFingerprint). A change to the core moves
// them in the game's tests first, and then here.
public static class CoreIdentity
{
    public const int PinnedRulesVersion = 2;
    public const ulong PinnedRulesHash = 0x1AF9F58A1ED37422UL;
    public const ulong PinnedBatchFingerprint = 0x0E7077FD7DB78B0EUL;

    public static int RulesVersion => ArenaRules.Current.Version;
    public static ulong RulesHash => ArenaRules.Current.Hash;

    // 64-bit values travel as 16 upper-case hex digits (docs/73 section 2).
    public static string Hex(ulong value) => value.ToString("X16", CultureInfo.InvariantCulture);

    // The game's pinned batch (DuelCoreTests.PinnedBatch): ranked rivals 0-39 of seed 2026 against rivals 40-79, and
    // open rivals at rising gear power, one seed a pair. The XOR of the 50 matches' fingerprints.
    public static ulong BatchFingerprint()
    {
        ArenaRules rules = ArenaRules.Current;
        ulong x = 0;
        for (int i = 0; i < 40; i++)
        {
            ArenaFighter a = ArenaResolver.Resolve(ArenaRivals.Ranked(2026, i, rules), rules);
            ArenaFighter b = ArenaResolver.Resolve(ArenaRivals.Ranked(2026, 40 + i, rules), rules);
            x ^= DuelCore.BestOfThree(a, b, 1000 + i).Fingerprint;
        }
        for (int i = 0; i < 10; i++)
        {
            ArenaFighter a = ArenaResolver.Resolve(ArenaRivals.Open(2026, i, 500 * i, rules), rules);
            ArenaFighter b = ArenaResolver.Resolve(ArenaRivals.Open(2026, 10 + i, 5000 - 500 * i, rules), rules);
            x ^= DuelCore.BestOfThree(a, b, 2000 + i).Fingerprint;
        }
        return x;
    }

    // The fixed duel the development endpoint plays: the first two ranked rivals of seed 2026, seed 1000 - the batch's
    // first match.
    public const int DevDuelSeed = 1000;

    public static DuelMatch DevDuel()
    {
        ArenaRules rules = ArenaRules.Current;
        ArenaFighter a = ArenaResolver.Resolve(ArenaRivals.Ranked(2026, 0, rules), rules);
        ArenaFighter b = ArenaResolver.Resolve(ArenaRivals.Ranked(2026, 40, rules), rules);
        return DuelCore.BestOfThree(a, b, DevDuelSeed);
    }
}
