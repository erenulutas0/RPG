using Cryptforge.Arena;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The phone and the server must never drift silently (docs/73 task 01): the server pins the game's rules version, the
// rules' content hash and the 50-match fingerprint the game's own tests pin (ArenaBuildTests, DuelCoreTests). If the
// core changes, the game's pins move first; this test then fails until the server's pins are moved with them.
public sealed class CoreIdentityTests
{
    [Test]
    public void TheRulesVersionIsThePinnedOne()
    {
        Assert.That(CoreIdentity.RulesVersion, Is.EqualTo(CoreIdentity.PinnedRulesVersion));
        Assert.That(ArenaRules.ShippedVersion, Is.EqualTo(CoreIdentity.PinnedRulesVersion));
    }

    [Test]
    public void TheRulesHashIsThePinnedOne()
    {
        Assert.That(CoreIdentity.RulesHash, Is.EqualTo(CoreIdentity.PinnedRulesHash),
            $"0x{CoreIdentity.Hex(CoreIdentity.RulesHash)}: the arena's rules changed - move the server's pin with the game's");
    }

    [Test]
    public void TheCoresBatchFingerprintIsThePinnedOne()
    {
        ulong fingerprint = CoreIdentity.BatchFingerprint();
        Assert.That(fingerprint, Is.EqualTo(CoreIdentity.PinnedBatchFingerprint),
            $"0x{CoreIdentity.Hex(fingerprint)}: the duel moved - move the server's pin with the game's");
    }

    [Test]
    public void TheBatchIsTheSameInParallel()
    {
        ulong sequential = CoreIdentity.BatchFingerprint();
        ulong[] parallel = new ulong[8];
        Parallel.For(0, parallel.Length, i => parallel[i] = CoreIdentity.BatchFingerprint());
        Assert.That(parallel, Is.All.EqualTo(sequential));
    }

    [Test]
    public void HexIsSixteenUpperCaseDigits()
    {
        Assert.That(CoreIdentity.Hex(0x1AF9F58A1ED37422UL), Is.EqualTo("1AF9F58A1ED37422"));
        Assert.That(CoreIdentity.Hex(1UL), Is.EqualTo("0000000000000001"));
    }
}
