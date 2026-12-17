using System.Buffers.Binary;
using System.IO.Compression;
using Cryptforge.Arena;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The event log on the wire (docs/73 task 08).
public sealed class EventLogTests
{
    // 2,000 best-of-three duels between generated ranked rivals, each with its log.
    private static IEnumerable<(DuelMatch match, DuelLog log)> Duels(int count, ArenaRules? rules = null)
    {
        rules ??= ArenaRules.Current;
        for (int i = 0; i < count; i++)
        {
            ArenaFighter a = ArenaResolver.Resolve(ArenaRivals.Ranked(31, i, rules), rules);
            ArenaFighter b = ArenaResolver.Resolve(ArenaRivals.Ranked(37, i, rules), rules);
            var log = new DuelLog();
            DuelMatch match = DuelCore.BestOfThree(a, b, 5000 + i, log);
            yield return (match, log);
        }
    }

    [Test]
    public void EveryVersionRoundTripsExactlyOverTwoThousandFights()
    {
        long plainBytes = 0, compactBytes = 0, wideBytes = 0, events = 0;
        int maxCompact = 0;
        foreach ((DuelMatch match, DuelLog log) in Duels(2000))
        {
            byte[] plain = EventLogCodec.EncodePlain(log);
            byte[] compact = EventLogCodec.EncodeCompact(log);
            byte[] wide = EventLogCodec.EncodeWide(log);
            Assert.That(wide[3], Is.EqualTo(EventLogCodec.Wide));
            Assert.That(EventLogCodec.Encode(log), Is.EqualTo(compact), "the server writes version 2 while every kind fits");
            Assert.That(EventLogCodec.Decode(plain).Events, Is.EqualTo(log.Events));
            Assert.That(EventLogCodec.Decode(wide).Events, Is.EqualTo(log.Events));
            DuelLog back = EventLogCodec.Decode(compact);
            Assert.That(back.Events, Is.EqualTo(log.Events));
            Assert.That(back.Fingerprint(), Is.EqualTo(match.Fingerprint));
            Assert.That(DuelReplay.Play(back).Select(r => r.Winner), Is.EqualTo(match.Rounds.Select(r => r.Winner)));
            wideBytes += wide.Length;
            plainBytes += plain.Length;
            compactBytes += compact.Length;
            maxCompact = Math.Max(maxCompact, compact.Length);
            events += log.Count;
        }
        TestContext.Progress.WriteLine(
            $"event log sizes over 2,000 fights: {events / 2000.0:0} events a fight; plain {plainBytes / 2000.0:0} bytes, " +
            $"compact {compactBytes / 2000.0:0} bytes (max {maxCompact}), {100.0 * compactBytes / plainBytes:0.0} % of plain; " +
            $"version 3 {wideBytes / 2000.0:0} bytes");
        Assert.That(compactBytes * 4, Is.LessThan(plainBytes), "the compact form is under a quarter of the plain");
        Assert.That(wideBytes * 4, Is.LessThan(plainBytes), "and so is version 3");
    }

    // docs/73 task 41 (f): a match of the shared weapons' table (version 4, whose MineLaid is kind 16) round-trips through
    // the compact codec's version 3; version 2 refuses it rather than writing another log.
    [Test]
    public void AVersionFourMatchRoundTripsThroughTheCompactCodec()
    {
        ArenaRules rules = ArenaRules.SharedWeapons;
        var mines = new List<(DuelMatch match, DuelLog log)>();
        ArenaHero vanguard = rules.Hero(ArenaRules.Vanguard);
        for (int i = 0; i < 20; i++)
        {
            ArenaFighter a = ArenaResolver.Resolve(ArenaBuild.Ranked(vanguard.Id, ArenaRules.EmberMines, vanguard.SkillIds, ArenaPolicy.Careful,
                rules.RankedPool(vanguard).Take(rules.RankedLines).ToList(), rules.Version), rules);
            ArenaFighter b = ArenaResolver.Resolve(ArenaRivals.Ranked(41, i, rules), rules);
            var log = new DuelLog();
            mines.Add((DuelCore.BestOfThree(a, b, 4100 + i, log), log));
        }
        int wideKinds = 0;
        foreach ((DuelMatch match, DuelLog log) in Duels(200, rules).Concat(mines))
        {
            byte[] bytes = EventLogCodec.Encode(log);
            DuelLog back = EventLogCodec.Decode(bytes);
            Assert.That(back.Events, Is.EqualTo(log.Events));
            Assert.That(back.Fingerprint(), Is.EqualTo(match.Fingerprint));
            Assert.That(DuelReplay.Play(back).Select(r => (r.Winner, r.HealthA, r.HealthB)),
                Is.EqualTo(match.Rounds.Select(r => (r.Winner, r.HealthA, r.HealthB))));
            if (log.Events.Any(e => (int)e.Kind > 0xF))
            {
                wideKinds++;
                Assert.That(() => EventLogCodec.EncodeCompact(log), Throws.ArgumentException, "version 2 cannot hold kind 16");
            }
        }
        Assert.That(wideKinds, Is.GreaterThan(0), "the batch lays mines");
    }

    [Test]
    public void EncodingIsDeterministic()
    {
        foreach ((_, DuelLog log) in Duels(20))
            Assert.That(EventLogCodec.EncodeCompact(log), Is.EqualTo(EventLogCodec.EncodeCompact(log)));
    }

    // Any corruption of the compact form is refused as InvalidDataException (never another exception, never a crash),
    // or - when the bytes that changed carried nothing, such as padding after the deflate stream - decodes to the very
    // same log: its fingerprint is checked. The plain version 1 has no checksum (it is no longer written or sent), so for
    // it only "never a crash" holds: a changed value can decode to another log.
    [Test]
    public void CorruptLogsAreRefusedNeverCrash([Values(1, 2, 3)] int version)
    {
        var random = new Random(808 + version);
        int refused = 0, harmless = 0;
        foreach ((_, DuelLog log) in Duels(150))
        {
            byte[] good = version == 1 ? EventLogCodec.EncodePlain(log) : version == 2 ? EventLogCodec.EncodeCompact(log) : EventLogCodec.EncodeWide(log);
            for (int trial = 0; trial < 12; trial++)
            {
                byte[] bad = Corrupt(good, random, trial % 6);
                try
                {
                    DuelLog decoded = EventLogCodec.Decode(bad);
                    if (version != EventLogCodec.Plain)
                        Assert.That(decoded.Events, Is.EqualTo(log.Events), "a corruption decoded to another log");
                    harmless++;
                }
                catch (InvalidDataException)
                {
                    refused++;
                }
            }
        }
        TestContext.Progress.WriteLine($"version {version}: {refused} corruptions refused, {harmless} harmless");
        Assert.That(refused + harmless, Is.EqualTo(150 * 12));
        Assert.That(refused, Is.GreaterThan(version != EventLogCodec.Plain ? 1200 : 600));
    }

    private static byte[] Corrupt(byte[] good, Random random, int kind)
    {
        byte[] bad = (byte[])good.Clone();
        switch (kind)
        {
            case 0: // one bit flipped anywhere
                bad[random.Next(bad.Length)] ^= (byte)(1 << random.Next(8));
                return bad;
            case 1: // a byte in the body replaced
                bad[8 + random.Next(bad.Length - 8)] = (byte)random.Next(256);
                return bad;
            case 2: // truncated
                return bad[..random.Next(bad.Length)];
            case 3: // padded
                return bad.Concat(Enumerable.Range(0, 1 + random.Next(20)).Select(_ => (byte)random.Next(256))).ToArray();
            case 4: // the count changed
                BinaryPrimitives.WriteInt32LittleEndian(bad.AsSpan(4), BinaryPrimitives.ReadInt32LittleEndian(bad.AsSpan(4)) + random.Next(-3, 4) | 1);
                return bad;
            default: // random bytes behind a good header
                byte[] noise = new byte[random.Next(400)];
                random.NextBytes(noise);
                return bad[..8].Concat(noise).ToArray();
        }
    }

    [TestCase(-1)]
    [TestCase(EventLogCodec.MaxEvents + 1)]
    [TestCase(int.MaxValue)]
    public void AnImpossibleCountIsRefusedBeforeAnything(int count)
    {
        byte[] bytes = EventLogCodec.EncodeCompact(Duels(1).Single().log);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), count);
        Assert.That(() => EventLogCodec.Decode(bytes), Throws.InstanceOf<InvalidDataException>());
    }

    // A small body that would inflate to 64 MB is refused after at most the count's bound, not allocated.
    [Test]
    public void ADecompressionBombIsRefused()
    {
        using var packed = new MemoryStream();
        using (var deflate = new DeflateStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            byte[] zeros = new byte[1 << 20];
            for (int i = 0; i < 64; i++)
                deflate.Write(zeros);
        }
        byte[] bomb = new byte[16 + packed.Length];
        "CFL"u8.CopyTo(bomb);
        bomb[3] = EventLogCodec.Compact;
        BinaryPrimitives.WriteInt32LittleEndian(bomb.AsSpan(4), EventLogCodec.MaxEvents);
        packed.ToArray().CopyTo(bomb, 16);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.That(() => EventLogCodec.Decode(bomb), Throws.InstanceOf<InvalidDataException>());
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(allocated, Is.LessThan(8L << 20), $"{allocated} bytes allocated for a 64 MB bomb");
    }

    [Test]
    public void UnknownVersionsAndForeignBytesAreRefused()
    {
        byte[] bytes = EventLogCodec.EncodeCompact(Duels(1).Single().log);
        bytes[3] = 9;
        Assert.That(() => EventLogCodec.Decode(bytes), Throws.InstanceOf<InvalidDataException>());
        Assert.That(() => EventLogCodec.Decode(Array.Empty<byte>()), Throws.InstanceOf<InvalidDataException>());
        Assert.That(() => EventLogCodec.Decode("not a log at all"u8), Throws.InstanceOf<InvalidDataException>());
    }
}
