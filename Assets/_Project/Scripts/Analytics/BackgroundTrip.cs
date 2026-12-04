using System;

namespace Cryptforge.Analytics
{
    // How long the app was away from the foreground. The telemetry clock's Seconds is a Stopwatch, which on Android reads
    // CLOCK_MONOTONIC: it counts on while the app sits in the background with the phone awake, but stops while the phone
    // sleeps (the screen off and the CPU suspended), so a trip timed on it alone leaves the sleep out - a phone put down
    // for an hour reads a few seconds away. On the Android player a trip is timed on SystemClock.elapsedRealtime
    // (ITelemetryClock.BootSeconds), which counts the sleep and never moves when the device's time is set: where both ends
    // read it, the trip is its difference, never less than the monotonic clock's and never below zero. Without it (the
    // Editor, a test's clock, a read that failed) the trip is the wall clock's (UTC) difference, which counts the sleep too
    // but jumps when the device's time is set - forward, it reads as a long trip; never less than the monotonic clock's (a
    // clock set back during the trip) and never below zero. Only time away is measured so: the run's active, choice and
    // pause seconds stay on the frames' deltas, and a session's seconds ("st") and the log's flush timing stay on the
    // monotonic clock.
    public static class BackgroundTrip
    {
        // The seconds between leaving (left: the monotonic seconds and the UTC time then) and coming back, on the wall clock.
        public static double Seconds(double leftSeconds, DateTime leftUtc, double backSeconds, DateTime backUtc)
        {
            double monotonic = backSeconds - leftSeconds;
            double wall = (ToUtc(backUtc) - ToUtc(leftUtc)).TotalSeconds;
            double trip = Math.Max(monotonic, wall);
            // NaN (a clock that never read) or a trip below zero (both clocks set back) is no time away.
            return trip > 0 ? trip : 0;
        }

        // The same trip with the boot clock read at each end (leftBoot, backBoot: ITelemetryClock.BootSeconds, NaN where it
        // was not): on the boot clock where both ends read it, else on the wall clock as above.
        public static double Seconds(double leftSeconds, DateTime leftUtc, double leftBoot, double backSeconds, DateTime backUtc,
            double backBoot)
        {
            return TryBootClock(leftSeconds, leftBoot, backSeconds, backBoot, out double trip)
                ? trip
                : Seconds(leftSeconds, leftUtc, backSeconds, backUtc);
        }

        // A trip measured on a clock: from the moment it left (its Seconds, UtcNow and BootSeconds then) to the clock's now.
        public static double Seconds(double leftSeconds, DateTime leftUtc, double leftBoot, ITelemetryClock clock)
        {
            if (clock == null)
                throw new ArgumentNullException(nameof(clock));
            return Seconds(leftSeconds, leftUtc, leftBoot, clock.Seconds, clock.UtcNow, clock.BootSeconds);
        }

        // The trip on the boot clock: its difference, never less than the monotonic clock's (the two are read a moment apart)
        // and never below zero. False, and the trip is the caller's to time, unless both ends read it.
        public static bool TryBootClock(double leftSeconds, double leftBoot, double backSeconds, double backBoot, out double trip)
        {
            double boot = backBoot - leftBoot;
            if (double.IsNaN(boot) || double.IsInfinity(boot))
            {
                trip = 0;
                return false;
            }
            double monotonic = backSeconds - leftSeconds;
            // A monotonic clock that never read (NaN) leaves the boot clock's alone.
            double longer = monotonic > boot ? monotonic : boot;
            trip = longer > 0 ? longer : 0;
            return true;
        }

        // A local time is converted; an unspecified one is taken as UTC (TelemetryJson.Timestamp's rule).
        private static DateTime ToUtc(DateTime time) => time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : time;
    }
}
