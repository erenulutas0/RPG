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
// the history row's Draw default (its one caller passes it), the development duel's seed and rival, the Glicko solver's
// bracket and steps (the same root, as task 67 found), and RankedBuilds' resolver re-check of the lines (no line the
// checks above let in is one the resolver changes).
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
