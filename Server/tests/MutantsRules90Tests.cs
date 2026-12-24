using System.IO.Compression;
using System.Reflection;
using Cryptforge.Arena;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-6 task 90: the survivors that matter of a mutation run on all 611 mutants of Server/src/Rules (task 67 sampled
// 51), each killed by a test that states the rule. The run's report: E:/server-tmp/mut90-rules.md (seed 67; main
// 1671b2da, whose Rules are main's today). Left alive, as they change nothing a test could see: the codec's first round
// and tick (the first event always starts a round), its "rounds go backwards" at equality (inside a new round, never
// equal), a reward's second cap of three scrolls (the first already caps it), a list's capacity, the season of the
// weeks before the first (a season is four weeks), the offer's tries (a count of attempts), an ordered pair of equal ids,
// the history row's Draw default and the fight row's Winner default (their callers pass them), a rival's week share
// past the whole (a target of at most 40: 40 x 1001 / 1000 is 40), a missing or unknown weapon (refused in the same
// words either way), the Glicko solver's bracket and steps (the same root within MutantsLadderTests' 1e-5 on its grid, as
// task 67 found), and RankedBuilds' resolver re-check of the lines (no line the checks above let in is one the resolver
// changes), its weapon re-check (the same), a line name the compiler will not take as null-safe (the mutant does not
// build), the codec's chunk size, its varint loop past 35 bits (the fifth byte's own check ends it first), an effect of
// exactly 255 (no effect is), the version parser's array of five (four parts at most reach it), the leagues' week share
// of 1 for 0 and a seal's cap of three (both bound before), Glicko's Expected (no caller), and the identity's own sample
// duels (changed alike on both sides). The development duel's seed and rival change only /v1/dev/duel, which exists in
// Development alone. Tests outside the run's filter kill VersionGate's (HandshakeTests).
public sealed class MutantsRules90Tests
{
    // ---- VersionGate: a fight is fought under the server's rules, version and content both ----------------------------

    [Test]
    public void AFightsRulesMatchOnlyWhenTheVersionAndTheContentBothDo()
    {
        ArenaRules table = ArenaRules.Current;
        string hash = CoreIdentity.Hex(table.Hash);
        string other = CoreIdentity.Hex(table.Hash ^ 1UL);
        Assert.That(VersionGate.RulesMatch(table.Version, hash), Is.True);
        Assert.That(VersionGate.RulesMatch(table.Version, hash.ToLowerInvariant()), Is.True, "the hex digits in either case");
        Assert.That(VersionGate.RulesMatch(table.Version, other), Is.False, "the right number, other content");
        Assert.That(VersionGate.RulesMatch(table.Version + 1, hash), Is.False, "the content, another number");
        Assert.That(VersionGate.RulesMatch(table.Version, null), Is.False, "no content named");
    }

    // ---- Leagues: the top fifth rises one league --------------------------------------------------------------------

    [Test]
    public void TheTopFifthRisesOneLeagueAndNoMore()
    {
        var table = new List<Leagues.Entry>();
        for (int i = 0; i < 20; i++)
            table.Add(new Leagues.Entry("p" + i, false, 100 - i, 5, 0));
        int moves = Leagues.MoveCount(table.Count);
        for (int league = 0; league < Leagues.Count; league++)
        {
            IReadOnlyDictionary<string, int> next = Leagues.NextLeagues(table, league);
            for (int rank = 0; rank < table.Count; rank++)
            {
                int expected = rank < moves ? Math.Min(Leagues.Count - 1, league + 1)
                    : rank >= table.Count - moves ? Math.Max(0, league - 1) : league;
                Assert.That(next["p" + rank], Is.EqualTo(expected), $"league {league}, rank {rank}");
            }
        }
    }

    // ---- RankedBuilds: each refusal says why --------------------------------------------------------------------------

    [Test]
    public void AnotherHerosSkillIsRefusedAsNotThisHeros()
    {
        BuildData data = DefenceTicketTests.Vanguard();
        data.skillIds = new[] { ArenaRules.ShieldRush, ArenaRules.FlameSigil, ArenaRules.IronResolve };
        (ArenaBuild? build, string? refused) = RankedBuilds.Check(data, ArenaRules.Current);
        Assert.That(build, Is.Null);
        Assert.That(refused, Is.EqualTo("A skill is not this hero's."));

        data.skillIds = new[] { ArenaRules.ShieldRush, "skill_nobody_has", ArenaRules.IronResolve };
        Assert.That(RankedBuilds.Check(data, ArenaRules.Current).refused, Is.EqualTo("A skill is not this hero's."), "no such skill");
    }

    [Test]
    public void AWeaponTheHeroDoesNotCarryAndALineTypeNobodyHasAreRefusedAsSuch()
    {
        BuildData data = DefenceTicketTests.Ilya();
        data.weaponId = ArenaRules.Sword;
        Assert.That(RankedBuilds.Check(data, ArenaRules.Current).refused, Is.EqualTo("This hero cannot carry that weapon."),
            "a real weapon Ilya does not carry");

        data = DefenceTicketTests.Vanguard();
        data.lineTypes = new[] { "CritChance", "NoSuchLine", "Armour" };
        Assert.That(RankedBuilds.Check(data, ArenaRules.Current).refused, Is.EqualTo("Unknown line type."),
            "refused, not thrown: the server answers 400, not 500");
    }

    // ---- Tickets: five a day, the day turning at 00:00 UTC ------------------------------------------------------------

    [Test]
    public void TicketsLeftAreThoseOfTheDayNotYetUsedAndNeverBelowNone()
    {
        Assert.That(Tickets.PerDay, Is.EqualTo(5), "docs/55 section 3.5: five ranked fights a day");
        Assert.That(Tickets.Left(0), Is.EqualTo(Tickets.PerDay));
        Assert.That(Tickets.Left(2), Is.EqualTo(Tickets.PerDay - 2));
        Assert.That(Tickets.Left(Tickets.PerDay), Is.Zero);
        Assert.That(Tickets.Left(Tickets.PerDay + 3), Is.Zero);
    }

    [Test]
    public void TheTicketDayEndsAtTheNextMidnightUtc()
    {
        var late = new DateTimeOffset(2026, 12, 24, 23, 59, 59, TimeSpan.FromHours(3));
        Assert.That(Tickets.ResetsAt(late), Is.EqualTo(new DateTimeOffset(2026, 12, 25, 0, 0, 0, TimeSpan.Zero)), "20:59:59 UTC");
        var midnight = new DateTimeOffset(2026, 12, 25, 0, 0, 0, TimeSpan.Zero);
        Assert.That(Tickets.ResetsAt(midnight), Is.EqualTo(midnight.AddDays(1)), "a day that just began ends tomorrow");
    }

    // ---- Glicko: a new player is the paper's ---------------------------------------------------------------------

    [Test]
    public void ANewPlayerStartsWhereGlickmansPaperDoes()
    {
        // Glickman, "Example of the Glicko-2 system": an unrated player is 1500, 350, 0.06.
        Assert.That((Glicko.New.Rating, Glicko.New.Deviation, Glicko.New.Volatility), Is.EqualTo((1500.0, 350.0, 0.06)));
    }

    // ---- EventLogCodec: what a log's head and events may say ---------------------------------------------------------

    private static DuelLog Log(params DuelEvent[] events)
    {
        var log = new DuelLog();
        foreach (DuelEvent e in events)
            log.Add(e);
        return log;
    }

    private static DuelEvent At(int round, int tick, DuelEventKind kind) => new(round, tick, kind, 0, default, 0, 0, 0);

    [Test]
    public void ALogWhoseFirstEventNeedsTheWideFormIsWrittenWide()
    {
        DuelLog log = Log(At(0, 0, DuelEventKind.MineLaid), At(0, 1, (DuelEventKind)1), At(0, 2, (DuelEventKind)2));
        byte[] bytes = EventLogCodec.Encode(log);
        Assert.That(bytes[3], Is.EqualTo(EventLogCodec.Wide));
        Assert.That(EventLogCodec.Decode(bytes).Events.Select(e => e.Kind), Is.EqualTo(log.Events.Select(e => e.Kind)));
    }

    [Test]
    public void ALogWhoseCountNoDuelHasIsRefusedForItsCount()
    {
        byte[] bytes = EventLogCodec.Encode(Log(At(0, 0, (DuelEventKind)1)));
        foreach (int count in new[] { -1, EventLogCodec.MaxEvents + 1 })
        {
            byte[] changed = (byte[])bytes.Clone();
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(changed.AsSpan(4), count);
            Assert.That(() => EventLogCodec.Decode(changed),
                Throws.TypeOf<InvalidDataException>().With.Message.EqualTo("The event count is out of range."), $"count {count}");
        }
    }

    [Test]
    public void AnEventOfAThirdSideIsRefused()
    {
        // A compact log of one event whose head names side 3 (bits 4-5): the fingerprint, then the deflated events.
        using var events = new MemoryStream();
        using (var deflate = new DeflateStream(events, CompressionLevel.Optimal, leaveOpen: true))
            deflate.Write(new byte[] { 0x31, 0, 0, 0, 0, 0, 0, 0 });
        var bytes = new List<byte> { (byte)'C', (byte)'F', (byte)'L', (byte)EventLogCodec.Compact, 1, 0, 0, 0 };
        bytes.AddRange(new byte[8]);
        bytes.AddRange(events.ToArray());
        Assert.That(() => EventLogCodec.Decode(bytes.ToArray()),
            Throws.TypeOf<InvalidDataException>().With.Message.EqualTo("An event's side is out of range."));
    }

    // ---- EventLogCodec: inflating gives back every byte ---------------------------------------------------------------

    [Test]
    public void InflatingGivesBackEveryByteHoweverFewThereAre()
    {
        MethodInfo inflate = typeof(EventLogCodec).GetMethod("Inflate", BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.That(inflate, Is.Not.Null, "EventLogCodec.Inflate(byte[] packed, int limit)");
        var random = new Random(90);
        foreach (int size in new[] { 1, 2, 7, 4095, 4096, 4097, 8193 })
        {
            byte[] data = new byte[size];
            random.NextBytes(data);
            using var packed = new MemoryStream();
            using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true))
                deflate.Write(data);
            byte[] back = (byte[])inflate.Invoke(null, new object[] { packed.ToArray(), size })!;
            Assert.That(back, Is.EqualTo(data), $"{size} bytes");
        }
    }
}
