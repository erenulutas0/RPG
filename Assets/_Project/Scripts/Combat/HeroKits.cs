using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cryptforge.Combat
{
    // docs/69's three new heroes in the scene (built 2026-12-07 behind development/bastion.txt, voltwright.txt and
    // beaconkeeper.txt; docs/69 "Built in the scene"): each hero's passive and the parts of its skill 1 that ride on its
    // weapons, played through the pure bodies the foundry simulation plays them through (BastionRule and RetortState,
    // VoltwrightRule, BeaconkeeperRule and KindleState; DescentSimulation.NewHeroes.cs), at the same places of the frame:
    // - the hero's AttackController asks its kit (AttackController.Kit; null on every enemy's and every other hero's) for the
    //   step each weapon's cooldown takes (Overclock), for the Bow's target (the Beacon's aim) and, after every strike, for
    //   the passive - the retort's flare, the arcs, the kindling - landed as that weapon's work but no strike of its own
    //   (the hero as the source, no crit, no proc);
    // - the Bastion's Health hands it what its armour kept off each hit (Health.ArmourKept);
    // - every weapon of the Beaconkeeper carries its kit as the Signal Flare's mark (WeaponRuntime.Mark).
    // Plain objects made by the composition root (CombatSetup) for its hero alone; nothing here draws (HeroKitView does)
    // and nothing allocates in a frame.
    public interface IHeroKit
    {
        // The frame's seconds a weapon's cooldown runs down by: Overclock's faster tick while it holds, deltaTime otherwise.
        float WeaponStep(float deltaTime);
        // The weapon's own target in place of the nearest within reach (the Beacon's aim for the Bow), or null: the nearest.
        Health Aim(WeaponRuntime weapon, float reach);
        // A strike of weapon has landed on target: nearby is the strike's own circle (the aura's round the hero, the
        // splash's round the target, AttackController's list), targetX and targetY the target's floor point as it was struck.
        void Struck(WeaponRuntime weapon, IDamageable target, float targetX, float targetY, IReadOnlyList<IDamageable> nearby);
        // Once a frame the hero's attacker fires, before its weapons: neither while the fight is held nor once the hero fell.
        void Frame(float deltaTime);
    }

    public abstract partial class HeroKit : IHeroKit
    {
        protected HeroKit(Health hero, Targeting targeting)
        {
            Hero = hero != null ? hero : throw new ArgumentNullException(nameof(hero));
            Targeting = targeting != null ? targeting : throw new ArgumentNullException(nameof(targeting));
        }

        public Health Hero { get; }
        protected Targeting Targeting { get; }
        // The weapon the passive rides on: the hero's own (its signature), slot 0 - or a runtime of it a card handed over
        // (development/start-weapon.txt). Null while the run carries none: then the passive rides on nothing, as in the
        // simulation (its PassiveOn reads the signature's id).
        public WeaponRuntime Signature { get; set; }
        // The run hands the kit its signature, once, as the loadout has it with its shares (CombatSetup.StartHeroKit).
        public virtual void TakeUp(WeaponRuntime signature) => Signature = signature;
        // Whether an enemy is the gate boss standing (EncounterController.GateBoss): it takes the passive's share.
        public Func<IDamageable, bool> IsGateBoss { get; set; }
        // Enemies the passive's extra landings felled over the run.
        public int PassiveKills { get; private set; }

        public virtual float WeaponStep(float deltaTime) => deltaTime;
        public virtual Health Aim(WeaponRuntime weapon, float reach) => null;
        public abstract void Struck(WeaponRuntime weapon, IDamageable target, float targetX, float targetY, IReadOnlyList<IDamageable> nearby);
        public virtual void Frame(float deltaTime)
        {
        }

        protected bool IsBoss(IDamageable enemy) => IsGateBoss != null && IsGateBoss(enemy);

        // A passive's extra landing on a living enemy, the hero its source: what it took off.
        protected float Land(IDamageable enemy, float amount)
        {
            if (enemy == null || !enemy.IsAlive || !(amount > 0f))
                return 0f;
            float before = CurrentOf(enemy);
            enemy.ApplyDamage(new DamageContext(amount, Hero));
            if (!enemy.IsAlive)
                PassiveKills++;
            return before - CurrentOf(enemy);
        }

        // A body's health now: a scene body's, or a bare state's (a test's stand-in).
        protected static float CurrentOf(IDamageable enemy) =>
            enemy is Health health ? health.Current : enemy is HealthState state ? state.Current : 0f;

        // An enemy's floor point.
        protected static void FloorOf(Health enemy, out float x, out float y)
        {
            Vector3 at = enemy.transform.position;
            x = at.x;
            y = ArenaFloor.FloorY(at.y);
        }
    }

    // The Bastion, Orr Bramm: Retort on the Cinder Saw (BastionRule). Every hit the hero takes banks what its armour kept off
    // (Kept, from Health.ArmourKept: the plate, the cards' and the gear's armour, Molten Guard's); once RetortThreshold is
    // banked the Saw's next strike flares - the bank times RetortShare on the strike's target and on every enemy of its
    // circle, a gate boss RetortBossShare of it - and the bank empties.
    public sealed partial class BastionKit : HeroKit
    {
        public BastionKit(Health hero, Targeting targeting) : base(hero, targeting)
        {
        }

        public RetortState Retort { get; } = new RetortState();
        // Over the run: what the armour kept off (all of it), the flares and what they dealt.
        public float ArmourPrevented { get; private set; }
        public int Flares => Retort.Flares;
        public float RetortDealt { get; private set; }
        // A flare as it went out: its damage on each enemy of the circle, and the circle's radius round the hero (the view's).
        public event Action<float, float> Flared;

        // The hero's armour kept prevented off a hit (BastionRule.Prevented, read in the hero's Health).
        public void Kept(float prevented)
        {
            if (!(prevented > 0f) || float.IsInfinity(prevented))
                return;
            ArmourPrevented += prevented;
            Retort.Add(prevented);
        }

        public override void Struck(WeaponRuntime weapon, IDamageable target, float targetX, float targetY, IReadOnlyList<IDamageable> nearby)
        {
            if (weapon == null || !ReferenceEquals(weapon, Signature) || !Retort.IsReady)
                return;
            float flare = BastionRule.FlareDamage(Retort.Release(), BastionRule.RetortShare);
            RetortDealt += Land(target, BastionRule.OnGateBoss(flare, IsBoss(target), BastionRule.RetortBossShare));
            for (int i = 0; nearby != null && i < nearby.Count; i++)
            {
                IDamageable enemy = nearby[i];
                if (enemy == null || ReferenceEquals(enemy, target))
                    continue;
                RetortDealt += Land(enemy, BastionRule.OnGateBoss(flare, IsBoss(enemy), BastionRule.RetortBossShare));
            }
            Flared?.Invoke(flare, weapon.SplashRadius);
        }
    }

    // The Voltwright, Tess Coil: Conductive on the Magma Mortar and Overclock as skill 1 (VoltwrightRule). After each shell,
    // ArcJumps arcs (OverclockJumps more while Overclock holds) jump from the conductors - the shell's target where it stood
    // and every enemy its blast struck, each arc's enemy joining them - to the living enemy nearest any of them within
    // ArcReach, never one already struck, each for ArcShare of the shell's landing (a gate boss ArcBossShare of that).
    // While Overclock holds, every weapon Tess carries readies OverclockSpeed faster (OverclockStep).
    public sealed partial class VoltwrightKit : HeroKit
    {
        public const int MostJumps = VoltwrightRule.ArcJumps + VoltwrightRule.OverclockJumps;
        private readonly List<IDamageable> _struck = new List<IDamageable>(16);
        private readonly List<float> _x = new List<float>(16);
        private readonly List<float> _y = new List<float>(16);

        public VoltwrightKit(Health hero, Targeting targeting) : base(hero, targeting)
        {
        }

        // Skill 1's runtime (AbilityKind.Overclock): its IsActive is the Overclock's seconds.
        public AbilityRuntime Overclock { get; set; }
        public bool IsOverclocked => Overclock != null && Overclock.Kind == AbilityKind.Overclock && Overclock.IsActive;
        // Over the run: the arcs that jumped, what they dealt, and the seconds Overclock held while the fight ran.
        public int ArcJumps { get; private set; }
        public float ArcDealt { get; private set; }
        public float OverclockSeconds { get; private set; }
        // An arc as it jumped: from a conductor's floor point to the enemy it struck (the view's).
        public event Action<float, float, Health> Arced;

        public override float WeaponStep(float deltaTime) =>
            IsOverclocked ? VoltwrightRule.OverclockStep(deltaTime, Overclock.Amount) : deltaTime;

        public override void Frame(float deltaTime)
        {
            if (IsOverclocked)
                OverclockSeconds += deltaTime;
        }

        public override void Struck(WeaponRuntime weapon, IDamageable target, float targetX, float targetY, IReadOnlyList<IDamageable> nearby)
        {
            if (weapon == null || !ReferenceEquals(weapon, Signature))
                return;
            int jumps = VoltwrightRule.ArcJumps + (IsOverclocked ? VoltwrightRule.OverclockJumps : 0);
            float damage = VoltwrightRule.ArcDamage(weapon.LastLanding, VoltwrightRule.ArcShare);
            if (jumps <= 0 || !(damage > 0f))
                return;
            _struck.Clear();
            _x.Clear();
            _y.Clear();
            _struck.Add(target);
            _x.Add(targetX);
            _y.Add(targetY);
            for (int i = 0; nearby != null && i < nearby.Count; i++)
            {
                if (!(nearby[i] is Health conductor) || ReferenceEquals(conductor, target))
                    continue;
                FloorOf(conductor, out float cx, out float cy);
                _struck.Add(conductor);
                _x.Add(cx);
                _y.Add(cy);
            }
            for (int j = 0; j < jumps; j++)
            {
                Health next = null;
                float best = 0f;
                int from = 0;
                float nextX = 0f, nextY = 0f;
                for (int i = 0; i < Targeting.CandidateCount; i++)
                {
                    Health candidate = Targeting.LivingCandidateAt(i);
                    if (candidate == null || AlreadyStruck(candidate))
                        continue;
                    FloorOf(candidate, out float x, out float y);
                    float d = float.PositiveInfinity;
                    int nearest = 0;
                    for (int k = 0; k < _x.Count; k++)
                    {
                        float dk = ArenaFloor.FloorDistanceSquared(x, y, _x[k], _y[k]);
                        if (dk < d)
                        {
                            d = dk;
                            nearest = k;
                        }
                    }
                    if (!VoltwrightRule.WithinArc(d, VoltwrightRule.ArcReach))
                        continue;
                    if (next == null || d < best)
                    {
                        next = candidate;
                        best = d;
                        from = nearest;
                        nextX = x;
                        nextY = y;
                    }
                }
                if (next == null)
                    return;
                float fromX = _x[from], fromY = _y[from];
                _struck.Add(next);
                _x.Add(nextX);
                _y.Add(nextY);
                ArcJumps++;
                ArcDealt += Land(next, VoltwrightRule.OnGateBoss(damage, IsBoss(next), VoltwrightRule.ArcBossShare));
                Arced?.Invoke(fromX, fromY, next);
            }
        }

        private bool AlreadyStruck(IDamageable enemy)
        {
            for (int i = 0; i < _struck.Count; i++)
                if (ReferenceEquals(_struck[i], enemy))
                    return true;
            return false;
        }
    }

    // The Beaconkeeper, Sable Quill: Beacon on the Forge Bow and Signal Flare's mark (BeaconkeeperRule). The Bow aims at the
    // heaviest elite or gate boss within its reach while one stands there (Heavier: the most maximum health, the nearest on
    // a tie), the nearest enemy otherwise; every shot on the target of its last shot kindles it (KindleState), KindleShare a
    // stack on top of the shot's landing up to KindleStacks (a gate boss BossShare of the extra). The flare's mark (Mark,
    // from AbilityController.Mark): every landing of the hero's weapons on the marked enemy deals FlareMarkShare more for the
    // flare's seconds (MarkedDamage; a gate boss BossShare of the share), read in WeaponRuntime's one landing path (On).
    public sealed partial class BeaconkeeperKit : HeroKit, IStrikeMark
    {
        private Action _onMarkedDied;

        public BeaconkeeperKit(Health hero, Targeting targeting) : base(hero, targeting)
        {
        }

        public KindleState Kindle { get; } = new KindleState();
        // Whether an enemy is an elite (an elite room's wave, EncounterController.IsHeavy) or the gate boss: the Beacon's aim.
        public Func<Health, bool> IsHeavy { get; set; }
        // The enemy the Bow kindles now (its last shot's target) and its stacks, for the view.
        public IDamageable KindleTarget { get; private set; }
        public int KindleStacks => KindleTarget != null && KindleTarget.IsAlive ? Kindle.Stacks : 0;
        // The flare's mark: the enemy, and the scaled run second it ends (Time.time: the run's clock, as the simulation's).
        public Health Marked => MarkHolds ? _marked : null;
        public float MarkEnds { get; private set; }
        private Health _marked;
        private bool MarkHolds => _marked != null && _marked.IsAlive && Time.time < MarkEnds;
        // Over the run: the shots that carried a stack and their extra, the marks laid, the mark's extra, and the enemies
        // that fell marked.
        public int KindledShots => Kindle.KindledShots;
        public float KindleDealt { get; private set; }
        public int Marks { get; private set; }
        public float MarkDealt { get; private set; }
        public int MarkedKills { get; private set; }

        // The Bow's own share on a gate boss, over the one the loadout and the gear handed it - the simulation's BuildKit,
        // through the same body (WeaponLoadout.ShareOf). A resumed climb's restore sets the share as it stood at the gate.
        public override void TakeUp(WeaponRuntime signature)
        {
            base.TakeUp(signature);
            signature.GateBossShare = WeaponLoadout.ShareOf(signature.GateBossShare, BeaconkeeperRule.SignatureBossShare);
        }

        public override Health Aim(WeaponRuntime weapon, float reach)
        {
            if (weapon == null || !ReferenceEquals(weapon, Signature) || IsHeavy == null)
                return null;
            Vector3 hero = Hero.transform.position;
            float heroX = hero.x, heroY = ArenaFloor.FloorY(hero.y);
            float reachSquared = (float)(reach * reach);
            Health best = null;
            float bestMaximum = 0f, bestDistance = 0f;
            for (int i = 0; i < Targeting.CandidateCount; i++)
            {
                Health candidate = Targeting.LivingCandidateAt(i);
                if (candidate == null || !IsHeavy(candidate))
                    continue;
                FloorOf(candidate, out float x, out float y);
                float d = ArenaFloor.FloorDistanceSquared(x, y, heroX, heroY);
                if (d > reachSquared)
                    continue;
                if (BeaconkeeperRule.Heavier(candidate.Maximum, d, best != null, bestMaximum, bestDistance))
                {
                    best = candidate;
                    bestMaximum = candidate.Maximum;
                    bestDistance = d;
                }
            }
            return best;
        }

        public override void Struck(WeaponRuntime weapon, IDamageable target, float targetX, float targetY, IReadOnlyList<IDamageable> nearby)
        {
            if (weapon == null || !ReferenceEquals(weapon, Signature))
                return;
            int stacks = Kindle.Shot(target);
            KindleTarget = target;
            if (stacks <= 0)
                return;
            float extra = BeaconkeeperRule.OnGateBoss(BeaconkeeperRule.KindleExtra(weapon.LastLanding, stacks, BeaconkeeperRule.KindleShare),
                IsBoss(target), BeaconkeeperRule.KindleBossShare);
            // The kindling lands as the Bow's own work, so a mark on its target takes its share of it too (the simulation's
            // KitLand meets the mark in its one damage path).
            KindleDealt += Land(target, On(target, extra, IsBoss(target)));
        }

        // Signal Flare's mark on enemy for seconds (AbilityController.Mark): one at a time, the last flare's.
        public void Mark(Health enemy, float seconds)
        {
            if (enemy == null || !enemy.IsAlive || !(seconds > 0f))
                return;
            Unmark();
            _marked = enemy;
            MarkEnds = Time.time + seconds;
            Marks++;
            _onMarkedDied ??= OnMarkedDied;
            enemy.Died += _onMarkedDied;
        }

        // IStrikeMark: a landing of the hero's weapons on the marked enemy, while the mark holds, deals its share more.
        public float On(IDamageable struck, float landing, bool gateBoss)
        {
            if (!(landing > 0f) || _marked == null || !ReferenceEquals(struck, _marked) || !MarkHolds)
                return landing;
            float marked = BeaconkeeperRule.MarkedDamage(landing,
                BeaconkeeperRule.OnGateBoss(BeaconkeeperRule.FlareMarkShare, gateBoss, BeaconkeeperRule.MarkBossShare));
            MarkDealt += marked - landing;
            return marked;
        }

        private void OnMarkedDied()
        {
            if (_marked != null && Time.time < MarkEnds)
                MarkedKills++;
            Unmark();
        }

        private void Unmark()
        {
            if (_marked != null && _onMarkedDied != null)
                _marked.Died -= _onMarkedDied;
            _marked = null;
        }
    }
}
