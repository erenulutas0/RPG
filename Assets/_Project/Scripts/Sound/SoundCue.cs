namespace Cryptforge.Sound
{
    // Who a sound speaks for, which is how it is mixed (docs/85 section 3): each category has its own voices, so no crowd can
    // take a voice a danger needs, and a louder one ducks the quieter.
    public enum SoundCategory
    {
        Crowd = 0,
        Reward = 1,
        Hero = 2,
        Danger = 3,
        Interface = 4
    }

    // The moments that make a sound (docs/85 section 2). SoundBook says how each one plays.
    public enum SoundCue
    {
        HitBlade,
        HitHeavy,
        HitEmber,
        Crit,
        Kill,
        // Many falling at once: one bigger fall in place of the ones the ear could not count.
        KillBurst,

        Coin,
        Shard,
        Chest,
        LevelUp,
        CardPick,
        NewWeapon,
        GateOpen,

        SkillReady,
        HeroHurt,
        LowHealth,
        // One for each AbilityKind (SoundBook.CastOf).
        CastBurst,
        CastGuard,
        CastRush,
        CastVent,
        CastSigil,
        CastWard,
        CastDash,
        CastFlurry,
        CastRiposte,
        CastOverclock,
        CastBarrage,
        CastAnchor,
        CastGroundbreak,
        CastHalo,
        CastFlare,
        CastVolley,
        CastScatter,

        // A tell starts as the mark goes down and ends as the blow lands: its clip is its telegraph's length.
        TellWarden,
        TellRegent,
        TellMyrr,
        TellAstronomer,
        TellNine,
        TellBell,
        TellNineBreath,
        TellAsh,
        TellPit,
        SlamWarden,
        SlamRegent,
        SlamMyrr,
        SlamAstronomer,
        SlamNine,
        BellToll,
        PitErupt,
        BossReveal,
        BossEnrage,
        BossFall,

        Tap,
        AnvilHold,
        AnvilStrike,
        AnvilSuccess,
        AnvilMiss,
        Defeat,
        Victory
    }
}
