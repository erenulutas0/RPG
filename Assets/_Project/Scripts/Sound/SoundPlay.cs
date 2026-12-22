namespace Cryptforge.Sound
{
    // One play the director allowed: start this clip on this voice, cutting whatever still rings there.
    public readonly struct SoundPlay
    {
        public SoundCue Cue { get; }
        public int Variant { get; }
        // Of SoundBook.VoiceCount.
        public int Voice { get; }
        // Linear; the duck and the player's volume go on top (SoundDirector.DuckGain).
        public float Volume { get; }
        public float Pitch { get; }

        public SoundPlay(SoundCue cue, int variant, int voice, float volume, float pitch)
        {
            Cue = cue;
            Variant = variant;
            Voice = voice;
            Volume = volume;
            Pitch = pitch;
        }
    }
}
