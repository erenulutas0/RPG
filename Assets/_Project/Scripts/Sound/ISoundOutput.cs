namespace Cryptforge.Sound
{
    // What SoundStage plays through: the AudioSource pool (SoundPlayer) on the phone, a list in a test.
    public interface ISoundOutput
    {
        // A clip's length at its own pitch; 0 for one that is missing, which is then never heard.
        float SecondsOf(SoundCue cue, int variant);
        void Play(SoundPlay play);
        void Stop(int voice);
        // One frame of the levels: each category's, and the floor's loop's (null for none), the player's volume in both.
        void SetLevels(float crowd, float reward, float hero, float danger, float ui, float ambient);
        void SetAmbient(string resource);
        void SetFrozen(bool frozen);
        void Silence();
    }
}
