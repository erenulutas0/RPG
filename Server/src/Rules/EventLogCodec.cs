using System.Buffers.Binary;
using System.IO.Compression;
using Cryptforge.Arena;

namespace Cryptforge.Server.Rules;

// The duel's event log as stored and sent (docs/73 tasks 07-08). Every version starts with the magic "CFL", the
// version byte and the event count (int32, little-endian), and every version stays readable.
//   Version 1, plain: each event's eight fields as little-endian 32-bit integers.
//   Version 2, compact: the log's FNV-1a fingerprint (uint64) after the count, then a raw deflate stream of the events,
//   each as one byte (kind in the low four bits, side in the next two, bit 6 "a new round", bit 7 "an effect follows"),
//   the effect byte when flagged, the tick as a delta from the previous event's in its round, and value, extra and aux
//   zig-zag LEB128 varints. The fingerprint is checked after decoding, so a corruption that still decodes is refused.
//   Version 3, compact with a whole byte for the kind (docs/73 task 41: the six heroes' and the shared weapons' kinds
//   passed four bits - MineLaid is 16): as version 2, but the head byte keeps the side in its low two bits (bits 2-5
//   zero), and the kind follows it as a byte of its own. Version 3 is written only for a log with a kind past four bits;
//   every other log is written as version 2, so a server rolled back to before version 3 still replays it. Version 2's
//   encoder refuses a kind it cannot hold rather than writing another log.
// Decoding refuses a corrupt, truncated, padded or oversized log with InvalidDataException - never another exception,
// never more than a bounded allocation.
public static class EventLogCodec
{
    public const int Plain = 1;
    public const int Compact = 2;
    public const int Wide = 3;
    // The newest version the server writes, and only for a log that needs it (Encode).
    public const int Current = Wide;
    // A best of three is a few hundred events; five rounds at the limit stay far under this.
    public const int MaxEvents = 20_000;

    private const int Fields = 8;
    private const int HeaderBytes = 8;

    public static byte[] EncodePlain(DuelLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        if (log.Count > MaxEvents)
            throw new ArgumentException("The log is longer than any duel's.", nameof(log));
        byte[] bytes = new byte[HeaderBytes + log.Count * Fields * 4];
        WriteHeader(bytes, Plain, log.Count);
        int at = HeaderBytes;
        for (int i = 0; i < log.Count; i++)
        {
            DuelEvent e = log[i];
            foreach (int value in new[] { e.Round, e.Tick, (int)e.Kind, e.Side, (int)e.Effect, e.Value, e.Extra, e.Aux })
            {
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), value);
                at += 4;
            }
        }
        return bytes;
    }

    public static DuelLog Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < HeaderBytes || bytes[0] != (byte)'C' || bytes[1] != (byte)'F' || bytes[2] != (byte)'L')
            throw new InvalidDataException("Not an event log.");
        int version = bytes[3];
        int count = BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]);
        if (count < 0 || count > MaxEvents)
            throw new InvalidDataException("The event count is out of range.");
        return version switch
        {
            Plain => DecodePlain(bytes[HeaderBytes..], count),
            Compact => DecodeCompact(bytes[HeaderBytes..], count, false),
            Wide => DecodeCompact(bytes[HeaderBytes..], count, true),
            _ => throw new InvalidDataException($"Event log version {version} is not one this server reads."),
        };
    }

    // What the server writes: version 2 when every kind fits its four bits, version 3 only when one does not. The version
    // written is the result's byte 3.
    public static byte[] Encode(DuelLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        for (int i = 0; i < log.Count; i++)
            if ((int)log[i].Kind > 0xF)
                return EncodeWide(log);
        return EncodeCompact(log, false);
    }

    // Version 2, as logs were written before version 3; a kind past its four bits is refused.
    public static byte[] EncodeCompact(DuelLog log) => EncodeCompact(log, false);

    public static byte[] EncodeWide(DuelLog log) => EncodeCompact(log, true);

    private static byte[] EncodeCompact(DuelLog log, bool wide)
    {
        ArgumentNullException.ThrowIfNull(log);
        if (log.Count > MaxEvents)
            throw new ArgumentException("The log is longer than any duel's.", nameof(log));
        using var raw = new MemoryStream(log.Count * 6);
        int round = -1, tick = 0;
        for (int i = 0; i < log.Count; i++)
        {
            DuelEvent e = log[i];
            bool newRound = e.Round != round;
            if (newRound)
            {
                if (e.Round < round)
                    throw new ArgumentException("The log's rounds go backwards.", nameof(log));
                round = e.Round;
                tick = 0;
            }
            if (e.Tick < tick)
                throw new ArgumentException("The log's ticks go backwards inside a round.", nameof(log));
            if (e.Side < 0 || e.Side > 2)
                throw new ArgumentException("An event's side is out of range.", nameof(log));
            if ((int)e.Kind < 0 || (int)e.Kind > (wide ? 0xFF : 0xF) || (int)e.Effect < 0 || (int)e.Effect > 0xFF)
                throw new ArgumentException($"Event kind {(int)e.Kind} or effect {(int)e.Effect} does not fit event log version {(wide ? Wide : Compact)}.", nameof(log));
            int head = wide
                ? e.Side | (newRound ? 0x40 : 0) | (e.Effect != 0 ? 0x80 : 0)
                : (int)e.Kind | (e.Side << 4) | (newRound ? 0x40 : 0) | (e.Effect != 0 ? 0x80 : 0);
            raw.WriteByte((byte)head);
            if (wide)
                raw.WriteByte((byte)e.Kind);
            if (newRound)
                raw.WriteByte((byte)e.Round);
            if (e.Effect != 0)
                raw.WriteByte((byte)e.Effect);
            WriteVarint(raw, (uint)(e.Tick - tick));
            WriteVarint(raw, ZigZag(e.Value));
            WriteVarint(raw, ZigZag(e.Extra));
            WriteVarint(raw, ZigZag(e.Aux));
            tick = e.Tick;
        }
        using var packed = new MemoryStream(log.Count * 3 + 32);
        packed.Write(new byte[HeaderBytes + 8]);
        using (var deflate = new DeflateStream(packed, CompressionLevel.SmallestSize, leaveOpen: true))
            deflate.Write(raw.GetBuffer(), 0, (int)raw.Length);
        byte[] bytes = packed.ToArray();
        WriteHeader(bytes, wide ? Wide : Compact, log.Count);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(HeaderBytes), log.Fingerprint());
        return bytes;
    }

    // At most this many bytes of events a compact event can inflate to (head, the kind's byte in version 3, round, effect,
    // four varints of five).
    private const int MaxCompactEventBytes = 4 + 4 * 5;

    private static DuelLog DecodeCompact(ReadOnlySpan<byte> body, int count, bool wide)
    {
        if (body.Length < 8)
            throw new InvalidDataException("The log is truncated.");
        ulong fingerprint = BinaryPrimitives.ReadUInt64LittleEndian(body);
        byte[] events = Inflate(body[8..].ToArray(), count * MaxCompactEventBytes);
        var log = new DuelLog();
        int at = 0, round = -1, tick = 0;
        for (int i = 0; i < count; i++)
        {
            int head = Byte(events, ref at);
            int side = wide ? head & 0x3 : (head >> 4) & 0x3;
            if (side == 3)
                throw new InvalidDataException("An event's side is out of range.");
            if (wide && (head & 0x3C) != 0)
                throw new InvalidDataException("An event's head has bits it does not use.");
            int kind = wide ? Byte(events, ref at) : head & 0xF;
            if ((head & 0x40) != 0)
            {
                int next = Byte(events, ref at);
                if (next <= round)
                    throw new InvalidDataException("The log's rounds go backwards.");
                round = next;
                tick = 0;
            }
            else if (round < 0)
            {
                throw new InvalidDataException("The log starts inside a round.");
            }
            int effect = (head & 0x80) != 0 ? Byte(events, ref at) : 0;
            long nextTick = tick + (long)ReadVarint(events, ref at);
            if (nextTick > DuelRules.LimitTicks)
                throw new InvalidDataException("An event's tick is out of range.");
            tick = (int)nextTick;
            int value = UnZigZag(ReadVarint(events, ref at));
            int extra = UnZigZag(ReadVarint(events, ref at));
            int aux = UnZigZag(ReadVarint(events, ref at));
            log.Add(Event(round, tick, kind, side, effect, value, extra, aux));
        }
        if (at != events.Length)
            throw new InvalidDataException("The log has bytes after its last event.");
        if (log.Fingerprint() != fingerprint)
            throw new InvalidDataException("The log does not match its fingerprint.");
        return log;
    }

    // Inflates at most `limit` bytes; more is refused before it is allocated.
    private static byte[] Inflate(byte[] packed, int limit)
    {
        try
        {
            using var input = new MemoryStream(packed, writable: false);
            using var deflate = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            byte[] chunk = new byte[4096];
            int read;
            while ((read = deflate.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (output.Length + read > limit)
                    throw new InvalidDataException("The log inflates past what its count allows.");
                output.Write(chunk, 0, read);
            }
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException)
        {
            throw new InvalidDataException("The log's compressed body is corrupt.", e);
        }
    }

    private static int Byte(byte[] bytes, ref int at)
    {
        if (at >= bytes.Length)
            throw new InvalidDataException("The log is truncated.");
        return bytes[at++];
    }

    private static void WriteVarint(Stream stream, uint value)
    {
        while (value >= 0x80)
        {
            stream.WriteByte((byte)(value | 0x80));
            value >>= 7;
        }
        stream.WriteByte((byte)value);
    }

    private static uint ReadVarint(byte[] bytes, ref int at)
    {
        uint value = 0;
        for (int shift = 0; shift < 35; shift += 7)
        {
            int b = Byte(bytes, ref at);
            if (shift == 28 && b > 0x0F)
                throw new InvalidDataException("A varint overflows 32 bits.");
            value |= (uint)(b & 0x7F) << shift;
            if ((b & 0x80) == 0)
                return value;
        }
        throw new InvalidDataException("A varint is too long.");
    }

    private static uint ZigZag(int value) => (uint)((value << 1) ^ (value >> 31));

    private static int UnZigZag(uint value) => (int)(value >> 1) ^ -(int)(value & 1);

    private static DuelLog DecodePlain(ReadOnlySpan<byte> body, int count)
    {
        if (body.Length != count * Fields * 4)
            throw new InvalidDataException("The log's length does not match its count.");
        var log = new DuelLog();
        Span<int> f = stackalloc int[Fields];
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> e = body.Slice(i * Fields * 4, Fields * 4);
            for (int field = 0; field < Fields; field++)
                f[field] = BinaryPrimitives.ReadInt32LittleEndian(e[(field * 4)..]);
            log.Add(Event(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7]));
        }
        return log;
    }

    // An event from its fields, every enum and side checked.
    internal static DuelEvent Event(int round, int tick, int kind, int side, int effect, int value, int extra, int aux)
    {
        if (round < 0 || round >= DuelRules.MaxRounds || tick < 0 || tick > DuelRules.LimitTicks)
            throw new InvalidDataException("An event's round or tick is out of range.");
        if (!Enum.IsDefined(typeof(DuelEventKind), kind) || !Enum.IsDefined(typeof(ArenaEffect), effect))
            throw new InvalidDataException("An event's kind or effect is unknown.");
        if (side < 0 || side > 2)
            throw new InvalidDataException("An event's side is out of range.");
        return new DuelEvent(round, tick, (DuelEventKind)kind, side, (ArenaEffect)effect, value, extra, aux);
    }

    private static void WriteHeader(byte[] bytes, int version, int count)
    {
        bytes[0] = (byte)'C';
        bytes[1] = (byte)'F';
        bytes[2] = (byte)'L';
        bytes[3] = (byte)version;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), count);
    }
}
