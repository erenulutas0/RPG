namespace Cryptforge.Analytics
{
    // The platform's clock that counts on while the phone sleeps and is never moved when the device's time is set: seconds
    // since the device booted, its sleep included - Android's SystemClock.elapsedRealtime (AndroidBootClock, the Android
    // player only). StopwatchTelemetryClock reads it for ITelemetryClock.BootSeconds, which times a trip away from the app
    // (BackgroundTrip); a test hands over its own.
    public interface IBootClock
    {
        // NaN when it cannot be read now.
        double Seconds { get; }
    }
}
