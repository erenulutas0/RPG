namespace Cryptforge.Combat
{
    // Phase Dash, the Riftblade's skill 1 (docs/46 section 2, built 2026-12-06; AbilityKind.Dash): Length floor units in
    // TravelSeconds along the stick's heading - or the last heading walked with no finger down - walls sliding or stopping
    // it as they do the walk (HeroDash, the Shield Rush's one body); for GuardSeconds from its first step every hit on the
    // hero is turned away (HealthState.SetGuarded: an enemy's strike, the gate boss's blow, the pit's spill). It deals
    // nothing, and runs on its cooldown alone; its travel is walking, so it feeds Quicksilver Stride (MomentumRule).
    //
    // The travel's numbers live on Ability_PhaseDash.asset (_amount the length, _duration the travel, _cooldown) as every
    // skill's do; the ones restated here are the simulation's and the autopilot's, which FoundrySimulationSceneValueTests
    // hold to the asset. The guard is a rule of the kind, not of the asset.
    public static class PhaseDashRule
    {
        public const float Length = 3f;
        public const float TravelSeconds = .2f;
        public const float GuardSeconds = .3f;
        public const float CooldownSeconds = 9f;

        // The autopilot's two dash rules (docs/46 section 3 step 6), one body for the simulation's pilot and the scene's
        // DevelopmentAutopilot. The late escape presses as the gate boss's blow comes due within the guard less a frame
        // (SkillFootwork.BlowDueWithin with GuardSeconds: the press is taken at the next walk step). Out of a surround:
        // SurroundCount or more enemies within their own reach of the hero and the hero under SurroundHealth of its maximum -
        // a dash along the kite's heading.
        public const int SurroundCount = 4;
        public const float SurroundHealth = .5f;

        public static bool Surrounded(int withinTheirReach, float health, float maximum) =>
            withinTheirReach >= SurroundCount && health < maximum * SurroundHealth;

        // The gate boss's mark round the hero is left this far from its centre, as the autopilot escapes the Warden's circle
        // (WardenRule.SlamRadius and its margin).
        public const float MarkReach = WardenRule.SlamRadius + .6f;

        // run_end's dash_hold_sec (docs/46 step 7): a frame of the gate boss's telegraph spent at its feet with the dash
        // ready - the hero inside the mark's reach (squared floor distance to its centre) and the boss within the Daggers'
        // reach - the hold a player makes by hand and the autopilot's late escape makes through the telegraph. The caller
        // reads the dash ready and the mark down.
        public static bool HoldsAtTheFeet(float toMarkSquared, float toBossSquared, float daggersReach) =>
            toMarkSquared < (float)(MarkReach * MarkReach) && toBossSquared <= (float)(daggersReach * daggersReach);
    }
}
