using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // What the ability does when fired. Burst strikes every enemy in reach for Damage (the Vanguard's Forge Burst). Vent
    // is the Cinder Arcanist's Crucible Vent (docs/45): every burning enemy in reach spends its Burn stacks at once, and
    // Damage is what each spent stack deals to it and to the enemies beside it (BurnRule.VentDamage). The four after them
    // are docs/57's skills 2 and 3 (SkillRule holds their shared arithmetic): Guard is the Vanguard's Iron Resolve, Amount
    // armour for Duration seconds; Rush its Shield Rush, Amount floor units in Duration seconds along a heading (HeroDash),
    // Damage to every enemy within Radius of the path and a daze; Sigil Ilya's Flame Sigil, a glyph of Radius at its feet
    // for Duration seconds slowing the walk inside by the share Amount (SigilZone, SlowState); Ward its Cinder Ward, a pool
    // of Amount of the hero's own maximum health for Duration seconds (HealthState.RaiseWard). Dash is docs/46's Phase Dash,
    // the Riftblade's skill 1 (built 2026-12-06): Amount floor units in Duration seconds along the stick's heading (HeroDash,
    // the Rush's one body) with PhaseDashRule's guard, no damage, Radius the dash's length for the ring. Overclock and
    // Flare are docs/69's new heroes' skill 1 (designed and measured in the simulation 2026-12-06; Ability_Overclock and
    // Ability_SignalFlare since 2026-12-07, behind their heroes' development switches): Overclock the Voltwright's, every weapon readying Amount faster for Duration seconds (VoltwrightRule), Radius
    // the reach its pilot reads; Flare the Beaconkeeper's, Damage on the heaviest enemy within Radius and a mark of Amount
    // more from the hero's weapons for Duration seconds (BeaconkeeperRule). The Bastion's Molten Guard is a Guard. The four
    // after them are docs/69's skills 2 and 3 of the Bastion and the Beaconkeeper (built 2026-12-08 behind their heroes'
    // development switches and development/skills.txt, docs/69 section 12): Groundbreak the Bastion's slam, Damage and the
    // halo's whole bank times Amount to every enemy within Radius, each dazed Duration seconds (BastionRule); HaloCast its
    // throw and PiercingVolley the Beaconkeeper's arrow, Damage to every enemy within Radius of an Amount-long line toward
    // the heaviest elite or gate boss (SkillRule.OnPath; they act at once, Duration 0); ScatterShot the Beaconkeeper's ring,
    // Damage to every enemy within Radius, each slowed by the share Amount for Duration seconds (BeaconkeeperRule). The two
    // after them are docs/46's skills 2 and 3 of the Riftblade (built 2026-12-09 behind development/nix.txt and
    // development/skills.txt, docs/46 section 9; RiftbladeSkillRule): QuicksilverFlurry, for Duration seconds every strike of
    // the weapon that carries Quicksilver Stride takes the primed crit (MomentumState.Flurry; no damage, no amount, Radius the
    // reach its ring shows); MirrorRiposte, for Duration seconds every hit on the hero is turned away as by Phase Dash's guard
    // (HealthState.SetGuarded) and its striker takes a wound of the share Amount of the hit (BleedRule), Radius the crowd's
    // reach its clumsy pilot reads. The two after them are docs/69's skills 2 and 3 of the Voltwright (built 2026-12-09
    // behind development/voltwright.txt and development/skills.txt, docs/69 section 14): Barrage, Amount of the Magma
    // Mortar's own shells at once onto the densest point within the Mortar's reach, Damage each (scaled by the Mortar's
    // build) to every enemy within the Mortar's blast of it, a gate boss half (BarrageRule; it acts at once, Duration 0;
    // Radius the Mortar's base reach, the press reads the Mortar's own); CoilAnchor, a coil of Radius at the hero's feet for
    // Duration seconds whose ticks (SigilZone's clock) slow every enemy inside by the share Amount (the gate boss half) and
    // shock it for Damage (scaled by the first weapon at the press; VoltwrightRule). Append, never renumber: the assets
    // store the number.
    public enum AbilityKind
    {
        Burst = 0,
        Vent = 1,
        Guard = 2,
        Rush = 3,
        Sigil = 4,
        Ward = 5,
        Dash = 6,
        Overclock = 7,
        Flare = 8,
        Groundbreak = 9,
        HaloCast = 10,
        PiercingVolley = 11,
        ScatterShot = 12,
        QuicksilverFlurry = 13,
        MirrorRiposte = 14,
        Barrage = 15,
        CoilAnchor = 16
    }

    // The hero's active ability this run: a burst that strikes every enemy within its radius of the hero, then cools down.
    // Plain state like WeaponRuntime; the scene's AbilityController and the Descent simulation both drive it.
    public sealed partial class AbilityRuntime
    {
        public float Damage { get; }
        // Floor units from the hero.
        public float Radius { get; }
        // As the definition authors it, or shorter by the gear's ability-cooldown line (ShortenCooldown, at the run's start).
        public float Cooldown { get; private set; }
        public AbilityKind Kind { get; }
        // docs/57's skills (AbilityKind): how long the effect holds - the guard's armour, the Rush's travel, the glyph, the
        // ward - and its size - armour, floor units, the share of the walk slowed, the share of the maximum health warded.
        // Both 0 for the Burst and the Vent, which act at once.
        public float Duration { get; }
        public float Amount { get; }
        // Seconds until the ability is ready again; zero means ready.
        public float Remaining { get; private set; }
        // Seconds the last use's effect still holds (Duration from each use; 0 for the Burst and the Vent): whoever plays
        // the skill reads IsActive turning false as the effect's end.
        public float ActiveLeft { get; private set; }
        public int UsesMade { get; private set; }

        public bool IsReady => Remaining <= 0f;
        public bool IsActive => ActiveLeft > 0f;

        public AbilityRuntime(float damage, float radius, float cooldown, AbilityKind kind = AbilityKind.Burst)
        {
            if (kind != AbilityKind.Burst && kind != AbilityKind.Vent)
                throw new ArgumentOutOfRangeException(nameof(kind));
            if (!(damage > 0f) || float.IsInfinity(damage))
                throw new ArgumentOutOfRangeException(nameof(damage));
            if (!(radius > 0f) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius));
            if (!(cooldown > 0f) || float.IsInfinity(cooldown))
                throw new ArgumentOutOfRangeException(nameof(cooldown));

            Damage = damage;
            Radius = radius;
            Cooldown = cooldown;
            Kind = kind;
        }

        // One of docs/57's skills 2 and 3 (Guard, Rush, Sigil, Ward), docs/46's Phase Dash (Dash, the Riftblade's skill 1)
        // or docs/69's (Overclock, Flare; Groundbreak, HaloCast, PiercingVolley, ScatterShot), or the Riftblade's skills 2
        // and 3 (QuicksilverFlurry, MirrorRiposte), or the Voltwright's (Barrage, CoilAnchor), each with what its kind needs:
        // the kinds that strike deal damage (Strikes), the others none; radius is the reach the skill reads (the guard's and
        // the ward's crowd, the Rush's and a throw's path either side, the glyph's, the slam's and the ring's circle, the
        // dash's length); duration and amount as Duration and Amount say. The Burst and the Vent keep the constructor above.
        public static AbilityRuntime Skill(AbilityKind kind, float damage, float radius, float cooldown, float duration,
            float amount) => new AbilityRuntime(kind, damage, radius, cooldown, duration, amount);

        private AbilityRuntime(AbilityKind kind, float damage, float radius, float cooldown, float duration, float amount)
        {
            if (kind < AbilityKind.Guard || kind > AbilityKind.CoilAnchor)
                throw new ArgumentOutOfRangeException(nameof(kind));
            // The Coil Anchor strikes nothing at the press, but its ticks shock: it deals damage too.
            if (float.IsNaN(damage) || float.IsInfinity(damage) || damage < 0f ||
                ((Strikes(kind) || kind == AbilityKind.CoilAnchor) && !(damage > 0f)))
                throw new ArgumentOutOfRangeException(nameof(damage));
            if (!(radius > 0f) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius));
            if (!(cooldown > 0f) || float.IsInfinity(cooldown))
                throw new ArgumentOutOfRangeException(nameof(cooldown));
            // docs/69's throws and the Barrage act at once: no effect holds after them (0 allowed); every other skill holds a
            // while.
            bool instant = kind == AbilityKind.HaloCast || kind == AbilityKind.PiercingVolley || kind == AbilityKind.Barrage;
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0f || (!instant && !(duration > 0f)))
                throw new ArgumentOutOfRangeException(nameof(duration));
            // The glyph's and the Scatter Shot's slow is a share of the walk, under 1 (neither roots); a ward's and Mirror
            // Riposte's wound a share - of the maximum health, of the hit turned - up to all of it; Quicksilver Flurry reads
            // none (0 or any finite amount); armour, floor units (the Rush's, the dash's, a throw's length) and Groundbreak's
            // share of the bank any positive amount; the Coil Anchor's slow a share under 1, as the glyph's; the Barrage's
            // shells a positive count.
            bool share = kind == AbilityKind.Sigil || kind == AbilityKind.ScatterShot || kind == AbilityKind.CoilAnchor
                ? amount >= 0f && amount < 1f
                : kind == AbilityKind.Ward || kind == AbilityKind.MirrorRiposte ? amount > 0f && amount <= 1f
                : kind == AbilityKind.QuicksilverFlurry ? amount >= 0f && !float.IsInfinity(amount)
                : amount > 0f && !float.IsInfinity(amount);
            if (!share)
                throw new ArgumentOutOfRangeException(nameof(amount));

            Kind = kind;
            Damage = damage;
            Radius = radius;
            Cooldown = cooldown;
            Duration = duration;
            Amount = amount;
        }

        // The skills of a kind that strike enemies at the press, and so must deal damage: the Rush, Signal Flare, docs/69's
        // four skills 2 and 3 of the Bastion and the Beaconkeeper, and the Voltwright's Barrage.
        public static bool Strikes(AbilityKind kind) =>
            kind == AbilityKind.Rush || kind == AbilityKind.Flare || kind == AbilityKind.Groundbreak || kind == AbilityKind.HaloCast ||
            kind == AbilityKind.PiercingVolley || kind == AbilityKind.ScatterShot || kind == AbilityKind.Barrage;

        // The gear's ability cooldown (docs/54 section 20): every cooldown from now on is factor of the authored one, factor
        // in (0, 1] - 0.9 at the line's cap of 10 %. Called once as the run begins (GearStats.Apply), before any use; a
        // cooldown already running keeps what it has left. One body, never inlined, for the scene and the simulation.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void ShortenCooldown(float factor)
        {
            if (!(factor > 0f) || factor > 1f)
                throw new ArgumentOutOfRangeException(nameof(factor));
            Cooldown *= factor;
        }

        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (Remaining > 0f)
                Remaining = Math.Max(0f, Remaining - deltaTime);
            if (ActiveLeft > 0f)
                ActiveLeft = Math.Max(0f, ActiveLeft - deltaTime);
        }

        // Tick, unless the fight is held (the boss's reveal, EncounterController.FightHold): a held skill keeps its cooldown
        // and its effect's seconds - the guard's armour, the ward - as if no time had passed, as a held burn does
        // (BurnState.Tick). Every slot ticks through it in the scene's AbilityController and the simulation: docs/57's
        // skills 2 and 3 in TickSkills (the review of 2026-12-04: their clocks ran through the ~2.6 s reveal while every
        // weapon waited), and skill 1 - the Forge Burst, the Crucible Vent - in the frame since 2026-12-05, whose cooldown
        // had kept running through the reveal (the simulation's FoundryLevers.SkillOneThroughReveal, research only, keeps
        // it running for a comparison on the same seeds).
        public void Tick(float deltaTime, bool held)
        {
            if (!held)
                Tick(deltaTime);
        }

        // Starts the cooldown without striking - the scene deals a Vent itself, burn by burn - and a skill's effect for its
        // Duration. False while cooling down.
        public bool TrySpend()
        {
            if (!IsReady)
                return false;
            Remaining = Cooldown;
            ActiveLeft = Duration;
            UsesMade++;
            return true;
        }

        // Strikes every living target and starts the cooldown; a ready burst with nothing in reach is still spent, as the
        // player chose the moment. False while cooling down.
        public bool TryUse(IDamageable source, IReadOnlyList<IDamageable> targets)
        {
            if (targets == null)
                throw new ArgumentNullException(nameof(targets));
            if (!IsReady)
                return false;

            Remaining = Cooldown;
            UsesMade++;
            for (int i = 0; i < targets.Count; i++)
            {
                IDamageable target = targets[i];
                if (target != null && target.IsAlive)
                    target.ApplyDamage(new DamageContext(Damage, source));
            }
            return true;
        }
    }
}
