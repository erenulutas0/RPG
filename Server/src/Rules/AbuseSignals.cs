namespace Cryptforge.Server.Rules;

// Signals of collusion and win-trading (docs/73 task 12): a report for a person to read, never an automatic ban. Over a
// window of player-versus-player fights it flags
//   - "repeat pair": the same two players met at least RepeatPair times (offers already keep a foe to once a day, so
//     this needs the pair to seek each other out day after day);
//   - "one-way": one player beat the other at least OneWay times and never lost to it (a feeder account);
//   - "feeder": a defender lost at least FeederLosses fights and every one of them to the same one or two attackers.
public static class AbuseSignals
{
    public const int RepeatPair = 6;
    public const int OneWay = 5;
    public const int FeederLosses = 8;

    public sealed record Fight(string AttackerId, string DefenderId, int Winner, DateTimeOffset FoughtAt);

    public sealed record Signal(string Kind, string PlayerA, string PlayerB, int Count, string Detail);

    public static IReadOnlyList<Signal> Report(IEnumerable<Fight> fights)
    {
        ArgumentNullException.ThrowIfNull(fights);
        List<Fight> all = fights.Where(f => f.AttackerId != f.DefenderId).ToList();
        var signals = new List<Signal>();

        // Pairs, unordered.
        foreach (var pair in all.GroupBy(f => Pair(f.AttackerId, f.DefenderId)))
        {
            (string a, string b) = pair.Key;
            int meetings = pair.Count();
            int aWins = pair.Count(f => Winner(f) == a);
            int bWins = pair.Count(f => Winner(f) == b);
            if (meetings >= RepeatPair)
                signals.Add(new Signal("repeat_pair", a, b, meetings, $"{aWins}-{bWins} over {meetings} meetings"));
            if (aWins >= OneWay && bWins == 0)
                signals.Add(new Signal("one_way", a, b, aWins, $"{a} won {aWins}, never lost"));
            if (bWins >= OneWay && aWins == 0)
                signals.Add(new Signal("one_way", b, a, bWins, $"{b} won {bWins}, never lost"));
        }

        // Defenders whose losses all went to one or two attackers.
        foreach (var defender in all.Where(f => f.Winner == 0).GroupBy(f => f.DefenderId))
        {
            int losses = defender.Count();
            string[] takers = defender.Select(f => f.AttackerId).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (losses >= FeederLosses && takers.Length <= 2)
                signals.Add(new Signal("feeder", defender.Key, string.Join(",", takers), losses, $"{losses} defences lost to {takers.Length} attacker(s)"));
        }
        return signals.OrderBy(s => s.Kind, StringComparer.Ordinal).ThenByDescending(s => s.Count)
            .ThenBy(s => s.PlayerA, StringComparer.Ordinal).ToList();
    }

    private static (string, string) Pair(string x, string y) => string.CompareOrdinal(x, y) < 0 ? (x, y) : (y, x);

    private static string? Winner(Fight f) => f.Winner switch { 0 => f.AttackerId, 1 => f.DefenderId, _ => null };
}
