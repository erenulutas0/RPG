using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Cryptforge.Arena;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// Leagues and seasons in the host (docs/73 task 10). A fight records league points in its own transaction; a week that
// has ended is closed - its tables, the next week's leagues, the week's reward claims and, after a season's last week,
// the season's - the next time anything looks (a background tick every minute, and every league or claims request).
// Weeks are closed oldest first, one transaction each, and a closed week is never closed again, so a server that was
// off over a week's turn catches up exactly.
public sealed class LeagueService
{
    private readonly IStore _store;
    private readonly TimeProvider _clock;

    public LeagueService(IStore store, TimeProvider clock)
    {
        _store = store;
        _clock = clock;
    }

    // The player's league in the season of `week`: as stored, one soft reset lower for every season begun since.
    public static int LeagueFor(IStoreSession s, string playerId, DateTimeOffset week)
    {
        (int league, int season)? stored = s.FindLeague(playerId);
        if (stored is null)
            return 0;
        int league = stored.Value.league;
        for (int season = stored.Value.season; season < Leagues.SeasonOf(week); season++)
            league = Leagues.AfterSeason(league);
        return league;
    }

    // The week a fight at this moment counts for: this one, or the first open one after it. This week is closed already when the clock
    // jumped over its end and was set back (LIST-7 task 114): what is fought in the rest of it was put where nothing ever pays it.
    public static DateTimeOffset WeekFor(IStoreSession s, DateTimeOffset at)
    {
        DateTimeOffset week = Leagues.WeekStart(at);
        while (s.IsWeekClosed(Leagues.WeekKey(week)))
            week = week.AddDays(7);
        return week;
    }

    // Inside a fight's transaction: the attacker's points, and the defender's when it is playing this week.
    public static void Record(IStoreSession s, string attackerId, string? defenderId, int winner, DateTimeOffset at)
    {
        DateTimeOffset week = WeekFor(s, at);
        string key = Leagues.WeekKey(week);
        if (s.FindMember(attackerId, key) is null)
        {
            // Joining a new week: every ended week is closed first, in this transaction, so the league joined is the
            // one the last week earned (task 16: a fight at Monday 00:00 came before the minute tick and dodged it).
            foreach (string ended in s.OpenWeeks(key))
            {
                if (!s.IsWeekClosed(ended))
                    Close(s, ended, at);
            }
            s.JoinGroup(attackerId, key, LeagueFor(s, attackerId, week), Leagues.GroupSize);
        }
        // Against a player 2 a win, 1 a draw; against a generated rival 1 and nothing (docs/73 section 5, T34).
        int attackPoints = defenderId is null
            ? winner switch { 0 => Leagues.RivalWin, -1 => Leagues.RivalDraw, _ => 0 }
            : winner switch { 0 => Leagues.AttackWin, -1 => Leagues.AttackDraw, _ => 0 };
        s.AddResult(attackerId, key, attackPoints, winner == 0 ? 1 : 0, winner == 1 ? 1 : 0, winner == -1 ? 1 : 0);
        if (defenderId is not null && s.FindMember(defenderId, key) is not null)
            s.AddResult(defenderId, key, winner == 1 ? Leagues.DefenceWin : 0, winner == 1 ? 1 : 0, winner == 0 ? 1 : 0, winner == -1 ? 1 : 0);
    }

    // Closes every week that has ended; returns how many it closed.
    public int CloseDue() => Due().Count(week => _store.Write(s => CloseOnce(s, week)));

    public async Task CloseDueAsync(CancellationToken cancellation)
    {
        foreach (string week in Due())
            await _store.WriteAsync(s => CloseOnce(s, week), cancellation);
    }

    private IReadOnlyList<string> Due()
    {
        string current = Leagues.WeekKey(Leagues.WeekStart(_clock.GetUtcNow()));
        return _store.Read(s => s.OpenWeeks(current));
    }

    private bool CloseOnce(IStoreSession s, string week)
    {
        if (s.IsWeekClosed(week))
            return false;
        Close(s, week, _clock.GetUtcNow());
        return true;
    }

    private static void Close(IStoreSession s, string weekKey, DateTimeOffset now)
    {
        DateTimeOffset week = DateTimeOffset.ParseExact(weekKey, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
        int season = Leagues.SeasonOf(week);
        bool endsSeason = Leagues.EndsSeason(week);
        foreach ((string groupId, int league) in s.Groups(weekKey))
        {
            IReadOnlyList<LeagueMemberRecord> members = s.GroupMembers(groupId);
            IReadOnlyList<Leagues.Entry> table = Table(groupId, members, 1000);
            IReadOnlyDictionary<string, int> next = Leagues.NextLeagues(table, league);
            for (int rank = 0; rank < table.Count; rank++)
            {
                Leagues.Entry entry = table[rank];
                if (entry.IsRival)
                    continue;
                int to = next[entry.Id];
                // A week of an older season closed late - fought under a clock that was years behind - must not take the league the player
                // holds now: LeagueFor would count every season between as ended again (LIST-7 task 125).
                if (!(s.FindLeague(entry.Id) is { } held && held.season > season))
                    s.SetLeague(entry.Id, to, season);
                IReadOnlyList<Leagues.Item> reward = Leagues.WeekReward(league, rank, entry.Points);
                if (reward.Count > 0)
                    s.InsertClaim(new ClaimRecord(ClaimId(entry.Id, "week", weekKey), entry.Id, "week", weekKey, Leagues.Items(reward), now, null));
                if (endsSeason)
                {
                    string period = "season-" + season.ToString(CultureInfo.InvariantCulture);
                    s.InsertClaim(new ClaimRecord(ClaimId(entry.Id, "season", period), entry.Id, "season", period,
                        Leagues.Items(Leagues.SeasonReward(season, to)), now, null));
                }
            }
        }
        if (endsSeason)
        {
            // Everyone who played in the season gets its reward, at the league it ended in - also a player who rested
            // in the last week (task 16: the reward went only to the last week's groups).
            // Season 1 also holds every week before the epoch (they count as its first week).
            string firstWeek = season == 1 ? "0000-01-01" : Leagues.WeekKey(week.AddDays(-7 * (Leagues.WeekOfSeason(week) - 1)));
            var rewarded = new HashSet<string>(s.PlayersOfWeeks(weekKey, weekKey));
            string seasonPeriod = "season-" + season.ToString(CultureInfo.InvariantCulture);
            foreach (string playerId in s.PlayersOfWeeks(firstWeek, weekKey).Where(p => !rewarded.Contains(p)))
            {
                s.InsertClaim(new ClaimRecord(ClaimId(playerId, "season", seasonPeriod), playerId, "season", seasonPeriod,
                    Leagues.Items(Leagues.SeasonReward(season, LeagueFor(s, playerId, week))), now, null));
            }
        }
        s.CloseWeek(weekKey, now);
    }

    // The group's table with its rivals at the share of the week that has passed (1000 at the close).
    public static IReadOnlyList<Leagues.Entry> Table(string groupId, IReadOnlyList<LeagueMemberRecord> members, int weekShare)
    {
        var entries = members.Select(m => new Leagues.Entry(m.PlayerId, false, m.Points, m.Wins, m.Losses)).ToList();
        return Leagues.Standings(groupId, entries, weekShare);
    }

    // The player's league page: its tier this week and, once it has played this week, its group's table.
    public LeagueReply View(string playerId)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        return _store.Read(s =>
        {
            DateTimeOffset week = WeekFor(s, now);
            string key = Leagues.WeekKey(week);
            LeagueMemberRecord? me = s.FindMember(playerId, key);
            var reply = new LeagueReply
            {
                seasonId = Leagues.SeasonOf(week),
                weekOfSeason = Leagues.WeekOfSeason(week),
                weekEndsAt = WireTime.Format(week.AddDays(7)),
                league = Leagues.LeagueId(me?.League ?? LeagueFor(s, playerId, week)),
            };
            if (me is null)
                return reply;
            IReadOnlyList<Leagues.Entry> table = Table(me.GroupId, s.GroupMembers(me.GroupId), Leagues.WeekShare(week, now));
            reply.groupId = me.GroupId;
            reply.moveCount = Leagues.MoveCount(table.Count);
            reply.standings = table.Select(e => new StandingRow
            {
                displayName = e.IsRival ? RivalName(e.Id) : s.FindPlayer(e.Id)?.DisplayName ?? "",
                isRival = e.IsRival,
                isMe = e.Id == playerId,
                points = e.Points,
                wins = e.Wins,
                losses = e.Losses,
            }).ToArray();
            return reply;
        });
    }

    private static string RivalName(string entryId)
    {
        string id = entryId[..entryId.IndexOf('#')];
        return FightService.TryRival(id, out int index) ? ArenaRivals.Name(index) : "";
    }

    public static ClaimView ClaimView(ClaimRecord claim) => new()
    {
        claimId = claim.ClaimId,
        kind = claim.Kind,
        period = claim.Period,
        items = Leagues.ParseItems(claim.Items).Select(i => new ClaimItem { id = i.Id, count = i.Count }).ToArray(),
        createdAt = WireTime.Format(claim.CreatedAt),
        collected = claim.CollectedAt is not null,
    };

    // The same player, kind and period always make the same id: the phone grants a claim once by its id, so a week closed
    // again after a backup was restored pays no one twice. Knowing an id gives nothing: only its player can collect it.
    private static string ClaimId(string playerId, string kind, string period) =>
        "c" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"claim/{playerId}/{kind}/{period}")).AsSpan(0, 12));
}

// Closes ended weeks once a minute, so a week turns even when nobody asks.
public sealed class LeagueCloser : BackgroundService
{
    private readonly LeagueService _leagues;
    private readonly ILogger _log;
    private readonly TimeSpan _retry;

    public LeagueCloser(LeagueService leagues, ILoggerFactory logs, IConfiguration configuration)
    {
        _leagues = leagues;
        _log = logs.CreateLogger("Cryptforge.Jobs");
        _retry = BackgroundJob.RetryDelay(configuration);
    }

    // The first turn is the start's own, so ended weeks are closed before the first request is served: from .NET 10 on, all of
    // ExecuteAsync runs beside the start. A failure there is caught and logged like any other and cannot stop the start.
    public override Task StartAsync(CancellationToken cancellationToken)
    {
        _first = BackgroundJob.Turn(Name, () => _leagues.CloseDue(), _log) ? Every : _retry;
        return base.StartAsync(cancellationToken);
    }

    private const string Name = "league closer";
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(1);
    private TimeSpan _first;

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        BackgroundJob.Loop(Name, () => _leagues.CloseDue(), Every, _retry, _log, stoppingToken, _first);
}
