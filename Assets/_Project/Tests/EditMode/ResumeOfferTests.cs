using System;
using System.Collections.Generic;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using Box = Cryptforge.UI.ResumeOfferLayout.Box;

namespace Cryptforge.Tests
{
    // docs/75 section 15, the resume offer: which screen a start shows, what a press, a double tap and the back button do on
    // it, its words, and where its parts stand on a phone. Pure, so Tools/CombatChecks runs it too; ResumeOfferFlowTests
    // (PlayMode) play it in the scene.
    public sealed class ResumeOfferTests
    {
        // A press this long after a screen showed: past its input delay.
        private const float Later = 1f;

        private static ResumeOffer Shown(ResumeOffer offer, ref float now, ref int frame)
        {
            offer.Tick(now, ++frame);
            now += Later;
            return offer;
        }

        private static ResumeOffer Offered(out float now, out int frame)
        {
            now = 10f;
            frame = 5;
            ResumeOffer offer = ResumeOffer.For(true, CheckpointRead.Resumed, true, false);
            offer.Hold(frame);
            return Shown(offer, ref now, ref frame);
        }

        [Test]
        public void AClimbThatCanGoOnIsOffered()
        {
            ResumeOffer offer = ResumeOffer.For(true, CheckpointRead.Resumed, true, false);
            Assert.That((offer.Screen, offer.Reason, offer.IsOpen), Is.EqualTo((ResumeScreen.Offer, ResumeReason.None, true)));
        }

        [Test]
        public void WithoutACheckpointNothingShows()
        {
            foreach (bool resumable in new[] { false, true })
                Assert.That(ResumeOffer.For(true, CheckpointRead.None, resumable, false).IsOpen, Is.False);
        }

        [Test]
        public void AStartThatAsksNothingShowsNothing()
        {
            foreach (CheckpointRead read in Enum.GetValues(typeof(CheckpointRead)))
                foreach (bool resumable in new[] { false, true })
                    Assert.That(ResumeOffer.For(false, read, resumable, false).IsOpen, Is.False, read.ToString());
        }

        [TestCase(CheckpointRead.AnotherBuild, ResumeReason.AnotherBuild)]
        [TestCase(CheckpointRead.NewerFormat, ResumeReason.NewerFormat)]
        [TestCase(CheckpointRead.Damaged, ResumeReason.Damaged)]
        [TestCase(CheckpointRead.Resumed, ResumeReason.Changed)]
        public void ARefusedClimbIsToldWithItsReason(CheckpointRead read, ResumeReason reason)
        {
            ResumeOffer offer = ResumeOffer.For(true, read, false, false);
            Assert.That((offer.Screen, offer.Reason), Is.EqualTo((ResumeScreen.Notice, reason)));
            Assert.That(ResumeOfferText.Reason(reason), Is.Not.Empty);
        }

        // Its run ended (a death, the walk-out, End climb) and only the file's deletion failed: the player knows.
        [Test]
        public void AnEndedClimbsLeftoverIsNotTold()
        {
            Assert.That(ResumeOffer.For(true, CheckpointRead.Resumed, false, true).IsOpen, Is.False);
        }

        // Its restore failed and was told in this session, and only the file's deletion failed (docs/75 section 16): the fresh
        // start after the notice does not tell it again.
        [Test]
        public void ACheckpointWhoseRestoreFailedIsToldOnce()
        {
            Assert.That(ResumeOffer.For(true, CheckpointRead.Refused, false, false).IsOpen, Is.False);
        }

        [Test]
        public void ResumeGoesOnOnce()
        {
            ResumeOffer offer = Offered(out float now, out int frame);
            Assert.That(offer.Press(ResumeButton.Primary, now, frame), Is.EqualTo(ResumeStep.GoOn));
            Assert.That(offer.IsAnswered, Is.True);
            Assert.That(offer.TakesPresses(now + Later), Is.False);
            foreach (ResumeButton button in Enum.GetValues(typeof(ResumeButton)))
                Assert.That(offer.Press(button, now + Later, frame + 1), Is.EqualTo(ResumeStep.None), "Answered once.");
            Assert.That(offer.Back(frame + 1), Is.False);
        }

        [Test]
        public void EndingTheClimbTakesTwoPressesOnTwoButtons()
        {
            ResumeOffer offer = Offered(out float now, out int frame);
            Assert.That(offer.Press(ResumeButton.EndClimb, now, frame), Is.EqualTo(ResumeStep.None), "Not on the offer.");
            Assert.That(offer.Press(ResumeButton.NewRun, now, frame), Is.EqualTo(ResumeStep.None), "New run only asks.");
            Assert.That(offer.Screen, Is.EqualTo(ResumeScreen.Confirm));
            Shown(offer, ref now, ref frame);
            Assert.That(offer.Press(ResumeButton.NewRun, now, frame), Is.EqualTo(ResumeStep.None), "New run is not on the question.");
            Assert.That(offer.Press(ResumeButton.EndClimb, now, frame), Is.EqualTo(ResumeStep.EndClimb));
            Assert.That(offer.Press(ResumeButton.EndClimb, now, frame), Is.EqualTo(ResumeStep.None));
        }

        // The second tap of a double tap on New run lands inside the question's own delay, whatever stands under the finger.
        [Test]
        public void ADoubleTapOnNewRunEndsNothing()
        {
            ResumeOffer offer = Offered(out float now, out int frame);
            offer.Press(ResumeButton.NewRun, now, frame);
            for (float after = 0f; after < ResumeOffer.InputDelay; after += .05f)
            {
                offer.Tick(now + after, ++frame);
                foreach (ResumeButton button in Enum.GetValues(typeof(ResumeButton)))
                    Assert.That(offer.Press(button, now + after, frame), Is.EqualTo(ResumeStep.None));
            }
            Assert.That(offer.Screen, Is.EqualTo(ResumeScreen.Confirm));
        }

        [Test]
        public void ResumeOnTheQuestionGoesOn()
        {
            ResumeOffer offer = Offered(out float now, out int frame);
            offer.Press(ResumeButton.NewRun, now, frame);
            Shown(offer, ref now, ref frame);
            Assert.That(offer.Press(ResumeButton.Primary, now, frame), Is.EqualTo(ResumeStep.GoOn));
        }

        [Test]
        public void TheBackButtonOnlyClosesTheQuestion()
        {
            ResumeOffer offer = Offered(out float now, out int frame);
            Assert.That(offer.Back(frame), Is.False, "Nothing on the offer.");
            Assert.That((offer.Screen, offer.IsAnswered), Is.EqualTo((ResumeScreen.Offer, false)));

            offer.Press(ResumeButton.NewRun, now, frame);
            Assert.That(offer.Back(frame), Is.True, "Even inside the question's delay.");
            Assert.That(offer.Screen, Is.EqualTo(ResumeScreen.Offer));
            Assert.That(offer.Press(ResumeButton.Primary, now, frame), Is.EqualTo(ResumeStep.None), "The offer's delay again.");
            Shown(offer, ref now, ref frame);
            Assert.That(offer.Press(ResumeButton.Primary, now, frame), Is.EqualTo(ResumeStep.GoOn));

            ResumeOffer notice = ResumeOffer.For(true, CheckpointRead.Damaged, false, false);
            Assert.That(notice.Back(frame), Is.False, "Nothing on the notice.");
            Assert.That(notice.Screen, Is.EqualTo(ResumeScreen.Notice));
        }

        [Test]
        public void TheNoticesOneButtonStartsAFreshRun()
        {
            float now = 0f;
            int frame = 0;
            ResumeOffer notice = Shown(ResumeOffer.For(true, CheckpointRead.AnotherBuild, false, false), ref now, ref frame);
            Assert.That(notice.Press(ResumeButton.NewRun, now, frame), Is.EqualTo(ResumeStep.None));
            Assert.That(notice.Press(ResumeButton.EndClimb, now, frame), Is.EqualTo(ResumeStep.None));
            Assert.That(notice.Press(ResumeButton.Primary, now, frame), Is.EqualTo(ResumeStep.NewRun));
        }

        // A phone's loading frame outlasts the delay, and its clock is its start: the delay counts from the first frame after.
        [Test]
        public void TheDelayCountsFromTheFirstFrameAfterTheHold()
        {
            ResumeOffer offer = ResumeOffer.For(true, CheckpointRead.Resumed, true, false);
            offer.Hold(7);
            offer.Tick(100f, 7);
            Assert.That(offer.TakesPresses(1000f), Is.False, "The loading frame starts no delay.");
            offer.Tick(103f, 8);
            offer.Tick(103.2f, 9);
            Assert.That(offer.TakesPresses(103f + ResumeOffer.InputDelay - .01f), Is.False);
            Assert.That(offer.TakesPresses(103f + ResumeOffer.InputDelay + .01f), Is.True);

            // Back in the app: held again.
            offer.Hold(20);
            Assert.That(offer.Press(ResumeButton.Primary, 200f, 20), Is.EqualTo(ResumeStep.None));
        }

        [Test]
        public void ARestoreThatFailsBecomesTheNotice()
        {
            ResumeOffer offer = Offered(out float now, out int frame);
            Assert.That(offer.Press(ResumeButton.Primary, now, frame), Is.EqualTo(ResumeStep.GoOn));
            offer.Fail(frame);
            Assert.That((offer.Screen, offer.Reason, offer.IsAnswered), Is.EqualTo((ResumeScreen.Notice, ResumeReason.Changed, false)));
            Assert.That(offer.Press(ResumeButton.Primary, now, frame), Is.EqualTo(ResumeStep.None), "The notice's own delay.");
            Shown(offer, ref now, ref frame);
            Assert.That(offer.Press(ResumeButton.Primary, now, frame), Is.EqualTo(ResumeStep.NewRun));
        }

        [Test]
        public void TheWordsNameTheFloorTheHeroAndTheTier()
        {
            Language? before = Loc.Override;
            LocTable table = Loc.Table;
            try
            {
                Loc.UseTable(LocalisationChecks.LoadTable(LocalisationChecks.Root()));
                Loc.Override = Language.English;
                Assert.That(ResumeOfferText.Title(3), Is.EqualTo("Your climb was kept: floor 3"));
                Assert.That(ResumeOfferText.Detail("Vanguard", "Tempered"), Is.EqualTo("Vanguard on Tempered"));
                Loc.Override = Language.Turkish;
                Assert.That(ResumeOfferText.Title(3), Does.EndWith("Kat 3"));
                Assert.That(ResumeOfferText.Detail("Vanguard", "Su Verilmi\u015f"), Is.EqualTo("Vanguard, Su Verilmi\u015f zorlu\u011funda"));
                Assert.That(ResumeOfferText.Reason(ResumeReason.None), Is.Empty);
            }
            finally
            {
                Loc.Override = before;
                Loc.UseTable(table);
            }
        }

        // The safe areas, in canvas units: a 16:9 phone, the S23 less its cutout, a 20:9 phone, a 4:3 tablet.
        private static readonly float[] SafeHeights = { 1920f, 2250f, 2400f, 1440f };

        private static float Stage(float safeHeight, out float scale)
        {
            scale = ResumeOfferLayout.Scale(ResumeOfferLayout.Width, safeHeight);
            return safeHeight / scale;
        }

        [Test]
        public void EveryPartStandsOnTheScreenAndNoneOverAnother()
        {
            foreach (float safe in SafeHeights)
            {
                float height = Stage(safe, out float scale);
                Assert.That(scale, Is.InRange(.5f, 1f));
                Assert.That(scale, Is.EqualTo(1f).Or.EqualTo(safe / ResumeOfferLayout.MinHeight).Within(1e-4f));
                Box plate = ResumeOfferLayout.Plate(height), note = ResumeOfferLayout.Note(height),
                    newRun = ResumeOfferLayout.NewRun(height), primary = ResumeOfferLayout.Primary(height),
                    notice = ResumeOfferLayout.NoticePlate(height);
                Assert.That(plate.Y - ResumeOfferLayout.CrestRise, Is.GreaterThanOrEqualTo(0f), "The crest is on the screen.");
                Assert.That(plate.Bottom, Is.LessThan(note.Y));
                Assert.That(note.Bottom, Is.LessThan(newRun.Y));
                Assert.That(newRun.Bottom, Is.LessThan(primary.Y));
                Assert.That(primary.Bottom, Is.LessThan(height));
                Assert.That(notice.Y - ResumeOfferLayout.CrestRise, Is.GreaterThanOrEqualTo(0f));
                Assert.That(notice.Bottom, Is.LessThan(primary.Y));
                foreach (Box box in new[] { plate, note, newRun, primary, notice })
                    Assert.That(box.X >= 0f && box.Right <= ResumeOfferLayout.Width, Is.True);
            }
        }

        [Test]
        public void EveryButtonIsLargeEnoughForAFingerAndEndClimbIsNotWhereNewRunWas()
        {
            foreach (float safe in SafeHeights)
            {
                float height = Stage(safe, out _);
                Box plate = ResumeOfferLayout.Plate(height), newRun = ResumeOfferLayout.NewRun(height), end = ResumeOfferLayout.EndClimb;
                foreach (Box button in new[] { ResumeOfferLayout.Primary(height), newRun, end })
                {
                    Assert.That(button.Width, Is.GreaterThanOrEqualTo(ResumeOfferLayout.MinTouch));
                    Assert.That(button.Height, Is.GreaterThanOrEqualTo(ResumeOfferLayout.MinTouch));
                }
                Assert.That(plate.Y + end.Bottom, Is.LessThan(newRun.Y - ResumeOfferLayout.MinTouch));
            }
        }

        [Test]
        public void EveryPartIsInsideItsPlateInOrder()
        {
            Inside(ResumeOfferLayout.PlateHeight, ResumeOfferLayout.Title, ResumeOfferLayout.MapPicture, ResumeOfferLayout.MapName,
                ResumeOfferLayout.Detail, ResumeOfferLayout.Pips, ResumeOfferLayout.Rule);
            Inside(ResumeOfferLayout.PlateHeight, ResumeOfferLayout.Title, ResumeOfferLayout.HeroPicture, ResumeOfferLayout.HeroName);
            Assert.That(ResumeOfferLayout.MapPicture.Right, Is.LessThan(ResumeOfferLayout.HeroPicture.X));
            Inside(ResumeOfferLayout.PlateHeight, ResumeOfferLayout.EndTitle, ResumeOfferLayout.EndDetail, ResumeOfferLayout.EndBanked,
                ResumeOfferLayout.EndRule, ResumeOfferLayout.EndClimb);
            Inside(ResumeOfferLayout.NoticePlateHeight, ResumeOfferLayout.NoticeTitle, ResumeOfferLayout.NoticeReason,
                ResumeOfferLayout.NoticeNext, ResumeOfferLayout.NoticeRule, ResumeOfferLayout.NoticeBanked);
        }

        // Top to bottom, none over the next, all inside the plate's frame (44 units of rim).
        private static void Inside(float plateHeight, params Box[] parts)
        {
            float above = 44f;
            foreach (Box part in new List<Box>(parts))
            {
                Assert.That(part.Y, Is.GreaterThanOrEqualTo(above));
                Assert.That(part.X, Is.GreaterThanOrEqualTo(44f));
                Assert.That(part.Right, Is.LessThanOrEqualTo(ResumeOfferLayout.PlateWidth - 44f));
                above = part.Bottom;
            }
            Assert.That(above, Is.LessThanOrEqualTo(plateHeight - 44f));
        }
    }
}
