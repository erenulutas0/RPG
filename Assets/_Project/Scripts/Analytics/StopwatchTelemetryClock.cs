using System;
using System.Diagnostics;

namespace Cryptforge.Analytics
{
    // The real clock: the system UTC time for stamps and a stopwatch for durations, which never runs backwards when the
    // user changes the device time. The stopwatch keeps counting while the app is in the background with the phone awake,
    // but on Android it reads CLOCK_MONOTONIC, which stops while the phone sleeps: a trip away from the app is therefore
    // timed on the platform's boot clock where it has one (BootSeconds: Android's elapsedRealtime), else on the wall clock
    // and the stopwatch (BackgroundTrip), and only time away is.
    public sealed class StopwatchTelemetryClock : ITelemetryClock
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
        private readonly IBootClock _boot;

        // boot: the platform's boot clock (AndroidBootClock.ForPlatform(): the Android player's), null where it has none.
        public StopwatchTelemetryClock(IBootClock boot = null)
        {
            _boot = boot;
        }

        public DateTime UtcNow => DateTime.UtcNow;
        public double Seconds => _stopwatch.ElapsedTicks / (double)Stopwatch.Frequency;
        public double BootSeconds => _boot != null ? _boot.Seconds : double.NaN;
    }
}
