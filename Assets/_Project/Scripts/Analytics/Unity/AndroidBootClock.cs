using UnityEngine;

namespace Cryptforge.Analytics
{
    // Android's SystemClock.elapsedRealtime: milliseconds since the device booted, counting the phone's deep sleep, and never
    // moved when the device's time is set - what a trip away from the app is timed on (ITelemetryClock.BootSeconds,
    // BackgroundTrip), where the stopwatch stops while the phone sleeps and the wall clock jumps with the device's time.
    // The Android player only: ForPlatform gives none in the Editor and on every other platform, whose trips keep the wall
    // clock and the stopwatch. Read on the main thread at the app's leaving and return (OnApplicationPause), and as a run
    // closes while the app is away: one JNI call each. A read that fails is NaN, and that trip is timed as without it.
    public sealed class AndroidBootClock : IBootClock
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaClass _systemClock;
#endif

        private AndroidBootClock()
        {
        }

        // The platform's boot clock: this on the Android player, null anywhere else (TelemetryRuntime hands it to
        // StopwatchTelemetryClock).
        public static IBootClock ForPlatform()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return new AndroidBootClock();
#else
            return null;
#endif
        }

        public double Seconds
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    if (_systemClock == null)
                        _systemClock = new AndroidJavaClass("android.os.SystemClock");
                    return _systemClock.CallStatic<long>("elapsedRealtime") / 1000.0;
                }
                catch (AndroidJavaException)
                {
                    return double.NaN;
                }
#else
                return double.NaN;
#endif
            }
        }
    }
}
