using System;

namespace Cryptforge.Analytics
{
    // What returning to the foreground did to the play session.
    public readonly struct SessionResume
    {
        // A new session began at the return: the trip outlasted its allowance.
        public bool NewSession { get; }
        // The trip began with a screen the game opened on screen: a rewarded video, the store's purchase (ExternalOpened).
        public bool ExternalTrip { get; }
        // The trip began with a video on screen.
        public bool VideoTrip { get; }
        // How long the app was away, in seconds: the boot clock's when the caller gave it at both ends, else the wall
        // clock's when it gave that (BackgroundTrip), else the monotonic clock's.
        public double TripSeconds { get; }
        // The session running now, counting from 1.
        public int Ordinal { get; }
        // When NewSession: the ended session's length, from its start to the moment the app left; 0 otherwise.
        public double EndedLength { get; }

        public SessionResume(bool newSession, bool externalTrip, bool videoTrip, double tripSeconds, int ordinal,
            double endedLength)
        {
            NewSession = newSession;
            ExternalTrip = externalTrip;
            VideoTrip = videoTrip;
            TripSeconds = tripSeconds;
            Ordinal = ordinal;
            EndedLength = endedLength;
        }
    }

    // The analytics' play sessions within one launch (docs/59 3.3: "background trips to a video must not count as a new
    // session"). GameAnalytics' default ends a session whenever the app goes to the background and starts one when it
    // returns; a rewarded video's full-screen activity sends the game to the background, and so does the store's purchase
    // sheet, so by that rule every video and every purchase would split a session in two. This clock keeps that rule for
    // an ordinary trip (graceSeconds 0: the session ends as the app leaves) and exempts a trip that began with a screen the
    // game opened (ExternalOpened: the video, the purchase) for up to externalTripSeconds; a longer one (the player left
    // the phone there) ends the session after all, as of the moment the app left. Pure: the caller passes monotonic
    // seconds (ITelemetryClock.Seconds) and, to time a trip through the phone's sleep, the boot clock's seconds and the
    // wall clock's UTC beside them (ITelemetryClock.BootSeconds, UtcNow: BackgroundTrip), and drives a backend's manual
    // sessions from the answers - Backgrounded true: end the session now; Foregrounded with NewSession: start one.
    // TelemetrySession's id stays the launch's.
    public sealed class SessionClock
    {
        // GameAnalytics' own rule: an ordinary trip ends the session at once.
        public const double DefaultGraceSeconds = 0;
        // A rewarded video runs 15-60 s with its end card, a purchase sheet about as long; five minutes is room for a slow
        // network, a payment's confirmation and a closing tap.
        public const double DefaultExternalTripSeconds = 300;
        // The same allowance, under the name it had while a video was the only screen the game opened.
        public const double DefaultVideoTripSeconds = DefaultExternalTripSeconds;

        private readonly double _graceSeconds;
        private readonly double _externalTripSeconds;
        private double _leftAt;
        private DateTime? _leftAtUtc;
        private double _leftAtBoot = double.NaN;
        private bool _endedAtLeaving;
        private bool _tripIsExternal;
        private bool _tripIsVideo;
        private int _externalOpen;
        // The time trips that kept this session spent with the phone asleep, which the monotonic seconds do not count:
        // the session's length adds it, so a kept trip counts in full.
        private double _slept;

        public SessionClock(double graceSeconds = DefaultGraceSeconds, double externalTripSeconds = DefaultExternalTripSeconds)
        {
            if (!(graceSeconds >= 0) || double.IsInfinity(graceSeconds))
                throw new ArgumentOutOfRangeException(nameof(graceSeconds));
            if (!(externalTripSeconds >= 0) || double.IsInfinity(externalTripSeconds))
                throw new ArgumentOutOfRangeException(nameof(externalTripSeconds));
            _graceSeconds = graceSeconds;
            _externalTripSeconds = externalTripSeconds;
        }

        // The current session, counting from 1; 0 before Start.
        public int Ordinal { get; private set; }
        public bool HasStarted => Ordinal > 0;
        public double StartedAt { get; private set; }
        public bool InBackground { get; private set; }
        // A rewarded video is on screen (RewardOfferCoordinator: from the show to its result).
        public bool VideoOpen { get; private set; }
        // A screen the game opened is up: the video, or the store's purchase (EntitlementService: from the purchase's
        // opening to its answer).
        public bool ExternalOpen => _externalOpen > 0;

        // The launch's first session. Later calls change nothing.
        public void Start(double now)
        {
            if (HasStarted)
                return;
            Ordinal = 1;
            StartedAt = now;
        }

        // The video is one of the screens the game opens; a second call before its close changes nothing.
        public void VideoOpened()
        {
            if (VideoOpen)
                return;
            VideoOpen = true;
            ExternalOpened();
        }

        public void VideoClosed()
        {
            if (!VideoOpen)
                return;
            VideoOpen = false;
            ExternalClosed();
        }

        // A screen the game opens over itself (the store's purchase sheet, a consent form) is up until ExternalClosed; each
        // opening is closed once. A trip that begins while one is up is that screen's, not the player's leaving.
        public void ExternalOpened()
        {
            _externalOpen++;
        }

        public void ExternalClosed()
        {
            if (_externalOpen > 0)
                _externalOpen--;
        }

        // The app left the foreground (OnApplicationPause(true)), now on the monotonic clock, utcNow on the wall clock (null:
        // none) and bootNow on the boot clock (NaN: none). True when this trip ends the session now: an ordinary trip with
        // no grace. A second call before Foregrounded is the same trip and returns false.
        public bool Backgrounded(double now, DateTime? utcNow = null, double bootNow = double.NaN)
        {
            RequireStarted();
            if (InBackground)
                return false;
            InBackground = true;
            _leftAt = now;
            _leftAtUtc = utcNow;
            _leftAtBoot = bootNow;
            _tripIsExternal = ExternalOpen;
            _tripIsVideo = VideoOpen;
            _endedAtLeaving = !_tripIsExternal && _graceSeconds <= 0;
            return _endedAtLeaving;
        }

        // The app came back (OnApplicationPause(false)). A return without a trip changes nothing. The trip is the boot
        // clock's when both ends gave it (BackgroundTrip: the phone's sleep counts, a change of the device's time does not),
        // else the wall clock's when both ends gave that (the sleep counts, and a change of the time with it), else the
        // monotonic clock's.
        public SessionResume Foregrounded(double now, DateTime? utcNow = null, double bootNow = double.NaN)
        {
            RequireStarted();
            if (!InBackground)
                return new SessionResume(false, false, false, 0, Ordinal, 0);
            InBackground = false;
            double awake = Math.Max(0, now - _leftAt);
            if (!BackgroundTrip.TryBootClock(_leftAt, _leftAtBoot, now, bootNow, out double trip))
                trip = _leftAtUtc.HasValue && utcNow.HasValue
                    ? BackgroundTrip.Seconds(_leftAt, _leftAtUtc.Value, now, utcNow.Value)
                    : awake;
            bool external = _tripIsExternal;
            bool video = _tripIsVideo;
            bool ends = _endedAtLeaving || trip > (external ? _externalTripSeconds : _graceSeconds);
            _tripIsExternal = false;
            _tripIsVideo = false;
            _endedAtLeaving = false;
            _leftAtUtc = null;
            _leftAtBoot = double.NaN;
            if (!ends)
            {
                _slept += Math.Max(0, trip - awake);
                return new SessionResume(false, external, video, trip, Ordinal, 0);
            }
            double ended = Math.Max(0, _leftAt - StartedAt) + _slept;
            Ordinal++;
            StartedAt = now;
            _slept = 0;
            return new SessionResume(true, external, video, trip, Ordinal, ended);
        }

        // The current session's length so far: from its start to now, or to the moment the app left while it is away. A
        // trip to a screen the game opened that kept the session counts in it, its sleep included: the player spent it in
        // the game's own screen.
        public double Length(double now)
        {
            if (!HasStarted)
                return 0;
            return Math.Max(0, (InBackground ? _leftAt : now) - StartedAt) + _slept;
        }

        private void RequireStarted()
        {
            if (!HasStarted)
                throw new InvalidOperationException("Start the session clock first.");
        }
    }
}
