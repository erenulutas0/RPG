namespace Cryptforge.Core
{
    // docs/69's unlock feats over one run (HeroUnlock.FeatDone, read as a floor is cleared): the Warden's slams that came down
    // on the hero, the strikes that felled three or more, and the unlock floor's elite leaders felled within HeroUnlock.
    // SwiftEliteSeconds of their wave walking in. CombatSetup counts them (WatchUnlockFeats). A climb's checkpoint carries them: a feat is the
    // run's, and the floor that asks for it may be cleared after a resume (docs/75 section 16).
    public sealed class UnlockFeats
    {
        public int SlamsTaken { get; private set; }
        public int ThreeKillStrikes { get; private set; }
        public int SwiftElites { get; private set; }

        public void TookSlam() => SlamsTaken++;

        // A strike of the hero's whose own landings felled this many.
        public void Struck(int felled)
        {
            if (HeroUnlock.IsThreeKillStrike(felled))
                ThreeKillStrikes++;
        }

        // An elite leader felled this many seconds after its wave walked in.
        public void FelledElite(float seconds)
        {
            if (HeroUnlock.IsSwiftElite(seconds))
                SwiftElites++;
        }

        public bool Done(HeroUnlockFeat feat) => HeroUnlock.FeatDone(feat, SlamsTaken, ThreeKillStrikes, SwiftElites);

        internal ClimbStateData.FeatsData CaptureClimb() => new ClimbStateData.FeatsData
        {
            slamsTaken = SlamsTaken, threeKillStrikes = ThreeKillStrikes, swiftElites = SwiftElites
        };

        internal void RestoreClimb(ClimbStateData.FeatsData data)
        {
            SlamsTaken = ClimbBits.Count(data.slamsTaken);
            ThreeKillStrikes = ClimbBits.Count(data.threeKillStrikes);
            SwiftElites = ClimbBits.Count(data.swiftElites);
        }
    }
}
