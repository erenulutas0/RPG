using System.Globalization;

namespace Cryptforge.Server.Rules;

// Who a player is offered (docs/73 task 09): three opponents near the player's hidden rating, drawn at random from the
// nearest few so the same foes do not come back every time, never the player itself, never a foe already offered to it
// today. When there are not enough real players near, generated rivals fill the offer, marked as such.
public static class Matchmaking
{
    public const int OfferSize = 3;
    // The offer is drawn from this many of the nearest eligible players.
    public const int Pool = 12;

    public sealed record Candidate(string PlayerId, double Rating);

    // nearby: real players near the rating (the store's window; any order). excluded: ids not to offer (the player,
    // today's offered foes). nextBelow(n): a random integer in [0, n). Returns the offer: player ids, then rival ids
    // ("rival-<index>") when real players run short.
    public static IReadOnlyList<string> Offer(double rating, IReadOnlyList<Candidate> nearby, IReadOnlySet<string> excluded,
        Func<int, int> nextBelow, int rivalCount)
    {
        ArgumentNullException.ThrowIfNull(nearby);
        ArgumentNullException.ThrowIfNull(excluded);
        ArgumentNullException.ThrowIfNull(nextBelow);
        List<Candidate> pool = nearby
            .Where(c => !excluded.Contains(c.PlayerId))
            .DistinctBy(c => c.PlayerId)
            .OrderBy(c => Math.Abs(c.Rating - rating))
            .ThenBy(c => c.PlayerId, StringComparer.Ordinal)
            .Take(Pool)
            .ToList();
        var offer = new List<string>(OfferSize);
        while (offer.Count < OfferSize && pool.Count > 0)
        {
            int pick = nextBelow(pool.Count);
            offer.Add(pool[pick].PlayerId);
            pool.RemoveAt(pick);
        }
        for (int tries = 0; offer.Count < OfferSize && tries < 1000; tries++)
        {
            string rival = Rival(nextBelow(rivalCount));
            if (!offer.Contains(rival) && !excluded.Contains(rival))
                offer.Add(rival);
        }
        return offer;
    }

    public static string Rival(int index) => "rival-" + index.ToString(CultureInfo.InvariantCulture);
}
