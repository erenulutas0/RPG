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

    // The table this service fights under (task 23d: Server:Rules; today's by default).
    private readonly ArenaRules _rules;

    public ArenaRules Rules => _rules;

    public FightService(IStore store, TimeProvider clock, int rivalSeed, ArenaRules? rules = null)
    {
        _store = store;
        _clock = clock;
        _rivalSeed = rivalSeed;
        _rules = rules ?? ArenaRules.Current;
    }

    public sealed record Outcome(FightReply? Reply, string? ErrorCode, string? Message);

    // beforeCommit: a test hook that runs inside the transaction after every write and before the commit.
    public Outcome Fight(string attackerId, FightRequest request, string key, Action? beforeCommit = null)
    {
        (Outcome? answered, Func<IStoreSession, Outcome>? fight) = Prepare(attackerId, request, key, beforeCommit, null);
        return answered ?? _store.Write(fight!);
    }

    // stillSignedIn: the caller's session, asked for again inside the write (Auth.Write says why).
    public async Task<Outcome> FightAsync(string attackerId, FightRequest request, string key, Func<IStoreSession, bool> stillSignedIn,
        CancellationToken cancellation)
    {
        (Outcome? answered, Func<IStoreSession, Outcome>? fight) = Prepare(attackerId, request, key, null, stillSignedIn);
        return answered ?? await _store.WriteAsync(fight!, cancellation);
    }

    // What needs no write lock: the answer to a known key or a refusal, or else the fight's transaction.
    private (Outcome? answered, Func<IStoreSession, Outcome>? fight) Prepare(string attackerId, FightRequest request, string key,
        Action? beforeCommit, Func<IStoreSession, bool>? stillSignedIn)
    {
        ArgumentNullException.ThrowIfNull(request);
        string requestHash = RequestHash(request);
        // The key comes first (task 17): a fight made before a server update, whose answer was lost, is answered by its
        // key even though its request names the old rules - the client would otherwise forget a fight that was fought.
        Outcome? known = _store.Read(s => s.FindFightKey(attackerId, key) is { } seen ? Known(s, seen, requestHash, attackerId) : null);
        if (known is not null)
            return (known, null);
        if (!VersionGate.RulesMatch(request.rulesVersion, request.rulesHash, _rules))
            return (Refuse(ErrorCodes.UpdateRequired, "This app's arena rules are not the server's; update the app."), null);
        (ArenaBuild? attack, string? refused) = RankedBuilds.Check(request.build, _rules);
        if (attack is null)
            return (Refuse(ErrorCodes.InvalidBuild, refused!), null);

        return (null, s =>
        {
            if (stillSignedIn is not null && !stillSignedIn(s))
                return Refuse(ErrorCodes.Unauthorized, "Sign in again.");
            // Again inside the write: a parallel request with the same key may have just made the fight.
            FightKeyRecord? seen = s.FindFightKey(attackerId, key);
            if (seen is not null)
                return Known(s, seen, requestHash, attackerId);
            if (s.FindDefence(attackerId) is null)
                return Refuse(ErrorCodes.NoDefence, "Set a defence before fighting.");
            DateTimeOffset now = _clock.GetUtcNow();
            string day = Tickets.Day(now);
            // Only an opponent of the player's current offer, made today and not yet fought, can be fought.
            OfferRecord? offer = s.FindOffer(attackerId);
            string opponentId = request.opponentId ?? "";
            if (offer is null || offer.OfferId != request.offerId || offer.Day != day || !offer.Opponents.Contains(opponentId) ||
                offer.Fought.Contains(opponentId))
                return Refuse(ErrorCodes.OpponentNotOffered, "That opponent is not in the current offer.");

            // The opponent: a generated rival by its index, or another player with a defence.
            ArenaBuild defence;
            string? defenderId = null;
            string? rivalName = null;
            if (TryRival(opponentId, out int rivalIndex))
            {
                defence = ArenaRivals.Ranked(_rivalSeed, rivalIndex, _rules);
                rivalName = ArenaRivals.Name(rivalIndex);
            }
            else
            {
                DefenceRecord? theirs = opponentId == attackerId ? null : s.FindDefence(opponentId);
                if (theirs is null)
                    return Refuse(ErrorCodes.OpponentNotOffered, "That opponent cannot be fought.");
                (ArenaBuild? resolved, _) = RankedBuilds.Check(RankedBuilds.FromJson(theirs.BuildJson), _rules);
                if (resolved is null)
                    return Refuse(ErrorCodes.OpponentNotOffered, "That opponent's defence is not valid under the current rules.");
                defence = resolved;
                defenderId = opponentId;
            }

            if (s.TicketsUsed(attackerId, day) >= Tickets.PerDay)
                return Refuse(ErrorCodes.TicketEmpty, "Today's tickets are spent.");
            int used = s.UseTicket(attackerId, day);

            // The seed is drawn only now, after the ticket is spent.
            int seed = RandomNumberGenerator.GetInt32(int.MaxValue);
            ArenaRules rules = _rules;
            var log = new DuelLog();
            DuelMatch match = DuelCore.BestOfThree(ArenaResolver.Resolve(attack, rules), ArenaResolver.Resolve(defence, rules), seed, log);

            string fightId = "f" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
            s.InsertFight(new FightRecord(fightId, attackerId, defenderId, now, rivalName is not null, match.Winner));
            s.InsertFightSide(new FightSideRecord(fightId, 0, RankedBuilds.ToJson(RankedBuilds.Data(attack))));
            s.InsertFightSide(new FightSideRecord(fightId, 1, RankedBuilds.ToJson(RankedBuilds.Data(defence))));
            byte[] eventLog = EventLogCodec.Encode(log);
            s.InsertMatch(new MatchRecord(fightId, seed, match.RulesVersion, CoreIdentity.Hex(match.RulesHash), CoreIdentity.Hex(match.Fingerprint),
                match.WinsA, match.WinsB, string.Join(",", Why(match)), eventLog[3], eventLog, rivalName));
            s.InsertFightKey(new FightKeyRecord(attackerId, key, requestHash, fightId, now));
            s.SetOffer(offer with { Fought = offer.Fought.Append(opponentId).ToArray() });
            // Both sides' hidden ratings move; a generated rival is unrated and moves no one (it never gives or takes a
            // rating from nowhere).
            if (defenderId is not null)
                Rate(s, attackerId, defenderId, match.Winner, day);
            LeagueService.Record(s, attackerId, defenderId, match.Winner, now);
            beforeCommit?.Invoke();
            FightReply reply = Reply(s, fightId, attackerId)!;
            reply.ticketsLeft = Tickets.Left(used);
            Operations.CountFight();
            return new Outcome(reply, null, null);
        });
    }

    // The answer to a key already used: its fight, or a conflict when the key came with another request.
    private Outcome Known(IStoreSession s, FightKeyRecord seen, string requestHash, string attackerId) =>
        seen.RequestHash == requestHash
            ? new Outcome(Reply(s, seen.FightId, attackerId), null, null)
            : Refuse(ErrorCodes.IdempotencyConflict, "This Idempotency-Key was used with another request.");

    private static void Rate(IStoreSession s, string attackerId, string defenderId, int winner, string day)
    {
        RatingRecord a = s.FindRating(attackerId) ?? new RatingRecord(attackerId, Glicko.New, 0, null);
        RatingRecord b = s.FindRating(defenderId) ?? new RatingRecord(defenderId, Glicko.New, 0, null);
        Glicko ga = a.Glicko.Idle(IdleDays(a.LastDay, day)), gb = b.Glicko.Idle(IdleDays(b.LastDay, day));
        double scoreA = winner switch { 0 => 1, 1 => 0, _ => 0.5 };
        s.SetRating(new RatingRecord(attackerId, ga.After(gb, scoreA), a.Games + 1, day));
        s.SetRating(new RatingRecord(defenderId, gb.After(ga, 1 - scoreA), b.Games + 1, day));
    }

    // Whole UTC days between two "yyyy-MM-dd" days; 0 for a first fight.
    private static int IdleDays(string? last, string today) =>
        last is null ? 0 : Math.Max(0, DateOnly.ParseExact(today, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayNumber -
                                       DateOnly.ParseExact(last, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayNumber - 1);

    // The player's offer (task 09): the current one while it is today's and has an opponent left, else a new one - three
    // near the player's hidden rating, never a foe already offered today, rivals filling. refresh draws a new one now.
    // How many foes a player is offered in a UTC day at most: twenty offers of three. Past it a refresh answers with
    // the current offer and writes nothing (task 16, finding 2: unbounded refreshes grew and rewrote the offer row).
    public const int MaxOfferedPerDay = 60;

    // Whether an offered opponent can be fought now: a generated rival, or a player whose defence the current rules
    // accept. An offer with no one fightable left is replaced even past the day's bound (task 16, review 2).
    private bool Fightable(IStoreSession s, string opponentId)
    {
        if (TryRival(opponentId, out _))
            return true;
        DefenceRecord? defence = s.FindDefence(opponentId);
        return defence is not null && RankedBuilds.Check(RankedBuilds.FromJson(defence.BuildJson), _rules).Item1 is not null;
    }

    public (OfferRecord? offer, string? errorCode) Offer(string playerId, bool refresh) =>
        Usable(playerId, refresh) is { } usable ? (usable, null) : _store.Write(s => NewOffer(s, playerId, refresh));

    public async Task<(OfferRecord? offer, string? errorCode)> OfferAsync(string playerId, bool refresh, CancellationToken cancellation) =>
        Usable(playerId, refresh) is { } usable ? (usable, null) : await _store.WriteAsync(s => NewOffer(s, playerId, refresh), cancellation);

    private OfferRecord? Usable(string playerId, bool refresh)
    {
        if (refresh)
            return null;
        // Most asks find today's offer with someone left in it: a read, not a write (task 14 found every ask taking the
        // single write lock, half of all write transactions).
        string today = Tickets.Day(_clock.GetUtcNow());
        return _store.Read(s =>
        {
            OfferRecord? current = s.FindOffer(playerId);
            return current is not null && current.Day == today && current.Opponents.Except(current.Fought).Any(id => Fightable(s, id)) &&
                   s.FindDefence(playerId) is not null
                ? current
                : null;
        });
    }

    private (OfferRecord? offer, string? errorCode) NewOffer(IStoreSession s, string playerId, bool refresh)
    {
        if (s.FindDefence(playerId) is null)
            return ((OfferRecord?)null, (string?)ErrorCodes.NoDefence);
        s.EnsureRating(playerId);
        DateTimeOffset now = _clock.GetUtcNow();
        string day = Tickets.Day(now);
        OfferRecord? current = s.FindOffer(playerId);
        if (!refresh && current is not null && current.Day == day && current.Opponents.Except(current.Fought).Any(id => Fightable(s, id)))
            return (current, null);
        IReadOnlyList<string> today = current is not null && current.Day == day ? current.OfferedToday : Array.Empty<string>();
        if (refresh && today.Count >= MaxOfferedPerDay && current!.Opponents.Except(current.Fought).Any(id => Fightable(s, id)))
            return (current, null);
        var excluded = new HashSet<string>(today) { playerId };
        double rating = s.FindRating(playerId)!.Glicko.Rating;
        IReadOnlyList<string> ids = Matchmaking.Offer(rating, s.NearbyRatings(rating, playerId, 20), excluded,
            RandomNumberGenerator.GetInt32, RivalCount);
        var made = new OfferRecord(playerId, "o" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8)), day, now, ids.ToArray(),
            Array.Empty<string>(), today.Concat(ids).ToArray());
        s.SetOffer(made);
        return (made, null);
    }

    // The cards of an offer's opponents not yet fought.
    public OpponentsReply Cards(OfferRecord offer) => _store.Read(s => new OpponentsReply
    {
        offerId = offer.OfferId,
        offeredAt = WireTime.Format(offer.OfferedAt),
        opponents = offer.Opponents.Except(offer.Fought).Select(id =>
        {
            if (TryRival(id, out int index))
            {
                return new OpponentCard
                {
                    opponentId = id, displayName = ArenaRivals.Name(index), isRival = true,
                    build = RankedBuilds.Data(ArenaRivals.Ranked(_rivalSeed, index, _rules)),
                };
            }
            DefenceRecord? defence = s.FindDefence(id);
            return new OpponentCard
            {
                opponentId = id, displayName = s.FindPlayer(id)?.DisplayName ?? "", isRival = false,
                build = defence is null ? new BuildData() : RankedBuilds.FromJson(defence.BuildJson),
            };
        }).ToArray(),
    });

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
