using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cryptforge.Combat
{
    // Why a press on a skill's button fired nothing (docs/57 section 5.3's ability_refused): its skill cooling down, the
    // fight held (the boss's reveal greys every button), the slot locked (its floor cleared, the Forge not yet forged it),
    // the hero planted (Myrr's roots grey the Shield Rush for their second: SkillRule.RefusedWhilePlanted), or the hero in
    // the air (docs/62 section 13's jump greys the Shield Rush while it flies: SkillRule.RefusedWhileAirborne).
    public enum AbilityRefusal
    {
        Cooling = 0,
        Held = 1,
        Locked = 2,
        Planted = 3,
        Airborne = 4
    }

    // Fires the hero's abilities on request. Slot 1 is the hero's shipped ability: every living enemy within its radius of
    // the hero on the floor takes its damage at once (a Burst), or every burning one erupts (a Vent), or - the Riftblade's
    // Phase Dash (docs/46, behind development/nix.txt) - the hero dashes along the stick under a guard (Dash). Slots 2 and 3 are
    // docs/57's skills (AbilityKind Guard, Rush, Sigil, Ward), empty until a run is handed them (InitializeSkills): the guard
    // lays armour on the hero's sheet for its seconds (GuardArmor), the ward a pool on its health (HealthState.RaiseWard),
    // the Rush strikes along its path and dashes the hero down it (Dash, read by HeroMovementInput), the glyph slows, heats
    // and lights what stands in it on Burn's clock (Sigil, SlowStatus). Every body these read is the foundry simulation's
    // too (SkillRule, HeroDash, SigilZone, SlowState). The cooldowns run on scaled time, so a pause or an open choice holds
    // them; the boss's reveal (FightHold) holds every slot whole - slot 1's cooldown (since 2026-12-05), skills 2 and 3's
    // cooldowns, their effects' seconds, the glyph and the slows and dazes they laid - and stops a dash in flight, as Myrr's
    // roots do (HeroPlanted), which refuse the Rush too (SkillRule.RefusedWhilePlanted). The glyph goes out as the run
    // leaves its floor (LeaveFloor).
    //   docs/69's new heroes' skill 1 (built 2026-12-07 behind their development switches): the Bastion's Molten Guard is a
    // Guard in slot 1 (its armour on at the press, off as its seconds end, as skills 2 and 3's); the Voltwright's Overclock
    // (AbilityKind.Overclock) strikes nothing - its seconds are IsActive, which its kit reads for every weapon's step
    // (VoltwrightKit); the Beaconkeeper's Signal Flare (AbilityKind.Flare) strikes the heaviest enemy within its reach and the
    // enemies round it and lays its mark on it (Mark).
    //   docs/69's skills 2 and 3 of the Bastion and the Beaconkeeper (built 2026-12-08 behind their heroes' switches and
    // development/skills.txt, or forged; docs/69 section 12) strike at the press in slots 2 and 3: Groundbreak cashes the
    // halo's bank (RetortCash) into a slam round the hero that dazes; Halo Cast and Piercing Volley strike one line at the
    // heaviest elite or gate boss (IsHeavy; Thrown for the view); Scatter Shot strikes and slows the ring round the hero.
    //   docs/46's skills 2 and 3 of the Riftblade (built 2026-12-09 behind development/nix.txt and development/skills.txt,
    // or forged; docs/46 section 9) strike nothing at the press: their seconds are IsActive, which Quicksilver Stride reads
    // in the Daggers' strike (Quicksilver Flurry, MomentumState.Flurry) and the walk step reads into the hero's guard
    // (Mirror Riposte, HeroMovementInput.Riposte); CombatSetup wires both (SkillOf). Neither is ever wasted, as the guard.
    //   docs/69's skills 2 and 3 of the Voltwright (built 2026-12-09 behind development/voltwright.txt and
    // development/skills.txt, or forged; docs/69 section 14): the Barrage fires the Magma Mortar's own shells at once onto
    // the densest point within the Mortar's reach (Mortar, BarrageRule.Densest; Barraged for the view), each striking the
    // Mortar's blast round it, a gate boss half; the Coil Anchor lays a coil at the hero's feet (Anchor, SigilZone's clock)
    // whose ticks slow and shock what stands inside, wasted, as the glyph, if no tick found an enemy.
    public sealed partial class AbilityController : MonoBehaviour
    {
        public const int SlotCount = 3;

        [SerializeField] private Health _owner;
        [SerializeField] private Targeting _targeting;
        private readonly List<IDamageable> _targets = new List<IDamageable>();
        private readonly List<IDamageable> _splash = new List<IDamageable>();
        private readonly List<Health> _vented = new List<Health>();
        private readonly List<int> _ventedStacks = new List<int>();
        private readonly AbilityRuntime[] _slots = new AbilityRuntime[SlotCount];
        private readonly bool[] _active = new bool[SlotCount];
        // The last heading the hero walked, for a Rush pressed with no finger down and nothing in its seek.
        private Vector2 _facing = new Vector2(0f, -1f);
        // The glyph's slot, and the enemies its ticks have found inside it since it was drawn (Wasted at its end).
        private int _sigilSlot;
        private int _sigilReached;

        // A Vent's eruptions: the burning enemy, and the stacks it spent. For the effects and the tests.
        public event Action<Health, int> Vented;

        // Slot 1's runtime; null until Initialize.
        public AbilityRuntime Ability => _slots[0];
        public int UseCount => Ability?.UsesMade ?? 0;
        // Slot 1's use (the shipped button, its telemetry and its effects).
        public event Action Used;
        // A use of slot 2 or 3: the slot and its runtime (docs/57 phase 3's effects and telemetry listen here).
        public event Action<int, AbilityRuntime> SkillUsed;
        // docs/57 section 5.3's ability_wasted: a use whose strike found nothing in its own reach, read off the very body
        // that strikes - a Burst with no living enemy in the circle it struck, a Vent with nothing burning in the circle it
        // erupts, a Rush that struck nothing on its path, and a glyph whose ticks found no enemy inside it for its whole life
        // (raised as it goes out). Raised after Used or SkillUsed. The guard and the ward reach nothing by design (they
        // guard the hero), so they are never wasted here. Telemetry listens; nothing here acts on it.
        public event Action<int, AbilityRuntime> Wasted;
        // docs/57 section 5.3: the HUD's presses that fired nothing, reported by the buttons (AbilityButtonView) for telemetry
        // (RunTelemetryBridge) - a tap on a slot's button refused (ReportRefusedPress: why), and a drag that began on a
        // slot's button, which the stick never takes (ReportDragFromButton: whether another finger held the stick). Nothing
        // here acts on them.
        public event Action<int, AbilityRefusal> PressRefused;
        public event Action<int, bool> DraggedFromButton;
        // A hold on every slot, asked on each use, as AttackController.FightHold is on each strike: while it answers true
        // TryUse refuses. The foundry's boss reveal holds the fight while the camera is at the gate (EncounterController.
        // FightHold), and the ability is part of the fight; the composition root hands it over. Null where nothing holds it.
        public Func<bool> FightHold { get; set; }
        public bool IsHeld => FightHold != null && FightHold();
        // Whether Rootmother Myrr's roots hold the hero where it stands (WardenSlamService.IsHeroPlanted, the one the stick
        // reads), asked as FightHold is; the composition root hands it over. Null where nothing plants the hero.
        public Func<bool> HeroPlanted { get; set; }
        public bool IsPlanted => HeroPlanted != null && HeroPlanted();

        // Whether the plant refuses slot's skill now (SkillRule.RefusedWhilePlanted: the Shield Rush, whose dash a planted
        // hero cannot take): TryUse refuses it and its button greys (AbilityButtonView.IsUsable) until the roots let go.
        public bool IsBlockedByPlant(int slot)
        {
            AbilityRuntime ability = SkillAt(slot);
            return ability != null && SkillRule.RefusedWhilePlanted(ability.Kind, IsPlanted);
        }

        // Whether the hero is in the air (docs/62 section 13's jump, HeroMovementInput.IsJumpAirborne), asked as HeroPlanted
        // is; the composition root hands it over on a run that plays the Outworks. Null where nothing jumps.
        public Func<bool> HeroAirborne { get; set; }
        public bool IsAirborne => HeroAirborne != null && HeroAirborne();

        // Whether the jump refuses slot's skill now (SkillRule.RefusedWhileAirborne: the Shield Rush cannot start mid-air):
        // TryUse refuses it and its button greys (AbilityButtonView.IsUsable) until the hero lands.
        public bool IsBlockedInAir(int slot)
        {
            AbilityRuntime ability = SkillAt(slot);
            return ability != null && SkillRule.RefusedWhileAirborne(ability.Kind, IsAirborne);
        }

        // What docs/57's skills reach, handed over by the composition root (CombatSetup); each null where nothing plays it.
        // The guard's armour on the hero's sheet (HeroStats.SetGuardArmor): the amount at the press, 0 as it ends.
        public Action<float> GuardArmor { get; set; }
        // Burn stacks set on an enemy as the hero's own (direct): the glyph's on the unburnt, Ember Memory's neighbourhood.
        public Action<Health, int> Ignite { get; set; }
        // The hero's first weapon, which a skill's damage scales by (SkillRule.Scaled).
        public Func<WeaponRuntime> FirstWeapon { get; set; }
        // Whether an enemy is the gate boss: slowed by half, never dazed.
        public Func<Health, bool> IsGateBoss { get; set; }
        // The stick's steer in floor units (HeroMovementInput.Steer): the Rush's heading while a finger is down.
        public Func<Vector2> Heading { get; set; }
        // docs/69's Signal Flare: lays its mark on the enemy it struck for the flare's seconds (BeaconkeeperKit.Mark), handed
        // over by CombatSetup; null where nothing plays it.
        public Action<Health, float> Mark { get; set; }
        // docs/69's Signal Flare as it struck: the enemy it marked (the view's flare); raised after Used.
        public event Action<Health> Flared;
        // docs/69's skills 2 and 3 of the Bastion and the Beaconkeeper (built 2026-12-08 behind their heroes' development
        // switches; docs/69 section 12), handed over by CombatSetup; each null where nothing plays it. Groundbreak cashes the
        // Bastion's halo: the bank emptied, without a flare (BastionKit's RetortState.Cash). The throws aim at the heaviest
        // elite or gate boss (EncounterController.IsHeavy, the simulation's Foe.Elite or GateBoss).
        public Func<float> RetortCash { get; set; }
        public Func<Health, bool> IsHeavy { get; set; }
        // A throw as it struck (Halo Cast, Piercing Volley): its slot and its line's floor ends, for the view; raised after
        // SkillUsed.
        public event Action<int, Vector2, Vector2> Thrown;
        // What docs/69's four skills took off over the run (the slam's, the throws', the ring's strikes), and the bank
        // Groundbreak cashed.
        public float KitSkillDealt { get; private set; }
        public float RetortCashed { get; private set; }
        // The Rush's dash (HeroMovementInput reads it) and the glyph; null for a hero without them.
        public HeroDash Dash { get; private set; }
        public SigilZone Sigil { get; private set; }
        // docs/69's Voltwright (built 2026-12-09; docs/69 section 14), handed over by CombatSetup; null where nothing plays it:
        // the weapon the Barrage fires - the hero's own Magma Mortar as the run has it (VoltwrightKit.Signature), whose reach,
        // blast and build the press reads; without it the first weapon.
        public Func<WeaponRuntime> Mortar { get; set; }
        // The Barrage as it struck: its slot, the floor point its shells landed on and the blast round it, for the view;
        // raised after SkillUsed.
        public event Action<int, Vector2, float> Barraged;
        // The Coil Anchor's coil (the view draws it); null for a hero without it.
        public SigilZone Anchor { get; private set; }
        // What the Barrage did over the run (telemetry's barrage_shells, barrage_hits, barrage_dealt: the simulation's
        // FoundryResult.BarrageShells, BarrageHits, BarrageDealt) and what the coil's shocks took off (both inside
        // KitSkillDealt).
        public int BarrageShells { get; private set; }
        public int BarrageHits { get; private set; }
        public float BarrageDealt { get; private set; }
        public float AnchorDealt { get; private set; }

        public void Initialize(AbilityRuntime ability)
        {
            if (_owner == null || _targeting == null)
                throw new InvalidOperationException("AbilityController needs owner and targeting references.");
            if (Ability != null)
                throw new InvalidOperationException("AbilityController has already been initialized.");

            _slots[0] = ability ?? throw new ArgumentNullException(nameof(ability));
            // docs/46's Phase Dash (the Riftblade's skill 1): the Rush's dash body with the dash's guard (PhaseDashRule),
            // which HeroMovementInput steps at the walk step and reads into the hero's health (HealthState.SetGuarded).
            if (ability.Kind == AbilityKind.Dash)
                Dash = new HeroDash(ability.Amount, ability.Duration, PhaseDashRule.GuardSeconds);
        }

        // docs/57's skills 2 and 3 for this run, after Initialize; either may be null for a slot the run leaves empty.
        public void InitializeSkills(AbilityRuntime second, AbilityRuntime third)
        {
            if (Ability == null)
                throw new InvalidOperationException("AbilityController needs its first ability before its skills.");
            if (_slots[1] != null || _slots[2] != null)
                throw new InvalidOperationException("AbilityController's skills are already set.");
            _slots[1] = second;
            _slots[2] = third;
            for (int i = 1; i < SlotCount; i++)
            {
                if (_slots[i] == null)
                    continue;
                // One dash a hero: a Rush beside a slot-1 Phase Dash would share the dash's body with another length.
                if (_slots[i].Kind == AbilityKind.Rush)
                {
                    if (Dash != null)
                        throw new InvalidOperationException("A hero carries one dash: the Shield Rush beside Phase Dash.");
                    Dash = new HeroDash(_slots[i].Amount, _slots[i].Duration);
                }
                if (_slots[i].Kind == AbilityKind.Sigil)
                {
                    Sigil = new SigilZone();
                    _sigilSlot = i + 1;
                }
                if (_slots[i].Kind == AbilityKind.CoilAnchor)
                {
                    Anchor = new SigilZone();
                    _anchorSlot = i + 1;
                }
            }
        }

        // The runtime in slot 1, 2 or 3; null for an empty slot.
        public AbilityRuntime SkillAt(int slot) => slot >= 1 && slot <= SlotCount ? _slots[slot - 1] : null;

        // Whether any living enemy - a burning one, for a skill only fire feeds - stands within the slot's own reach now, as a
        // tap would collect them: the new player's skill hint waits for one (FirstRunGuideView).
        internal bool HasTargetInReach(int slot)
        {
            AbilityRuntime ability = SkillAt(slot);
            if (ability == null || _targeting == null)
                return false;
            _targeting.CollectNear(_owner, ability.Radius, _targets);
            bool found = false;
            for (int i = 0; i < _targets.Count && !found; i++)
                found = ability.Kind != AbilityKind.Vent ||
                        (_targets[i] is Health enemy && enemy.TryGetComponent(out BurnStatus burn) && burn.IsBurning);
            _targets.Clear();
            return found;
        }

        // The runtime of the first slot carrying a skill of kind; null with none (docs/46's Riftblade wires its Quicksilver
        // Flurry and Mirror Riposte by kind, wherever the hero asset slots them).
        public AbilityRuntime SkillOf(AbilityKind kind)
        {
            for (int i = 0; i < SlotCount; i++)
                if (_slots[i] != null && _slots[i].Kind == kind)
                    return _slots[i];
            return null;
        }

        public bool TryUse() => TryUse(1);

        // A press of slot along heading (floor units): the development autopilot's Rush, which picks its way as the
        // simulation's pilot does rather than reading the stick. Every other kind ignores the heading.
        public bool TryUse(int slot, Vector2 heading)
        {
            _pressHeading = heading;
            try
            {
                return TryUse(slot);
            }
            finally
            {
                _pressHeading = Vector2.zero;
            }
        }

        private Vector2 _pressHeading;

        // The skill striking right now (its enemies fall inside TryUse, before Used or SkillUsed is raised), and what the
        // last use reached at its press: -1 for a kind that reaches nothing then. For whoever counts "in one cast" (the
        // achievements); nothing here reads them.
        public AbilityRuntime Casting { get; private set; }
        public int LastReached { get; private set; } = -1;

        // False while cooling down, for an empty slot, before Initialize, once the hero has fallen, while the fight is held
        // (FightHold), or for the Rush while the hero stands planted (HeroPlanted) or flies a jump (HeroAirborne): refused, it
        // neither strikes nor spends.
        public bool TryUse(int slot)
        {
            AbilityRuntime ability = SkillAt(slot);
            if (ability == null || !_owner.isActiveAndEnabled || !_owner.IsAlive || !ability.IsReady || IsHeld ||
                SkillRule.RefusedWhilePlanted(ability.Kind, IsPlanted) || SkillRule.RefusedWhileAirborne(ability.Kind, IsAirborne))
                return false;

            bool used;
            // What the press reached in its own reach (Wasted): -1 for a kind that reaches nothing at the press.
            int reached = -1;
            Casting = ability;
            switch (ability.Kind)
            {
                case AbilityKind.Vent:
                    _targeting.CollectNear(_owner, ability.Radius, _targets);
                    used = Vent(ability);
                    reached = _vented.Count;
                    _targets.Clear();
                    break;
                case AbilityKind.Burst:
                    _targeting.CollectNear(_owner, ability.Radius, _targets);
                    // The living enemies of the very circle the Burst strikes (AbilityRuntime.TryUse strikes each living one).
                    reached = Living(_targets);
                    used = ability.TryUse(_owner, _targets);
                    _targets.Clear();
                    break;
                default:
                    used = ability.TrySpend();
                    if (used)
                        reached = Begin(ability);
                    break;
            }
            Casting = null;
            if (!used)
                return false;
            LastReached = reached;
            if (slot == 1)
                Used?.Invoke();
            else
                SkillUsed?.Invoke(slot, ability);
            if (_flaredAt != null)
            {
                Health flared = _flaredAt;
                _flaredAt = null;
                Flared?.Invoke(flared);
            }
            if (_threw)
            {
                _threw = false;
                Thrown?.Invoke(slot, _throwFrom, _throwTo);
            }
            if (_barraged)
            {
                _barraged = false;
                Barraged?.Invoke(slot, _barrageAt, _barrageBlast);
            }
            if (reached == 0)
                Wasted?.Invoke(slot, ability);
            return true;
        }

        // A tap on slot's button that fired nothing (docs/57 5.3), reported by the button: the slot is locked (no runtime:
        // the run does not carry it), the fight is held, the hero's plant refuses its skill (the Rush: IsBlockedByPlant), the
        // hero's jump does (the Rush mid-air: IsBlockedInAir), or the skill cools down - the first of these that holds, so a
        // hold of the fight or of the hero comes before the
        // cooldown, which the line's cooldown_sec still tells. False, and nothing raised, for a press refused for anything
        // else - the button greyed by a choice, the pause or the run's end is not a skill's refusal.
        public bool ReportRefusedPress(int slot)
        {
            if (slot < 1 || slot > SlotCount)
                return false;
            AbilityRuntime ability = SkillAt(slot);
            AbilityRefusal reason;
            if (ability == null)
                reason = AbilityRefusal.Locked;
            else if (IsHeld)
                reason = AbilityRefusal.Held;
            else if (IsBlockedByPlant(slot))
                reason = AbilityRefusal.Planted;
            else if (IsBlockedInAir(slot))
                reason = AbilityRefusal.Airborne;
            else if (!ability.IsReady)
                reason = AbilityRefusal.Cooling;
            else
                return false;
            PressRefused?.Invoke(slot, reason);
            return true;
        }

        // A drag that began on slot's button (docs/57 5.3's stick_on_button), reported by the button once a press on it moves
        // as far as the stick's dead zone: the stick never takes a touch that began on the UI (HeroMovementInput), so that
        // drag steered nothing. stickHeld: another finger held the stick meanwhile.
        public void ReportDragFromButton(int slot, bool stickHeld)
        {
            if (slot >= 1 && slot <= SlotCount)
                DraggedFromButton?.Invoke(slot, stickHeld);
        }

        // The living targets of a collected list, as a strike reads them.
        private static int Living(List<IDamageable> targets)
        {
            int living = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                IDamageable target = targets[i];
                if (target != null && target.IsAlive)
                    living++;
            }
            return living;
        }

        // A skill's effect at the press; what it struck at the press (the Rush), or -1 for a skill that strikes nothing then.
        private int Begin(AbilityRuntime skill)
        {
            switch (skill.Kind)
            {
                case AbilityKind.Guard:
                    GuardArmor?.Invoke(skill.Amount);
                    break;
                case AbilityKind.Ward:
                    _owner.State.RaiseWard(SkillRule.WardOf(_owner.Maximum, skill.Amount));
                    break;
                case AbilityKind.Sigil:
                    Sigil.Begin(transform.position.x, ArenaFloor.FloorY(transform.position.y), skill.Radius, skill.Duration,
                        skill.Amount);
                    _sigilReached = 0;
                    break;
                case AbilityKind.Rush:
                    return Rush(skill);
                case AbilityKind.Dash:
                    PhaseDash();
                    break;
                case AbilityKind.Flare:
                    return Flare(skill);
                case AbilityKind.Groundbreak:
                    return Slam(skill);
                case AbilityKind.ScatterShot:
                    return Scatter(skill);
                case AbilityKind.HaloCast:
                case AbilityKind.PiercingVolley:
                    return Throw(skill);
                case AbilityKind.Barrage:
                    return Barrage(skill);
                case AbilityKind.CoilAnchor:
                    Anchor.Begin(transform.position.x, ArenaFloor.FloorY(transform.position.y), skill.Radius, skill.Duration,
                        skill.Amount);
                    _anchorDamage = SkillDamage(skill);
                    _anchorReached = 0;
                    break;
            }
            return -1;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // docs/69's skills 2 and 3 of the Voltwright (built 2026-12-09; docs/69 section 14), as the foundry simulation's
        // UseSkill plays them through the same bodies (DescentSimulation.Barrage.cs: FireBarrage, AnchorTick).
        // ---------------------------------------------------------------------------------------------------------------

        // The coil's slot, its shock (scaled at the press) and the enemies its ticks have found inside it (Wasted at its end).
        private int _anchorSlot;
        private float _anchorDamage;
        private int _anchorReached;
        // The living candidates' floor points, in Targeting's order, for the Barrage's densest point (grown, never shrunk).
        private float[] _xs = new float[32];
        private float[] _ys = new float[32];
        private bool _barraged;
        private Vector2 _barrageAt;
        private float _barrageBlast;

        // The weapon the Barrage fires: the Mortar handed over, else the first weapon (DevelopmentAutopilot reads its reach).
        public WeaponRuntime BarrageWeapon()
        {
            WeaponRuntime mortar = Mortar?.Invoke();
            return mortar ?? FirstWeapon?.Invoke();
        }

        // The Barrage: the densest point within the Mortar's reach (BarrageRule.Densest over the living candidates, the
        // Mortar's TargetReach and SplashRadius as the run has them), then each of its shells (BarrageRule.ShellsOf) onto it
        // at once - every living enemy within the Mortar's blast of it (BarrageRule.InBlast) struck for the skill's damage
        // scaled by the Mortar's build (SkillRule.Scaled), a gate boss its share (BarrageRule.OnGateBoss); each shell gathers
        // its blast anew, so what the first fells the next finds gone. Nothing moves the hero; no projectile object. Returns
        // the enemy-hits it landed: none, and it is wasted, with no enemy within the Mortar's reach.
        private int Barrage(AbilityRuntime skill)
        {
            WeaponRuntime mortar = BarrageWeapon();
            if (mortar == null)
                return 0;
            float x = transform.position.x, y = ArenaFloor.FloorY(transform.position.y);
            float reach = mortar.TargetReach, blast = mortar.SplashRadius;
            int count = 0;
            for (int i = 0; i < _targeting.CandidateCount; i++)
            {
                Health candidate = _targeting.LivingCandidateAt(i);
                if (candidate == null)
                    continue;
                if (count == _xs.Length)
                {
                    Array.Resize(ref _xs, count * 2);
                    Array.Resize(ref _ys, count * 2);
                }
                Vector3 at = candidate.transform.position;
                _xs[count] = at.x;
                _ys[count] = ArenaFloor.FloorY(at.y);
                count++;
            }
            int centre = BarrageRule.Densest(_xs, _ys, null, count, x, y, reach, blast, out _);
            if (centre < 0)
                return 0;
            float cx = _xs[centre], cy = _ys[centre];
            float damage = SkillRule.Scaled(skill.Damage, mortar.Damage, mortar.BaseDamage);
            int shells = BarrageRule.ShellsOf(skill.Amount);
            int hits = 0;
            for (int s = 0; s < shells; s++)
            {
                BarrageShells++;
                _targeting.CollectWithin(cx, cy, blast + .01f, _targets);
                for (int i = 0; i < _targets.Count; i++)
                {
                    if (!(_targets[i] is Health enemy) || !enemy.IsAlive)
                        continue;
                    Vector3 at = enemy.transform.position;
                    if (!BarrageRule.InBlast(at.x, ArenaFloor.FloorY(at.y), cx, cy, blast))
                        continue;
                    hits++;
                    BarrageHits++;
                    BarrageDealt += SkillStrike(enemy,
                        BarrageRule.OnGateBoss(damage, IsGateBoss != null && IsGateBoss(enemy), BarrageRule.GateBossShare));
                }
                _targets.Clear();
            }
            _barraged = true;
            _barrageAt = new Vector2(cx, cy);
            _barrageBlast = blast;
            return hits;
        }

        // One tick of the coil: every living enemy inside slowed by its share (the gate boss half, SkillRule.SlowOn) to the
        // next tick and shocked for its damage.
        private void AnchorTick()
        {
            _targeting.CollectWithin(Anchor.X, Anchor.Y, Anchor.Radius + .01f, _targets);
            for (int i = 0; i < _targets.Count; i++)
            {
                if (!(_targets[i] is Health enemy) || !enemy.IsAlive)
                    continue;
                Vector3 at = enemy.transform.position;
                if (!Anchor.Contains(at.x, ArenaFloor.FloorY(at.y)))
                    continue;
                _anchorReached++;
                bool boss = IsGateBoss != null && IsGateBoss(enemy);
                SlowStatus.On(enemy, FightHold)?.State.ApplySlow(SkillRule.SlowOn(Anchor.Slow, boss), SigilZone.HoldSeconds);
                AnchorDealt += SkillStrike(enemy, _anchorDamage);
            }
            _targets.Clear();
        }

        // ---------------------------------------------------------------------------------------------------------------
        // docs/69's skills 2 and 3 of the Bastion and the Beaconkeeper (built 2026-12-08; docs/69 section 12): each strikes
        // at the press, as the foundry simulation's UseSkill does through the same bodies (DescentSimulation.NewHeroes.cs:
        // Slam, Scatter, Throw) - the damage scaled by the first weapon (SkillRule.Scaled), the hero the source.
        // ---------------------------------------------------------------------------------------------------------------

        private float SkillDamage(AbilityRuntime skill)
        {
            WeaponRuntime first = FirstWeapon?.Invoke();
            return first != null ? SkillRule.Scaled(skill.Damage, first.Damage, first.BaseDamage) : skill.Damage;
        }

        // A skill's strike on an enemy: what it took off.
        private float SkillStrike(Health enemy, float damage)
        {
            float before = enemy.Current;
            enemy.ApplyDamage(new DamageContext(damage, _owner));
            float dealt = before - enemy.Current;
            KitSkillDealt += dealt;
            return dealt;
        }

        // Groundbreak: the halo's bank cashed (RetortCash; none without the Bastion's kit), every living enemy within its
        // reach struck for the scaled damage plus the bank times the skill's amount (BastionRule.GroundbreakStrike) and, but
        // the gate boss, dazed for its seconds (SlowStatus). Returns how many it struck.
        private int Slam(AbilityRuntime skill)
        {
            float bank = RetortCash != null ? RetortCash() : 0f;
            RetortCashed += bank;
            float strike = BastionRule.GroundbreakStrike(SkillDamage(skill), bank, skill.Amount);
            _targeting.CollectNear(_owner, skill.Radius, _targets);
            int struck = 0;
            for (int i = 0; i < _targets.Count; i++)
            {
                if (!(_targets[i] is Health enemy) || !enemy.IsAlive)
                    continue;
                struck++;
                SkillStrike(enemy, strike);
                if (enemy.IsAlive && (IsGateBoss == null || !IsGateBoss(enemy)))
                    SlowStatus.On(enemy, FightHold)?.State.Daze(skill.Duration);
            }
            _targets.Clear();
            return struck;
        }

        // Scatter Shot: every living enemy within its reach struck for the scaled damage - the gate boss its share of it
        // (BeaconkeeperRule.OnGateBoss, SkillsBossShare) - then slowed by its share for its seconds, half of it on the gate
        // boss (SkillRule.SlowOn). Returns how many it struck.
        private int Scatter(AbilityRuntime skill)
        {
            float damage = SkillDamage(skill);
            _targeting.CollectNear(_owner, skill.Radius, _targets);
            int struck = 0;
            for (int i = 0; i < _targets.Count; i++)
            {
                if (!(_targets[i] is Health enemy) || !enemy.IsAlive)
                    continue;
                struck++;
                bool boss = IsGateBoss != null && IsGateBoss(enemy);
                SkillStrike(enemy, OnGateBoss(enemy, damage));
                if (enemy.IsAlive)
                    SlowStatus.On(enemy, FightHold)?.State.ApplySlow(SkillRule.SlowOn(skill.Amount, boss), skill.Duration);
            }
            _targets.Clear();
            return struck;
        }

        // Halo Cast, Piercing Volley: one capsule at the press from the hero, the skill's amount long and its radius either
        // side (SkillRule.Heading, LineEnd, OnPath), every living enemy on it struck for the scaled damage. Its heading: the
        // autopilot's (TryUse(slot, heading), any length but none); else at the heaviest elite or gate boss between the
        // throw's inner reach and its length (HeavyFor: the simulation's HeavyBeyond); else along the stick; else at the
        // nearest enemy within its length; else the way the hero last walked. Returns how many it struck.
        private int Throw(AbilityRuntime skill)
        {
            float x = transform.position.x, y = ArenaFloor.FloorY(transform.position.y);
            Vector2 heading = _pressHeading;
            if (heading == Vector2.zero)
            {
                Health heavy = HeavyFor(skill, x, y);
                if (heavy != null)
                    heading = new Vector2(heavy.transform.position.x - x, ArenaFloor.FloorY(heavy.transform.position.y) - y);
                else
                {
                    heading = Heading != null ? Heading() : Vector2.zero;
                    if (heading.sqrMagnitude < .05f * .05f)
                    {
                        Health nearest = _targeting.Acquire(skill.Amount);
                        heading = nearest != null
                            ? new Vector2(nearest.transform.position.x - x, ArenaFloor.FloorY(nearest.transform.position.y) - y)
                            : _facing;
                    }
                }
            }
            SkillRule.Heading(heading.x, heading.y, out float hx, out float hy);
            float toX = SkillRule.LineEnd(x, hx, skill.Amount), toY = SkillRule.LineEnd(y, hy, skill.Amount);
            float damage = SkillDamage(skill);
            bool volley = skill.Kind == AbilityKind.PiercingVolley;
            _targeting.CollectWithin((x + toX) * .5f, (y + toY) * .5f, skill.Amount * .5f + skill.Radius, _targets);
            int struck = 0;
            for (int i = 0; i < _targets.Count; i++)
            {
                if (!(_targets[i] is Health enemy) || !enemy.IsAlive)
                    continue;
                Vector3 at = enemy.transform.position;
                if (!SkillRule.OnPath(at.x, ArenaFloor.FloorY(at.y), x, y, toX, toY, skill.Radius))
                    continue;
                struck++;
                // Piercing Volley: the gate boss its share (BeaconkeeperRule.SkillsBossShare).
                SkillStrike(enemy, volley ? OnGateBoss(enemy, damage) : damage);
            }
            _targets.Clear();
            _threw = true;
            _throwFrom = new Vector2(x, y);
            _throwTo = new Vector2(toX, toY);
            return struck;
        }

        private bool _threw;
        private Vector2 _throwFrom;
        private Vector2 _throwTo;

        // The heaviest elite or gate boss (IsHeavy) standing between the throw's inner reach - Halo Cast's: the first
        // weapon's reach (SkillFootwork.ThrowInner) - and its length (SkillRule.WithinBand), the nearest on a tie
        // (BeaconkeeperRule.Heavier); null with none.
        private Health HeavyFor(AbilityRuntime skill, float x, float y)
        {
            if (IsHeavy == null)
                return null;
            WeaponRuntime first = FirstWeapon?.Invoke();
            float inner = Cryptforge.Core.SkillFootwork.ThrowInner(skill.Kind, first != null ? first.TargetReach : 0f);
            Health best = null;
            float bestMaximum = 0f, bestDistance = 0f;
            for (int i = 0; i < _targeting.CandidateCount; i++)
            {
                Health candidate = _targeting.LivingCandidateAt(i);
                if (candidate == null || !IsHeavy(candidate))
                    continue;
                Vector3 at = candidate.transform.position;
                float d = ArenaFloor.FloorDistanceSquared(at.x, ArenaFloor.FloorY(at.y), x, y);
                if (!SkillRule.WithinBand(d, inner, skill.Amount))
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

        // docs/69's Signal Flare (the Beaconkeeper's skill 1): the heaviest enemy within its reach (Targeting.Heaviest: the
        // most maximum health, the nearest on a tie) takes its damage and every other enemy within BeaconkeeperRule.FlareSplash
        // of it the splash's, both scaled by the first weapon's build (SkillRule.Scaled; the splash through its one body,
        // BeaconkeeperRule.Splash), a gate boss its share of either (BeaconkeeperRule.OnGateBoss, SkillsBossShare), all the
        // ability's work; then it is marked for the flare's seconds (Mark). Returns how many it struck: none, and the flare is
        // wasted, with no enemy in reach.
        private int Flare(AbilityRuntime skill)
        {
            Health target = _targeting.Heaviest(skill.Radius);
            if (target == null)
                return 0;
            WeaponRuntime first = FirstWeapon?.Invoke();
            float scale = first != null ? SkillRule.Scaled(1f, first.Damage, first.BaseDamage) : 1f;
            float damage = first != null ? SkillRule.Scaled(skill.Damage, first.Damage, first.BaseDamage) : skill.Damage;
            _targeting.CollectNear(target, BeaconkeeperRule.FlareSplash, _splash);
            int struck = 1;
            float before = target.Current;
            target.ApplyDamage(new DamageContext(OnGateBoss(target, damage), _owner));
            FlareDealt += before - target.Current;
            float splash = BeaconkeeperRule.Splash(BeaconkeeperRule.FlareSplashDamage, scale);
            for (int i = 0; i < _splash.Count; i++)
            {
                if (!(_splash[i] is Health near) || !near.IsAlive)
                    continue;
                struck++;
                float was = near.Current;
                near.ApplyDamage(new DamageContext(OnGateBoss(near, splash), _owner));
                FlareDealt += was - near.Current;
            }
            _splash.Clear();
            if (target.IsAlive)
                Mark?.Invoke(target, skill.Duration);
            _flaredAt = target;
            return struck;
        }

        // What the Beaconkeeper's skill lands on an enemy: a gate boss its share (BeaconkeeperRule.SkillsBossShare), anyone else all of it.
        private float OnGateBoss(Health enemy, float damage) =>
            BeaconkeeperRule.OnGateBoss(damage, IsGateBoss != null && IsGateBoss(enemy), BeaconkeeperRule.SkillsBossShare);

        // The flare's target of this press, for Flared after Used.
        private Health _flaredAt;

        // What Signal Flare's strikes took off over the run (telemetry's flare_dealt): its target's and its splash's.
        public float FlareDealt { get; private set; }

        // docs/46's Phase Dash: along the stick's heading (or the autopilot's, TryUse(slot, heading)), or with no finger down
        // the way the hero last steered; the dash itself and its guard begin at the next walk step (HeroMovementInput). It
        // strikes nothing, so it is never wasted.
        private void PhaseDash()
        {
            Vector2 heading = _pressHeading.sqrMagnitude >= .05f * .05f ? _pressHeading
                : Heading != null ? Heading() : Vector2.zero;
            if (heading.sqrMagnitude < .05f * .05f)
                heading = _facing;
            Dash.Begin(heading.x, heading.y);
            DashesMade++;
        }

        // Phase Dashes pressed this run (telemetry's dashes; the Rush's are its uses).
        public int DashesMade { get; private set; }

        // A skill's effect as it ends.
        private void End(AbilityRuntime skill)
        {
            if (skill.Kind == AbilityKind.Guard)
                GuardArmor?.Invoke(0f);
            else if (skill.Kind == AbilityKind.Ward)
                _owner.State.ClearWard();
        }

        // Shield Rush: along the stick's heading, or with no finger down at the nearest enemy within its seek, or the way
        // the hero last walked. Every enemy within the path's radius takes the damage scaled by the first weapon and, but the
        // gate boss, a daze; the dash itself begins at the next walk step (HeroMovementInput). Returns how many it struck.
        private int Rush(AbilityRuntime skill)
        {
            float x = transform.position.x, y = ArenaFloor.FloorY(transform.position.y);
            Vector2 heading = _pressHeading.sqrMagnitude >= .05f * .05f ? _pressHeading
                : Heading != null ? Heading() : Vector2.zero;
            if (heading.sqrMagnitude < .05f * .05f)
            {
                Health nearest = _targeting.Acquire(SkillRule.RushSeek);
                heading = nearest != null
                    ? new Vector2(nearest.transform.position.x - x, ArenaFloor.FloorY(nearest.transform.position.y) - y)
                    : _facing;
            }
            // The heading as the dash will take it (HeroDash.Begin normalises it the same way).
            float length = heading.magnitude;
            float hx = length > 1e-5f ? heading.x / length : 0f, hy = length > 1e-5f ? heading.y / length : -1f;
            float toX = x + hx * skill.Amount, toY = y + hy * skill.Amount;
            WeaponRuntime first = FirstWeapon?.Invoke();
            float damage = first != null ? SkillRule.Scaled(skill.Damage, first.Damage, first.BaseDamage) : skill.Damage;
            _targeting.CollectWithin((x + toX) * .5f, (y + toY) * .5f, skill.Amount * .5f + skill.Radius, _targets);
            // Every enemy on the path; with SkillRule.RushStopsOnImpact the first ahead halts the dash short of it, and the
            // strike reaches no farther than it (the simulation's Rush, through the same bodies).
            float impact = float.PositiveInfinity;
            for (int i = _targets.Count - 1; i >= 0; i--)
            {
                if (!(_targets[i] is Health enemy) || !enemy.IsAlive)
                {
                    _targets.RemoveAt(i);
                    continue;
                }
                Vector3 at = enemy.transform.position;
                float ex = at.x, ey = ArenaFloor.FloorY(at.y);
                if (!SkillRule.OnPath(ex, ey, x, y, toX, toY, skill.Radius))
                {
                    _targets.RemoveAt(i);
                    continue;
                }
                float along = SkillRule.Along(ex, ey, x, y, hx, hy);
                if (along > 0f)
                    impact = Math.Min(impact, along);
            }
            float travel = skill.Amount;
            if (SkillRule.RushStopsOnImpact && !float.IsPositiveInfinity(impact))
            {
                travel = SkillRule.ImpactTravel(impact, skill.Amount);
                float reachX = x + hx * impact, reachY = y + hy * impact;
                for (int i = _targets.Count - 1; i >= 0; i--)
                {
                    Vector3 at = ((Health)_targets[i]).transform.position;
                    if (!SkillRule.OnPath(at.x, ArenaFloor.FloorY(at.y), x, y, reachX, reachY, skill.Radius))
                        _targets.RemoveAt(i);
                }
            }
            Dash.Begin(hx, hy, travel);
            int struck = 0;
            for (int i = 0; i < _targets.Count; i++)
            {
                var enemy = (Health)_targets[i];
                if (!enemy.IsAlive)
                    continue;
                struck++;
                enemy.ApplyDamage(new DamageContext(damage, _owner));
                if (enemy.IsAlive && (IsGateBoss == null || !IsGateBoss(enemy)))
                    SlowStatus.On(enemy, FightHold)?.State.Daze(SkillRule.DazeSeconds);
            }
            _targets.Clear();
            return struck;
        }

        // One tick of the glyph: every enemy inside slowed (half on the gate boss) and heated until the next, an unburnt one
        // lit with a direct stack.
        private void SigilTick()
        {
            _targeting.CollectWithin(Sigil.X, Sigil.Y, Sigil.Radius + .01f, _targets);
            for (int i = 0; i < _targets.Count; i++)
            {
                if (!(_targets[i] is Health enemy) || !enemy.IsAlive)
                    continue;
                Vector3 at = enemy.transform.position;
                if (!Sigil.Contains(at.x, ArenaFloor.FloorY(at.y)))
                    continue;
                _sigilReached++;
                SlowStatus slow = SlowStatus.On(enemy, FightHold);
                if (slow == null)
                    continue;
                bool boss = IsGateBoss != null && IsGateBoss(enemy);
                slow.State.ApplySlow(SkillRule.SlowOn(Sigil.Slow, boss), SigilZone.HoldSeconds);
                slow.State.ApplyHeat(SkillRule.HeatOn(SkillRule.SigilHeat, boss, SkillRule.GateBossHeatShare), SigilZone.HoldSeconds);
                if (!enemy.TryGetComponent(out BurnStatus burn) || !burn.IsBurning)
                    Ignite?.Invoke(enemy, SkillRule.SigilStacks);
            }
            _targets.Clear();
        }

        // Crucible Vent (docs/45): every burning enemy in reach spends its stacks at once; each spent stack deals the
        // ability's damage to it and to every living enemy within BurnRule.VentSplashRadius of it. The stacks are all
        // spent before any damage lands, so an eruption that fells a neighbour never takes that neighbour's own stacks
        // with it unspent. A Vent with nothing burning in reach is still spent, as the player chose the moment.
        private bool Vent(AbilityRuntime ability)
        {
            if (!ability.TrySpend())
                return false;
            _vented.Clear();
            _ventedStacks.Clear();
            for (int i = 0; i < _targets.Count; i++)
            {
                if (!(_targets[i] is Health enemy) || !enemy.IsAlive)
                    continue;
                // TryGetComponent: a failed GetComponent allocates in the Editor for every unburnt enemy in reach.
                if (!enemy.TryGetComponent(out BurnStatus burn) || !burn.IsBurning)
                    continue;
                _vented.Add(enemy);
                _ventedStacks.Add(burn.Consume());
            }
            for (int i = 0; i < _vented.Count; i++)
            {
                Health centre = _vented[i];
                float damage = BurnRule.VentDamage(_ventedStacks[i], ability.Damage);
                _targeting.CollectNear(centre, BurnRule.VentSplashRadius, _splash);
                if (centre.IsAlive)
                    centre.ApplyDamage(new DamageContext(damage, _owner));
                for (int j = 0; j < _splash.Count; j++)
                {
                    IDamageable near = _splash[j];
                    if (near != null && near.IsAlive)
                        near.ApplyDamage(new DamageContext(damage, _owner));
                }
                _splash.Clear();
                Vented?.Invoke(centre, _ventedStacks[i]);
            }
            return true;
        }

        // The run leaves the floor (CombatSetup.OnCheckpointChosen, as Descend takes it down: the foundry and the hall arena
        // alike): the glyph goes out with the floor it was drawn on - its decal with it (CombatEffectsView reads the zone) -
        // and is wasted, as it would be going out on its own, if none of its ticks found an enemy. The simulation's Descend
        // puts out its own (DescentSimulation.HeroSkills.cs). The guard and the ward ride on the hero and hold.
        public void LeaveFloor()
        {
            // The Voltwright's coil goes out with its floor the same way.
            if (Anchor != null && Anchor.IsLive)
            {
                Anchor.End();
                if (_anchorReached == 0)
                    Wasted?.Invoke(_anchorSlot, _slots[_anchorSlot - 1]);
            }
            if (Sigil == null || !Sigil.IsLive)
                return;
            Sigil.End();
            if (_sigilReached == 0)
                Wasted?.Invoke(_sigilSlot, _slots[_sigilSlot - 1]);
        }

        private void Update()
        {
            if (Ability == null || !_owner.isActiveAndEnabled || !_owner.IsAlive || Time.deltaTime <= 0f)
                return;
            float deltaTime = Time.deltaTime;
            // The boss's reveal holds the fight (FightHold), and every slot with it as it holds every weapon and burn: no
            // cooldown readies, no guard or ward runs down, the glyph neither ticks nor fades, and the slows and dazes
            // they laid keep their seconds (SlowStatus) - the simulation's frame and TickSkills hold on its reveal the same
            // way (the review of 2026-12-04 held skills 2 and 3; skill 1, the Forge Burst or the Crucible Vent, since
            // 2026-12-05, its cooldown having run on through the ~2.6 s while every weapon waited). A dash in flight stops
            // where it is while the hero cannot walk - the reveal switched the stick off, or the roots plant it - rather
            // than wait to lunge on along its old heading once it walks again (HeroDash.Stop; the simulation stops its own
            // at its walk step).
            bool held = IsHeld;
            // Slot 1's effect ends as its seconds run out, as skills 2 and 3's below: docs/69's Molten Guard (a Guard in slot
            // 1) takes its armour off; nothing for the Burst and the Vent, which hold no seconds, the dash or Overclock.
            bool wasActive = Ability.IsActive;
            Ability.Tick(deltaTime, held);
            if (wasActive && !Ability.IsActive)
                End(Ability);
            if (Heading != null)
            {
                Vector2 steer = Heading();
                if (steer.sqrMagnitude >= .05f * .05f)
                    _facing = steer;
            }
            if (Dash != null && Dash.IsDashing && (held || IsPlanted))
                Dash.Stop();
            for (int i = 1; i < SlotCount; i++)
            {
                AbilityRuntime skill = _slots[i];
                if (skill == null)
                    continue;
                _active[i] = skill.IsActive;
                skill.Tick(deltaTime, held);
                if (_active[i] && !skill.IsActive)
                    End(skill);
            }
            if (Sigil != null && Sigil.IsLive)
            {
                for (int ticks = Sigil.Tick(deltaTime, held); ticks > 0; ticks--)
                    SigilTick();
                // The glyph has gone out: wasted if none of its ticks found an enemy inside it.
                if (!Sigil.IsLive && _sigilReached == 0)
                    Wasted?.Invoke(_sigilSlot, _slots[_sigilSlot - 1]);
            }
            // The Voltwright's coil the same way, on its own clock.
            if (Anchor != null && Anchor.IsLive)
            {
                for (int ticks = Anchor.Tick(deltaTime, held); ticks > 0; ticks--)
                    AnchorTick();
                if (!Anchor.IsLive && _anchorReached == 0)
                    Wasted?.Invoke(_anchorSlot, _slots[_anchorSlot - 1]);
            }
        }
    }
}
