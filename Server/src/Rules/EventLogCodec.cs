using System.Buffers.Binary;
using Cryptforge.Arena;

namespace Cryptforge.Server.Rules;

// The duel's event log as stored and sent (docs/73 tasks 07-08). Version 1 is the plain form: the magic "CFL", the
// version byte, the event count, then each event's eight fields as little-endian 32-bit integers. Task 08 adds a
// compact compressed version; every version stays readable. Decoding checks everything and refuses a corrupt or
// oversized log with InvalidDataException - never a crash, never a huge allocation.
public static class EventLogCodec
{
    public const int Plain = 1;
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
            _ => throw new InvalidDataException($"Event log version {version} is not one this server reads."),
        };
    }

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
