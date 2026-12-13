using System.Globalization;

namespace Cryptforge.Server.Rules;

// Ranked tickets (docs/73 task 07, docs/55 section 3.5): five fights a day, the day turning at 00:00 UTC.
public static class Tickets
{
    public const int PerDay = 5;

    // The UTC day a moment belongs to, as "yyyy-MM-dd" (how the store keys a day's count).
    public static string Day(DateTimeOffset at) =>
        at.UtcDateTime.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // When the day of `at` ends: the next 00:00 UTC.
    public static DateTimeOffset ResetsAt(DateTimeOffset at) =>
        new DateTimeOffset(at.UtcDateTime.Date, TimeSpan.Zero).AddDays(1);

    public static int Left(int used) => Math.Max(0, PerDay - used);
}
