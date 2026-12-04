using System;
using Cryptforge.Analytics;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/59 3.3: a background trip to a rewarded video is not a new session; any other trip ends the session as it
    // leaves, GameAnalytics' own rule, unless a grace is given.
    public sealed class SessionClockTests
    {
        [Test]
        public void AnOrdinaryTripEndsTheSessionAsTheAppLeaves()
        {
            var clock = new SessionClock();
            Assert.Throws<InvalidOperationException>(() => clock.Backgrounded(1), "Nothing before the first session.");
            Assert.That((clock.Ordinal, clock.HasStarted, clock.Length(5)), Is.EqualTo((0, false, 0.0)));

            clock.Start(10);
            clock.Start(99);
            Assert.That((clock.Ordinal, clock.StartedAt), Is.EqualTo((1, 10.0)), "Only the first Start counts.");

            Assert.That(clock.Backgrounded(70), Is.True, "Ended now: a backend is told at once.");
            Assert.That(clock.Backgrounded(71), Is.False, "The same trip.");
            Assert.That((clock.InBackground, clock.Length(500)), Is.EqualTo((true, 60.0)), "Up to the moment the app left.");

            SessionResume resume = clock.Foregrounded(72);
            Assert.That((resume.NewSession, resume.VideoTrip, resume.TripSeconds, resume.Ordinal, resume.EndedLength),
                Is.EqualTo((true, false, 2.0, 2, 60.0)));
            Assert.That((clock.Ordinal, clock.StartedAt, clock.InBackground, clock.Length(80)), Is.EqualTo((2, 72.0, false, 8.0)));

            SessionResume none = clock.Foregrounded(90);
            Assert.That((none.NewSession, none.TripSeconds, none.Ordinal), Is.EqualTo((false, 0.0, 2)), "A return without a trip.");
        }

        [Test]
        public void ABackgroundTripToAVideoIsNotANewSession()
        {
            var clock = new SessionClock();
            clock.Start(0);
            clock.VideoOpened();
            Assert.That(clock.VideoOpen, Is.True);
            Assert.That(clock.Backgrounded(100), Is.False, "A video trip does not end the session as it leaves.");
            SessionResume resume = clock.Foregrounded(135);
            clock.VideoClosed();
            Assert.That((resume.NewSession, resume.VideoTrip, resume.TripSeconds, resume.Ordinal), Is.EqualTo((false, true, 35.0, 1)));
            Assert.That((clock.Ordinal, clock.Length(140)), Is.EqualTo((1, 140.0)), "The video's time is the session's.");

            // The next ordinary trip is ordinary again.
            Assert.That(clock.Backgrounded(150), Is.True);
            Assert.That(clock.Foregrounded(151).NewSession, Is.True);
            Assert.That(clock.Ordinal, Is.EqualTo(2));
        }

        [Test]
        public void AVideoTripPastItsAllowanceEndsTheSessionAsOfLeaving()
        {
            var clock = new SessionClock(0, 300);
            clock.Start(0);
            clock.VideoOpened();
            Assert.That(clock.Backgrounded(50), Is.False);
            SessionResume atLimit = clock.Foregrounded(350);
            Assert.That((atLimit.NewSession, atLimit.TripSeconds), Is.EqualTo((false, 300.0)), "Exactly the allowance still holds.");

            Assert.That(clock.Backgrounded(400), Is.False, "The video is still open: its close has not arrived.");
            SessionResume past = clock.Foregrounded(1400);
            Assert.That((past.NewSession, past.VideoTrip, past.Ordinal, past.EndedLength), Is.EqualTo((true, true, 2, 400.0)));
            Assert.That(clock.StartedAt, Is.EqualTo(1400.0));

            // A video opened after the app left does not change the trip it is on.
            clock.VideoClosed();
            clock.Backgrounded(1500);
            clock.VideoOpened();
            Assert.That(clock.Foregrounded(1501).NewSession, Is.True);
        }

        [Test]
        public void AGraceKeepsShortOrdinaryTripsInTheSession()
        {
            var clock = new SessionClock(30, 300);
            clock.Start(0);
            Assert.That(clock.Backgrounded(10), Is.False, "With a grace the end is decided on return.");
            Assert.That(clock.Foregrounded(40).NewSession, Is.False, "30 s away is within the grace.");
            clock.Backgrounded(50);
            SessionResume past = clock.Foregrounded(81);
            Assert.That((past.NewSession, past.Ordinal, past.EndedLength), Is.EqualTo((true, 2, 50.0)));

            Assert.Throws<ArgumentOutOfRangeException>(() => new SessionClock(-1, 300));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SessionClock(0, double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SessionClock(double.PositiveInfinity, 300));
            Assert.That((SessionClock.DefaultGraceSeconds, SessionClock.DefaultVideoTripSeconds), Is.EqualTo((0.0, 300.0)));
            Assert.That(SessionClock.DefaultExternalTripSeconds, Is.EqualTo(300.0), "Every screen the game opens has the video's allowance.");
        }

        // The review of 2026-12-04: the store's purchase sheet sends the game to the background as a video does, so any
        // screen the game opens over itself (ExternalOpened) keeps the session for the allowance, not the video alone.
        [Test]
        public void ATripToAnyScreenTheGameOpensKeepsTheSession()
        {
            var clock = new SessionClock();
            clock.Start(0);
            clock.ExternalOpened();
            Assert.That((clock.ExternalOpen, clock.VideoOpen), Is.EqualTo((true, false)));
            Assert.That(clock.Backgrounded(10), Is.False, "The purchase sheet is the game's own screen.");
            SessionResume back = clock.Foregrounded(70);
            clock.ExternalClosed();
            Assert.That((back.NewSession, back.ExternalTrip, back.VideoTrip, back.TripSeconds, back.Ordinal),
                Is.EqualTo((false, true, false, 60.0, 1)));
            Assert.That(clock.ExternalOpen, Is.False);

            // A video is one of them: open with another, the screen counts until both close.
            clock.VideoOpened();
            clock.VideoOpened();
            clock.ExternalOpened();
            clock.VideoClosed();
            Assert.That((clock.VideoOpen, clock.ExternalOpen), Is.EqualTo((false, true)), "The second VideoOpened was the same video.");
            clock.ExternalClosed();
            clock.ExternalClosed();
            Assert.That(clock.ExternalOpen, Is.False, "A close never goes below none.");
            Assert.That(clock.Backgrounded(100), Is.True, "An ordinary trip again.");
            Assert.That(clock.Foregrounded(101).ExternalTrip, Is.False);

            // Past the allowance the session ends after all, as of leaving.
            clock.ExternalOpened();
            clock.Backgrounded(200);
            SessionResume past = clock.Foregrounded(200 + SessionClock.DefaultExternalTripSeconds + 1);
            Assert.That((past.NewSession, past.ExternalTrip, past.EndedLength), Is.EqualTo((true, true, 99.0)));
        }

        // The review of 2026-12-04: the monotonic clock (a Stopwatch: CLOCK_MONOTONIC on Android) stops while the phone
        // sleeps, so a trip given both clocks is timed on the wall clock - never below the monotonic one, never below zero.
        [Test]
        public void ATripIsTimedOnTheWallClockSoThePhonesSleepCounts()
        {
            var noon = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
            var clock = new SessionClock();
            clock.Start(0);
            clock.VideoOpened();
            Assert.That(clock.Backgrounded(100, noon), Is.False);
            // Five seconds on the stopwatch, ten minutes on the wall: the phone slept through the video.
            SessionResume slept = clock.Foregrounded(105, noon.AddMinutes(10));
            Assert.That((slept.NewSession, slept.TripSeconds, slept.Ordinal, slept.EndedLength), Is.EqualTo((true, 600.0, 2, 100.0)),
                "Past the 300 s allowance, which the stopwatch alone never saw.");
            clock.VideoClosed();

            // A kept trip counts in the session in full, its sleep included.
            clock.VideoOpened();
            clock.Backgrounded(110, noon.AddMinutes(11));
            SessionResume kept = clock.Foregrounded(111, noon.AddMinutes(13));
            clock.VideoClosed();
            Assert.That((kept.NewSession, kept.TripSeconds), Is.EqualTo((false, 120.0)));
            Assert.That(clock.Length(121), Is.EqualTo(16.0 + 119.0), "From 105: 16 s on the stopwatch and the 119 s it slept.");

            // The wall clock set back an hour during a trip: the stopwatch's 30 s stand.
            clock.Backgrounded(200, noon.AddMinutes(20));
            SessionResume setBack = clock.Foregrounded(230, noon.AddMinutes(20).AddHours(-1));
            Assert.That((setBack.NewSession, setBack.TripSeconds, setBack.EndedLength), Is.EqualTo((true, 30.0, 95.0 + 119.0)));

            // Without the wall clock (a caller that gives none) the stopwatch times it, as before.
            clock.Backgrounded(300);
            Assert.That(clock.Foregrounded(312, noon.AddDays(1)).TripSeconds, Is.EqualTo(12.0), "Both ends need the wall clock.");

            Assert.That(BackgroundTrip.Seconds(10, noon, 15, noon.AddSeconds(90)), Is.EqualTo(90.0));
            Assert.That(BackgroundTrip.Seconds(10, noon, 15, noon.AddSeconds(-90)), Is.EqualTo(5.0));
            Assert.That(BackgroundTrip.Seconds(10, noon, 5, noon.AddSeconds(-1)), Is.EqualTo(0.0), "Never below zero.");
            Assert.That(BackgroundTrip.Seconds(double.NaN, noon, 5, noon), Is.EqualTo(0.0));
            Assert.That(BackgroundTrip.Seconds(0, noon.ToLocalTime(), 0, noon.AddSeconds(7)), Is.EqualTo(7.0), "A local time is converted.");
        }

        // The follow-up to the review of 2026-12-04: the wall clock jumps when the device's time is set, so a clock set
        // forward an hour during a short trip read as an hour away - a new session, an hour of background_sec. On the Android
        // player the caller gives the boot clock too (ITelemetryClock.BootSeconds: SystemClock.elapsedRealtime, which counts
        // the sleep and never moves with the device's time), and where both ends read it the trip is its own, never below the
        // stopwatch's. The Editor's and the tests' clocks read none (NaN) and keep the wall clock's answer, as does a trip
        // one end of which did not read it.
        [Test]
        public void ATripIsTimedOnTheBootClockWhereBothEndsReadIt()
        {
            var noon = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
            var clock = new SessionClock();
            clock.Start(0);
            clock.ExternalOpened();
            // Five seconds on the purchase sheet, the device's clock set forward an hour meanwhile: five seconds away, kept.
            Assert.That(clock.Backgrounded(100, noon, 5000), Is.False);
            SessionResume forward = clock.Foregrounded(104, noon.AddHours(1).AddSeconds(5), 5005);
            Assert.That((forward.NewSession, forward.TripSeconds), Is.EqualTo((false, 5.0)), "Not the hour the wall clock moved.");
            // Ten minutes asleep on it, three seconds on the stopwatch: past the allowance.
            clock.Backgrounded(110, noon.AddHours(1).AddSeconds(10), 5011);
            SessionResume slept = clock.Foregrounded(113, noon.AddHours(1).AddSeconds(610), 5611);
            Assert.That((slept.NewSession, slept.TripSeconds, slept.EndedLength), Is.EqualTo((true, 600.0, 111.0)),
                "Its length: to the leaving at 110, and the second the kept trip spent asleep.");
            clock.ExternalClosed();

            // One end without the boot clock: the wall clock's, as before - the hour forward counts.
            Assert.That(clock.Backgrounded(200, noon.AddHours(2), 6000), Is.True);
            Assert.That(clock.Foregrounded(202, noon.AddHours(3)).TripSeconds, Is.EqualTo(3600.0));

            Assert.That(BackgroundTrip.Seconds(10, noon, 5000, 15, noon.AddHours(1), 5006), Is.EqualTo(6.0));
            Assert.That(BackgroundTrip.Seconds(10, noon, 5000, 15, noon.AddHours(1), 5002), Is.EqualTo(5.0), "Never below the stopwatch's.");
            Assert.That(BackgroundTrip.Seconds(10, noon, 5000, 5, noon, 4990), Is.EqualTo(0.0), "Never below zero.");
            Assert.That(BackgroundTrip.Seconds(double.NaN, noon, 5000, 5, noon, 5007), Is.EqualTo(7.0), "A stopwatch that never read.");
            Assert.That(BackgroundTrip.Seconds(10, noon, 5000, 15, noon.AddHours(1), double.NaN), Is.EqualTo(3600.0), "No boot clock at one end.");
            Assert.That(BackgroundTrip.Seconds(10, noon, double.NaN, 15, noon.AddSeconds(90), double.NaN), Is.EqualTo(90.0));

            // The real clock reads the boot clock it is handed (the Android player's: AndroidBootClock); without one, NaN.
            Assert.That(new StopwatchTelemetryClock(new FixedBootClock(4321.5)).BootSeconds, Is.EqualTo(4321.5));
            Assert.That(double.IsNaN(new StopwatchTelemetryClock().BootSeconds), Is.True);
        }

        private sealed class FixedBootClock : IBootClock
        {
            public FixedBootClock(double seconds) => Seconds = seconds;

            public double Seconds { get; }
        }
    }
}
