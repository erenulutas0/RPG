using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using Box = Cryptforge.UI.ResumeOfferLayout.Box;
using Entries = Cryptforge.UI.SettingsLayout.Entries;

namespace Cryptforge.Tests
{
    // docs/59 section 9, the settings page (development/settings.txt): what a press, a double tap and the phone's back button
    // do on it, and where its parts stand. Pure, so Tools/CombatChecks runs it too; SettingsFlowTests (PlayMode) play it in the
    // scene and SavedDataTests hold what it deletes.
    public sealed class SettingsPageTests
    {
        private const float Later = 1f;

        private SettingsFlow _flow;
        private float _now;
        private int _frame;

        private void Open(bool canDelete = true)
        {
            _now = 10f;
            _frame = 5;
            _flow = new SettingsFlow();
            _flow.Open(canDelete, _frame);
            Wait();
        }

        private void Wait()
        {
            _flow.Tick(_now, ++_frame);
            _now += Later;
        }

        private SettingsStep Press(SettingsButton button) => _flow.Press(button, _now, _frame);

        [Test]
        public void DeletingTakesTwoPressesOnTwoButtons()
        {
            Open();
            Assert.That(Press(SettingsButton.Confirm), Is.EqualTo(SettingsStep.None), "No yes before the question.");
            Assert.That((Press(SettingsButton.Delete), _flow.Screen), Is.EqualTo((SettingsStep.None, SettingsScreen.Question)));
            Assert.That(Press(SettingsButton.Confirm), Is.EqualTo(SettingsStep.None), "Not inside the question's delay.");
            Wait();
            Assert.That((Press(SettingsButton.Delete), _flow.Screen), Is.EqualTo((SettingsStep.None, SettingsScreen.Question)));
            Assert.That(Press(SettingsButton.Confirm), Is.EqualTo(SettingsStep.Erase));
            Assert.That(_flow.Erased(true, _frame), Is.EqualTo(SettingsStep.Reload));
            foreach (SettingsButton button in Enum.GetValues(typeof(SettingsButton)))
                Assert.That(_flow.Press(button, _now + Later, _frame + 1), Is.EqualTo(SettingsStep.None), "Answered once.");
            Assert.That(_flow.Back(_frame), Is.EqualTo(SettingsStep.None));
        }

        // The no stands where Delete stood (TheQuestionsNoStandsWhereDeleteWas): taps going on there only ever keep.
        [Test]
        public void TappingOnWhereDeleteStoodDeletesNothing()
        {
            Open();
            for (int tap = 0; tap < 20; tap++)
            {
                SettingsButton under = _flow.Screen == SettingsScreen.Question ? SettingsButton.Keep : SettingsButton.Delete;
                Assert.That(Press(under), Is.EqualTo(SettingsStep.None));
                _flow.Tick(_now, ++_frame);
                _now += .13f;
            }
        }

        [Test]
        public void DeletingIsClosedDuringARun()
        {
            Open(canDelete: false);
            Assert.That((Press(SettingsButton.Delete), _flow.Screen), Is.EqualTo((SettingsStep.None, SettingsScreen.Page)));
            Assert.That(Press(SettingsButton.Confirm), Is.EqualTo(SettingsStep.None));
            Assert.That((Press(SettingsButton.Credits), _flow.Screen), Is.EqualTo((SettingsStep.None, SettingsScreen.Credits)));
        }

        [Test]
        public void ThePhonesBackButtonGoesOneScreenBackAndNeverDeletes()
        {
            Open();
            Press(SettingsButton.Credits);
            Assert.That((_flow.Back(_frame), _flow.Screen), Is.EqualTo((SettingsStep.None, SettingsScreen.Page)), "It waits for no delay.");
            Wait();
            Press(SettingsButton.Delete);
            Assert.That((_flow.Back(_frame), _flow.Screen), Is.EqualTo((SettingsStep.None, SettingsScreen.Page)));
            Assert.That((_flow.Back(_frame), _flow.Screen), Is.EqualTo((SettingsStep.Close, SettingsScreen.Closed)));
            Assert.That(_flow.Back(_frame), Is.EqualTo(SettingsStep.None));
            Assert.That(_flow.TakesPresses(_now + Later), Is.False);
        }

        // Half the data may be gone and nothing saves any more (SaveFence): the page is not gone back to.
        [Test]
        public void AFailedDeletionIsAskedAgainOrTheSceneLoads()
        {
            foreach (SettingsButton way in new[] { SettingsButton.Keep, SettingsButton.Back })
            {
                Open();
                Press(SettingsButton.Delete);
                Wait();
                Press(SettingsButton.Confirm);
                Assert.That((_flow.Erased(false, _frame), _flow.Screen), Is.EqualTo((SettingsStep.None, SettingsScreen.Failed)));
                Assert.That(Press(SettingsButton.Confirm), Is.EqualTo(SettingsStep.None), "The delay again.");
                Wait();
                Assert.That(Press(SettingsButton.Confirm), Is.EqualTo(SettingsStep.Erase));
                _flow.Erased(false, _frame);
                Wait();
                Assert.That(Press(way), Is.EqualTo(SettingsStep.Reload));
            }
        }

        [Test]
        public void TheReturnToTheAppHoldsEveryButton()
        {
            Open();
            _flow.Hold(_frame);
            Assert.That(Press(SettingsButton.Back), Is.EqualTo(SettingsStep.None));
            _flow.Tick(_now + 100f, _frame);
            Assert.That(_flow.TakesPresses(_now + 200f), Is.False, "The frame of the return has the old clock.");
            Wait();
            Assert.That(_flow.TakesPresses(_now), Is.True);
        }

        // ---- Where it stands. ----

        // Surfaces: the shortest the canvas gives, the shortest phone's, 1080x1920, 1080x2340 less its cutout.
        private static readonly float[] Heights =
        {
            SettingsLayout.MinHeight, HudLayout.PanelHeight - 2f * PageLayout.End, 1920f - 2f * PageLayout.End, 2158f - 2f * PageLayout.End
        };

        private static IEnumerable<Entries> EveryBuild() =>
            from sound in new[] { false, true } from skip in new[] { false, true } from privacy in new[] { false, true }
            select new Entries(sound, skip, privacy);

        private static List<Box> Buttons(Entries entries, float height)
        {
            var boxes = new List<Box>();
            if (entries.Sound)
                boxes.Add(SettingsLayout.Sound);
            boxes.Add(SettingsLayout.Language(entries));
            if (entries.Skip)
                boxes.Add(SettingsLayout.Skip(entries));
            if (entries.Privacy)
                boxes.Add(SettingsLayout.Privacy(entries));
            boxes.Add(SettingsLayout.Credits(entries));
            boxes.Add(SettingsLayout.Delete(height));
            return boxes;
        }

        private static bool Apart(Box a, Box b) => a.Right <= b.X || b.Right <= a.X || a.Bottom <= b.Y || b.Bottom <= a.Y;

        [Test]
        public void EveryButtonIsAFingersAndNothingStandsOverAnything()
        {
            Assert.That(PageLayout.TitleTop + PageLayout.TitleHeight + SettingsLayout.BackRoom.Bottom, Is.LessThan(SettingsLayout.Sound.Y));
            Assert.That(SettingsLayout.BackRoom.Top, Is.LessThanOrEqualTo(PageLayout.TitleTop), "Inside the surface.");
            Assert.That(PageLayout.TitleHeight + SettingsLayout.BackRoom.Top + SettingsLayout.BackRoom.Bottom, Is.GreaterThanOrEqualTo(HudLayout.TouchFloor));
            foreach (float height in Heights)
            foreach (Entries entries in EveryBuild())
            foreach (bool inARun in new[] { false, true })
            {
                List<Box> boxes = Buttons(entries, height);
                foreach (Box box in boxes)
                    Assert.That(Math.Min(box.Width, box.Height), Is.GreaterThanOrEqualTo(HudLayout.TouchFloor));
                // The sound row is two buttons side by side.
                Assert.That(SettingsLayout.Sound.Width / 2f - 12f, Is.GreaterThanOrEqualTo(HudLayout.TouchFloor));
                boxes.Add(SettingsLayout.Rule(height, inARun));
                boxes.Add(SettingsLayout.Version(height));
                if (inARun)
                    boxes.Add(SettingsLayout.Note(height));
                for (int a = 0; a < boxes.Count; a++)
                {
                    Assert.That(boxes[a].X >= PageLayout.Inset && boxes[a].Right <= SettingsLayout.SurfaceWidth - PageLayout.Inset &&
                                boxes[a].Bottom <= height, Is.True);
                    for (int b = a + 1; b < boxes.Count; b++)
                        Assert.That(Apart(boxes[a], boxes[b]), Is.True, $"{a} over {b} at {height}");
                }
            }
        }

        [Test]
        public void AnAbsentEntryLeavesNoHole()
        {
            foreach (Entries entries in EveryBuild())
            {
                List<Box> rows = Buttons(entries, HudLayout.PanelHeight);
                rows.RemoveAt(rows.Count - 1);
                Assert.That(rows[0].Y, Is.EqualTo(SettingsLayout.Sound.Y), "The first starts where the first always does.");
                for (int i = 1; i < rows.Count; i++)
                    Assert.That(rows[i].Y - rows[i - 1].Bottom, Is.LessThanOrEqualTo(60f));
                Box last = SettingsLayout.Credits(entries);
                Assert.That(last.Right, Is.EqualTo(SettingsLayout.SurfaceWidth - PageLayout.Inset).Within(.01f), "The row is filled to its end.");
                Assert.That(entries.Privacy ? SettingsLayout.Privacy(entries).X : last.X, Is.EqualTo(PageLayout.Inset));
            }
        }

        [Test]
        public void TheQuestionsNoStandsWhereDeleteWasAndItsYesDoesNot()
        {
            foreach (float height in Heights)
            {
                Box plate = SettingsLayout.Plate(height), delete = SettingsLayout.Delete(height), keep = SettingsLayout.Keep(height);
                Assert.That((keep.X, keep.Y, keep.Width, keep.Height), Is.EqualTo((delete.X, delete.Y, delete.Width, delete.Height)));
                Assert.That(plate.Y, Is.GreaterThanOrEqualTo(PageLayout.TitleTop + PageLayout.TitleHeight + 20f));
                Assert.That(plate.Bottom, Is.LessThanOrEqualTo(keep.Y - 20f));
                Assert.That(Math.Min(SettingsLayout.Confirm.Width, SettingsLayout.Confirm.Height), Is.GreaterThanOrEqualTo(HudLayout.TouchFloor));
                Assert.That(keep.Y - (plate.Y + SettingsLayout.Confirm.Bottom), Is.GreaterThanOrEqualTo(HudLayout.TouchFloor / 2f));
            }
            float above = 40f;
            foreach (Box part in new[] { SettingsLayout.QuestionTitle, SettingsLayout.QuestionDetail, SettingsLayout.QuestionBought,
                         SettingsLayout.QuestionRule, SettingsLayout.Confirm })
            {
                Assert.That(part.Y, Is.GreaterThanOrEqualTo(above));
                above = part.Bottom;
            }
            Assert.That(above, Is.LessThanOrEqualTo(SettingsLayout.PlateHeight - 40f));
        }
    }
}
