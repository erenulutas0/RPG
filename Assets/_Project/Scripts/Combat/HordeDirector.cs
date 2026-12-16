using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cryptforge.Progression;

namespace Cryptforge.Combat
{
    // Where the floor's horde stands in its arc. The foundry keeps its six nodes - three combat halls, the forge, the
    // elite and the boss gate - as objectives, and the horde walks the whole map round them (the owner, 2026-10-26: the
    // Megabonk-style hybrid of docs/27, after the hall surges alone left the walk between nodes empty).
    public enum HordeState
    {
        // Nothing cleared yet: a thin crowd that teaches the walk without deciding it.
        Ramp = 0,
        // One node down: the crowd a Megabonk minute looks like.
        Horde = 1,
        // Two or more down: the floor leans on the hero all the way to the gate.
        Pressure = 2,
        // The boss gate is open: the boss room is the fight, and the horde thins so the boss can be read on a phone.
        Boss = 3
    }

    // How a floor's continuous horde paces itself. Pure, so the scene and the simulation agree on when an enemy walks in,
    // and on a phone the thing that must be controlled is how many stand at once, not how fast they arrive: a Samsung
    // S23 is the first prototype's floor, at 30-40 active enemies (the owner, 2026-10-26). Every number here is a
    // starting value, to be measured against the device log the way the swarm's were (docs/35, docs/36).
    public static class HordeRule
    {
        // How many seconds of kills and spawns the director remembers when it judges how fast the hero is killing. A
        // short window, so the boost follows the fight the hero is in now and not the one a minute ago. Whole seconds:
        // the memory is a per-second ring, so a kill is forgotten between WindowSeconds - 1 and WindowSeconds after it.
        public const float WindowSeconds = 5f;
        // How fast the horde may fill towards its target. Two a second is the rate the hall surges measured as a 5 s beat
        // of 10, and the crowd on a phone must grow in a way the eye can follow, not appear.
        public const float MaxSpawnsPerSecond = 2f;
        // Spawn credit never holds more than this many seconds' worth of spawns, so a frozen frame or a lag spike - a
        // level-up sitting, a scene load, the phone's thermal stall - never bursts a crowd onto the floor when it ends.
        public const float CreditCapSeconds = 1.5f;
        // Two spawns are never closer than this, even with credit to spare: the scene places each one, and a phone
        // instancing four in a frame is a hitch the device log would show.
        public const float MinSpawnGapSeconds = 0.25f;

        // The standing crowd each state aims for, indexed by (int)HordeState: how many horde enemies may stand at once
        // before the director stops filling. A target and not a rate, because the alive count is what the phone pays for.
        // Boss sits below Horde on purpose: the boss room must stay readable (docs/27).
        // First set 6/12/18/8; beside the hall surges at full strength the autopilot died in the first hall, so the opening
        // is thinner and the surges are off (docs/41, 2026-10-26).
        public static readonly int[] TargetByState = { 4, 10, 16, 6 };

        // How much of itself the target may grow when the hero is killing as fast as the horde arrives: at a kill ratio of
        // one the crowd aims half again higher, so a hero who clears the floor meets more of it, and a hero who is
        // struggling is not buried (docs/27, Megabonk's own pressure curve). Never past the cap.
        public const float ReactiveShare = 0.5f;

        // The most enemies the scene lets stand at once, horde and node waves together: the top of the owner's first
        // range (2026-10-26: 30-40 on the S23, raised by measurement). The density probe held 10, 20, 30 and 40 at 59.9
        // fps, p95 16.7 ms, GPU under 4.2 ms (docs/21); past 40 waits for the drops' draw calls. Larger targets at this
        // cap (6/14/22/8, experience 0.1) were measured and kept the floor no longer while two seeds of six cleared
        // against three, so the targets stay.
        public const int SceneCap = 40;
        // A horde enemy pays this share of its authored experience and no gold. The horde is the floor's pressure, not its
        // purse: at full experience a kill a second opened a card offer every second or two at the floor's opening levels,
        // and its gold would have flooded the forge's economy, which the node waves and chests carry. At 0.3 the
        // autopilot reached the floor-1 gate at level 19-25 against the report's 11-13 by the fifth minute; at 0.15 two of
        // three seeds died in the first halls (docs/41).
        public const float ExperienceShare = 0.2f;
        // A horde enemy is fodder: this share of its authored health and of its damage. At full strength the autopilot,
        // luring to the pit as the owner's own play does, died in the first hall on every seed (18-23 s, horde of 7
        // beside the hall's waves): a Staff strike of 11 needs five hits for a Grunt of 50. At these shares a Mite falls to
        // one strike and a Grunt to two - Megabonk's crowd that dies by the dozen - while the halls' own waves keep their
        // authored strength (docs/41).
        public const float HealthShare = 0.3f;
        public const float DamageShare = 0.5f;
        // How long a fallen horde enemy's body stays on the floor before it is taken away.
        public const float RetireSeconds = 1.5f;

        // The RunRandom purpose the horde's role draws come from. RunRandom lists its own purposes one to four; this is
        // the next, kept here so the horde slice touches no existing file. It must stay unique among them.
        public const int RandomPurpose = 5;

        // The state a floor's horde is in from how far the hero has got: the first node cleared moves it from Ramp to
        // Horde, the second to Pressure, and the gate opening overrides everything.
        public static HordeState StateFor(int nodesCleared, bool bossOpen)
        {
            if (nodesCleared < 0)
                throw new ArgumentOutOfRangeException(nameof(nodesCleared));

            if (bossOpen)
                return HordeState.Boss;
            if (nodesCleared == 0)
                return HordeState.Ramp;
            return nodesCleared == 1 ? HordeState.Horde : HordeState.Pressure;
        }

        // A role's weight in a state: the lightest role leads the opening, and each state further on gives every heavier
        // role one more share. The boss room weights the roles as the opening does, so its minions stay light.
        public static int Weight(HordeState state, int role)
        {
            if (state < HordeState.Ramp || state > HordeState.Boss)
                throw new ArgumentOutOfRangeException(nameof(state));
            if (role < 0)
                throw new ArgumentOutOfRangeException(nameof(role));
            int pressure = state == HordeState.Boss ? 0 : (int)state;
            return Math.Max(0, 2 + pressure - role);
        }

        // Whether an enemy holds its strike because the forge holds the horde frozen. From the forge's offer until the floor
        // moves on from it - the pick, and the advance delay's second after it - the horde neither walks, spawns nor
        // retires a body (EncounterController.TickHorde's IsInNonCombatRoom, the simulation's _nonCombat), and since
        // 2026-12-05 its attackers neither ready nor strike either: before, an enemy frozen in reach went on hitting a hero
        // the frozen crowd still stood round, for the second after the pick. A node wave's enemy is not the horde's (the
        // forge released the wave). The scene's horde attackers (EncounterController's HordeFightHold) and the
        // simulation's EnemyAttack read this one rule.
        public static bool HoldsStrike(bool horde, bool forgeHolds) => horde && forgeHolds;

        // The experience a horde enemy pays, from its authored reward: ExperienceShare of it, rounded, at least one.
        public static int Experience(int authored)
        {
            if (authored < 0)
                throw new ArgumentOutOfRangeException(nameof(authored));
            return authored == 0 ? 0 : Math.Max(1, (int)(authored * ExperienceShare + 0.5f));
        }

        // The crowd the director aims for now: the state's target, raised by ReactiveShare times the window's kill ratio
        // (kills over spawns, clamped to one), rounded to the nearest, and never above the cap. One body that is never
        // inlined, so the scene and the simulation round the same float the same way (docs/21, the targeting divergence).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int EffectiveTarget(HordeState state, int killsInWindow, int spawnsInWindow, int cap)
        {
            if (state < HordeState.Ramp || state > HordeState.Boss)
                throw new ArgumentOutOfRangeException(nameof(state));
            if (killsInWindow < 0)
                throw new ArgumentOutOfRangeException(nameof(killsInWindow));
            if (spawnsInWindow < 0)
                throw new ArgumentOutOfRangeException(nameof(spawnsInWindow));
            if (cap < 1)
                throw new ArgumentOutOfRangeException(nameof(cap));

            float ratio = killsInWindow / (float)Math.Max(1, spawnsInWindow);
            if (ratio > 1f)
                ratio = 1f;
            // Rounded to a float before the cast (docs/80 c1): the Editor's Mono keeps a float product at double precision,
            // so 10 x 1.4 read 13.99... there and 14 on the phone; FloorDanger.EffectiveTarget does the same.
            int target = (int)(float)(TargetByState[(int)state] * (1f + ReactiveShare * ratio) + 0.5f);
            return target < cap ? target : cap;
        }

        // The same target on a clocked floor: the state's crowd grown by HordeClock for the seconds the floor has run, then
        // the reactive boost; in overtime the cap. The boss room keeps its plain target so the boss can still be read -
        // its horde grows in health and damage only. One body that is never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int EffectiveTarget(HordeState state, int killsInWindow, int spawnsInWindow, int cap, float clockSeconds)
        {
            int target = EffectiveTarget(state, killsInWindow, spawnsInWindow, cap);
            if (float.IsNaN(clockSeconds) || clockSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(clockSeconds));
            if (state == HordeState.Boss)
                return target;
            if (HordeClock.IsOvertime(clockSeconds))
                return cap;
            float ratio = killsInWindow / (float)Math.Max(1, spawnsInWindow);
            if (ratio > 1f)
                ratio = 1f;
            float grown = TargetByState[(int)state] * HordeClock.TargetMultiplier(clockSeconds);
            int clocked = (int)(float)(grown * (1f + ReactiveShare * ratio) + 0.5f);
            return clocked < cap ? clocked : cap;
        }
    }

    // The floor's clock (the owner, 2026-10-26: "Sürü bassın", five minutes a floor). The owner's first full run spent
    // 1,209 active seconds on floor 1 against 240-360: nothing on a floor grew with time, so the walk was free experience,
    // the horde stood at 2-6 against targets of 15-24 and a hero left alone took no hit for nine minutes (docs/21). Now
    // the horde grows with the seconds the floor has run - health, damage, the crowd it aims for and how fast it fills -
    // and once TargetSeconds pass the floor is overrun: the crowd aims for the scene's cap, fills at OvertimeRate, and
    // its health and damage climb a step every OvertimeStepSeconds until standing still is death. Megabonk's stage timer,
    // which is what makes its players move. Only the horde grows; the halls keep their authored waves.
    //
    // Growth inside the five minutes is linear; overtime grows in whole steps by repeated multiplication in one body
    // that is never inlined, never Math.Pow, for the reason SwarmRule.DifficultyAt gives (docs/21, the targeting
    // divergence).
    public static class HordeClock
    {
        // The floor the owner asked for: five minutes from the first step to the gate.
        public const float TargetSeconds = 300f;
        // How much each grows by TargetSeconds, as a share of its value at the floor's first second: at five minutes a
        // horde enemy has twice its health, half again its damage, the crowd aims half again higher and fills twice as
        // fast.
        public const float HealthGrowth = 1f;
        public const float DamageGrowth = .5f;
        public const float TargetGrowth = .5f;
        public const float RateGrowth = 1f;
        // Overtime: every OvertimeStepSeconds past TargetSeconds a horde enemy that walks in has OvertimeHealthStep times
        // the health and OvertimeDamageStep times the damage of the step before - 3.6 and 2.2 times the floor's opening a
        // minute in, 6.6 and 3.2 two minutes in - and the crowd fills at OvertimeRate a second.
        public const float OvertimeStepSeconds = 15f;
        public const float OvertimeHealthStep = 1.16f;
        public const float OvertimeDamageStep = 1.1f;
        public const float OvertimeRate = 8f;
        // Steps stop counting here, so a floor left running for hours never overflows a float.
        public const int MaxOvertimeSteps = 200;

        public static bool IsOvertime(float seconds) => seconds >= TargetSeconds;

        // Whether a horde enemy that walks in now pays its experience. Not once the floor is overrun: a hero farming the
        // walk with every drop gathered still reached level 34-52 and lived up to three minutes into the overrun while it
        // paid, the eight-a-second crowd feeding the build that fought it (docs/21, 2026-10-26). The overrun is a reason
        // to leave, not a farm; what the hero holds stops growing while the horde does not.
        public static bool PaysExperience(float seconds) => !IsOvertime(seconds);

        // Seconds left before the floor is overrun; zero from then on.
        public static float Remaining(float seconds) => seconds < TargetSeconds ? TargetSeconds - seconds : 0f;

        // The whole seconds a clock on the screen says: left before the overrun, rounded up so 0:00 is the overrun itself;
        // once overrun, how long ago, rounded down.
        public static int ShownSecond(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (IsOvertime(seconds))
                return (int)(seconds - TargetSeconds);
            float left = TargetSeconds - seconds;
            int whole = (int)left;
            return left > whole ? whole + 1 : whole;
        }

        // Whole overtime steps behind the clock: zero until the first OvertimeStepSeconds of overtime have passed.
        public static int OvertimeSteps(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (seconds < TargetSeconds)
                return 0;
            int steps = (int)((seconds - TargetSeconds) / OvertimeStepSeconds);
            return steps < MaxOvertimeSteps ? steps : MaxOvertimeSteps;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float HealthMultiplier(float seconds) =>
            Grown(seconds, HealthGrowth) * Stepped(OvertimeSteps(seconds), OvertimeHealthStep);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float DamageMultiplier(float seconds) =>
            Grown(seconds, DamageGrowth) * Stepped(OvertimeSteps(seconds), OvertimeDamageStep);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float TargetMultiplier(float seconds) => Grown(seconds, TargetGrowth);

        // Spawns a second the horde may fill at: HordeRule.MaxSpawnsPerSecond at the first second, RateGrowth more of it
        // by TargetSeconds, OvertimeRate once overrun.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float SpawnRate(float seconds) =>
            IsOvertime(seconds) ? OvertimeRate : HordeRule.MaxSpawnsPerSecond * Grown(seconds, RateGrowth);

        // The least time between two spawns: HordeRule.MinSpawnGapSeconds while the rate allows it, closer only when the
        // rate itself asks for more than one a gap - at OvertimeRate one an eighth of a second, a spawn every seven or
        // eight frames, which the S23's density probe showed costs nothing (docs/21).
        public static float SpawnGap(float seconds)
        {
            float rate = SpawnRate(seconds);
            float gap = 1f / rate;
            return gap < HordeRule.MinSpawnGapSeconds ? gap : HordeRule.MinSpawnGapSeconds;
        }

        private static float Grown(float seconds, float growth)
        {
            if (float.IsNaN(seconds) || seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            float progress = seconds < TargetSeconds ? seconds / TargetSeconds : 1f;
            return 1f + growth * progress;
        }

        private static float Stepped(int steps, float step)
        {
            float value = 1f;
            for (int i = 0; i < steps; i++)
                value *= step;
            return value;
        }
    }

    // Decides, frame by frame, when a horde enemy walks onto the floor and which role it has. Pure and shared, modelled
    // on SwarmDirector: the scene reports what stands and what fell, and reads back a list of spawns to place.
    //
    // The director fills towards a target crowd and no faster than its credit allows. Credit grows at MaxSpawnsPerSecond
    // while the crowd is below target, is capped so a stalled frame cannot burst, and is spent one whole spawn at a time
    // with MinSpawnGapSeconds between them. Node-wave enemies stand on the same floor, so they count towards the phone's
    // cap but not towards the horde's target: a hall fight is allowed to crowd the horde out, never the other way round.
    // Nothing is allocated after construction; the scene calls Tick every frame.
    public sealed class HordeDirector
    {
        public readonly struct Spawn
        {
            // Which role of the floor's horde table walks in.
            public int Role { get; }
            // Which spawn of the director's life this is, from zero.
            public int Ordinal { get; }

            public Spawn(int role, int ordinal)
            {
                Role = role;
                Ordinal = ordinal;
            }
        }

        private const int States = 4;
        private const int WindowBuckets = (int)HordeRule.WindowSeconds;

        private readonly int _cap;
        private readonly int _roleCount;
        private readonly RunRandom _random;
        // Role weights per state, flat: state * roleCount + role. Uniform until SetRoleWeights says otherwise.
        private readonly int[] _weights;
        private readonly int[] _weightTotals;
        // The window's per-second ring: bucket s % WindowBuckets holds second s. The sums are kept alongside.
        private readonly int[] _killBuckets = new int[WindowBuckets];
        private readonly int[] _spawnBuckets = new int[WindowBuckets];
        // The whole second the ring has been advanced to.
        private int _second;
        // Spawns owed, in whole and part spawns.
        private float _credit;
        // The clock time the next spawn is allowed; the gap is measured from it.
        private float _nextSpawnAt;
        private HordeState _state;
        private readonly bool _clocked;
        // docs/67's danger curve on the floor's clock (FloorDanger), in place of HordeClock's: null, as every shipped floor
        // plays, and HordeClock alone grows the horde.
        private readonly FloorDanger _danger;
        // The floor's clock the danger curve stopped at as the gate opened (FloorDanger.HoldsAtGate); NaN while it climbs.
        private float _dangerHeldAt = float.NaN;

        // Seconds the horde has been running: on a clocked floor, the floor's clock.
        public float Seconds { get; private set; }
        // Whether the floor's clock grows this horde (HordeClock); the scene's foundry horde is, the rule tests mostly not.
        public bool IsClocked => _clocked;
        public bool IsOvertime => _clocked && HordeClock.IsOvertime(Seconds);
        // The danger curve this horde grows by (docs/67, FloorDanger); null for HordeClock's, as every shipped floor plays.
        public FloorDanger Danger => _danger;
        // The clock the danger curve reads: the floor's, or - once the gate has opened (FloorDanger.HoldsAtGate) - the floor's
        // up to the later of the gate's opening and the knee, and no further. The boss is fought at the danger the player left
        // the floor at; a gate opened inside the knee climbs on to the knee as today's clock does, so a floor played at
        // today's pace meets today's horde in its boss room too.
        public float DangerSeconds => float.IsNaN(_dangerHeldAt) ? Seconds
            : Math.Min(Seconds, Math.Max(_dangerHeldAt, _danger.KneeSeconds));
        public bool IsDangerHeld => !float.IsNaN(_dangerHeldAt) && Seconds >= Math.Max(_dangerHeldAt, _danger.KneeSeconds);
        // What a horde enemy walking in now multiplies its health and damage by: one on an unclocked horde; the danger
        // curve's on a horde given one.
        public float HealthMultiplier => !_clocked ? 1f : _danger != null ? _danger.HealthMultiplier(DangerSeconds) : HordeClock.HealthMultiplier(Seconds);
        public float DamageMultiplier => !_clocked ? 1f : _danger != null ? _danger.DamageMultiplier(DangerSeconds) : HordeClock.DamageMultiplier(Seconds);
        // Enemies spawned so far.
        public int Spawned { get; private set; }
        // The crowd the director aims for now, the reactive boost applied, never above the cap.
        public int TargetNow { get; private set; }
        // Horde deaths and spawns inside the last WindowSeconds.
        public int KillsInWindow { get; private set; }
        public int SpawnsInWindow { get; private set; }
        public HordeState State => _state;

        // cap: the most enemies the floor may hold at once, horde and node waves together (the scene passes 30-40).
        // roleCount: how many roles the floor's horde table has. seed: the run's, so the horde reproduces with the run.
        // clocked: the floor's clock grows the horde with Seconds (HordeClock). danger: docs/67's curve in HordeClock's place
        // (a clocked horde only); null, as shipped, for HordeClock's.
        public HordeDirector(int cap, int roleCount, int seed, bool clocked = false, FloorDanger danger = null)
        {
            if (cap < 1)
                throw new ArgumentOutOfRangeException(nameof(cap));
            if (roleCount < 1)
                throw new ArgumentOutOfRangeException(nameof(roleCount));
            if (danger != null && !clocked)
                throw new ArgumentException("The danger curve runs on the floor's clock: a clocked horde only.", nameof(danger));

            _clocked = clocked;
            _danger = danger;
            _cap = cap;
            _roleCount = roleCount;
            // One stream, drawn in order. The run's other consumers derive a stream per draw (a chest, an attack), but
            // Stream allocates and the horde draws many times a second for a whole floor; one generator seeded from the
            // run is as reproducible, because every draw is this director's and they happen in Tick order.
            _random = RunRandom.Stream(seed, HordeRule.RandomPurpose, 0);
            _weights = new int[States * roleCount];
            _weightTotals = new int[States];
            for (int i = 0; i < _weights.Length; i++)
                _weights[i] = 1;
            for (int s = 0; s < States; s++)
                _weightTotals[s] = roleCount;
            _state = HordeState.Ramp;
            Retarget();
        }

        // How the roles are weighted in one state. weights has one entry per role, none negative, at least one above zero.
        public void SetRoleWeights(HordeState state, int[] weights)
        {
            if (state < HordeState.Ramp || state > HordeState.Boss)
                throw new ArgumentOutOfRangeException(nameof(state));
            if (weights == null)
                throw new ArgumentNullException(nameof(weights));
            if (weights.Length != _roleCount)
                throw new ArgumentException("One weight per role of the horde table.", nameof(weights));

            int total = 0;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] < 0)
                    throw new ArgumentOutOfRangeException(nameof(weights));
                total += weights[i];
            }
            if (total < 1)
                throw new ArgumentException("At least one role must have weight.", nameof(weights));

            int offset = (int)state * _roleCount;
            for (int i = 0; i < weights.Length; i++)
                _weights[offset + i] = weights[i];
            _weightTotals[(int)state] = total;
        }

        // The floor has moved on; the horde aims for its new state's crowd from the next Tick.
        public void SetState(HordeState state)
        {
            if (state < HordeState.Ramp || state > HordeState.Boss)
                throw new ArgumentOutOfRangeException(nameof(state));

            _state = state;
            // docs/67: the gate's opening holds the danger curve where the floor's clock stands (FloorDanger.HoldsAtGate),
            // for the rest of the floor - an enraged boss turning the crowd back to Horde does not let it climb again.
            if (_danger != null && _danger.HoldsAtGate && state == HordeState.Boss && float.IsNaN(_dangerHeldAt))
                _dangerHeldAt = Seconds;
            Retarget();
        }

        // Moves the clock on without walking anyone in: a development look at a late floor (DevelopmentStart's floor
        // clock). The window forgets what the jump left behind and the next spawn's gap counts from the new time.
        public void SkipClock(float seconds)
        {
            if (float.IsNaN(seconds) || seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds));

            Seconds += seconds;
            Advance((int)Seconds);
            _nextSpawnAt = Seconds;
            Retarget();
        }

        // The scene reports a horde enemy's death: it counts in the window and raises the target while it is remembered.
        public void Fell()
        {
            _killBuckets[_second % WindowBuckets]++;
            KillsInWindow++;
            Retarget();
        }

        // One frame of the floor. alive is how many horde enemies stand, otherAlive how many node-wave enemies stand
        // beside them; whatever is due walks into spawns.
        public void Tick(float deltaTime, int alive, int otherAlive, List<Spawn> spawns)
        {
            if (float.IsNaN(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (alive < 0)
                throw new ArgumentOutOfRangeException(nameof(alive));
            if (otherAlive < 0)
                throw new ArgumentOutOfRangeException(nameof(otherAlive));
            if (spawns == null)
                throw new ArgumentNullException(nameof(spawns));

            spawns.Clear();
            float before = Seconds;
            Seconds += deltaTime;
            Advance((int)Seconds);
            Retarget();

            // Credit grows only while the crowd is short, and never past the cap: a frame that lasted ten seconds owes
            // the floor a second and a half of spawns, not ten seconds of them. A clocked floor fills faster as it runs.
            float rate = !_clocked ? HordeRule.MaxSpawnsPerSecond
                : _danger != null ? _danger.SpawnRate(DangerSeconds) : HordeClock.SpawnRate(Seconds);
            float gap = !_clocked ? HordeRule.MinSpawnGapSeconds
                : _danger != null ? _danger.SpawnGap(DangerSeconds) : HordeClock.SpawnGap(Seconds);
            if (alive < TargetNow)
                _credit += deltaTime * rate;
            float creditCap = HordeRule.CreditCapSeconds * rate;
            if (_credit > creditCap)
                _credit = creditCap;

            // Spawns are spaced on the clock, so a long frame emits the ones its span allowed and no more, and the next
            // frame picks up the gap where this one left it.
            float at = _nextSpawnAt > before ? _nextSpawnAt : before;
            while (_credit >= 1f && at <= Seconds
                   && alive + spawns.Count < TargetNow
                   && alive + otherAlive + spawns.Count < _cap)
            {
                _credit -= 1f;
                at += gap;
                spawns.Add(Take());
            }
            _nextSpawnAt = at;
        }

        // Drops the window's buckets the clock has left behind.
        private void Advance(int second)
        {
            if (second - _second >= WindowBuckets)
            {
                for (int i = 0; i < WindowBuckets; i++)
                {
                    _killBuckets[i] = 0;
                    _spawnBuckets[i] = 0;
                }
                KillsInWindow = 0;
                SpawnsInWindow = 0;
                _second = second;
                return;
            }
            while (_second < second)
            {
                _second++;
                int bucket = _second % WindowBuckets;
                KillsInWindow -= _killBuckets[bucket];
                SpawnsInWindow -= _spawnBuckets[bucket];
                _killBuckets[bucket] = 0;
                _spawnBuckets[bucket] = 0;
            }
        }

        private void Retarget()
        {
            TargetNow = !_clocked ? HordeRule.EffectiveTarget(_state, KillsInWindow, SpawnsInWindow, _cap)
                : _danger != null ? _danger.EffectiveTarget(_state, KillsInWindow, SpawnsInWindow, _cap, DangerSeconds)
                : HordeRule.EffectiveTarget(_state, KillsInWindow, SpawnsInWindow, _cap, Seconds);
        }

        // One spawn: a role drawn by the state's weights, counted in the window and in the director's life.
        private Spawn Take()
        {
            int offset = (int)_state * _roleCount;
            int draw = _random.NextBelow(_weightTotals[(int)_state]);
            int role = 0;
            while (role < _roleCount - 1 && draw >= _weights[offset + role])
            {
                draw -= _weights[offset + role];
                role++;
            }
            _spawnBuckets[_second % WindowBuckets]++;
            SpawnsInWindow++;
            return new Spawn(role, Spawned++);
        }
    }
}
