using System;

namespace Cryptforge.Analytics
{
    // How long the app was away from the foreground. The telemetry clock's Seconds is a Stopwatch, which on Android reads
    // CLOCK_MONOTONIC: it counts on while the app sits in the background with the phone awake, but stops while the phone
    // sleeps (the screen off and the CPU suspended), so a trip timed on it alone leaves the sleep out - a phone put down
    // for an hour reads a few seconds away. The wall clock (UTC) counts through sleep but jumps when the device's time is
    // set. A trip is therefore the wall clock's difference, never less than the monotonic clock's (a clock set back during
    // the trip) and never below zero. Only time away is measured so: the run's active, choice and pause seconds stay on
    // the frames' deltas, and a session's seconds ("st") and the log's flush timing stay on the monotonic clock.
    public static class BackgroundTrip
    {
        // The seconds between leaving (left: the monotonic seconds and the UTC time then) and coming back.
        public static double Seconds(double leftSeconds, DateTime leftUtc, double backSeconds, DateTime backUtc)
        {
            double monotonic = backSeconds - leftSeconds;
            double wall = (ToUtc(backUtc) - ToUtc(leftUtc)).TotalSeconds;
            double trip = Math.Max(monotonic, wall);
            // NaN (a clock that never read) or a trip below zero (both clocks set back) is no time away.
            return trip > 0 ? trip : 0;
        }

        // A trip measured on a clock: from the moment it left (its Seconds and UtcNow then) to the clock's now.
        public static double Seconds(double leftSeconds, DateTime leftUtc, ITelemetryClock clock)
        {
            if (clock == null)
                throw new ArgumentNullException(nameof(clock));
            return Seconds(leftSeconds, leftUtc, clock.Seconds, clock.UtcNow);
        }

        // A local time is converted; an unspecified one is taken as UTC (TelemetryJson.Timestamp's rule).
        private static DateTime ToUtc(DateTime time) => time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : time;
    }
}
