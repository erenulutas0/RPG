namespace Cryptforge.Analytics
{
    // Android's SystemClock.elapsedRealtime (milliseconds since the device booted, counting the phone's deep sleep, never
    // moved when the device's time is set) would time a trip away from the app (ITelemetryClock.BootSeconds, BackgroundTrip)
    // better than the stopwatch, which stops while the phone sleeps, and the wall clock, which jumps with the device's time.
    // Reading it needs AndroidJavaClass, which lives in the built-in "Android JNI" module, and that module is not enabled in
    // this project (Packages/manifest.json is the owner's to change): the 2026-12-04 build failed on it. Until it is
    // enabled, ForPlatform gives no boot clock on any platform, and every trip is timed as before by the wall clock and the
    // stopwatch (BackgroundTrip's larger of the two) - so a device clock set forward while the app is away still reads as a
    // long trip. To turn it on: enable the module, then read
    // `new AndroidJavaClass("android.os.SystemClock").CallStatic<long>("elapsedRealtime") / 1000.0` here under
    // UNITY_ANDROID && !UNITY_EDITOR, NaN on an AndroidJavaException.
    public sealed class AndroidBootClock : IBootClock
    {
        private AndroidBootClock()
        {
        }

        // The platform's boot clock: none until the Android JNI module is enabled (TelemetryRuntime hands null to
        // StopwatchTelemetryClock, which then times trips as it always did).
        public static IBootClock ForPlatform() => null;

        public double Seconds => double.NaN;
    }
}
