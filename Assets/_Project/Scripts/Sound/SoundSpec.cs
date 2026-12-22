namespace Cryptforge.Sound
{
    // How one cue plays. The clips of a category are equally loud (Tools/Audio), so LevelDb alone is the mix.
    public sealed class SoundSpec
    {
        public SoundCue Cue { get; internal set; }
        public SoundCategory Category { get; internal set; }
        // Resources/Sound/<Clip>_1 ... _<Variants>.
        public string Clip { get; internal set; }
        public int Variants { get; internal set; } = 1;
        public float LevelDb { get; internal set; }
        // Within its category a higher one takes a lower one's voice when none is free.
        public int Priority { get; internal set; }
        // The least time between two of it, and how many of it may sound together.
        public float Gap { get; internal set; }
        public int MaxVoices { get; internal set; } = 1;
        // Each play is up to this far off its pitch (semitones) and its level (dB), either way: a repeated sound is a machine's.
        public float PitchJitter { get; internal set; }
        public float LevelJitterDb { get; internal set; }
        // While it plays (or for DuckSeconds) the others stand back by this much, by category (SoundBook.DuckShare).
        public float DuckDb { get; internal set; }
        public float DuckSeconds { get; internal set; }
        // It belongs to the run's clock: a tell stands still while the run is frozen and ends with its blow all the same.
        public bool FreezesWithRun { get; internal set; }

        public string PathOf(int variant) => SoundBook.Folder + Clip + "_" + (variant + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
