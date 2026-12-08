namespace Cryptforge.Combat
{
    // The Riftblade's skills 2 and 3 (docs/46 "Skills 2 and 3 for Nix", proposed and measured 2026-12-06; built 2026-12-09
    // behind development/nix.txt and development/skills.txt, docs/46 section 9). Skill 2 opens at floor 2's first clear,
    // skill 3 at floor 3's, the Forge forging each as docs/57's (300 and 500 gold).
    // - Quicksilver Flurry (AbilityKind.QuicksilverFlurry, Ability_QuicksilverFlurry): for FlurrySeconds every strike of the
    //   weapon that carries Quicksilver Stride (the Daggers) takes the primed crit, and so opens a wound, every
    //   FlurryCooldown. No damage of its own: it scales with the build through the Daggers. The window is the skill's own
    //   seconds (AbilityRuntime.IsActive), read by the stride in the strike (MomentumState.Flurry, PrimeForFlurry, inside
    //   WeaponRuntime.TryAttack) - one body for the scene's AttackController and the simulation's HeroAttacks.
    // - Mirror Riposte (AbilityKind.MirrorRiposte, Ability_MirrorRiposte): for RiposteSeconds every hit on the hero is
    //   turned away as by Phase Dash's guard (HealthState.SetGuarded at the walk step, Guarded) and its striker takes a
    //   wound of RiposteWoundShare of the hit (BleedRule.WoundOf; the asset's Amount), every RiposteCooldown. A hit both
    //   guards hold is the dash's (TurnedByRiposte), as the research counted it.
    // The numbers live on the two assets as every skill's do; the ones restated here are the simulation's and the
    // autopilot's, which FoundrySimulationSceneValueTests hold to the assets.
    public static class RiftbladeSkillRule
    {
        public const string HeroId = "hero_riftblade";

        public const float FlurrySeconds = 3f;
        public const float FlurryCooldown = 20f;
        // The reach Flurry's ring shows: the Daggers' 2.2 in the Riftblade's hands (RiftbladeReachRule). Its pilot reads the
        // Daggers' reach as the run has it (SkillFootwork.ReachOf with the stride's reach).
        public const float FlurryReach = 2.2f;

        public const float RiposteSeconds = 1.2f;
        public const float RiposteCooldown = 18f;
        public const float RiposteWoundShare = .6f;
        // The crowd's reach its clumsy pilot reads (SkillFootwork.CrowdReach).
        public const float RiposteReach = 2f;

        // Whether every hit on the hero is turned away this frame: the dash's guard (HeroDash.Guarded) or the riposte's
        // window (its skill's seconds). riposte null: no Mirror Riposte this run.
        public static bool Guarded(bool dashGuarded, AbilityRuntime riposte) =>
            dashGuarded || (riposte != null && riposte.IsActive);

        // Whether a hit the guard turned was the riposte's: its window holds and the dash's guard does not.
        public static bool TurnedByRiposte(AbilityRuntime riposte, bool dashGuarded) =>
            riposte != null && riposte.IsActive && !dashGuarded;
    }
}
