using System.Buffers.Binary;
using System.IO.Compression;
using Cryptforge.Arena;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Rules of the stored event log, the version check, the credentials and the save's revisions that the mutants of docs/73
// task 67 showed no test held.
public sealed class MutantsWireTests
{
    private static DuelEvent At(int round, int tick, DuelEventKind kind = DuelEventKind.Strike, int side = 0, int value = 0, int extra = 0,
        int aux = 0, ArenaEffect effect = ArenaEffect.Weapon) => new(round, tick, kind, side, effect, value, extra, aux);

    private static DuelLog Log(params DuelEvent[] events)
    {
        var log = new DuelLog();
        foreach (DuelEvent e in events)
            log.Add(e);
        return log;
    }

    // A compact log put together by hand: any bytes for the events, the count, and the fingerprint of the log they mean.
    private static byte[] Packed(int version, int count, ulong fingerprint, params byte[] events)
    {
        using var packed = new MemoryStream();
        packed.Write(new byte[16]);
        using (var deflate = new DeflateStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
            deflate.Write(events);
        byte[] bytes = packed.ToArray();
        "CFL"u8.CopyTo(bytes);
        bytes[3] = (byte)version;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), count);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8), fingerprint);
        return bytes;
    }

    private static byte[] Unpacked(byte[] log)
    {
        using var deflate = new DeflateStream(new MemoryStream(log, 16, log.Length - 16), CompressionMode.Decompress);
        using var events = new MemoryStream();
        deflate.CopyTo(events);
        return events.ToArray();
    }

    private static void Refused(byte[] log, string says) =>
        Assert.That(() => EventLogCodec.Decode(log), Throws.InstanceOf<InvalidDataException>().With.Message.Contains(says));

    // Stored logs outlive the server that wrote them: the bytes of each version are fixed. Two events: side 1 strikes in
    // round 0 at tick 3 for 5 with a crit's flag; side 2 in round 1 at tick 0, a round's end with an effect.
    [Test]
    public void EveryVersionsBytesAreFixed()
    {
        DuelLog log = Log(At(0, 3, DuelEventKind.Strike, 1, 5, -1, 300),
            At(1, 0, DuelEventKind.RoundEnd, 2, effect: ArenaEffect.ForgeBurst));
        byte[] two = EventLogCodec.EncodeCompact(log), three = EventLogCodec.EncodeWide(log), one = EventLogCodec.EncodePlain(log);
        // head (kind | side << 4 | 0x40 a new round | 0x80 an effect), round, [effect], tick, then value, extra and aux
        // zig-zag: 5 is 10, -1 is 1, 300 is 600 (0xD8 0x04).
        Assert.That(Unpacked(two), Is.EqualTo(new byte[] { 0x52, 0, 3, 10, 1, 0xD8, 0x04, 0xE8, 1, 2, 0, 0, 0, 0 }));
        Assert.That(Unpacked(three), Is.EqualTo(new byte[] { 0x41, 2, 0, 3, 10, 1, 0xD8, 0x04, 0xC2, 8, 1, 2, 0, 0, 0, 0 }));
        foreach (byte[] compact in new[] { two, three })
        {
            Assert.That(BinaryPrimitives.ReadInt32LittleEndian(compact.AsSpan(4)), Is.EqualTo(2));
            Assert.That(BinaryPrimitives.ReadUInt64LittleEndian(compact.AsSpan(8)), Is.EqualTo(log.Fingerprint()));
        }
        Assert.That((one[3], two[3], three[3]), Is.EqualTo(((byte)1, (byte)2, (byte)3)));
        var fields = new List<int>();
        for (int at = 8; at < one.Length; at += 4)
            fields.Add(BinaryPrimitives.ReadInt32LittleEndian(one.AsSpan(at)));
        Assert.That(fields, Is.EqualTo(new[] { 0, 3, 2, 1, 0, 5, -1, 300, 1, 0, 8, 2, 2, 0, 0, 0 }));
        // And read by hand-made bytes, not only by what the encoder wrote.
        Assert.That(EventLogCodec.Decode(Packed(2, 2, log.Fingerprint(), 0x52, 0, 3, 10, 1, 0xD8, 0x04, 0xE8, 1, 2, 0, 0, 0, 0)).Events, Is.EqualTo(log.Events));
        Assert.That(EventLogCodec.Decode(Packed(3, 2, log.Fingerprint(), 0x41, 2, 0, 3, 10, 1, 0xD8, 0x04, 0xC2, 8, 1, 2, 0, 0, 0, 0)).Events, Is.EqualTo(log.Events));
    }

    // Every width of number: one byte to five, both signs, the ends of an int.
    [Test]
    public void EveryNumberSurvivesTheVarints()
    {
        foreach (int v in new[] { 0, 1, -1, 63, 64, -64, -65, 8191, 8192, -8193, 1 << 20, 1 << 27, -(1 << 27) - 1, int.MaxValue, int.MinValue })
        {
            DuelLog log = Log(At(0, 0, value: v, extra: -(v / 2), aux: v ^ 5));
            foreach (byte[] bytes in new[] { EventLogCodec.EncodePlain(log), EventLogCodec.EncodeCompact(log), EventLogCodec.EncodeWide(log) })
                Assert.That(EventLogCodec.Decode(bytes).Events, Is.EqualTo(log.Events), $"{v}, version {bytes[3]}");
        }
        Assert.That(Unpacked(EventLogCodec.EncodeCompact(Log(At(0, 0, value: 63, extra: 64)))), Is.EqualTo(new byte[] { 0x42, 0, 0, 126, 0x80, 1, 0 }),
            "seven bits a byte");
    }

    // The longest log there may be, and the last round and tick, are taken; one more of each is refused.
    [Test]
    public void TheLimitsThemselvesAreAllowedAndNothingPastThem()
    {
        var full = new DuelLog();
        for (int i = 0; i < EventLogCodec.MaxEvents; i++)
            full.Add(At(DuelRules.MaxRounds - 1, DuelRules.LimitTicks, side: 2, value: int.MinValue, extra: int.MinValue, aux: int.MinValue));
        Assert.That(EventLogCodec.MaxEvents, Is.EqualTo(20_000));
        foreach (byte[] bytes in new[] { EventLogCodec.EncodePlain(full), EventLogCodec.EncodeCompact(full), EventLogCodec.EncodeWide(full) })
            Assert.That(EventLogCodec.Decode(bytes).Count, Is.EqualTo(EventLogCodec.MaxEvents));
        full.Add(At(DuelRules.MaxRounds - 1, DuelRules.LimitTicks));
        Assert.That(() => EventLogCodec.EncodePlain(full), Throws.ArgumentException);
        Assert.That(() => EventLogCodec.EncodeCompact(full), Throws.ArgumentException);

        // The plain form checks each field as it reads it.
        Refused(EventLogCodec.EncodePlain(Log(At(DuelRules.MaxRounds, 0))), "round or tick");
        Refused(EventLogCodec.EncodePlain(Log(At(-1, 0))), "round or tick");
        Refused(EventLogCodec.EncodePlain(Log(At(0, -1))), "round or tick");
        Refused(EventLogCodec.EncodePlain(Log(At(0, DuelRules.LimitTicks + 1))), "round or tick");
        Refused(EventLogCodec.EncodePlain(Log(At(0, 0, side: 3))), "side");
        Refused(EventLogCodec.EncodePlain(Log(At(0, 0, side: -1))), "side");
        Refused(EventLogCodec.EncodePlain(Log(At(0, 0, (DuelEventKind)99))), "kind or effect");
        Refused(EventLogCodec.EncodePlain(Log(At(0, 0, effect: (ArenaEffect)99))), "kind or effect");
        Refused(EventLogCodec.EncodeCompact(Log(At(0, DuelRules.LimitTicks + 1))), "tick");
    }

    [Test]
    public void AnEmptyLogIsALog()
    {
        foreach (byte[] bytes in new[] { EventLogCodec.EncodePlain(Log()), EventLogCodec.Encode(Log()), EventLogCodec.EncodeWide(Log()) })
            Assert.That(EventLogCodec.Decode(bytes).Count, Is.Zero);
        Assert.That(EventLogCodec.EncodePlain(Log()), Has.Length.EqualTo(8));
        Refused(EventLogCodec.EncodePlain(Log())[..7], "Not an event log");
        Refused(EventLogCodec.Encode(Log())[..15], "truncated");
        for (int i = 0; i < 3; i++)
        {
            byte[] foreign = EventLogCodec.EncodePlain(Log());
            foreign[i]++;
            Refused(foreign, "Not an event log");
        }
    }

    // What no duel's log holds is refused when it is written, not stored to fail when it is read.
    [Test]
    public void TheWriterRefusesALogOutOfOrderOrOutOfRange()
    {
        foreach (Func<DuelLog, byte[]> encode in new Func<DuelLog, byte[]>[] { EventLogCodec.EncodeCompact, EventLogCodec.EncodeWide })
        {
            Assert.That(() => encode(Log(At(1, 0), At(0, 5))), Throws.ArgumentException, "rounds backwards");
            Assert.That(() => encode(Log(At(0, 5), At(0, 4))), Throws.ArgumentException, "ticks backwards");
            Assert.That(() => encode(Log(At(0, 5), At(0, 5), At(1, 0))), Throws.Nothing, "the same tick, then a new round's first");
            Assert.That(() => encode(Log(At(0, 0, side: 3))), Throws.ArgumentException);
            Assert.That(() => encode(Log(At(0, 0, side: -1))), Throws.ArgumentException);
            Assert.That(() => encode(Log(At(0, 0, (DuelEventKind)(-1)))), Throws.ArgumentException);
            Assert.That(() => encode(Log(At(0, 0, effect: (ArenaEffect)(-1)))), Throws.ArgumentException);
            Assert.That(() => encode(Log(At(0, 0, effect: (ArenaEffect)0x100))), Throws.ArgumentException);
        }
        Assert.That(() => EventLogCodec.EncodeWide(Log(At(0, 0, (DuelEventKind)0x100))), Throws.ArgumentException);
        // Kind 15 is the last that fits version 2; the first past it makes the log a version 3.
        Assert.That(EventLogCodec.Encode(Log(At(0, 0, DuelEventKind.Kindle)))[3], Is.EqualTo(2));
        byte[] mine = EventLogCodec.Encode(Log(At(0, 0), At(0, 1, DuelEventKind.MineLaid)));
        Assert.That(mine[3], Is.EqualTo(3));
        Assert.That(EventLogCodec.Decode(mine)[1].Kind, Is.EqualTo(DuelEventKind.MineLaid));
    }

    // Bytes that decode to a log but were never written by the encoder: each rule of the form refuses its own.
    [Test]
    public void TheReaderRefusesEachBrokenRuleByItsName()
    {
        ulong strike = Log(At(0, 0)).Fingerprint();
        Assert.That(EventLogCodec.Decode(Packed(2, 1, strike, 0x42, 0, 0, 0, 0, 0)).Count, Is.EqualTo(1), "the whole one");
        Refused(Packed(2, 1, strike, 0x72, 0, 0, 0, 0, 0), "side");
        Refused(Packed(3, 1, strike, 0x43, 2, 0, 0, 0, 0, 0), "side");
        foreach (byte spare in new byte[] { 0x04, 0x08, 0x10, 0x20 })
            Refused(Packed(3, 1, strike, (byte)(0x40 | spare), 2, 0, 0, 0, 0, 0), "bits it does not use");
        Refused(Packed(2, 1, strike, 0x02, 0, 0, 0, 0), "starts inside a round");
        Refused(Packed(2, 2, strike, 0x42, 1, 0, 0, 0, 0, 0x42, 1, 0, 0, 0, 0), "rounds go backwards");
        Refused(Packed(2, 1, strike, 0x42, 0, 0, 0, 0), "truncated");
        Refused(Packed(2, 1, strike, 0x42, 0, 0, 0, 0, 0, 0), "after its last event");
        Refused(Packed(2, 1, strike + 1, 0x42, 0, 0, 0, 0, 0), "fingerprint");
        // A varint is at most five bytes, and its fifth holds the last four bits.
        Refused(Packed(2, 1, strike, 0x42, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0x10, 0, 0), "overflows");
        Refused(Packed(2, 1, strike, 0x42, 0, 0x80, 0x80, 0x80, 0x80, 0x80, 0, 0, 0, 0), "overflows");
        // One event of 24 bytes is the most one event can be; 25 inflated are refused before they are read.
        Refused(Packed(2, 1, strike, new byte[25]), "inflates past");
        Refused(Packed(2, 1, strike, new byte[24]), "starts inside a round");
    }

    [Test]
    public void AnAppVersionHasTwoToFourNumbersOfUpToNineDigits()
    {
        Assert.That(VersionGate.TryParseAppVersion("1.2.3.4", out Version four), Is.True);
        Assert.That(four, Is.EqualTo(new Version(1, 2, 3, 4)));
        Assert.That(VersionGate.TryParseAppVersion("5.6", out Version two), Is.True);
        Assert.That(two, Is.EqualTo(new Version(5, 6, 0, 0)));
        Assert.That(VersionGate.TryParseAppVersion("999999999.0", out _), Is.True);
        Assert.That(VersionGate.TryParseAppVersion("1000000000.0", out _), Is.False);
        // 32 characters are read, 33 are not (each number within its nine digits).
        Assert.That(VersionGate.TryParseAppVersion("00000001.00000001.0000001.000001", out _), Is.True);
        Assert.That(VersionGate.TryParseAppVersion("00000001.00000001.0000001.0000001", out _), Is.False);
        Assert.That(VersionGate.TryParseAppVersion("bad", out Version none), Is.False);
        Assert.That(none, Is.EqualTo(new Version(0, 0, 0, 0)));
    }

    [Test]
    public void TheMinimumAppVersionItselfMayPlay()
    {
        var phone = new Contracts.HandshakeRequest
        {
            appVersion = "0.9.3", wireVersion = Contracts.WireVersion.Current,
            rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
        };
        Assert.That(VersionGate.Check(phone, "0.9.3"), Is.Null);
        Assert.That(VersionGate.Check(phone, "0.9.4"), Is.EqualTo(Contracts.ErrorCodes.UpdateRequired));
        Assert.That(() => VersionGate.Check(phone, "nine"), Throws.ArgumentException, "a server set up wrong says so");
    }

    // docs/73 section 2: 128 random bits for the id, 256 for a secret and a token, a session of 24 hours.
    [Test]
    public void TheCredentialsAreAsLongAsTheyArePromised()
    {
        Assert.That(Credentials.SessionLifetime, Is.EqualTo(TimeSpan.FromDays(1)));
        Assert.That(Credentials.NewPlayerId(), Does.Match("^p[0-9a-f]{32}$"));
        Assert.That(Credentials.NewSecret(), Does.Match("^[0-9a-f]{64}$"));
        Assert.That(Credentials.NewToken(), Does.Match("^[0-9a-f]{64}$"));
        string id = "p" + new string('0', 31);
        Assert.That(Credentials.IsPlayerId(id + "f"), Is.True);
        foreach (string? bad in new[] { null, "", id, id + "ff", "q" + id[1..] + "f", id + "g", id + "F", id + "/", id + ":", id + "`" })
            Assert.That(Credentials.IsPlayerId(bad), Is.False, bad);
        Assert.That(Credentials.IsPlayerId("pp" + id[2..] + "f"), Is.False, "every digit after the p is read");
        string token = new('9', 63);
        Assert.That(Credentials.IsSecretOrToken(token + "a"), Is.True);
        foreach (string? bad in new[] { null, token, token + "aa", token + "x", "x" + token })
            Assert.That(Credentials.IsSecretOrToken(bad), Is.False, bad);
        string hash = Credentials.Hash("secret");
        Assert.That(Credentials.Matches("secret", hash), Is.True);
        Assert.That(Credentials.Matches("Secret", hash), Is.False);
        Assert.That(Credentials.Matches("secret", hash[..63]), Is.False);
    }

    [Test]
    public void ANameIsOneTheServerCouldHaveDrawn()
    {
        for (int i = 0; i < 200; i++)
            Assert.That(DisplayNames.IsDrawable(DisplayNames.Draw()), Is.True);
        Assert.That((DisplayNames.AdjectiveCount, DisplayNames.NounCount), Is.EqualTo((40, 40)));
        Assert.That(DisplayNames.IsDrawable("Ashen Wyrm 9999"), Is.True);
        Assert.That(DisplayNames.IsDrawable("Ashen Wyrm 0"), Is.True);
        foreach (string bad in new[]
                 {
                     "Ashen Wyrm 10000", "Ashen Wyrm 007", "Ashen Wyrm", "Ashen Wyrm 1 2", "Ashen Wyrm x", "Wyrm Ashen 1", "Rude Wyrm 1", "Ashen Rude 1", ""
                 })
            Assert.That(DisplayNames.IsDrawable(bad), Is.False, bad);
    }

    [Test]
    public void TheFakePlayGamesIdHasOneToSixtyFourSafeLetters()
    {
        var fake = new FakePlayGamesVerifier();
        string Code(string id) => FakePlayGamesVerifier.Prefix + id;
        foreach (string id in new[] { "a", "A-b_9", new string('x', 64) })
            Assert.That(fake.Verify(Code(id)), Is.EqualTo(id));
        foreach (string code in new[] { Code(""), Code(new string('x', 65)), Code("a b"), Code("a/b"), "a", "" })
            Assert.That(fake.Verify(code), Is.Null, code);
        Assert.That(fake.Verify(null!), Is.Null);
        Assert.That(new DisabledPlayGamesVerifier().Verify(Code("a")), Is.Null);
    }

    // docs/73 task 06 and section 5 (T36): half a megabyte, the newest five, twenty uploads a day.
    [Test]
    public void AnUploadIsTakenOnTheNewestRevisionOnly()
    {
        Assert.That((SaveBackup.MaxBytes, SaveBackup.Keep, SaveBackup.UploadsPerDay), Is.EqualTo((524_288, 5, 20)));
        Assert.That(SaveBackup.Decide(null, 0, "a"), Is.EqualTo((SaveBackup.Outcome.Accepted, 1L)));
        Assert.That(SaveBackup.Decide(null, -1, "a"), Is.EqualTo((SaveBackup.Outcome.Conflict, 0L)), "no save to have been based on");
        Assert.That(SaveBackup.Decide(null, 1, "a"), Is.EqualTo((SaveBackup.Outcome.Conflict, 0L)));
        var newest = new SaveRecord("p", 7, 1, "a", DateTimeOffset.UnixEpoch, new byte[1]);
        Assert.That(SaveBackup.Decide(newest, 7, "b"), Is.EqualTo((SaveBackup.Outcome.Accepted, 8L)));
        Assert.That(SaveBackup.Decide(newest, 6, "a"), Is.EqualTo((SaveBackup.Outcome.AlreadyStored, 7L)), "the lost answer's retry");
        Assert.That(SaveBackup.Decide(newest, 6, "b"), Is.EqualTo((SaveBackup.Outcome.Conflict, 7L)));
        Assert.That(SaveBackup.Decide(newest, 5, "a"), Is.EqualTo((SaveBackup.Outcome.Conflict, 7L)), "the same bytes on an older base");
        Assert.That(SaveBackup.Decide(newest, 8, "a"), Is.EqualTo((SaveBackup.Outcome.Conflict, 7L)));
    }
}
