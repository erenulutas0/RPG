using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The floor's danger on its clock, docs/67's redesign of the overrun (research lever, development/progression.txt in the
    // scene, FoundryLevers.Progression in the simulation; off, nothing reads it and HordeClock alone grows the horde).
    //
    // The owner's session of 2026-12-06 (docs/67 section 1): past HordeClock.TargetSeconds the horde paid nothing and its
    // health and damage jumped a step every OvertimeStepSeconds, so a slow player went four minutes without a level and the
    // last third of the run held no growth. The owner asked for Megabonk's rule instead: the player may stay as long as they
    // can and farm, and the world gets harder as time passes. So the anti-farm safety moves from "no pay" to "rising danger":
    //
    // - Inside the knee (KneeSeconds, the overrun's moment) the horde grows as HordeClock grows it today - health, damage, the
    //   crowd it aims for and how fast it fills, linearly from the floor's first second - so a floor played at today's pace
    //   meets today's horde.
    // - Past the knee it keeps growing, now without a seam: health and damage climb a factor every StepSeconds - gentle at
    //   first and steeper each step (HealthStep + HealthStepRise x k) - interpolated within each step so no second is a
    //   jump; the crowd's target climbs to the scene's cap and
    //   the fill rate to FillRate over CrowdSeconds; and a share of the walkers are champions - ChampionHealth times the
    //   health, ChampionDamage the damage, ChampionExperience the experience - rising ChampionPermillePerMinute a minute to
    //   ChampionPermilleCap.
    // - The gate's opening holds the curve (HoldsAtGate, HordeDirector.DangerSeconds) at the later of its moment and the
    //   knee: the boss is fought at the danger the player left the floor at.
    // - The horde always pays its experience (Pays): staying is a choice the player makes while they survive it.
    // - The HUD reads Level: one rank each KneeSeconds / InTimeLevels inside the knee, one more each LevelSeconds past it.
    //
    // Every number is a field so the simulation can sweep it; a new FloorDanger() holds the proposal (docs/67 section 7),
    // which the scene plays. Every product a spawn reads comes out of one body that is never inlined, the steps by repeated
    // multiplication (never Math.Pow), and every float that becomes an integer is cast to float first, because the Editor's
    // Mono reckons floats wider than .NET (docs/21's targeting divergence, the movement budget's lesson).
    public sealed class FloorDanger
    {
        // Where the curve steepens: the overrun's moment, HordeClock.TargetSeconds.
        public float KneeSeconds = HordeClock.TargetSeconds;
        // Inside the knee, how much each grows by it, as a share of its value at the floor's first second: HordeClock's own.
        public float HealthGrowth = HordeClock.HealthGrowth;
        public float DamageGrowth = HordeClock.DamageGrowth;
        public float TargetGrowth = HordeClock.TargetGrowth;
        public float RateGrowth = HordeClock.RateGrowth;
        // Past the knee: every StepSeconds a walker has a step's factor times the health and the damage of one a step before,
        // continuous within the step. The k-th step's factor (from 0) is HealthStep + HealthStepRise x k (DamageStep +
        // DamageStepRise x k): gentle at first, so a stay of a few minutes is a choice, and steeper each step after, so a
        // long one is not. With the rises at 0 the steps are HordeClock's own kind (1.16 and 1.1 there).
        public float StepSeconds = 15f;
        public float HealthStep = 1.05f;
        public float HealthStepRise = .005f;
        public float DamageStep = 1.03f;
        public float DamageStepRise = .004f;
        // Past the knee the crowd's target climbs from the knee's to the cap, and the fill rate from the knee's to FillRate,
        // over CrowdSeconds.
        public float CrowdSeconds = 180f;
        public float FillRate = HordeClock.OvertimeRate;
        // Champions, in walkers a thousand: none inside the knee, ChampionPermillePerMinute more each minute past it, at most
        // ChampionPermilleCap.
        public int ChampionPermillePerMinute = 40;
        public int ChampionPermilleCap = 200;
        public float ChampionHealth = 3f;
        public float ChampionDamage = 1.5f;
        public int ChampionExperience = 5;
        // The gate's opening holds the curve (HordeDirector.DangerSeconds) at the later of its moment and the knee: the boss is
        // fought at the danger the player chose to leave the floor at, and the stay's price is paid before the gate, not
        // twice; a gate opened inside the knee climbs on to it, as today's clock does.
        public bool HoldsAtGate = true;
        // The HUD's danger ranks: InTimeLevels inside the knee (rank 0 at the floor's first second), then one each
        // LevelSeconds past it.
        public int InTimeLevels = 4;
        public float LevelSeconds = 60f;
        // Steps stop counting here, so a floor left running for hours never overflows a float.
        public const int MaxSteps = 400;

        public FloorDanger Copy() => (FloorDanger)MemberwiseClone();

        public bool IsPastKnee(float seconds) => seconds >= KneeSeconds;

        // The horde pays its experience at every second of the floor: the overrun is danger, not a stop on the pay
        // (HordeClock.PaysExperience is today's rule, which this replaces under the lever).
        public bool Pays(float seconds) => true;

        // Seconds past the knee; zero before it.
        public float PastKnee(float seconds)
        {
            Check(seconds);
            return seconds > KneeSeconds ? seconds - KneeSeconds : 0f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public float HealthMultiplier(float seconds) => Grown(seconds, HealthGrowth) * Climb(seconds, HealthStep, HealthStepRise);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public float DamageMultiplier(float seconds) => Grown(seconds, DamageGrowth) * Climb(seconds, DamageStep, DamageStepRise);

        // The crowd the director aims for, as HordeRule.EffectiveTarget with the floor's clock: the boss room keeps its plain
        // target so the boss can still be read; inside the knee the state's crowd grown linearly, then the kill ratio's
        // boost; past it that climbs to the cap over CrowdSeconds. Never above the cap.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int EffectiveTarget(HordeState state, int killsInWindow, int spawnsInWindow, int cap, float seconds)
        {
            int target = HordeRule.EffectiveTarget(state, killsInWindow, spawnsInWindow, cap);
            Check(seconds);
            if (state == HordeState.Boss)
                return target;
            float ratio = killsInWindow / (float)Math.Max(1, spawnsInWindow);
            if (ratio > 1f)
                ratio = 1f;
            float grown = (float)(HordeRule.TargetByState[(int)state] * Grown(seconds, TargetGrowth));
            float boosted = (float)(grown * (1f + HordeRule.ReactiveShare * ratio));
            float past = PastKnee(seconds);
            if (past > 0f && boosted < cap)
                boosted = (float)(boosted + (cap - boosted) * Ramp(past));
            int clocked = (int)(boosted + .5f);
            return clocked < cap ? clocked : cap;
        }

        // Spawns a second the horde may fill at: HordeRule.MaxSpawnsPerSecond grown linearly inside the knee, then towards
        // FillRate over CrowdSeconds.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public float SpawnRate(float seconds)
        {
            float rate = (float)(HordeRule.MaxSpawnsPerSecond * Grown(seconds, RateGrowth));
            float past = PastKnee(seconds);
            if (past > 0f && rate < FillRate)
                rate = (float)(rate + (FillRate - rate) * Ramp(past));
            return rate;
        }

        // The least time between two spawns, as HordeClock.SpawnGap: HordeRule.MinSpawnGapSeconds while the rate allows it.
        public float SpawnGap(float seconds)
        {
            float gap = 1f / SpawnRate(seconds);
            return gap < HordeRule.MinSpawnGapSeconds ? gap : HordeRule.MinSpawnGapSeconds;
        }

        // Champions in walkers a thousand at this second.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int ChampionPermille(float seconds)
        {
            float past = PastKnee(seconds);
            if (past <= 0f || ChampionPermillePerMinute <= 0)
                return 0;
            int permille = (int)(float)(past / 60f * ChampionPermillePerMinute);
            return permille < ChampionPermilleCap ? permille : ChampionPermilleCap;
        }

        // Whether the horde's spawn of this ordinal (HordeDirector.Spawn.Ordinal) walks in as a champion at this second: its
        // ordinal hashed to a place in a thousand, under the share. A hash and not a draw, so the director's own stream - and
        // with it every role the horde draws - is the one it would be without champions.
        public bool IsChampion(int ordinal, float seconds)
        {
            if (ordinal < 0)
                throw new ArgumentOutOfRangeException(nameof(ordinal));
            int permille = ChampionPermille(seconds);
            return permille > 0 && Place(ordinal) < permille;
        }

        // A walker's health and damage multiplier, and its experience multiplier, as a champion or not.
        public float ChampionHealthOf(bool champion) => champion ? ChampionHealth : 1f;
        public float ChampionDamageOf(bool champion) => champion ? ChampionDamage : 1f;

        // The experience a horde walker pays: what HordeRule pays for its authored reward (or the caller's own share, as the
        // simulation's research reads it), times ChampionExperience for a champion.
        public int Experience(int paid, bool champion)
        {
            if (paid < 0)
                throw new ArgumentOutOfRangeException(nameof(paid));
            return champion ? paid * ChampionExperience : paid;
        }

        // The rank the HUD shows: 0 at the floor's first second, InTimeLevels at the knee, one more each LevelSeconds past it.
        public int Level(float seconds)
        {
            Check(seconds);
            if (seconds < KneeSeconds)
                return InTimeLevels <= 0 ? 0 : (int)(float)(seconds / KneeSeconds * InTimeLevels);
            int past = (int)(float)((seconds - KneeSeconds) / LevelSeconds);
            return InTimeLevels + (past < MaxSteps ? past : MaxSteps);
        }

        // 1 + growth x the share of the knee the clock has run, as HordeClock.Grown.
        private float Grown(float seconds, float growth)
        {
            Check(seconds);
            float progress = seconds < KneeSeconds ? seconds / KneeSeconds : 1f;
            return 1f + growth * progress;
        }

        // The steps past the knee: the whole steps' factors multiplied in turn - the k-th (step + rise x k) - then the step
        // under way's by the part of it run (1 + (factor - 1) x part), so the curve has no seam.
        private float Climb(float seconds, float step, float rise)
        {
            float past = PastKnee(seconds);
            if (past <= 0f || (step == 1f && rise == 0f))
                return 1f;
            float steps = (float)(past / StepSeconds);
            int whole = (int)steps;
            if (whole >= MaxSteps)
            {
                whole = MaxSteps;
                steps = MaxSteps;
            }
            float value = 1f;
            for (int i = 0; i < whole; i++)
                value *= (float)(step + rise * i);
            float part = steps - whole;
            float next = (float)(step + rise * whole);
            return value * (1f + (next - 1f) * part);
        }

        // How far through CrowdSeconds the clock is past the knee, 0 to 1.
        private float Ramp(float past)
        {
            if (CrowdSeconds <= 0f)
                return 1f;
            float share = (float)(past / CrowdSeconds);
            return share < 1f ? share : 1f;
        }

        // A spawn ordinal's place in a thousand: an integer mix, the same on every runtime.
        public static int Place(int ordinal)
        {
            unchecked
            {
                uint h = (uint)ordinal * 2654435761u;
                h ^= h >> 15;
                h *= 2246822519u;
                h ^= h >> 13;
                return (int)(h % 1000u);
            }
        }

        private static void Check(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds));
        }
    }
}
