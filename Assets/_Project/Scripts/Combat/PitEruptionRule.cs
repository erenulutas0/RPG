using System;
using Cryptforge.Art;

namespace Cryptforge.Combat
{
    // The foundry's furnace pit erupts (2026-10-24): every Period seconds of fighting molten metal spills over the
    // pit's rim, after a Warning in which the rim's danger band glows. Everything standing within Reach of the pit's edge
    // when it spills is burnt - the hero for HeroShare of its maximum health, each enemy for EnemyShare of its own - so a
    // hero who draws a pack to the rim and steps out of the band in time uses the pit as a weapon. Through the warning the
    // glowing slag holds every enemy standing in the band where it is (the hero walks free): without the hold the pack
    // simply followed the hero out, and a device run that lured to the rim on every fight burnt enemies on 2 of 17 spills
    // (2026-10-25). Pure, so the band and the clock can be tested without a scene.
    public static class PitEruptionRule
    {
        public const float Period = 7f;
        public const float Warning = 1.5f;
        // Design units beyond the hole's edge: the hero keeps .6 off it, so the band is 2.4 wide where the hero can stand.
        // It was 2: a pack forms up round a hero on the rim on the hero's far side, out of a band that narrow, and the
        // autopilot's lured fights burnt nothing after floor 1's first rooms (2026-10-25).
        public const float Reach = 3f;
        public const float HeroShare = .1f;
        // Floor 1's spill takes half of it: most of the pit's deaths were floor 1's, and a first spill should sting and be
        // survived (docs/77 section 4, read with the softer gate bosses in docs/82 section 9.6).
        public const float FloorOneHeroShare = .05f;
        public const float EnemyShare = .4f;
        // The gate boss is chipped, not felled: at EnemyShare two spills lured to the rim took 80% of the Warden and the
        // autopilot's fights ended a frame after 38% (docs/41, 2026-10-26).
        public const float BossShare = .05f;

        // Every floor's after the first.
        public static readonly PitEruptionTuning AsBuilt = new PitEruptionTuning(Warning, HeroShare);
        // Floor 1's: the same glow, half the harm. The scene and the simulation both read it through On.
        public static readonly PitEruptionTuning FloorOne = new PitEruptionTuning(Warning, FloorOneHeroShare);

        public static PitEruptionTuning On(int floor, PitEruptionTuning floorOne) => floor == 1 ? floorOne : AsBuilt;

        // How far a floor point lies outside the pit's square hole, in design units (0 inside it).
        public static float DistanceOutside(float floorX, float floorY)
        {
            FoundryMap.ToDesign(floorX, floorY, out float u, out float v);
            float du = Math.Max(0f, Math.Max(FoundryMap.PitWest - u, u - FoundryMap.PitEast));
            float dv = Math.Max(0f, Math.Max(FoundryMap.PitSouth - v, v - FoundryMap.PitNorth));
            return (float)Math.Sqrt(du * du + dv * dv);
        }

        public static bool InBand(float floorX, float floorY) => DistanceOutside(floorX, floorY) <= Reach;
    }

    // What one floor's spill gives and takes from the hero: how long the band glows before it, and its share of the hero's
    // maximum health. The period, the band and what the enemies lose are every floor's alike.
    public readonly struct PitEruptionTuning
    {
        public float Warning { get; }
        public float HeroShare { get; }

        public PitEruptionTuning(float warning, float heroShare)
        {
            if (!(warning > 0f && warning < PitEruptionRule.Period))
                throw new ArgumentOutOfRangeException(nameof(warning));
            if (!(heroShare >= 0f && heroShare <= 1f))
                throw new ArgumentOutOfRangeException(nameof(heroShare));
            Warning = warning;
            HeroShare = heroShare;
        }
    }

    // The eruption clock: it runs only while a fight is on.
    public sealed partial class PitEruptionClock
    {
        public float Seconds { get; private set; }
        // The floor's own, set by whoever steps the clock on every frame, so a resumed climb needs none of it stored.
        public PitEruptionTuning Tuning { get; set; } = PitEruptionRule.AsBuilt;
        public bool IsWarning => Seconds >= PitEruptionRule.Period - Tuning.Warning;
        // How far through the warning the clock is, 0 before it and 1 at the spill.
        public float WarningProgress =>
            Math.Max(0f, Math.Min(1f, (Seconds - (PitEruptionRule.Period - Tuning.Warning)) / Tuning.Warning));

        // What the spill takes from a hero of this maximum standing in the band, before its armour.
        public float HeroBurn(float maximum) => maximum * Tuning.HeroShare;

        public void Reset() => Seconds = 0f;

        // A frame with no fight to run the clock - nothing standing, a swarm room, the run over (PitEruptionService.IsRunning
        // false). The glow goes with the fight, so a stop inside the warning starts the warning over, whole, for when the
        // fight comes back; before the warning the clock keeps its time. It kept its progress: the last enemy fell 1.4 s
        // into the 1.5 s warning, the glow went, and the next spawn brought the band back at 93 % to spill 0.1 s later on a
        // hero who never saw it come (the review of 2026-12-04). One body for the scene and the simulation.
        public void Stop()
        {
            if (IsWarning)
                Seconds = PitEruptionRule.Period - Tuning.Warning;
        }

        // One frame of a fight; true on the frame the pit spills.
        public bool Step(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            Seconds += deltaTime;
            if (Seconds < PitEruptionRule.Period)
                return false;
            Seconds -= PitEruptionRule.Period;
            return true;
        }
    }
}
