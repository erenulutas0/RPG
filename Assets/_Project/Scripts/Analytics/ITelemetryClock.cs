using System;

namespace Cryptforge.Analytics
{
    // Where telemetry reads time, so tests step a fake clock instead of waiting.
    public interface ITelemetryClock
    {
        // Wall-clock time for the "t" stamp; it may jump when the device clock changes.
        DateTime UtcNow { get; }

        // Monotonic seconds since the clock was created; durations and flush timing use this, never UtcNow alone. It may
        // stop while the phone sleeps, so a trip away from the app is timed on another clock (BackgroundTrip).
        double Seconds { get; }

        // Seconds on the platform's boot clock (IBootClock: Android's SystemClock.elapsedRealtime), which counts the phone's
        // sleep and never moves when the device's time is set, read only to time a trip away from the app (BackgroundTrip);
        // NaN where the platform has none (the Editor, a test's clock), and a trip is then timed on UtcNow and Seconds.
        double BootSeconds { get; }
    }
}
