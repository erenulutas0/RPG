using System;
using System.Diagnostics;

namespace Cryptforge.Analytics
{
    // The real clock: the system UTC time for stamps and a stopwatch for durations, which never runs backwards when the
    // user changes the device time. The stopwatch keeps counting while the app is in the background with the phone awake,
    // but on Android it reads CLOCK_MONOTONIC, which stops while the phone sleeps: a trip away from the app is therefore
    // timed on both (BackgroundTrip), and only time away is.
    public sealed class StopwatchTelemetryClock : ITelemetryClock
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

        public DateTime UtcNow => DateTime.UtcNow;
        public double Seconds => _stopwatch.ElapsedTicks / (double)Stopwatch.Frequency;
    }
}
