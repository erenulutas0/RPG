using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cryptforge.Progression;

namespace Cryptforge.Combat
{
    // docs/69's Signal Flare (the Beaconkeeper's skill 1, built in the scene 2026-12-07 behind development/beaconkeeper.txt):
    // a mark read on every landing of the weapon that carries it (WeaponRuntime.Mark) - the strike's, its splash's, its
    // burst's, its splinter's and its pulse's - after the gate boss's and the elites' shares (LastLanding is read before it):
    // the landing as it lands on struck. The scene's BeaconkeeperKit is the one implementation; the simulation reads the same
    // pure bodies in its own damage path (DescentSimulation.NewHeroes.cs, BeaconMarked).
    public interface IStrikeMark
    {
        float On(IDamageable struck, float landing, bool gateBoss);
    }

    // A per-attacker snapshot. Definitions are never mutated by combat; upgrades modify these runtime stats.
    public sealed partial class WeaponRuntime
    {
        // Safety floors, not balance values: damage cannot go negative and cadence cannot stall.
        private const float MinimumDamage = 0f;
        private const float MinimumAttackSpeed = 0.1f;
        private const float MinimumRange = 0.1f;
        // A shrinking card can take a circle down to nothing, never inside out.
        private const float MinimumArea = 0f;

        // A rolled crit needs a multiplier even on a weapon whose pattern authors none, and doubling is the rhythm
        // the Daggers already use.
        private const float RolledCritMultiplier = 2f;

        private readonly ModifiableStat _damage;
        private readonly ModifiableStat _attackSpeed;
        private readonly ModifiableStat _range;
        private readonly ModifiableStat _critChance;
        // The share of this weapon's damage a pulse deals; 0 on every weapon until a card grants it (PulseRule).
        private readonly ModifiableStat _pulseDamage;
        // The share of a critical strike that splinters near its target; 0 until a card grants it (CritSplashRule).
        private readonly ModifiableStat _critSplash;
        // The share of this weapon's damage an enemy its strike fells bursts for; 0 until the Staff's evolution grants
        // it (KillBurstRule).
        private readonly ModifiableStat _killBurst;
        // What every circle this weapon draws is multiplied by - the splash round its target, the pulse round its
        // attacker, the splinter round a crit, the burst round a kill - 1 until a card or a tome widens it (docs/42, the
        // Reach tome). One factor for all four, so Reach is worth something to the Daggers once they splinter, and
        // nothing until then.
        private readonly ModifiableStat _area;
        // The enemies the strike in progress has felled, for their bursts once it has landed. Made the first time a
        // weapon with a burst fells anything, so a weapon without one - every enemy's - never holds a list.
        private List<IDamageable> _felled;
        private readonly float _baseInterval;
        // The cooldown a new runtime starts on, which Restore starts it on again.
        private readonly float _initialDelay;
        private float _cooldown;
        private float _gateBossShare = 1f;
        private float _eliteShare = 1f;

        public float Damage => _damage.Value;
        // The damage the runtime was made with, before any card, tome or gear: what docs/57's skills scale their damage by
        // the build against (SkillRule.Scaled).
        public float BaseDamage => _damage.Base;
        public float Interval => _baseInterval / _attackSpeed.Value;
        public float Range => _range.Value;
        // The chance, in [0, 1], that an attack crits on top of the pattern's fixed rhythm.
        public float CritChance => _critChance.Value;
        // The share of Damage a pulse deals, 0 for no pulse at all.
        public float PulseDamage => _pulseDamage.Value;
        // How many pulses this weapon has fired, for a report that wants to tell a pulse's work from a strike's.
        public int PulsesFired { get; private set; }
        // The share of a critical strike that splinters, 0 for no splinter at all.
        public float CritSplash => _critSplash.Value;
        public int SplintersFired { get; private set; }
        // The share of Damage a felled enemy bursts for, 0 for no burst at all.
        public float KillBurst => _killBurst.Value;
        // How many of this weapon's kills have burst: one for each enemy a strike felled while it carried a share.
        public int KillBurstsFired { get; private set; }
        // docs/70's Ember Mines: the mines this weapon has laid (TryLay) and the bursts it has landed (Blast); 0 on every
        // weapon that lays none.
        public int MinesLaid { get; private set; }
        public int MinesBurst { get; private set; }
        // The factor on every radius below, 1 for a weapon nothing has widened.
        public float Area => _area.Value;

        // The four circles, each its authored radius times Area. The scene's AttackController, the simulation and the
        // strike art all read them here and nowhere else, and each is one body that is never inlined: a radius is
        // squared into a reach comparison the moment it is read, and two copies of float arithmetic in two assemblies
        // have already disagreed in the last bit once (docs/21, the movement budget). At Area 1 each is its authored
        // radius exactly, since multiplying by 1 is exact.
        public float SplashRadius
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get => Pattern.SplashRadius * _area.Value;
        }

        public float PulseRadius
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get => PulseRule.Radius * _area.Value;
        }

        public float CritSplashRadius
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get => CritSplashRule.Radius * _area.Value;
        }

        public float KillBurstRadius
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get => KillBurstRule.Radius * _area.Value;
        }

        // The reach this weapon acquires its target within: its Range, except an aura's (docs/63's Cinder Saw), which
        // strikes whatever stands inside its own circle - SplashRadius, round the wielder - so the circle that strikes is
        // the circle that sets it off, and Area (the Reach tome, its own line) widens both at once. The scene's
        // AttackController and the simulations acquire through it; one body, never inlined, since it is squared into a
        // reach comparison the moment it is read. Every other weapon's is its Range exactly.
        public float TargetReach
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            get => Pattern.StrikesRoundWielder ? SplashRadius : _range.Value;
        }

        // The run seed the crit roll is drawn from; 0 for every weapon that never rolls, which is all of them until a
        // card grants a chance. A weapon in a loadout's later slot is handed a seed of its own (WeaponLoadout.SeedFor).
        public int Seed { get; set; }

        // What this weapon's landings on the foundry's gate boss are multiplied by (WardenRule.DamageOn), handed to it by
        // the loadout that takes it up from its id (WardenRule.GateBossShareOf): the Sword's 1.5, every other weapon's 1,
        // and 1 on a weapon no loadout holds - every enemy's, and the hall arena's hero, which meets no gate boss.
        public float GateBossShare
        {
            get => _gateBossShare;
            set
            {
                RequirePositiveFinite(value, nameof(value));
                _gateBossShare = value;
            }
        }

        // What this weapon's landings on the foundry's elites are multiplied by (EliteRule.DamageOn), handed to it by the
        // loadout that takes it up from its id (EliteRule.EliteShareOf): the Daggers' 2, every other weapon's 1, and 1 on
        // a weapon no loadout holds.
        public float EliteShare
        {
            get => _eliteShare;
            set
            {
                RequirePositiveFinite(value, nameof(value));
                _eliteShare = value;
            }
        }

        public AttackPattern Pattern { get; }
        // Successful attacks so far; the critical rhythm counts them.
        public int AttacksMade { get; private set; }

        // docs/46's Quicksilver Stride (the Riftblade's passive, built 2026-12-06): the stride this weapon carries - the
        // hero's walk and clock toward its next primed crit - or null, as on every weapon of every other hero and every
        // enemy's. While it is primed the next strike that its rhythm does not crit takes the primed crit and spends it
        // (TryAttack: rhythm, primed, rolled). The composition root hands it to the Riftblade's Daggers (CombatSetup), the
        // simulation to the same weapon (DescentSimulation's StridesWith).
        public MomentumState Momentum { get; set; }
        // docs/69's Signal Flare's mark (IStrikeMark), on every weapon of the Beaconkeeper (CombatSetup); null on every other
        // weapon - every enemy's, every other hero's and the simulation's, whose landings are as they always were.
        public IStrikeMark Mark { get; set; }
        // The last strike's facts, for what a crit opens (docs/46's Bleed, on StruckWith): whether it was critical (the
        // rhythm's, a rolled one or the primed one), whether it was the primed one, and its landing on its own target as
        // this weapon dealt it - the amount after the gate boss's and the elites' shares, before the body's own guard.
        public bool LastStrikeCritical { get; private set; }
        public bool LastStrikePrimed { get; private set; }
        public float LastLanding { get; private set; }
        public bool IsReady => _cooldown <= 0f;
        // Read-only presentation timing; observing it cannot advance cadence or apply damage.
        public float CooldownRemaining => _cooldown;
        public event Action StatsChanged;
        // Raised after a pulse has landed on everything it reached, for whatever draws it later. A pulse that found
        // nothing still raises it: the pulse happened, and the art owner decides whether an empty one is worth showing.
        public event Action Pulsed;

        // initialDelay is a windup before the first attack only; later attacks follow the interval.
        public WeaponRuntime(float damage, float interval, float range, float initialDelay = 0f, AttackPattern pattern = default)
        {
            RequirePositiveFinite(damage, nameof(damage));
            RequirePositiveFinite(interval, nameof(interval));
            RequirePositiveFinite(range, nameof(range));
            if (float.IsNaN(initialDelay) || float.IsInfinity(initialDelay) || initialDelay < 0f)
                throw new ArgumentOutOfRangeException(nameof(initialDelay));

            _damage = new ModifiableStat(damage, MinimumDamage);
            _attackSpeed = new ModifiableStat(1f, MinimumAttackSpeed);
            _range = new ModifiableStat(range, MinimumRange);
            _critChance = new ModifiableStat(0f, 0f);
            _pulseDamage = new ModifiableStat(0f, 0f);
            _critSplash = new ModifiableStat(0f, 0f);
            _killBurst = new ModifiableStat(0f, 0f);
            _area = new ModifiableStat(1f, MinimumArea);
            _baseInterval = interval;
            _initialDelay = initialDelay;
            _cooldown = initialDelay;
            Pattern = pattern;
        }

        // The runtime as its constructor left it, for a pooled enemy's next life (EncounterController's horde pool, through
        // AttackController.Rearm): every stat at its base with no modifier, the first strike after the initial delay,
        // nothing made, fired or felled, no share, no seed and no listener. The Descent simulation never restores one.
        internal void Restore()
        {
            _damage.Restore();
            _attackSpeed.Restore();
            _range.Restore();
            _critChance.Restore();
            _pulseDamage.Restore();
            _critSplash.Restore();
            _killBurst.Restore();
            _area.Restore();
            _felled?.Clear();
            _cooldown = _initialDelay;
            _gateBossShare = 1f;
            _eliteShare = 1f;
            PulsesFired = 0;
            SplintersFired = 0;
            KillBurstsFired = 0;
            MinesLaid = 0;
            MinesBurst = 0;
            AttacksMade = 0;
            Seed = 0;
            Momentum = null;
            Mark = null;
            LastStrikeCritical = false;
            LastStrikePrimed = false;
            LastLanding = 0f;
            StatsChanged = null;
            Pulsed = null;
        }

        private bool RollsCritical()
        {
            float chance = CritChance;
            if (chance <= 0f)
                return false;
            if (chance >= 1f)
                return true;

            return RunRandom.Stream(Seed, RunRandom.Crits, AttacksMade).NextBelow(CritSteps) < CritThreshold(chance);
        }

        internal const int CritSteps = 10000;

        // A crit chance as the roll's threshold out of CritSteps, rounded to a float before the cast (docs/80 c2): the
        // Editor's Mono read 0.04 x 10000 as 399.99... and 399, the phone 400, so a draw of 399 crit on one and not the other.
        internal static int CritThreshold(float chance) => (int)(float)(chance * CritSteps);

        // Whether a stat is this weapon's to carry rather than the hero's (HeroStats.Owns is the other half).
        public static bool Owns(UpgradeStat stat) =>
            stat == UpgradeStat.Damage || stat == UpgradeStat.AttackSpeed || stat == UpgradeStat.Range ||
            stat == UpgradeStat.CritChance || stat == UpgradeStat.PulseDamage || stat == UpgradeStat.CritSplash ||
            stat == UpgradeStat.Area || stat == UpgradeStat.KillBurst;

        public void AddModifier(UpgradeStat stat, StatModifier modifier)
        {
            switch (stat)
            {
                case UpgradeStat.Damage:
                    _damage.AddModifier(modifier);
                    break;
                case UpgradeStat.AttackSpeed:
                    // An in-progress cooldown keeps its remaining time; the new cadence starts with the next attack.
                    _attackSpeed.AddModifier(modifier);
                    break;
                case UpgradeStat.Range:
                    _range.AddModifier(modifier);
                    break;
                case UpgradeStat.CritChance:
                    _critChance.AddModifier(modifier);
                    break;
                case UpgradeStat.PulseDamage:
                    _pulseDamage.AddModifier(modifier);
                    break;
                case UpgradeStat.CritSplash:
                    _critSplash.AddModifier(modifier);
                    break;
                case UpgradeStat.Area:
                    _area.AddModifier(modifier);
                    break;
                case UpgradeStat.KillBurst:
                    _killBurst.AddModifier(modifier);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(stat));
            }

            StatsChanged?.Invoke();
        }

        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));

            _cooldown = Math.Max(0f, _cooldown - deltaTime);
        }

        // source is the attacker, passed on so targets know who hit them. nearby lists other enemies within
        // SplashRadius of the target, nearest first: a cleave strikes the first living one, an area attack every living
        // one, and a direct hit ignores the list. An aura's nearby is drawn round the attacker instead (AttackPattern.
        // StrikesRoundWielder) and holds the target too, which is struck once, as the strike's own. inPulseRadius lists the enemies within PulseRadius of the attacker
        // itself, which is a different circle from nearby's and drawn round a different centre; a caller whose weapon
        // has no pulse may leave it null, and every enemy weapon does. inCritSplashRadius is a third circle, round the
        // target again but at CritSplashRadius rather than the splash's, for the splinter a critical strike throws;
        // null unless a card granted one. The caller gathers all three, so this method never reads their radii itself.
        // The fourth circle cannot be gathered ahead: it is drawn round each enemy the strike fells, at KillBurstRadius,
        // and which enemies those are is only known once the strike has landed. So aroundTheFallen is asked for it then,
        // once per kill and only while the weapon carries a burst; null unless one was granted. gateBoss is the foundry's
        // gate boss while it stands (EncounterController.GateBoss), null elsewhere: every landing of this weapon on it -
        // the strike's, the splash's, the burst's, the splinter's and the pulse's - deals GateBossShare of its amount.
        // elites are the foundry's elites standing (EncounterController.Elites), null or empty elsewhere: every landing of
        // this weapon on one of them deals EliteShare of its amount, the same way.
        public bool TryAttack(IDamageable target, IDamageable source = null, IReadOnlyList<IDamageable> nearby = null,
            IReadOnlyList<IDamageable> inPulseRadius = null, IReadOnlyList<IDamageable> inCritSplashRadius = null,
            INeighbourhood aroundTheFallen = null, IDamageable gateBoss = null, IReadOnlyList<IDamageable> elites = null)
        {
            if (_cooldown > 0f || target == null || !target.IsAlive)
                return false;

            // Consume cadence before callbacks so an on-hit callback cannot attack recursively.
            _cooldown = Interval;
            AttacksMade++;
            // The fixed rhythm first, then Quicksilver Stride's primed crit, then the rolled chance: a rhythm crit never
            // spends the primed one or a draw, a primed one draws nothing, and a rolled one is a function of the seed and the
            // attack's number, so the scene and the simulation crit on the same swings. Without a stride (Momentum null) the
            // primed one never comes and this is the strike it always was.
            // docs/46's Quicksilver Flurry: inside its window the stride is primed for this strike (MomentumState.PrimeForFlurry;
            // nothing without the skill or outside its seconds).
            Momentum?.PrimeForFlurry();
            bool rhythm = Pattern.IsCritical(AttacksMade);
            bool primed = !rhythm && Momentum != null && Momentum.Spend();
            bool rolled = !rhythm && !primed && RollsCritical();
            bool critical = rhythm || primed || rolled;
            float multiplier = rhythm ? Pattern.CritMultiplier : primed ? MomentumRule.MultiplierOf(Pattern) : RolledCritMultiplier;
            float damage = critical ? Damage * multiplier : Damage;
            LastStrikeCritical = critical;
            LastStrikePrimed = primed;
            // Read once, so a share granted from a death callback mid-strike waits for the next strike.
            float burstShare = KillBurst;
            float landing = LandingOn(target, damage, gateBoss, elites);
            LastLanding = landing;
            target.ApplyDamage(new DamageContext(Marked(target, landing, gateBoss), source, critical));
            NoteIfFelled(target, burstShare);
            if (Pattern.Behavior != WeaponBehavior.DirectHit && nearby != null)
            {
                for (int i = 0; i < nearby.Count; i++)
                {
                    IDamageable other = nearby[i];
                    if (other == null || ReferenceEquals(other, target) || !other.IsAlive)
                        continue;
                    Land(other, damage * Pattern.SplashFraction, source, critical, gateBoss, elites);
                    NoteIfFelled(other, burstShare);
                    if (Pattern.Behavior == WeaponBehavior.Cleave)
                        break;
                }
            }

            // What the strike felled bursts where it fell, once the strike has landed in full and before anything it
            // sets off: the bursts are the strike's, and the splinter and the pulse are not part of it.
            Burst(burstShare, source, aroundTheFallen, gateBoss, elites);

            // A critical strike splinters where it landed, off the critical damage it just dealt.
            Splinter(critical, damage, source, target, inCritSplashRadius, gateBoss, elites);

            // The pulse, last and outside everything above: it reads the strike's number but not its damage, so a crit
            // can be the strike that triggers one and the pulse still lands flat. It is not a strike itself - no
            // cadence, no rhythm, no pulse of its own - and it reaches whatever stands near the attacker rather than
            // near what the attacker hit.
            Pulse(source, inPulseRadius, gateBoss, elites);
            return true;
        }

        // docs/70's Ember Mines: a ready mine weapon's attack, which lays a mine rather than striking (AttackPattern.LaysMines;
        // the caller puts the mine down where EmberMineRule.Spot says). It consumes the cadence and counts the attack as
        // TryAttack does, so the Tempo tome and the weapon's own lines lay mines faster exactly as they swing a sword faster;
        // nothing is struck, nothing crits, and the burst is Blast's. False while the cadence runs.
        public bool TryLay()
        {
            if (_cooldown > 0f)
                return false;
            _cooldown = Interval;
            AttacksMade++;
            MinesLaid++;
            return true;
        }

        // docs/70's Ember Mines: one mine's burst - this weapon's Damage times the pattern's fraction on every living enemy
        // caught (the caller gathers them round the mine at SplashRadius, EmberMineRule.InBlast), each landing through the gate
        // boss's and the elites' shares as every landing of the weapon is (LandingOn); never critical. The burst is the
        // weapon's strike for its evolution's sake: what it fells bursts where it fell (KillBurst, aroundTheFallen), as a
        // strike's splash does. Returns how many enemies it reached.
        public int Blast(IReadOnlyList<IDamageable> caught, IDamageable source = null, INeighbourhood aroundTheFallen = null,
            IDamageable gateBoss = null, IReadOnlyList<IDamageable> elites = null)
        {
            MinesBurst++;
            if (caught == null)
                return 0;
            float damage = Damage * Pattern.SplashFraction;
            float burstShare = KillBurst;
            int reached = 0;
            for (int i = 0; i < caught.Count; i++)
            {
                IDamageable struck = caught[i];
                if (struck == null || !struck.IsAlive)
                    continue;
                Land(struck, damage, source, false, gateBoss, elites);
                NoteIfFelled(struck, burstShare);
                reached++;
            }
            Burst(burstShare, source, aroundTheFallen, gateBoss, elites);
            return reached;
        }

        // Only the strike's own landings call this - its target, its splash, its cleave - so a burst's kills, a
        // splinter's and a pulse's are never noted and never burst.
        private void NoteIfFelled(IDamageable struck, float burstShare)
        {
            if (!KillBurstRule.Bursts(!struck.IsAlive, burstShare))
                return;

            if (_felled == null)
                _felled = new List<IDamageable>();
            _felled.Add(struck);
        }

        // Each enemy the strike felled bursts once, in the order it fell, onto every other living enemy near it. The
        // list is spent and cleared here; a strike tried again from a death callback below is turned away by the
        // cadence before it can touch it.
        private void Burst(float burstShare, IDamageable source, INeighbourhood aroundTheFallen, IDamageable gateBoss,
            IReadOnlyList<IDamageable> elites)
        {
            if (_felled == null || _felled.Count == 0)
                return;

            float amount = KillBurstRule.DamageOf(Damage, burstShare);
            float radius = KillBurstRadius;
            for (int i = 0; i < _felled.Count; i++)
            {
                IDamageable fallen = _felled[i];
                KillBurstsFired++;
                if (aroundTheFallen == null || amount <= 0f)
                    continue;

                IReadOnlyList<IDamageable> caught = aroundTheFallen.Near(fallen, radius);
                if (caught == null)
                    continue;
                for (int j = 0; j < caught.Count; j++)
                {
                    IDamageable near = caught[j];
                    // Never the fallen enemy itself, and nothing a burst before this one has already felled.
                    if (near != null && !ReferenceEquals(near, fallen) && near.IsAlive)
                        Land(near, amount, source, false, gateBoss, elites);
                }
            }
            _felled.Clear();
        }

        private void Splinter(bool critical, float criticalDamage, IDamageable source, IDamageable target,
            IReadOnlyList<IDamageable> inCritSplashRadius, IDamageable gateBoss, IReadOnlyList<IDamageable> elites)
        {
            if (!CritSplashRule.Splinters(critical, CritSplash))
                return;

            SplintersFired++;
            float amount = CritSplashRule.DamageOf(criticalDamage, CritSplash);
            if (inCritSplashRadius == null || amount <= 0f)
                return;

            for (int i = 0; i < inCritSplashRadius.Count; i++)
            {
                IDamageable caught = inCritSplashRadius[i];
                // Never the struck enemy again: it took the crit itself.
                if (caught != null && !ReferenceEquals(caught, target) && caught.IsAlive)
                    Land(caught, amount, source, false, gateBoss, elites);
            }
        }

        private void Pulse(IDamageable source, IReadOnlyList<IDamageable> inPulseRadius, IDamageable gateBoss,
            IReadOnlyList<IDamageable> elites)
        {
            if (!PulseRule.Pulses(AttacksMade, PulseDamage))
                return;

            PulsesFired++;
            float amount = PulseRule.DamageOf(Damage, PulseDamage);
            if (inPulseRadius != null && amount > 0f)
            {
                for (int i = 0; i < inPulseRadius.Count; i++)
                {
                    IDamageable caught = inPulseRadius[i];
                    if (caught != null && caught.IsAlive)
                        Land(caught, amount, source, false, gateBoss, elites);
                }
            }

            Pulsed?.Invoke();
        }

        // Every landing of this weapon, whatever dealt it: the gate boss takes GateBossShare of the amount (WardenRule), an
        // elite EliteShare of it (EliteRule), anything else the amount itself. A weapon whose elite share is 1 never looks
        // the struck enemy up among the elites: the product would be the amount.
        private void Land(IDamageable struck, float amount, IDamageable source, bool critical, IDamageable gateBoss,
            IReadOnlyList<IDamageable> elites) =>
            struck.ApplyDamage(new DamageContext(Marked(struck, LandingOn(struck, amount, gateBoss, elites), gateBoss), source,
                critical));

        // A landing through the weapon's mark (docs/69's Signal Flare), the landing itself on a weapon without one.
        private float Marked(IDamageable struck, float landing, IDamageable gateBoss) =>
            Mark != null ? Mark.On(struck, landing, gateBoss != null && ReferenceEquals(struck, gateBoss)) : landing;

        // What a landing of amount deals struck, its shares taken: Land's amount, and the strike's own target's (LastLanding).
        private float LandingOn(IDamageable struck, float amount, IDamageable gateBoss, IReadOnlyList<IDamageable> elites) =>
            EliteRule.DamageOn(
                WardenRule.DamageOn(amount, _gateBossShare, gateBoss != null && ReferenceEquals(struck, gateBoss)),
                _eliteShare, _eliteShare != 1f && EliteRule.IsAmong(struck, elites));

        private static void RequirePositiveFinite(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(name);
        }
    }
}
