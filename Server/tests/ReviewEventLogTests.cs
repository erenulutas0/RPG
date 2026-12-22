using Cryptforge.Arena;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// docs/80 section (h) (docs/73 task 63 b): the event log's codec attacked exhaustively where EventLogTests draws at random.
public sealed class ReviewEventLogTests
{
    // One short log a table (v2, v3, v4, v6), v4's with a kind past four bits, in each version that holds it.
    private static IEnumerable<(DuelLog log, byte[] bytes, int version)> Logs()
    {
        foreach (ArenaRules rules in new[] { ArenaRules.Current, ArenaRules.SixHeroes, ArenaRules.SharedWeapons, ArenaRules.FirstRelease })
        {
            ArenaHero hero = rules.Heroes[0];
            string weapon = rules.Weapons.Any(w => w.Id == ArenaRules.EmberMines) ? ArenaRules.EmberMines : hero.WeaponIds[0];
            ArenaFighter a = ArenaResolver.Resolve(ArenaBuild.Ranked(hero.Id, weapon, hero.SkillIds, ArenaPolicy.Bold,
                rules.RankedPool(hero).Take(rules.RankedLines).ToList(), rules.Version), rules);
            ArenaFighter b = ArenaResolver.Resolve(ArenaRivals.Ranked(41, 3, rules), rules);
            var log = new DuelLog();
            DuelCore.BestOfThree(a, b, 63, log);
            yield return (log, EventLogCodec.EncodePlain(log), EventLogCodec.Plain);
            yield return (log, EventLogCodec.EncodeWide(log), EventLogCodec.Wide);
            if (log.Events.All(e => (int)e.Kind <= 0xF))
                yield return (log, EventLogCodec.EncodeCompact(log), EventLogCodec.Compact);
        }
    }

    // The whole log or a refusal: true when it decoded, and then to the very same events.
    private static bool Decodes(byte[] bytes, DuelLog log, string what)
    {
        DuelLog back;
        try
        {
            back = EventLogCodec.Decode(bytes);
        }
        catch (InvalidDataException)
        {
            return false;
        }
        Assert.That(back.Events, Is.EqualTo(log.Events), what);
        return true;
    }

    [Test]
    public void ALogCutAtAnyByteIsRefusedOrWhole()
    {
        foreach ((DuelLog log, byte[] bytes, int version) in Logs())
        {
            Assert.That(Decodes(bytes, log, "whole"), Is.True);
            int whole = 0;
            for (int length = 0; length < bytes.Length; length++)
                if (Decodes(bytes[..length], log, $"version {version} cut to {length} of {bytes.Length}"))
                    whole++;
            // Only the deflate stream's own ending carries no event.
            Assert.That(whole, Is.LessThanOrEqualTo(version == EventLogCodec.Plain ? 0 : 4), $"version {version}");
        }
    }

    // A version rolled back or forward on the wire: a log named another version is refused, never read as another duel.
    [Test]
    public void ALogNamedAnotherVersionIsRefused()
    {
        foreach ((DuelLog log, byte[] bytes, int version) in Logs())
        {
            for (int named = 0; named < 256; named++)
            {
                byte[] renamed = (byte[])bytes.Clone();
                renamed[3] = (byte)named;
                Assert.That(Decodes(renamed, log, $"version {version} named {named}"), Is.EqualTo(named == version), $"version {version} named {named}");
            }
        }
    }

    // Every single bit of a compact log flipped: refused, or it carried nothing.
    [Test]
    public void AnyFlippedBitIsRefusedOrHarmless()
    {
        foreach ((DuelLog log, byte[] bytes, int version) in Logs().Where(l => l.version != EventLogCodec.Plain))
        {
            int harmless = 0;
            for (int bit = 0; bit < bytes.Length * 8; bit++)
            {
                byte[] flipped = (byte[])bytes.Clone();
                flipped[bit / 8] ^= (byte)(1 << (bit % 8));
                if (Decodes(flipped, log, $"version {version}, bit {bit}"))
                    harmless++;
            }
            Assert.That(harmless, Is.LessThan(16), $"version {version}: only the padding after the stream's end carries nothing");
        }
    }
}
