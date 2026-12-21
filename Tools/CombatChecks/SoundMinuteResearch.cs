using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Cryptforge.Sound;
using NUnit.Framework;

namespace Cryptforge.CombatChecks
{
    // docs/85 section 7: moments of play put through the SoundDirector as SoundStage would, sixty times a second, and what it
    // decided written down for Tools/Audio/mix.py to render - a minute to listen to, and a horde with and without a tell to
    // measure how far the tell stands out. The moments are written here by hand, with the game's rates (docs/40, docs/67);
    // the plays, voices, levels and ducks are the director's. Into SOUND_OUT, or sound-minute beside the test's own files.
    [Explicit("docs/85's sample and its masking measure: run it by name.")]
    public sealed class SoundMinuteResearch
    {
        private const int Frames = 60;

        private sealed class Tape
        {
            private readonly SoundDirector _director = new SoundDirector(SoundClips.Seconds(), 20261222u);
            private readonly StringBuilder _plays = new StringBuilder("start,voice,clip,volume,pitch\n");
            private readonly StringBuilder _levels = new StringBuilder("time,crowd,reward,hero,danger,ui,ambient\n");
            private readonly SortedDictionary<double, List<Action<double>>> _at = new SortedDictionary<double, List<Action<double>>>();
            private readonly Random _random = new Random(85);

            public void At(double time, Action<double> what)
            {
                if (!_at.TryGetValue(time, out List<Action<double>> list))
                    _at.Add(time, list = new List<Action<double>>());
                list.Add(what);
            }

            public void Say(double time, SoundCue cue, float strength = 1f) => At(time, now =>
            {
                if (_director.TryPlay(cue, now, out SoundPlay play, strength))
                    Write(now, play);
            });

            public void Take(double time, bool gold, bool experience) => At(time, now =>
            {
                if (_director.TryPickup(gold, experience, now, out SoundPlay play))
                    Write(now, play);
            });

            // About rate a second between the two times, spread as a fight spreads them.
            public void Many(double from, double to, double rate, Action<double> one)
            {
                for (double t = from; t < to; t += -Math.Log(1.0 - _random.NextDouble()) / rate)
                    one(t);
            }

            public bool Chance(double chance) => _random.NextDouble() < chance;

            public void Fight(double from, double to, double strikes, double kills)
            {
                Many(from, to, strikes, t => Say(t, Chance(.15) ? SoundCue.Crit : Chance(.75) ? SoundCue.HitBlade : SoundCue.HitEmber));
                Many(from, to, kills, t => Say(t, SoundCue.Kill));
                Many(from + .4, to + .4, kills * .7, t => Take(t, Chance(.3), true));
            }

            private void Write(double now, SoundPlay play)
            {
                _plays.Append(FormattableString.Invariant($"{now:F4},{play.Voice},{Path.GetFileName(SoundBook.Of(play.Cue).PathOf(play.Variant))},{play.Volume:F5},{play.Pitch:F5}\n"));
            }

            public void Run(string name, double seconds)
            {
                using SortedDictionary<double, List<Action<double>>>.Enumerator next = _at.GetEnumerator();
                bool more = next.MoveNext();
                for (int frame = 0; frame < seconds * Frames; frame++)
                {
                    double now = frame / (double)Frames;
                    for (; more && next.Current.Key <= now; more = next.MoveNext())
                        foreach (Action<double> what in next.Current.Value)
                            what(now);
                    while (_director.TryNext(now, out SoundPlay play))
                        Write(now, play);
                    float ambient = SoundBook.Gain(SoundBook.AmbientDb) * _director.AmbientDuckGain(now);
                    _levels.Append(FormattableString.Invariant($"{now:F4},{_director.DuckGain(SoundCategory.Crowd, now):F5},{_director.DuckGain(SoundCategory.Reward, now):F5},{_director.DuckGain(SoundCategory.Hero, now):F5},{_director.DuckGain(SoundCategory.Danger, now):F5},{_director.DuckGain(SoundCategory.Interface, now):F5},{ambient:F5}\n"));
                }
                string output = Environment.GetEnvironmentVariable("SOUND_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "sound-minute");
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, name + "-plays.csv"), _plays.ToString());
                File.WriteAllText(Path.Combine(output, name + "-levels.csv"), _levels.ToString());
            }
        }

        // The foundry floor squeezed into a minute: a first pack, a level and its card, a chest, the pit, the horde, the
        // Warden, his fall, the gate and the end of the run.
        [Test]
        public void AMinuteOfPlay()
        {
            var tape = new Tape();
            tape.Say(.5, SoundCue.Tap);
            tape.Fight(1.5, 7.0, 3.0, 1.2);
            tape.Say(4.2, SoundCue.HeroHurt, .6f);
            tape.Say(6.0, SoundCue.CastBurst);
            for (int i = 0; i < 6; i++)
                tape.Say(6.05 + i * .01, SoundCue.Kill);
            tape.Say(7.6, SoundCue.LevelUp);
            tape.Say(9.4, SoundCue.CardPick);
            tape.Fight(9.8, 16.0, 5.0, 3.0);
            tape.Say(12.0, SoundCue.Chest);
            for (int i = 0; i < 9; i++)
                tape.Take(12.5 + i * .02, true, i % 3 == 0);
            tape.Say(13.0, SoundCue.SkillReady);
            tape.Say(14.0, SoundCue.TellPit);
            tape.Say(15.5, SoundCue.PitErupt);
            tape.Fight(16.0, 27.0, 14.0, 12.0);
            tape.Say(18.0, SoundCue.CastDash);
            tape.Say(19.5, SoundCue.HeroHurt);
            tape.Say(20.4, SoundCue.HeroHurt, .8f);
            tape.Say(21.0, SoundCue.LowHealth);
            tape.Say(22.0, SoundCue.CastGuard);
            tape.Say(23.0, SoundCue.LevelUp);
            tape.Say(24.6, SoundCue.NewWeapon);
            tape.Say(26.0, SoundCue.CastBurst);
            for (int i = 0; i < 25; i++)
                tape.Say(26.05 + i * .008, SoundCue.Kill);
            tape.Say(29.0, SoundCue.BossReveal);
            tape.Fight(32.0, 48.0, 7.0, 3.0);
            foreach (double mark in new[] { 33.5, 39.5, 43.5 })
            {
                tape.Say(mark, SoundCue.TellWarden);
                tape.Say(mark + 1.1, SoundCue.SlamWarden);
            }
            tape.Say(37.0, SoundCue.CastBurst);
            tape.Say(40.65, SoundCue.HeroHurt);
            tape.Say(42.0, SoundCue.BossEnrage);
            tape.Say(46.0, SoundCue.CastOverclock);
            tape.Say(48.2, SoundCue.BossFall);
            for (int i = 0; i < 14; i++)
                tape.Take(49.0 + i * .05, true, true);
            tape.Say(51.5, SoundCue.GateOpen);
            tape.Say(54.0, SoundCue.Tap);
            tape.Say(55.0, SoundCue.Victory);
            tape.Run("minute", 60.0);
        }

        // Every sound by itself, one after another: what each hero's skills, each boss and the Anvil say.
        [Test]
        public void TheRestOneByOne()
        {
            // A tell and its blow are one sentence: the blow comes as the tell ends.
            var blows = new Dictionary<SoundCue, SoundCue>
            {
                { SoundCue.TellWarden, SoundCue.SlamWarden }, { SoundCue.TellRegent, SoundCue.SlamRegent },
                { SoundCue.TellMyrr, SoundCue.SlamMyrr }, { SoundCue.TellAstronomer, SoundCue.SlamAstronomer },
                { SoundCue.TellNine, SoundCue.SlamNine }, { SoundCue.TellBell, SoundCue.BellToll },
                { SoundCue.TellPit, SoundCue.PitErupt }, { SoundCue.AnvilHold, SoundCue.AnvilStrike }
            };
            float[][] seconds = SoundClips.Seconds();
            var tape = new Tape();
            double at = .3;
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
            {
                if (blows.ContainsValue(cue))
                    continue;
                tape.Say(at, cue);
                at += seconds[(int)cue][0];
                if (blows.TryGetValue(cue, out SoundCue blow))
                {
                    tape.Say(at, blow);
                    at += seconds[(int)blow][0];
                }
                at += .3;
            }
            tape.Run("catalogue", at + .5);
        }

        [TestCase("horde", false)]
        [TestCase("horde-tells", true)]
        public void AHorde(string name, bool tells)
        {
            var tape = new Tape();
            for (int frame = 0; frame < 24 * Frames; frame++)
            {
                double now = frame / (double)Frames;
                for (int i = 0; i < 5; i++)
                {
                    tape.Say(now, tape.Chance(.15) ? SoundCue.Crit : SoundCue.HitBlade);
                    tape.Say(now, SoundCue.Kill);
                    tape.Take(now, tape.Chance(.3), true);
                }
            }
            if (tells)
            {
                double at = 2.0;
                foreach (SoundCue tell in new[] { SoundCue.TellWarden, SoundCue.TellRegent, SoundCue.TellMyrr, SoundCue.TellAstronomer, SoundCue.TellNine, SoundCue.TellBell, SoundCue.TellNineBreath, SoundCue.TellAsh })
                {
                    tape.Say(at, tell);
                    at += 2.7;
                }
            }
            tape.Run(name, 24.0);
        }
    }
}
