using System;

namespace Cryptforge.Sound
{
    // Decides what is heard (docs/85 section 4). The game says what happened; this answers with a play - a voice, a variant, a
    // pitch and a level - or with silence, so that a horde stays readable:
    // - each category owns its voices (SoundBook), so three hundred kills a second never cost a boss's tell its place;
    // - a cue has a gap and a number of voices; the crowd's plays past them are dropped, and its kills past them gathered into
    //   one bigger fall (KillBurst);
    // - the busier the crowd, the quieter and the further apart its plays;
    // - pickups climb a scale while they keep coming, and those of one frame are played one after another (TryNext);
    // - a tell always plays, and the others stand back while it does (DuckGain).
    // Pure and without allocations; the clock is the caller's, in unscaled seconds. Its random numbers are its own, so a run's
    // draws are the same with the sound on or off.
    public sealed class SoundDirector
    {
        // Kills not heard on their own, within BurstWindow of the last, that make the next one a burst.
        public const int BurstKills = 4;
        public const double BurstWindow = .3;
        // The crowd's plays in about the last second and a half at which it is at its quietest, and how quiet that is; there
        // its gaps are twice as long.
        public const float CrowdFull = 24f;
        public const float CrowdHushDb = -7f;
        private const double CrowdMemory = 1.5;

        // A streak goes on while a pickup follows the last within this.
        public const double StreakSeconds = 1.2;
        // Pickups of one moment still to be played: enough for a run of notes, few enough to end before the next kill's.
        public const int MaxWaiting = 6;
        // D major pentatonic from each clip's own note (the coin's D, the shard's A), in semitones.
        private static readonly int[] CoinSteps = { 0, 2, 4, 7, 9, 12, 14, 16 };
        private static readonly int[] ShardSteps = { 0, 2, 5, 7, 9, 12, 14, 17 };
        // At the top the last three go round, so a long sweep does not hammer one note.
        private const int StreakLoop = 3;
        // Up there it also slows down: a horde's drops would otherwise be sixteen high notes a second for as long as it falls.
        private const float TopGap = .16f;

        // How fast a duck goes down and comes back, dB a second.
        private const float DuckDown = 220f;
        private const float DuckUp = 22f;

        private struct Voice
        {
            public SoundCue Cue;
            public double Start;
            public double End;
            public bool Used;
        }

        private readonly Voice[] _voices = new Voice[SoundBook.VoiceCount];
        private readonly float[][] _seconds;
        private readonly double[] _last;
        private readonly int[] _lastVariant;
        private uint _random;

        private int _unheardKills;
        private double _killAt = double.NegativeInfinity;
        private float _heat;
        private double _heatAt;

        private int _streak = -1;
        private double _streakAt = double.NegativeInfinity;
        private double _pickupAt = double.NegativeInfinity;
        private int _waitingCoins;
        private int _waitingShards;

        private float _duck;
        private float _duckTo;
        private SoundCategory _duckedBy;
        private bool _duckFreezes;
        private double _duckEnd = double.NegativeInfinity;
        private double _duckAt;

        private bool _frozen;
        private double _frozenAt;

        // seconds[cue][variant]: how long each clip rings at its own pitch.
        public SoundDirector(float[][] seconds, uint seed = 1u)
        {
            if (seconds == null || seconds.Length != SoundBook.CueCount)
                throw new ArgumentException("Every cue needs its clips' lengths.", nameof(seconds));
            for (int i = 0; i < seconds.Length; i++)
                if (seconds[i] == null || seconds[i].Length != SoundBook.Of((SoundCue)i).Variants)
                    throw new ArgumentException($"{(SoundCue)i} needs {SoundBook.Of((SoundCue)i).Variants} lengths.", nameof(seconds));
            _seconds = seconds;
            _last = new double[SoundBook.CueCount];
            _lastVariant = new int[SoundBook.CueCount];
            for (int i = 0; i < _last.Length; i++)
            {
                _last[i] = double.NegativeInfinity;
                _lastVariant[i] = -1;
            }
            _random = seed == 0u ? 1u : seed;
        }

        public int StreakStep => _streak;
        public int Waiting => _waitingCoins + _waitingShards;

        // The moment happened; whether it is heard, and how. strength (0-1) is how much of a moment it was: at 0 it plays 9 dB
        // under its level.
        public bool TryPlay(SoundCue cue, double now, out SoundPlay play, float strength = 1f)
        {
            if (cue == SoundCue.Kill)
                return TryKill(now, strength, out play);
            return TryStart(cue, now, 0f, (1f - Clamp01(strength)) * -9f, out play);
        }

        private bool TryKill(double now, float strength, out SoundPlay play)
        {
            if (now - _killAt > BurstWindow)
                _unheardKills = 0;
            _killAt = now;
            if (_unheardKills >= BurstKills && TryStart(SoundCue.KillBurst, now, 0f, 0f, out play))
            {
                _unheardKills = 0;
                return true;
            }
            if (TryStart(SoundCue.Kill, now, 0f, (1f - Clamp01(strength)) * -9f, out play))
                return true;
            _unheardKills++;
            return false;
        }

        // A drop taken: gold, experience, or both - then the coin and the shard take turns along the streak. A pickup that
        // cannot sound yet waits its turn (TryNext), up to MaxWaiting of them.
        public bool TryPickup(bool gold, bool experience, double now, out SoundPlay play)
        {
            play = default;
            if (!gold && !experience)
                return false;
            bool coin = gold && (!experience || ((_streak + Waiting) & 1) == 0);
            if (Waiting == 0 && PickupIsDue(now))
                return PlayPickup(coin, now, out play);
            if (Waiting >= MaxWaiting)
                return false;
            if (coin)
                _waitingCoins++;
            else
                _waitingShards++;
            return false;
        }

        // The next waiting pickup, when its turn has come. Ask until it answers no.
        public bool TryNext(double now, out SoundPlay play)
        {
            play = default;
            if (Waiting == 0 || !PickupIsDue(now))
                return false;
            bool coin = _waitingCoins > 0 && (_waitingShards == 0 || (_streak & 1) != 0);
            if (coin)
                _waitingCoins--;
            else
                _waitingShards--;
            return PlayPickup(coin, now, out play);
        }

        private bool PickupIsDue(double now) =>
            now - _pickupAt >= (_streak >= CoinSteps.Length - 1 ? TopGap : SoundBook.Of(SoundCue.Coin).Gap);

        private bool PlayPickup(bool coin, double now, out SoundPlay play)
        {
            _streak = now - _streakAt > StreakSeconds ? 0 : _streak + 1;
            _streakAt = now;
            _pickupAt = now;
            int[] steps = coin ? CoinSteps : ShardSteps;
            int step = _streak < steps.Length ? _streak : steps.Length - StreakLoop + (_streak - steps.Length) % StreakLoop;
            return TryStart(coin ? SoundCue.Coin : SoundCue.Shard, now, steps[step], 0f, out play);
        }

        private bool TryStart(SoundCue cue, double now, float semitones, float level, out SoundPlay play)
        {
            play = default;
            SoundSpec spec = SoundBook.Of(cue);
            bool crowd = spec.Category == SoundCategory.Crowd;
            if (now - _last[(int)cue] < (crowd ? spec.Gap * (1f + CrowdBusy(now)) : spec.Gap))
                return false;
            int voice = VoiceFor(spec, now);
            if (voice < 0)
                return false;

            int variant = 0;
            if (spec.Variants > 1)
            {
                // Never the same one twice running.
                int before = _lastVariant[(int)cue];
                variant = (int)(Next() * (before < 0 ? spec.Variants : spec.Variants - 1));
                if (before >= 0 && variant >= before)
                    variant++;
                _lastVariant[(int)cue] = variant;
            }
            level += spec.LevelDb;
            if (spec.LevelJitterDb > 0f)
                level += (Next() * 2f - 1f) * spec.LevelJitterDb;
            if (spec.PitchJitter > 0f)
                semitones += (Next() * 2f - 1f) * spec.PitchJitter;
            if (crowd)
            {
                _heat = CrowdHeat(now) + 1f;
                _heatAt = now;
                level += CrowdHushDb * CrowdBusy(now);
            }
            float pitch = semitones == 0f ? 1f : (float)Math.Pow(2.0, semitones / 12.0);
            float seconds = _seconds[(int)cue][variant] / pitch;
            // On the clip's own clock: a tell begun while the run stands begins with the run.
            double start = ClockOf(cue, now);
            _voices[voice] = new Voice { Cue = cue, Start = start, End = start + seconds, Used = true };
            _last[(int)cue] = now;
            if (spec.DuckDb < 0f)
                Duck(spec, now, spec.DuckSeconds > 0f ? spec.DuckSeconds : seconds);
            play = new SoundPlay(cue, variant, voice, Math.Min(1f, SoundBook.Gain(level)), pitch);
            return true;
        }

        private float CrowdHeat(double now) => (float)(_heat * Math.Exp(-(now - _heatAt) / CrowdMemory));

        // How busy the crowd has been, 0 to 1.
        private float CrowdBusy(double now) => Math.Min(1f, CrowdHeat(now) / CrowdFull);

        // A voice of the cue's own category: its own oldest when it already has all it may (never the crowd's, which waits), a
        // free one, or a lesser one's. A danger takes the least of the dangers whatever it is, so it always has one.
        private int VoiceFor(SoundSpec spec, double now)
        {
            int first = SoundBook.FirstVoiceOf(spec.Category);
            int end = first + SoundBook.VoicesOf(spec.Category);
            int own = 0, oldest = -1, free = -1, least = -1;
            for (int i = first; i < end; i++)
            {
                if (!Rings(i, now))
                {
                    if (free < 0)
                        free = i;
                    continue;
                }
                if (_voices[i].Cue == spec.Cue)
                {
                    own++;
                    if (oldest < 0 || _voices[i].Start < _voices[oldest].Start)
                        oldest = i;
                }
                int priority = SoundBook.Of(_voices[i].Cue).Priority;
                int lowest = least < 0 ? int.MaxValue : SoundBook.Of(_voices[least].Cue).Priority;
                if (priority < lowest || (priority == lowest && _voices[i].End < _voices[least].End))
                    least = i;
            }
            if (own >= spec.MaxVoices)
                return spec.Category == SoundCategory.Crowd ? -1 : oldest;
            if (free >= 0)
                return free;
            int taken = SoundBook.Of(_voices[least].Cue).Priority;
            if (spec.Category == SoundCategory.Danger || taken < spec.Priority ||
                (taken == spec.Priority && spec.Category != SoundCategory.Crowd))
                return least;
            return -1;
        }

        private bool Rings(int voice, double now) => _voices[voice].Used && _voices[voice].End > ClockOf(_voices[voice].Cue, now);

        // What the cue's clip has reached: the run's clock while the run is frozen, for a cue that freezes with it.
        private double ClockOf(SoundCue cue, double now) => _frozen && SoundBook.Of(cue).FreezesWithRun ? _frozenAt : now;

        public bool IsRinging(SoundCue cue, double now)
        {
            for (int i = 0; i < _voices.Length; i++)
                if (_voices[i].Cue == cue && Rings(i, now))
                    return true;
            return false;
        }

        // The moment is off (a mark withdrawn, the finger lifted): the voice to stop, or -1 when it no longer rings.
        public int Stop(SoundCue cue, double now)
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Cue != cue || !Rings(i, now))
                    continue;
                _voices[i].Used = false;
                if (SoundBook.Of(cue).DuckDb < 0f)
                    _duckEnd = Math.Min(_duckEnd, now);
                return i;
            }
            return -1;
        }

        // The run stands still (a choice, the pause) or goes on: the tells and blows stop where they are and go on from there.
        public void SetFrozen(bool frozen, double now)
        {
            if (frozen == _frozen)
                return;
            if (frozen)
            {
                _frozen = true;
                _frozenAt = now;
                return;
            }
            double stood = now - _frozenAt;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (!_voices[i].Used || !SoundBook.Of(_voices[i].Cue).FreezesWithRun)
                    continue;
                if (_voices[i].End > _frozenAt)
                    _voices[i].End += stood;
            }
            if (_duckFreezes && _duckEnd > _frozenAt)
                _duckEnd += stood;
            _frozen = false;
        }

        private void Duck(SoundSpec spec, double now, float seconds)
        {
            StepDuck(now);
            // One that waits with the run is not over, however long the run has stood.
            bool over = (_frozen && _duckFreezes ? _frozenAt : now) >= _duckEnd;
            if (!over && spec.DuckDb > _duckTo)
                return;
            double end = ClockOf(spec.Cue, now) + seconds;
            _duckEnd = over ? end : Math.Max(_duckEnd, end);
            _duckTo = spec.DuckDb;
            _duckedBy = spec.Category;
            _duckFreezes = spec.FreezesWithRun;
        }

        private void StepDuck(double now)
        {
            float passed = (float)Math.Max(0.0, now - _duckAt);
            _duckAt = now;
            float target = now < _duckEnd ? _duckTo : 0f;
            _duck = target < _duck ? Math.Max(target, _duck - DuckDown * passed) : Math.Min(target, _duck + DuckUp * passed);
        }

        // What a category's voices are multiplied by now. The one that ducks does not duck itself.
        public float DuckGain(SoundCategory category, double now)
        {
            StepDuck(now);
            float share = category == _duckedBy ? 0f : SoundBook.DuckShare(category);
            return _duck == 0f || share == 0f ? 1f : SoundBook.Gain(_duck * share);
        }

        // The floor's loop stands back as the crowd does.
        public float AmbientDuckGain(double now)
        {
            StepDuck(now);
            return _duck == 0f ? 1f : SoundBook.Gain(_duck);
        }

        // Nothing rings, waits or stands back: whoever plays this may sleep until the next cue.
        public bool IsQuiet(double now)
        {
            if (Waiting > 0)
                return false;
            StepDuck(now);
            if (_duck != 0f || now < _duckEnd)
                return false;
            for (int i = 0; i < _voices.Length; i++)
                if (Rings(i, now))
                    return false;
            return true;
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;

        // Xorshift, 0 up to but not 1.
        private float Next()
        {
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return (_random >> 8) / 16777216f;
        }
    }
}
