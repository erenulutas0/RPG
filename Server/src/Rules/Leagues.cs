using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Cryptforge.Server.Rules;

// Weekly leagues and four-week seasons (docs/73 task 10, docs/55 section 3.5). Pure rules: the calendar, a group's
// standings with rivals filling it, who goes up and down, the season's soft reset and the rewards. The host stores
// them and closes each week that has ended, in order, whenever it next runs - so a week turns even if the server was off.
public static class Leagues
{
    // League tiers 0 (the lowest) to 4; the phone shows "league_<n>".
    public const int Count = 5;
    public const int GroupSize = 50;
    // A group with fewer real players is filled to this many entries with generated rivals.
    public const int FillTo = 20;
    public const int WeeksPerSeason = 4;
    // The share of a group's entries that goes up (and down): a fifth, at least one.
    public const int MovePercent = 20;

    // Points: an attack won 2, drawn 1, lost 0; a defence won 1.
    public const int AttackWin = 2;
    public const int AttackDraw = 1;
    public const int DefenceWin = 1;
    // A win against a generated rival pays 1, a draw nothing (docs/73 section 5, T34): rivals are offered to fill, not
    // to farm.
    public const int RivalWin = 1;
    public const int RivalDraw = 0;
    // A rival's own target for the week, from the group's seed (T35).
    public const int RivalTargetMin = 4;
    public const int RivalTargetMax = 40;
    // Going up needs at least this many points (T35: one win no longer wins a thin group).
    public const int MinPointsToRise = 10;

    // The first season's first Monday, 00:00 UTC. Season 1 is its four weeks; season n the n-th four.
    public static readonly DateTimeOffset Epoch = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);

    public static string LeagueId(int league) => "league_" + league.ToString(CultureInfo.InvariantCulture);

    // The Monday 00:00 UTC that starts the week of `at`.
    public static DateTimeOffset WeekStart(DateTimeOffset at)
    {
        DateTime day = at.UtcDateTime.Date;
        int sinceMonday = ((int)day.DayOfWeek + 6) % 7;
        return new DateTimeOffset(day.AddDays(-sinceMonday), TimeSpan.Zero);
    }

    // Weeks are numbered from the epoch's (0). A week before the epoch counts as the first week of season 1.
    public static int WeekNumber(DateTimeOffset weekStart) => (int)Math.Floor((weekStart - Epoch).TotalDays / 7);

    public static int SeasonOf(DateTimeOffset weekStart) => Math.Max(0, WeekNumber(weekStart)) / WeeksPerSeason + 1;

    // 1 to 4: which week of its season.
    public static int WeekOfSeason(DateTimeOffset weekStart) => Math.Max(0, WeekNumber(weekStart)) % WeeksPerSeason + 1;

    public static bool EndsSeason(DateTimeOffset weekStart) => WeekOfSeason(weekStart) == WeeksPerSeason;

    // How much of the week starting at weekStart has passed at `at`, per mille (0-1000).
    public static int WeekShare(DateTimeOffset weekStart, DateTimeOffset at) =>
        (int)Math.Max(0, Math.Min(1000, (at - weekStart).Ticks * 1000 / TimeSpan.FromDays(7).Ticks));

    public static string WeekKey(DateTimeOffset weekStart) => weekStart.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // One entry of a group's table: a real player or a generated rival.
    public sealed record Entry(string Id, bool IsRival, int Points, int Wins, int Losses);

    // The group's table: its real players and, below FillTo, rivals from the group's own seed (the same group always shows
    // the same rivals). Each rival has its own target for the week, RivalTargetMin-RivalTargetMax, and shows the share of
    // it that has passed of the week (weekShare, per mille: 0 on Monday 00:00, 1000 at the close) - so its points only
    // ever rise, a full table stands from Monday, and the best player's score does not move them (docs/73 section 5,
    // T35). Ordered by points, then wins, then fewer losses, then id.
    public static IReadOnlyList<Entry> Standings(string groupId, IReadOnlyList<Entry> players, int weekShare)
    {
        var entries = new List<Entry>(players);
        int rivals = Math.Max(0, FillTo - players.Count);
        int share = Math.Max(0, Math.Min(1000, weekShare));
        for (int i = 0; i < rivals; i++)
        {
            int target = RivalTargetMin + (int)(Hash(groupId, i) % (ulong)(RivalTargetMax - RivalTargetMin + 1));
            int points = target * share / 1000;
            entries.Add(new Entry(Matchmaking.Rival((int)(Hash(groupId, 1000 + i) % 1000)) + "#" + i.ToString(CultureInfo.InvariantCulture),
                true, points, points / AttackWin, 0));
        }
        return entries
            .OrderByDescending(e => e.Points)
            .ThenByDescending(e => e.Wins)
            .ThenBy(e => e.Losses)
            .ThenBy(e => e.Id, StringComparer.Ordinal)
            .ToList();
    }

    public static int MoveCount(int entries) => Math.Max(1, entries * MovePercent / 100);

    // The real players' leagues next week, by their place in the closed week's table: the top fifth up (not past the
    // top league), the bottom fifth down (not below the lowest), the rest stay. A player under MinPointsToRise never goes
    // up.
    public static IReadOnlyDictionary<string, int> NextLeagues(IReadOnlyList<Entry> table, int league)
    {
        int moves = MoveCount(table.Count);
        var next = new Dictionary<string, int>();
        for (int rank = 0; rank < table.Count; rank++)
        {
            Entry e = table[rank];
            if (e.IsRival)
                continue;
            int to = league;
            if (rank < moves && e.Points >= MinPointsToRise)
                to = Math.Min(Count - 1, league + 1);
            else if (rank >= table.Count - moves)
                to = Math.Max(0, league - 1);
            next[e.Id] = to;
        }
        return next;
    }

    // The soft reset between seasons: one league down.
    public static int AfterSeason(int league) => Math.Max(0, league - 1);

    // A reward item: a stable id the phone translates and grants, and a count.
    public sealed record Item(string Id, int Count);

    public const string ForgeSeal = "forge_seal";
    public const string EfsunScroll = "efsun_scroll";

    // The week's reward by league and place (rank 0 is first): boosters only, bounded by docs/55 section 3.5 - the top
    // league's best three get 2 Forge Seals and 3 Efsun Scrolls, nothing more; no gold, no items, no materials.
    public static IReadOnlyList<Item> WeekReward(int league, int rank, int points)
    {
        if (points <= 0)
            return Array.Empty<Item>();
        int band = rank < 3 ? 0 : rank < 10 ? 1 : 2;
        int seals = Math.Max(0, (league + 1) / 2 - band);
        int scrolls = Math.Max(0, Math.Min(3, league + 1) - band);
        var items = new List<Item>(2);
        if (seals > 0)
            items.Add(new Item(ForgeSeal, Math.Min(2, seals)));
        if (scrolls > 0)
            items.Add(new Item(EfsunScroll, Math.Min(3, scrolls)));
        return items;
    }

    // The season's reward: a cosmetic frame for the league the player ended the season in.
    public static IReadOnlyList<Item> SeasonReward(int season, int league) =>
        new[] { new Item("frame_s" + season.ToString(CultureInfo.InvariantCulture) + "_" + LeagueId(league), 1) };

    public static string Items(IEnumerable<Item> items) =>
        string.Join(",", items.Select(i => i.Id + ":" + i.Count.ToString(CultureInfo.InvariantCulture)));

    public static IReadOnlyList<Item> ParseItems(string text) =>
        text.Length == 0
            ? Array.Empty<Item>()
            : text.Split(',').Select(part =>
            {
                string[] kv = part.Split(':');
                return new Item(kv[0], int.Parse(kv[1], NumberStyles.None, CultureInfo.InvariantCulture));
            }).ToArray();

    private static ulong Hash(string groupId, int i) =>
        BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(groupId + "/" + i.ToString(CultureInfo.InvariantCulture))), 0);
}
