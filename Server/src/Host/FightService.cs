using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Cryptforge.Arena;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// A ranked fight (docs/73 task 07): the server decides it. One request is one transaction:
//   1. the Idempotency-Key: seen with the same request -> the fight it made, again (no ticket, no new seed);
//      seen with another request -> 409;
//   2. the attacker's own defence must exist, the opponent must be another player with a defence or a generated rival;
//   3. a ticket is spent (five a UTC day);
//   4. only then is the seed drawn, with RandomNumberGenerator;
//   5. both builds are resolved under the current rules, the core plays the best of three with its log;
//   6. the fight, its two sides (ids), its match (seed, rules, fingerprint, rounds, why, log) and the key are stored.
// The client sends ids and its choice of opponent, never a result, a rating, a seed or a handicap.
public sealed class FightService
{
    public const string RivalPrefix = "rival-";
    public const int RivalCount = 1000;

    private readonly IStore _store;
    private readonly TimeProvider _clock;
    private readonly int _rivalSeed;

    public FightService(IStore store, TimeProvider clock, int rivalSeed)
    {
        _store = store;
        _clock = clock;
        _rivalSeed = rivalSeed;
    }

    public sealed record Outcome(FightReply? Reply, string? ErrorCode, string? Message);

    // beforeCommit: a test hook that runs inside the transaction after every write and before the commit.
    public Outcome Fight(string attackerId, FightRequest request, string key, Action? beforeCommit = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!VersionGate.RulesMatch(request.rulesVersion, request.rulesHash))
            return Refuse(ErrorCodes.UpdateRequired, "This app's arena rules are not the server's; update the app.");
        (ArenaBuild? attack, string? refused) = RankedBuilds.Check(request.build, ArenaRules.Current);
        if (attack is null)
            return Refuse(ErrorCodes.InvalidBuild, refused!);
        string requestHash = RequestHash(request);

        return _store.Write(s =>
        {
            FightKeyRecord? seen = s.FindFightKey(attackerId, key);
            if (seen is not null)
            {
                return seen.RequestHash == requestHash
                    ? new Outcome(Reply(s, seen.FightId, attackerId), null, null)
                    : Refuse(ErrorCodes.IdempotencyConflict, "This Idempotency-Key was used with another request.");
            }
            if (s.FindDefence(attackerId) is null)
                return Refuse(ErrorCodes.NoDefence, "Set a defence before fighting.");

            // The opponent: a generated rival by its index, or another player with a defence.
            ArenaBuild defence;
            string? defenderId = null;
            string? rivalName = null;
            if (TryRival(request.opponentId, out int rivalIndex))
            {
                defence = ArenaRivals.Ranked(_rivalSeed, rivalIndex, ArenaRules.Current);
                rivalName = ArenaRivals.Name(rivalIndex);
            }
            else
            {
                DefenceRecord? theirs = request.opponentId == attackerId ? null : s.FindDefence(request.opponentId ?? "");
                if (theirs is null)
                    return Refuse(ErrorCodes.OpponentNotOffered, "That opponent cannot be fought.");
                (ArenaBuild? resolved, _) = RankedBuilds.Check(RankedBuilds.FromJson(theirs.BuildJson), ArenaRules.Current);
                if (resolved is null)
                    return Refuse(ErrorCodes.OpponentNotOffered, "That opponent's defence is not valid under the current rules.");
                defence = resolved;
                defenderId = request.opponentId;
            }

            DateTimeOffset now = _clock.GetUtcNow();
            string day = Tickets.Day(now);
            if (s.TicketsUsed(attackerId, day) >= Tickets.PerDay)
                return Refuse(ErrorCodes.TicketEmpty, "Today's tickets are spent.");
            int used = s.UseTicket(attackerId, day);

            // The seed is drawn only now, after the ticket is spent.
            int seed = RandomNumberGenerator.GetInt32(int.MaxValue);
            ArenaRules rules = ArenaRules.Current;
            var log = new DuelLog();
            DuelMatch match = DuelCore.BestOfThree(ArenaResolver.Resolve(attack, rules), ArenaResolver.Resolve(defence, rules), seed, log);

            string fightId = "f" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            s.InsertFight(new FightRecord(fightId, attackerId, defenderId, now, rivalName is not null, match.Winner));
            s.InsertFightSide(new FightSideRecord(fightId, 0, RankedBuilds.ToJson(RankedBuilds.Data(attack))));
            s.InsertFightSide(new FightSideRecord(fightId, 1, RankedBuilds.ToJson(RankedBuilds.Data(defence))));
            s.InsertMatch(new MatchRecord(fightId, seed, match.RulesVersion, CoreIdentity.Hex(match.RulesHash), CoreIdentity.Hex(match.Fingerprint),
                match.WinsA, match.WinsB, string.Join(",", Why(match)), EventLogCodec.Plain, EventLogCodec.EncodePlain(log), rivalName));
            s.InsertFightKey(new FightKeyRecord(attackerId, key, requestHash, fightId, now));
            beforeCommit?.Invoke();
            FightReply reply = Reply(s, fightId, attackerId)!;
            reply.ticketsLeft = Tickets.Left(used);
            return new Outcome(reply, null, null);
        });
    }

    // The fight as one of its players sees it; null when the caller was in neither side.
    public FightReply? Read(string playerId, string fightId) => _store.Read(s => Reply(s, fightId, playerId));

    private FightReply? Reply(IStoreSession s, string fightId, string playerId)
    {
        FightRecord? fight = s.FindFight(fightId);
        MatchRecord? match = s.FindMatch(fightId);
        if (fight is null || match is null || (fight.AttackerId != playerId && fight.DefenderId != playerId))
            return null;
        IReadOnlyList<FightSideRecord> sides = s.FightSides(fightId);
        FighterView Side(int side, string? id)
        {
            PlayerRecord? player = id is null ? null : s.FindPlayer(id);
            bool rival = side == 1 && fight.DefenderIsRival;
            return new FighterView
            {
                playerId = player?.PlayerId ?? "",
                displayName = rival ? match.RivalName ?? "" : player?.DisplayName ?? "",
                isRival = rival,
                build = RankedBuilds.FromJson(sides.Single(x => x.Side == side).BuildJson),
            };
        }
        return new FightReply
        {
            fightId = fightId,
            foughtAt = WireTime.Format(fight.FoughtAt),
            rulesVersion = match.RulesVersion,
            rulesHash = match.RulesHash,
            seed = match.Seed,
            fingerprint = match.Fingerprint,
            winner = fight.Winner switch { 0 => "attacker", 1 => "defender", _ => "draw" },
            attackerRounds = match.AttackerRounds,
            defenderRounds = match.DefenderRounds,
            attacker = Side(0, fight.AttackerId),
            defender = Side(1, fight.DefenderId),
            why = match.Why.Length == 0 ? Array.Empty<string>() : match.Why.Split(','),
            eventLogVersion = match.LogVersion,
            eventLog = Convert.ToBase64String(match.EventLog),
            ticketsLeft = Tickets.Left(s.TicketsUsed(playerId, Tickets.Day(_clock.GetUtcNow()))),
        };
    }

    // "attacker:crits", "defender:ability_iron_resolve": the side that won and the effect, by the core's stable ids.
    public static IEnumerable<string> Why(DuelMatch match) =>
        match.Why.Select(w => (w.Side == 0 ? "attacker:" : "defender:") + DuelSummary.Id(w.Effect));

    public static bool TryRival(string? opponentId, out int index)
    {
        index = -1;
        return opponentId is not null && opponentId.StartsWith(RivalPrefix, StringComparison.Ordinal) &&
               int.TryParse(opponentId.AsSpan(RivalPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out index) &&
               index < RivalCount && opponentId == RivalPrefix + index.ToString(CultureInfo.InvariantCulture);
    }

    // An Idempotency-Key: 1 to 64 letters, digits, '-' or '_'.
    public static bool IsKey(string? key) =>
        key is { Length: >= 1 and <= 64 } && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    // What a request is, for the key's check: its fields, not its JSON's spelling.
    public static string RequestHash(FightRequest request)
    {
        BuildData b = request.build ?? new BuildData();
        // Each part length-prefixed, so no two different requests read the same.
        var parts = new List<string>
        {
            request.offerId ?? "", request.opponentId ?? "", request.rulesVersion.ToString(CultureInfo.InvariantCulture),
            (request.rulesHash ?? "").ToUpperInvariant(), b.heroId ?? "", b.weaponId ?? "", b.policy ?? "",
        };
        parts.AddRange(b.skillIds ?? Array.Empty<string>());
        parts.Add("|");
        parts.AddRange(b.lineTypes ?? Array.Empty<string>());
        string canonical = string.Concat(parts.Select(p => (p ?? "").Length.ToString(CultureInfo.InvariantCulture) + ":" + (p ?? "")));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static Outcome Refuse(string code, string message) => new(null, code, message);
}
