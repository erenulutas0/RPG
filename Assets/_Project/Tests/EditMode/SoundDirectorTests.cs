using System;
using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Sound;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/85 section 4: what the director lets through. The horde stays within its voices whatever it does, a danger is
    // always heard, and the pieces around them (streaks, bursts, ducking, the frozen run) do what the document says.
    public sealed class SoundDirectorTests
    {
        private static SoundDirector Director(float seconds = .3f, uint seed = 7u)
        {
            var lengths = new float[SoundBook.CueCount][];
            for (int i = 0; i < lengths.Length; i++)
            {
                lengths[i] = new float[SoundBook.Of((SoundCue)i).Variants];
                for (int v = 0; v < lengths[i].Length; v++)
                    lengths[i][v] = SoundBook.Of((SoundCue)i).Category == SoundCategory.Danger ? 1.2f : seconds;
            }
            return new SoundDirector(lengths, seed);
        }

        private static IEnumerable<SoundCue> Dangers()
        {
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
                if (SoundBook.Of(cue).Category == SoundCategory.Danger)
                    yield return cue;
        }

        [Test]
        public void EveryCueHasItsPlaceInTheBook()
        {
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
            {
                SoundSpec spec = SoundBook.Of(cue);
                Assert.That(spec, Is.Not.Null, cue.ToString());
                Assert.That(spec.Cue, Is.EqualTo(cue));
                Assert.That(spec.Clip, Is.Not.Empty);
                Assert.That(spec.LevelDb, Is.InRange(-24f, 0f), cue + "'s level");
                Assert.That(spec.MaxVoices, Is.InRange(1, SoundBook.VoicesOf(spec.Category)), cue + "'s voices");
                Assert.That(spec.FreezesWithRun, Is.EqualTo(spec.Category == SoundCategory.Danger), cue.ToString());
            }
            foreach (AbilityKind kind in Enum.GetValues(typeof(AbilityKind)))
                Assert.That(SoundBook.Of(SoundBook.CastOf(kind)).Category, Is.EqualTo(SoundCategory.Hero), kind.ToString());
            int voices = 0;
            for (int i = 0; i < SoundBook.CategoryCount; i++)
            {
                Assert.That(SoundBook.FirstVoiceOf((SoundCategory)i), Is.EqualTo(voices));
                voices += SoundBook.VoicesOf((SoundCategory)i);
            }
            Assert.That(voices, Is.EqualTo(SoundBook.VoiceCount));
        }

        [Test]
        public void TheMixPutsTheDangerOverTheHeroOverTheRewardsOverTheCrowd()
        {
            float Loudest(SoundCategory category)
            {
                float loudest = -100f;
                foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
                    if (SoundBook.Of(cue).Category == category)
                        loudest = Math.Max(loudest, SoundBook.Of(cue).LevelDb);
                return loudest;
            }
            Assert.That(Loudest(SoundCategory.Danger), Is.GreaterThan(Loudest(SoundCategory.Hero)));
            Assert.That(Loudest(SoundCategory.Hero), Is.GreaterThan(Loudest(SoundCategory.Reward)));
            Assert.That(Loudest(SoundCategory.Reward), Is.GreaterThan(Loudest(SoundCategory.Crowd)));
            foreach (SoundCue cue in Dangers())
                Assert.That(SoundBook.Of(cue).LevelDb, Is.GreaterThan(Loudest(SoundCategory.Crowd) + 4f), cue.ToString());
        }

        // Three hundred kills and three hundred hits a second for ten seconds, pickups with them, at 60 frames: the crowd
        // never has more than its voices, starts no more than its gaps allow, and does not climb in level.
        [Test]
        public void AHordeOfThreeHundredKillsASecondStaysWithinItsVoices()
        {
            SoundDirector director = Director();
            var ends = new double[SoundBook.VoiceCount];
            var rings = new SoundCue[SoundBook.VoiceCount];
            int crowd = 0, bursts = 0, kills = 0;
            float early = 0f, late = 0f;
            for (int frame = 0; frame < 600; frame++)
            {
                double now = frame / 60.0;
                for (int i = 0; i < 5; i++)
                {
                    Count(director.TryPlay(SoundCue.HitBlade, now, out SoundPlay hit), hit);
                    Count(director.TryPlay(SoundCue.Kill, now, out SoundPlay kill), kill);
                    Count(director.TryPickup(true, true, now, out SoundPlay drop), drop);
                }
                while (director.TryNext(now, out SoundPlay next))
                    Count(true, next);
                Assert.That(director.Waiting, Is.LessThanOrEqualTo(SoundDirector.MaxWaiting));

                int ringing = 0;
                for (int v = 0; v < SoundBook.VoicesOf(SoundCategory.Crowd); v++)
                    ringing += ends[v] > now ? 1 : 0;
                Assert.That(ringing, Is.LessThanOrEqualTo(SoundBook.VoicesOf(SoundCategory.Crowd)));

                void Count(bool played, SoundPlay play)
                {
                    if (!played)
                        return;
                    SoundSpec spec = SoundBook.Of(play.Cue);
                    int first = SoundBook.FirstVoiceOf(spec.Category);
                    Assert.That(play.Voice, Is.InRange(first, first + SoundBook.VoicesOf(spec.Category) - 1), play.Cue + " outside its voices");
                    if (spec.Category == SoundCategory.Crowd)
                    {
                        Assert.That(ends[play.Voice] <= now || SoundBook.Of(rings[play.Voice]).Priority < spec.Priority, Is.True,
                            $"{play.Cue} cut {rings[play.Voice]} off, which matters as much.");
                        crowd++;
                        if (play.Cue == SoundCue.KillBurst)
                            bursts++;
                        if (play.Cue == SoundCue.Kill)
                        {
                            kills++;
                            if (now < .1)
                                early = Math.Max(early, play.Volume);
                            if (now > 5.0)
                                late = Math.Max(late, play.Volume);
                        }
                    }
                    ends[play.Voice] = now + .3 / play.Pitch;
                    rings[play.Voice] = play.Cue;
                }
            }
            Assert.That(crowd, Is.InRange(80, 220), "Six thousand strikes and kills over ten seconds are some fifteen sounds a second.");
            Assert.That(bursts, Is.InRange(15, 40), "The kills the ear could not count are the bigger falls.");
            Assert.That(kills, Is.GreaterThan(10));
            Assert.That(late, Is.LessThan(early * .85f), "The crowd keeps its voice down as it grows.");
        }

        [Test]
        public void ADangerIsAlwaysHeardWhateverElseSounds()
        {
            foreach (SoundCue danger in Dangers())
            {
                SoundDirector director = Director();
                double now = 0.0;
                for (int frame = 0; frame < 240; frame++, now = frame / 60.0)
                {
                    foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
                        if (SoundBook.Of(cue).Category != SoundCategory.Danger)
                            director.TryPlay(cue, now, out _);
                    if (frame % 20 != 0)
                        continue;
                    // The other dangers of the same instant as well: four voices, and one more asked for.
                    foreach (SoundCue other in Dangers())
                        director.TryPlay(other, now, out _);
                    Assert.That(director.TryPlay(danger, now, out SoundPlay play), Is.True, danger + " was dropped");
                    Assert.That(play.Pitch, Is.EqualTo(1f), "A tell off its pitch would miss its blow.");
                    Assert.That(play.Volume, Is.EqualTo(SoundBook.Gain(SoundBook.Of(danger).LevelDb)).Within(1e-4f));
                }
            }
        }

        // The blow of one danger may cut another blow, never a tell while a blow's voice can be had.
        [Test]
        public void ABlowTakesABlowsVoiceBeforeATells()
        {
            SoundDirector director = Director();
            director.TryPlay(SoundCue.TellWarden, 0.0, out SoundPlay tell);
            director.TryPlay(SoundCue.TellPit, .1, out SoundPlay pit);
            director.TryPlay(SoundCue.PitErupt, .2, out SoundPlay erupt);
            director.TryPlay(SoundCue.BossEnrage, .3, out _);
            Assert.That(director.TryPlay(SoundCue.SlamWarden, .4, out SoundPlay slam), Is.True);
            Assert.That(slam.Voice, Is.EqualTo(erupt.Voice));
            Assert.That(director.IsRinging(SoundCue.TellWarden, .4) && director.IsRinging(SoundCue.TellPit, .4), Is.True);
            Assert.That(tell.Voice, Is.Not.EqualTo(pit.Voice));
        }

        [Test]
        public void ACueWaitsForItsGapAndNeverRepeatsAVariant()
        {
            SoundDirector director = Director(.05f);
            float gap = SoundBook.Of(SoundCue.HitBlade).Gap;
            Assert.That(director.TryPlay(SoundCue.HitBlade, 0.0, out SoundPlay last), Is.True);
            Assert.That(director.TryPlay(SoundCue.HitBlade, gap * .9, out _), Is.False);
            var heard = new HashSet<int> { last.Variant };
            var pitches = new HashSet<float> { last.Pitch };
            for (int i = 1; i < 200; i++)
            {
                Assert.That(director.TryPlay(SoundCue.HitBlade, i * .2, out SoundPlay play), Is.True);
                Assert.That(play.Variant, Is.Not.EqualTo(last.Variant));
                Assert.That(play.Pitch, Is.InRange(Math.Pow(2.0, -1.5 / 12.0) - 1e-4, Math.Pow(2.0, 1.5 / 12.0) + 1e-4));
                heard.Add(play.Variant);
                pitches.Add(play.Pitch);
                last = play;
            }
            Assert.That(heard.Count, Is.EqualTo(SoundBook.Of(SoundCue.HitBlade).Variants));
            Assert.That(pitches.Count, Is.GreaterThan(100));
        }

        [Test]
        public void PickupsClimbWhileTheyKeepComingAndStartAgainAfterAPause()
        {
            SoundDirector director = Director();
            float before = 0f;
            for (int i = 0; i < 8; i++)
            {
                Assert.That(director.TryPickup(true, false, i * .2, out SoundPlay coin), Is.True);
                Assert.That(coin.Cue, Is.EqualTo(SoundCue.Coin));
                Assert.That(coin.Pitch, Is.GreaterThan(before));
                before = coin.Pitch;
            }
            Assert.That(before, Is.EqualTo(Math.Pow(2.0, 16 / 12.0)).Within(1e-4), "The scale's top.");
            for (int i = 8; i < 40; i++)
            {
                Assert.That(director.TryPickup(true, false, i * .2, out SoundPlay coin), Is.True);
                Assert.That(coin.Pitch, Is.InRange(Math.Pow(2.0, 12 / 12.0) - 1e-4, before + 1e-4), "It goes round at the top.");
            }
            Assert.That(director.TryPickup(true, false, 39 * .2 + SoundDirector.StreakSeconds + .1, out SoundPlay again), Is.True);
            Assert.That(again.Pitch, Is.EqualTo(1f));
        }

        [Test]
        public void ASweepOfOneFrameIsARunOfNotesAndNotAChord()
        {
            SoundDirector director = Director();
            int played = 0;
            for (int i = 0; i < 40; i++)
                played += director.TryPickup(true, true, 1.0, out _) ? 1 : 0;
            Assert.That(played, Is.EqualTo(1));
            Assert.That(director.Waiting, Is.EqualTo(SoundDirector.MaxWaiting));
            int coins = 0, shards = 0;
            double last = 1.0;
            for (int frame = 1; frame < 60; frame++)
            {
                double now = 1.0 + frame / 60.0;
                while (director.TryNext(now, out SoundPlay play))
                {
                    Assert.That(now - last, Is.GreaterThanOrEqualTo(SoundBook.Of(SoundCue.Coin).Gap - 1e-6));
                    last = now;
                    if (play.Cue == SoundCue.Coin)
                        coins++;
                    else
                        shards++;
                }
            }
            Assert.That(coins + shards, Is.EqualTo(SoundDirector.MaxWaiting));
            Assert.That(coins, Is.GreaterThan(1));
            Assert.That(shards, Is.GreaterThan(1));
            Assert.That(last, Is.LessThan(1.7), "It is over before the next thing happens.");
        }

        [Test]
        public void EveryoneElseStandsBackForATellAndComesBackAfterIt()
        {
            SoundDirector director = Director();
            Assert.That(director.DuckGain(SoundCategory.Crowd, 0.0), Is.EqualTo(1f));
            director.TryPlay(SoundCue.TellWarden, 1.0, out _);
            Assert.That(director.DuckGain(SoundCategory.Crowd, 1.06), Is.EqualTo(SoundBook.Gain(-9f)).Within(1e-3f));
            Assert.That(director.DuckGain(SoundCategory.Reward, 1.06), Is.EqualTo(SoundBook.Gain(-5.4f)).Within(1e-3f));
            Assert.That(director.DuckGain(SoundCategory.Hero, 1.06), Is.EqualTo(SoundBook.Gain(-2.7f)).Within(1e-3f));
            Assert.That(director.DuckGain(SoundCategory.Danger, 1.06), Is.EqualTo(1f));
            Assert.That(director.DuckGain(SoundCategory.Interface, 1.06), Is.EqualTo(1f));
            Assert.That(director.DuckGain(SoundCategory.Crowd, 2.19), Is.EqualTo(SoundBook.Gain(-9f)).Within(1e-3f), "To its end.");
            director.DuckGain(SoundCategory.Crowd, 2.21);
            Assert.That(director.DuckGain(SoundCategory.Crowd, 2.8), Is.EqualTo(1f));
        }

        [Test]
        public void ALesserDuckNeverLiftsATells()
        {
            SoundDirector director = Director();
            director.TryPlay(SoundCue.TellWarden, 0.0, out _);
            director.DuckGain(SoundCategory.Crowd, .1);
            director.TryPlay(SoundCue.HeroHurt, .2, out _);
            director.TryPlay(SoundCue.LevelUp, .3, out _);
            Assert.That(director.DuckGain(SoundCategory.Crowd, .5), Is.EqualTo(SoundBook.Gain(-9f)).Within(1e-3f));
            Assert.That(director.DuckGain(SoundCategory.Crowd, 1.15), Is.EqualTo(SoundBook.Gain(-9f)).Within(1e-3f));
        }

        [Test]
        public void AWithdrawnMarkIsStoppedAndLetsTheOthersBack()
        {
            SoundDirector director = Director();
            Assert.That(director.Stop(SoundCue.TellWarden, 0.0), Is.EqualTo(-1));
            director.TryPlay(SoundCue.TellWarden, 1.0, out SoundPlay tell);
            Assert.That(director.Stop(SoundCue.TellWarden, 1.3), Is.EqualTo(tell.Voice));
            Assert.That(director.IsRinging(SoundCue.TellWarden, 1.3), Is.False);
            director.DuckGain(SoundCategory.Crowd, 1.31);
            Assert.That(director.DuckGain(SoundCategory.Crowd, 1.9), Is.EqualTo(1f));
        }

        // The run stands still under a choice: the tell waits with the mark it speaks for, and the crowd's tails do not.
        [Test]
        public void ATellStandsStillWithTheRun()
        {
            SoundDirector director = Director();
            director.TryPlay(SoundCue.TellWarden, 0.0, out _);
            director.TryPlay(SoundCue.Kill, 0.0, out _);
            director.SetFrozen(true, .5);
            Assert.That(director.IsRinging(SoundCue.TellWarden, 20.0), Is.True);
            Assert.That(director.IsRinging(SoundCue.Kill, 20.0), Is.False);
            director.SetFrozen(false, 20.5);
            Assert.That(director.IsRinging(SoundCue.TellWarden, 21.1), Is.True, "0.7 s of it were left.");
            Assert.That(director.IsRinging(SoundCue.TellWarden, 21.3), Is.False);
        }

        // One that begins while the run stands begins with the run: it does not ring, nor keep the others down, for as long
        // again as the pause was (docs/80 j2).
        [Test]
        public void ATellBegunWhileTheRunStandsLastsItsOwnLength()
        {
            SoundDirector director = Director();
            director.SetFrozen(true, 0.0);
            Assert.That(director.TryPlay(SoundCue.TellPit, 50.0, out _), Is.True);
            director.SetFrozen(false, 60.0);
            Assert.That(director.IsRinging(SoundCue.TellPit, 61.1), Is.True);
            Assert.That(director.IsRinging(SoundCue.TellPit, 61.3), Is.False);
            director.DuckGain(SoundCategory.Crowd, 61.1);
            Assert.That(director.DuckGain(SoundCategory.Crowd, 63.0), Is.EqualTo(1f));
        }

        // A tell waiting under a choice keeps its room: the choice's own fanfare takes it only for as long as nothing waits
        // (docs/80 j3).
        [Test]
        public void ALesserFanfareUnderAChoiceLeavesTheWaitingTellItsRoom()
        {
            SoundDirector director = Director();
            director.TryPlay(SoundCue.TellWarden, 0.0, out _);
            director.SetFrozen(true, .5);
            Assert.That(director.TryPlay(SoundCue.LevelUp, 20.0, out _), Is.True);
            director.SetFrozen(false, 25.0);
            director.DuckGain(SoundCategory.Crowd, 25.0);
            Assert.That(director.DuckGain(SoundCategory.Crowd, 25.6),
                Is.EqualTo(SoundBook.Gain(SoundBook.Of(SoundCue.TellWarden).DuckDb)).Within(1e-3f));
        }

        [Test]
        public void ItSleepsOnlyWhenNothingRingsOrWaits()
        {
            SoundDirector director = Director();
            Assert.That(director.IsQuiet(0.0), Is.True);
            director.TryPickup(true, false, 0.0, out _);
            director.TryPickup(true, false, 0.0, out _);
            Assert.That(director.IsQuiet(.01), Is.False);
            Assert.That(director.TryNext(.1, out _), Is.True);
            Assert.That(director.IsQuiet(.2), Is.False);
            Assert.That(director.IsQuiet(1.0), Is.True);
            director.TryPlay(SoundCue.TellWarden, 1.0, out _);
            Assert.That(director.IsQuiet(2.19), Is.False);
            Assert.That(director.IsQuiet(2.21), Is.False, "The others are still on their way back.");
            Assert.That(director.IsQuiet(3.0), Is.True);
        }

        [Test]
        public void NothingItDecidesAllocates()
        {
            SoundDirector director = Director();
            Round(0.0);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 1; i <= 500; i++)
                Round(i / 60.0);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);

            void Round(double now)
            {
                director.TryPlay(SoundCue.HitBlade, now, out _);
                director.TryPlay(SoundCue.Kill, now, out _, .5f);
                director.TryPlay(SoundCue.TellWarden, now, out _);
                director.TryPickup(true, true, now, out _);
                director.TryNext(now, out _);
                director.DuckGain(SoundCategory.Crowd, now);
                director.IsQuiet(now);
            }
        }

        [Test]
        public void TheSameSeedDecidesTheSame()
        {
            SoundDirector a = Director(.1f, 3u), b = Director(.1f, 3u), c = Director(.1f, 4u);
            bool differs = false;
            for (int i = 0; i < 50; i++)
            {
                a.TryPlay(SoundCue.Kill, i, out SoundPlay one);
                b.TryPlay(SoundCue.Kill, i, out SoundPlay two);
                c.TryPlay(SoundCue.Kill, i, out SoundPlay three);
                Assert.That((two.Variant, two.Pitch, two.Volume), Is.EqualTo((one.Variant, one.Pitch, one.Volume)));
                differs |= three.Pitch != one.Pitch;
            }
            Assert.That(differs, Is.True);
        }

        [TestCase(100, 75)]
        [TestCase(75, 50)]
        [TestCase(50, 25)]
        [TestCase(25, 100)]
        [TestCase(0, 100)]
        [TestCase(-40, 100)]
        [TestCase(480, 75)]
        public void TheVolumesButtonGoesRound(int from, int to) => Assert.That(SoundVolume.Next(from), Is.EqualTo(to));

        [Test]
        public void AVolumeIsNeverSilenceNorPastFull()
        {
            for (int stored = -200; stored <= 400; stored += 7)
            {
                Assert.That(SoundVolume.Clean(stored) % SoundVolume.Step, Is.Zero);
                Assert.That(SoundVolume.Gain(stored), Is.InRange(.06f, 1f));
            }
            Assert.That(SoundVolume.Gain(100), Is.EqualTo(1f));
        }
    }
}
