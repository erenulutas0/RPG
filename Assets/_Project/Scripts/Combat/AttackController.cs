using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cryptforge.Combat
{
    public sealed class AttackController : MonoBehaviour, INeighbourhood
    {
        [SerializeField] private Health _owner;
        [SerializeField] private Targeting _targeting;
        private readonly List<IDamageable> _nearby = new List<IDamageable>();
        // Enemies within the weapon's PulseRadius of this attacker, gathered only when it actually pulses. A different
        // circle from _nearby's and drawn round a different centre: the attacker, not what it hit.
        private readonly List<IDamageable> _inPulseRadius = new List<IDamageable>();
        // Enemies within the weapon's CritSplashRadius of the target, for the splinter a critical strike throws. Gathered
        // before the strike, because whether the strike crits is the weapon's business and not this controller's.
        private readonly List<IDamageable> _inCritSplashRadius = new List<IDamageable>();
        // Enemies within the weapon's KillBurstRadius of an enemy its strike has just felled, for that enemy's burst.
        // Gathered when the runtime asks (INeighbourhood), once per kill, because where a burst is centred is only known
        // once the strike has landed - and only asked for by a weapon that carries a burst, so an enemy's attack never
        // gathers it.
        private readonly List<IDamageable> _inKillBurstRadius = new List<IDamageable>();
        private WeaponRuntime _weapon;
        // The weapons after the first, in slot order; null on every attacker that carries one weapon, which is every
        // enemy, so a horde of forty pays one null check a frame for the hero's loadout - no list, no loop.
        private List<WeaponRuntime> _moreWeapons;

        // Strikes of the first weapon. The body swings with it alone (docs/42, risks): a hero with three weapons must
        // not play three swings, so Attacked, Struck and this count stay the first weapon's, as they were.
        public int AttackCount { get; private set; }
        // Null until Initialize; behaviours such as enrage modify this runtime, never the definition. Always slot 0.
        public WeaponRuntime Weapon => _weapon;
        // How many weapons this attacker fires, 1 once initialised.
        public int WeaponCount => _weapon == null ? 0 : 1 + (_moreWeapons?.Count ?? 0);
        // For tests: the weapon this attacker fires in the given slot (0 is Weapon), as AddWeapon placed it.
        internal WeaponRuntime WeaponAt(int slot) => slot == 0 ? _weapon : _moreWeapons[slot - 1];
        // While set, this attacker neither readies nor strikes: its cooldowns stand still and no strike is due. The foundry's
        // gate boss is held so while it winds up a slam and while its hammer is in the floor (WardenSlamService,
        // WardenRule.RecoverySeconds), and floor 3's Cinder Bloom while its bloom is open (GloamService, BloomRule).
        public bool IsHeld { get; set; }
        // A hold on every fight at once, asked each frame: while it answers true this attacker neither readies nor strikes,
        // as while IsHeld. The foundry's boss reveal holds the fight while the camera is at the gate, so that nothing is
        // fought off screen (BossRevealView, EncounterController.IsRevealHeld): the encounter hands it to every enemy it
        // spawns - a horde enemy's holds while the forge holds the horde frozen too (EncounterController.HordeFightHold) -
        // and the composition root to the hero. Null where nothing holds the fight.
        public Func<bool> FightHold { get; set; }
        private bool IsFightHeld => FightHold != null && FightHold();
        // The foundry's gate boss while it stands (EncounterController.GateBoss), handed to every strike so a weapon's
        // landings on it take the weapon's share (WeaponRuntime.GateBossShare, WardenRule: the Sword's 1.5). Set on the
        // hero's attacker by WardenSlamService, which runs before every attacker; null on every enemy's, and wherever no
        // gate boss stands.
        public IDamageable GateBoss { get; set; }
        // The foundry's elites standing (EncounterController.Elites: a list it fills as an elite room's wave walks in and
        // empties as the wave goes), handed to every strike so a weapon's landings on them take the weapon's share
        // (WeaponRuntime.EliteShare, EliteRule: the Daggers' 2). Set once on the hero's attacker by CombatSetup; null on
        // every enemy's.
        public IReadOnlyList<IDamageable> Elites { get; set; }
        // docs/57's daze on this attacker (SlowStatus.On sets it on the enemy's first touch): while dazed its weapon's clock
        // runs and it swings at nothing, as the simulation's EnemyAttack holds it. Null on every body no skill has touched.
        internal SlowStatus Slow { get; set; }
        // docs/69's new heroes' kits (built 2026-12-07 behind their development switches; HeroKits): the step every weapon's
        // cooldown takes (Overclock), the Bow's target (the Beacon's aim) and the passive after each strike (the retort's
        // flare, the arcs, the kindling). Set on the hero's attacker by CombatSetup for such a hero alone; null on every
        // enemy's and every other hero's, whose strikes are as they always were.
        public IHeroKit Kit { get; set; }
        // How many of the enemies the last strike reached - its target and its circle (the splash round it, an aura's round
        // the attacker) - its own landings felled; counted only where CountsFelled is set (the hero's attacker, for docs/69's
        // Voltwright unlock: HeroUnlock.IsThreeKillStrike), 0 on every other.
        public bool CountsFelled { get; set; }
        public int LastStrikeFelled { get; private set; }
        // The weapon whose landings are falling right now, so whoever hears an enemy fall inside them knows what felled it
        // (the achievements' "with the Sword"); null outside a strike.
        public WeaponRuntime Striking { get; private set; }
        // docs/70's shared weapons in the scene (built 2026-12-07 behind development/shared-weapons.txt): the Anvil's pin, the
        // Lance's count and the mines' ground and their events (SharedWeaponsKit). Set on the hero's attacker by CombatSetup with
        // the switch alone; null on every enemy's and on the hero's without it.
        public SharedWeaponsKit Shared { get; set; }
        // docs/70's Ember Mines: the mines this attacker's Mines weapon has laid and that still lie, made the first time such a
        // weapon steps (Fire) - null on every attacker that never carried one, every enemy's among them. A fixed pool of
        // EmberMineRule.Cap points, no collider and no update of its own; and the enemies a burst caught, a list kept for it.
        public EmberMineField Mines => _mines;
        private EmberMineField _mines;
        private List<IDamageable> _mineCaught;
        // Room for every candidate a burst may catch without the list growing mid-fight (the foundry's horde stands at 40).
        private const int MineCaughtCapacity = 64;
        public event Action Attacked;
        // The target of each successful attack, right after Attacked, so views can place a strike effect at it.
        public event Action<Health> Struck;
        // Every weapon's successful attack, the first's included and right after its Struck, with the weapon that made
        // it, for a view that draws each weapon's own strike.
        public event Action<Health, WeaponRuntime> StruckWith;

        public void Initialize(WeaponRuntime weapon)
        {
            if (_owner == null || _targeting == null)
                throw new InvalidOperationException("AttackController needs owner and targeting references.");
            if (_weapon != null)
                throw new InvalidOperationException("AttackController has already been initialized.");

            _weapon = weapon ?? throw new ArgumentNullException(nameof(weapon));
        }

        // A pooled body back on the floor (EncounterController's horde pool): armed as Initialize arms a new one - its one
        // weapon restored to what its definition makes (WeaponRuntime.Restore: base stats, the initial delay's cooldown);
        // nothing holding it, no gate boss or elites, no strike counted - and heard by no one until its views take it up
        // again as it is enabled. Only while it is off the floor, after Initialize; the pool keeps a body to its kind, so
        // the weapon is its definition's.
        internal void Rearm()
        {
            if (_weapon == null)
                throw new InvalidOperationException("AttackController needs Initialize before it is rearmed.");
            if (gameObject.activeInHierarchy)
                throw new InvalidOperationException("Only an attacker off the floor is rearmed.");

            _weapon.Restore();
            _moreWeapons = null;
            AttackCount = 0;
            IsHeld = false;
            FightHold = null;
            GateBoss = null;
            Elites = null;
            Kit = null;
            Shared = null;
            _mines?.Clear();
            CountsFelled = false;
            LastStrikeFelled = 0;
            Striking = null;
            Attacked = null;
            Struck = null;
            StruckWith = null;
            _nearby.Clear();
            _inPulseRadius.Clear();
            _inCritSplashRadius.Clear();
            _inKillBurstRadius.Clear();
        }

        // Puts a further weapon in the next slot, fired after every weapon before it. The loadout decides what the hero
        // holds (WeaponLoadout); this only fires it, in the order the loadout added it.
        public void AddWeapon(WeaponRuntime weapon)
        {
            if (weapon == null)
                throw new ArgumentNullException(nameof(weapon));
            if (_weapon == null)
                throw new InvalidOperationException("AttackController needs Initialize before a second weapon.");
            if (WeaponCount == WeaponLoadout.MaxSlots)
                throw new InvalidOperationException($"An attacker fires at most {WeaponLoadout.MaxSlots} weapons.");
            if (ReferenceEquals(weapon, _weapon) || (_moreWeapons != null && _moreWeapons.Contains(weapon)))
                throw new InvalidOperationException("That weapon is already fired by this attacker.");

            if (_moreWeapons == null)
                _moreWeapons = new List<WeaponRuntime>(WeaponLoadout.MaxSlots - 1);
            _moreWeapons.Add(weapon);
        }

        // One Update for every weapon, in slot order: Unity does not order Update across components, and the simulation
        // fires the same slots in the same order (DescentSimulation.StrikeInSlotOrder). Each weapon acquires its own
        // target with its own reach after the slots before it have struck, so a later slot never strikes what an earlier
        // one felled this frame - Targeting skips the fallen.
        private void Update() => Step(Time.deltaTime);

        // One frame of every weapon, Update's body: internal so a test can time a frame's own work (docs/70's mines).
        internal void Step(float deltaTime)
        {
            if (_weapon == null || IsHeld || IsFightHeld || !_owner.isActiveAndEnabled || !_owner.IsAlive || deltaTime <= 0f)
                return;

            Kit?.Frame(deltaTime);
            Fire(_weapon, deltaTime, true);
            if (_moreWeapons == null)
                return;
            for (int i = 0; i < _moreWeapons.Count; i++)
                Fire(_moreWeapons[i], deltaTime, false);
        }

        private void Fire(WeaponRuntime weapon, float deltaTime, bool first)
        {
            IHeroKit kit = Kit;
            weapon.Tick(kit != null ? kit.WeaponStep(deltaTime) : deltaTime);
            // docs/70's Ember Mines lay rather than strike: their slot steps the field, bursts what was stepped on and lays a
            // mine when ready (the simulation's MinesSlot; no other weapon lays mines).
            if (weapon.Pattern.LaysMines)
            {
                FireMines(weapon, deltaTime, first);
                return;
            }
            if (!weapon.IsReady)
                return;
            if (Slow != null && Slow.IsDazed)
                return;

            // Its Range, or an aura's own circle (WeaponRuntime.TargetReach) - or the kit's own aim for it (docs/69's Beacon).
            Health target = kit != null ? kit.Aim(weapon, weapon.TargetReach) ?? _targeting.Acquire(weapon.TargetReach)
                : _targeting.Acquire(weapon.TargetReach);
            if (target == null)
                return;

            // Splash candidates are gathered only for a ready attack, into a reused list. The lists are shared by every
            // slot because each slot fills and spends them before the next one starts. An aura's circle is round this
            // attacker, as the pulse's is (docs/63's Cinder Saw); every other splash's round the target.
            _nearby.Clear();
            float splashRadius = weapon.SplashRadius;
            if (splashRadius > 0f && weapon.Pattern.StrikesAlongLine)
                // docs/70's Searing Lance: the line from this attacker through the target out to its reach, where an area
                // weapon gathers its circle (the simulation's CollectAlongLine).
                CollectAlongLine(target, weapon.TargetReach, splashRadius);
            else if (splashRadius > 0f)
                _targeting.CollectNear(weapon.Pattern.StrikesRoundWielder ? _owner : target, splashRadius, _nearby);
            // The same, for the pulse, round this attacker. Nothing pulses until a card grants one, so this costs a
            // float comparison on every attack any enemy ever makes.
            _inPulseRadius.Clear();
            if (weapon.PulseDamage > 0f)
                _targeting.CollectNear(_owner, weapon.PulseRadius, _inPulseRadius);
            _inCritSplashRadius.Clear();
            if (weapon.CritSplash > 0f)
                _targeting.CollectNear(target, weapon.CritSplashRadius, _inCritSplashRadius);
            // docs/69's Voltwright's arcs leave from where the shell's target stood as it was struck.
            float targetX = 0f, targetY = 0f;
            if (kit != null)
            {
                Vector3 at = target.transform.position;
                targetX = at.x;
                targetY = ArenaFloor.FloorY(at.y);
            }
            Striking = weapon;
            bool struck = weapon.TryAttack(target, _owner, _nearby, _inPulseRadius, _inCritSplashRadius,
                weapon.KillBurst > 0f ? this : null, GateBoss, Elites);
            Striking = null;
            if (!struck)
                return;
            if (CountsFelled)
                LastStrikeFelled = Felled(target);
            // docs/69's passive after a strike of the weapon it rides on, before anything hears of the strike (the
            // simulation's KitStruck comes before the Riftblade's wound and Ember Memory's burn).
            kit?.Struck(weapon, target, targetX, targetY, _nearby);
            // docs/70's Gravity Anvil pins what it struck (SharedWeaponsKit; nothing for any other weapon), as the simulation's
            // PinStruck follows its KitStruck.
            if (Shared != null && weapon.Pattern.HoldsACrowd)
                Shared.Struck(weapon, target, _nearby);

            if (first)
            {
                AttackCount++;
                Attacked?.Invoke();
                Struck?.Invoke(target);
            }
            StruckWith?.Invoke(target, weapon);
        }

        // The strike's own landings that felled what they struck: its target, and every other enemy of its circle (living
        // as it was gathered).
        private int Felled(Health target)
        {
            int felled = target.IsAlive ? 0 : 1;
            for (int i = 0; i < _nearby.Count; i++)
            {
                IDamageable other = _nearby[i];
                if (other != null && !ReferenceEquals(other, target) && !other.IsAlive)
                    felled++;
            }
            return felled;
        }

        // docs/70's Searing Lance: every living candidate within the line's half-width of the segment from this attacker through
        // the target to the lance's reach (SearingLanceRule.LineEnd, Targeting.CollectAlong), the target among them.
        private void CollectAlongLine(Health target, float reach, float halfWidth)
        {
            Vector3 from = transform.position, through = target.transform.position;
            float fromX = from.x, fromY = ArenaFloor.FloorY(from.y);
            SearingLanceRule.LineEnd(fromX, fromY, through.x, ArenaFloor.FloorY(through.y), reach, out float endX, out float endY);
            _targeting.CollectAlong(fromX, fromY, endX, endY, halfWidth, _nearby);
            Shared?.Gathered(_nearby.Count, _nearby.Contains(target));
        }

        // docs/70's Ember Mines, after the weapon's cadence ticked (the simulation's MinesSlot): the field ages (Update runs
        // only while the fight is not held, so the reveal holds it), every armed mine an enemy stands on bursts - oldest first -
        // and a ready weapon lays a mine round this attacker while an enemy stands within its reach. A lay is the weapon's
        // attack (the first weapon's swing, if it is the first); a burst its strike (StruckWith, on the enemy that set it off).
        // Nothing allocates once the field is made: its pool is fixed and the burst's list is kept.
        private void FireMines(WeaponRuntime weapon, float deltaTime, bool first)
        {
            if (_mines == null)
            {
                _mines = new EmberMineField();
                _mineCaught = new List<IDamageable>(MineCaughtCapacity);
            }
            _mines.Step(deltaTime);
            for (int i = 0; i < _mines.Count;)
            {
                Health trigger = _mines.IsArmed(i) ? _targeting.SteppingOn(_mines.X(i), _mines.Y(i), EmberMineRule.TriggerRadius) : null;
                if (trigger == null)
                {
                    i++;
                    continue;
                }
                float x = _mines.X(i), y = _mines.Y(i);
                _mines.RemoveAt(i);
                BurstMine(weapon, trigger, x, y);
                if (!_owner.IsAlive)
                    return;
            }
            if (!weapon.IsReady)
                return;
            Health target = _targeting.Acquire(weapon.TargetReach);
            if (target == null || !weapon.TryLay())
                return;
            Vector3 at = transform.position;
            float heroX = at.x, heroY = ArenaFloor.FloorY(at.y);
            EmberMineRule.Spot(_mines.Laid, heroX, heroY, EmberMineRule.RingRadius, out float mx, out float my);
            // A spot off the floor (a wall, the court's edge) is no spot: the mine falls at the hero's feet.
            if (Shared != null && !Shared.Ground(mx, my))
            {
                mx = heroX;
                my = heroY;
            }
            _mines.Lay(mx, my);
            Shared?.Laid(mx, my);
            if (first)
            {
                AttackCount++;
                Attacked?.Invoke();
                Struck?.Invoke(target);
            }
        }

        // One mine's burst, as the weapon's strike: every living enemy within its blast (the weapon's SplashRadius, Area
        // widening it; EmberMineRule.InBlast) takes its landing (WeaponRuntime.Blast, through the gate boss's and the elites'
        // shares), and the enemy that set it off hears it as a strike's target does (Ember Memory lights it).
        private void BurstMine(WeaponRuntime weapon, Health trigger, float x, float y)
        {
            float radius = weapon.SplashRadius;
            _targeting.CollectInBlast(x, y, radius, _mineCaught);
            Striking = weapon;
            int reached = weapon.Blast(_mineCaught, _owner, weapon.KillBurst > 0f ? this : null, GateBoss, Elites);
            Striking = null;
            if (CountsFelled)
                LastStrikeFelled = FelledAmong(_mineCaught);
            _mineCaught.Clear();
            Shared?.Burst(x, y, radius, reached);
            StruckWith?.Invoke(trigger, weapon);
        }

        private static int FelledAmong(List<IDamageable> caught)
        {
            int felled = 0;
            for (int i = 0; i < caught.Count; i++)
                if (caught[i] != null && !caught[i].IsAlive)
                    felled++;
            return felled;
        }

        // The mines go out with the floor they were laid on (CombatSetup at the descent, the simulation's
        // SharedWeaponsLeaveFloor).
        public void ClearMines() => _mines?.Clear();

        // docs/75 section 11: a resumed climb's Ember Mines' field, made as the first lay makes it and its counts set back
        // before the resumed floor's first lay (the count laid is the next spot's turn, EmberMineRule.Spot).
        internal void RestoreMines(Cryptforge.Core.ClimbStateData.MinesData data)
        {
            if (_mines == null)
            {
                _mines = new EmberMineField();
                _mineCaught = new List<IDamageable>(MineCaughtCapacity);
            }
            _mines.RestoreClimb(data);
        }

        // For presentation that anticipates a blow (an enemy's strike windup, EnemyLookView): the target the first weapon
        // will strike when its cooldown runs out, if no more than `within` seconds of it are left and that target - the
        // strike's own Acquire at the weapon's reach - stands in reach now; null otherwise, and while this attacker cannot
        // strike at all. It reads the cooldown and the candidates and changes neither, so every strike still comes when
        // and where it would have: the cooldown ticks and the strike fires in Update alone.
        public Health StrikeDue(float within)
        {
            if (_weapon == null || IsHeld || IsFightHeld || !isActiveAndEnabled || !_owner.isActiveAndEnabled || !_owner.IsAlive ||
                _weapon.CooldownRemaining > within)
                return null;
            return _targeting.Acquire(_weapon.Range);
        }

        // The fallen enemy is still where it fell: a body is hidden at once but retired only later, so its position is
        // the one the strike reached it at. Explicit, so the controller's own surface stays what it was.
        IReadOnlyList<IDamageable> INeighbourhood.Near(IDamageable centre, float radius)
        {
            _targeting.CollectNear(centre as Health, radius, _inKillBurstRadius);
            return _inKillBurstRadius;
        }
    }
}
