using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Beaconkeeper, Sable Quill (docs/69; new, the owner's brief of 2026-12-06): the hunter who picks off elites and
    // bosses from range with the Forge Bow, weak in the crowd. Designed and measured in the foundry simulation on
    // 2026-12-06 (docs/69 sections 4 and 5), built in the scene on 2026-12-07 behind development/beaconkeeper.txt (docs/69
    // "Built in the scene": Hero_Beaconkeeper, BeaconkeeperKit, AbilityController's Flare). Every number lives here, each
    // beside the sweep docs/69 measured it in.
    //
    // - The body: MaximumHealth; the foundry's walk.
    // - Beacon, the passive, on the Forge Bow alone (HeroPassive.Beacon): while an elite or the gate boss stands within the
    //   Bow's reach the Bow aims at it - the heaviest of them, the nearest on a tie (Heavier) - and at the nearest enemy
    //   otherwise, as every weapon does (the heaviest of any kind, measured first, left the Mites to bite); and every shot
    //   on the target of its last shot kindles it (KindleState.Shot), a stack a shot up to KindleStacks, each stack
    //   KindleShare more on the shot's landing (KindleExtra, landed after the strike). A shot on another target starts the
    //   stacks over. A gate boss takes BossShare of the extra (OnGateBoss; KindleBossShare), and of the flare's mark below
    //   (MarkBossShare).
    // - Signal Flare, skill 1 (AbilityKind.Flare): a flare on the heaviest enemy within FlareReach - FlareDamage (scaled by
    //   the Bow's build, SkillRule.Scaled) on it and FlareSplashDamage (scaled) on every other enemy within FlareSplash of
    //   it - marked for FlareMarkSeconds: every landing of the hero's weapons on it deals FlareMarkShare more (MarkedDamage,
    //   the extra the ability's work), every FlareCooldown.
    public static class BeaconkeeperRule
    {
        public const string HeroId = "hero_beaconkeeper";

        // The body (docs/69 4.1; swept 80 / 100).
        public const float MaximumHealth = 90f;

        // Beacon (docs/69 4.1; swept stacks 2 / 6, share 0.1 / 0.25, the aim at the nearest).
        public const int KindleStacks = 4;
        public const float KindleShare = .15f;
        // A gate boss takes this share of the kindling's extra and of the flare's mark (docs/69 4.1, as docs/57's skills give
        // a gate boss half their slow and heat; swept 1 / 0).
        public const float BossShare = .5f;
        // The kindling's share and the mark's share on a gate boss apart, each BossShare as built: docs/70 section 17
        // (2026-12-10) measured them as research levers (the simulation kit's BossShare and MarkBossShare;
        // NewHeroesResearch's kindleboss and markboss words). The scene's BeaconkeeperKit reads these two.
        public const float KindleBossShare = BossShare;
        public const float MarkBossShare = BossShare;

        // Signal Flare, skill 1 (docs/69 4.1; swept mark 0.15 / 0.5, cooldown 9 / 16): its asset's numbers as the simulation
        // restates them.
        public const float FlareDamage = 25f;
        public const float FlareReach = 7f;
        public const float FlareSplash = 2f;
        public const float FlareSplashDamage = 10f;
        public const float FlareMarkSeconds = 5f;
        public const float FlareMarkShare = .3f;
        public const float FlareCooldown = 12f;
        // The pilot presses it on an elite or the gate boss within FlareReach, or with this many enemies within it.
        public const int FlareCrowd = 3;

        // Piercing Volley, skill 2 (docs/69 4.2; built 2026-12-08 behind development/beaconkeeper.txt and skills.txt, docs/69
        // section 12; AbilityKind.PiercingVolley, Ability_PiercingVolley): a heavy arrow through the whole line - VolleyDamage
        // (the Bow's 25 x 2.5, scaled by its build) to every enemy within VolleyWidth of a VolleyLength line toward the
        // heaviest elite or gate boss within it (one capsule at the press, SkillRule.OnPath), every VolleyCooldown.
        public const float VolleyDamage = 62.5f;
        public const float VolleyWidth = .6f;
        public const float VolleyLength = 7f;
        public const float VolleyCooldown = 14f;

        // Scatter Shot, skill 3 (docs/69 4.3; built as Piercing Volley; AbilityKind.ScatterShot, Ability_ScatterShot): a ring
        // of arrows round her - every enemy within ScatterReach takes ScatterDamage (scaled) and walks ScatterSlow slower for
        // ScatterSeconds (a gate boss half of it, SkillRule.SlowOn), every ScatterCooldown. docs/69 5.8 measured it the answer
        // to her weakness in the crowd: the standing cohort's climb 176 of 200 against 128 without it. The timing pilot presses
        // it with SkillFootwork.SigilCrowd enemies within its reach or out of a surround (SkillFootwork.Scatters).
        public const float ScatterDamage = 25f;
        public const float ScatterReach = 3f;
        public const float ScatterSlow = .5f;
        public const float ScatterSeconds = 2f;
        public const float ScatterCooldown = 16f;

        // What a gate boss takes of the Forge Bow and of her skills 1-3 (docs/82 section 9, its candidate C): her gate fights
        // were the shortest of the six heroes', under the 45-65 s band on every floor even with the bosses' longer health.
        // - SignatureBossShare is the Bow's own share on a gate boss, on top of the gear's (WeaponLoadout.ShareOf, as the
        //   Sword's 1.5 is handed), so each shot carries it and so does what the Beacon and the mark read from a landing. The
        //   scene's BeaconkeeperKit.TakeUp and the simulation's BuildKit hand it over.
        // - SkillsBossShare is Signal Flare's, its splash's, Piercing Volley's and Scatter Shot's, through OnGateBoss: the
        //   scene's AbilityController (Flare, Throw, Scatter) and the simulation's one damage path.
        // Her other weapons, burns and the pit deal a gate boss what they always did.
        public const float SignatureBossShare = .75f;
        public const float SkillsBossShare = .75f;

        // What a kindled shot deals on top of its landing: the landing times stacks x share, landed on the shot's own target
        // after the strike (the Bow's work, no landing of its own). One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float KindleExtra(float landing, int stacks, float share) => landing * (stacks * share);

        // Signal Flare's splash on each enemy round its target: the splash's damage times the first weapon's build scale
        // (SkillRule.Scaled(1, its damage, its base)). One body, never inlined, for the scene's AbilityController and the
        // simulation's Flare.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Splash(float damage, float scale) => damage * scale;

        // A landing on a flare-marked enemy: times 1 + share. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float MarkedDamage(float landing, float share) => landing * (1f + share);

        // The kindling's extra, the mark's share or a skill's damage on what it lands on: all of it, or share of it on a gate
        // boss. One body, never inlined, for the scene and the simulation.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float OnGateBoss(float amount, bool gateBoss, float share) => gateBoss ? amount * share : amount;

        // The Beacon's aim: whether a candidate of this maximum health at this squared distance is preferred to the best so
        // far (none: any is) - more maximum health, or as much and nearer. Targeting.Acquire's walk, with the weight first.
        public static bool Heavier(float maximum, float distanceSquared, bool any, float bestMaximum, float bestDistanceSquared) =>
            !any || maximum > bestMaximum || (maximum == bestMaximum && distanceSquared < bestDistanceSquared);

        // Whether the pilot presses Signal Flare.
        public static bool FlaresNow(bool heavyWithinReach, int crowdWithinReach) =>
            heavyWithinReach || crowdWithinReach >= FlareCrowd;
    }

    // The Bow's kindling: the target of its last shot and the stacks on it. One a run of the Beaconkeeper; the scene's Bow
    // view reads Stacks for its string's glow.
    public sealed partial class KindleState
    {
        private object _target;

        public int Cap { get; }
        public int Stacks { get; private set; }
        // Over the run: the shots that carried a stack, and the most stacks reached.
        public int KindledShots { get; private set; }

        public KindleState(int cap = BeaconkeeperRule.KindleStacks)
        {
            if (cap < 0)
                throw new ArgumentOutOfRangeException(nameof(cap));
            Cap = cap;
        }

        // A shot of the Bow on target: the stacks it carries - 0 on a new target, one more than the last shot's on the same
        // target, up to Cap.
        public int Shot(object target)
        {
            if (target != null && ReferenceEquals(target, _target))
                Stacks = Math.Min(Cap, Stacks + 1);
            else
            {
                _target = target;
                Stacks = 0;
            }
            if (Stacks > 0)
                KindledShots++;
            return Stacks;
        }
    }
}
