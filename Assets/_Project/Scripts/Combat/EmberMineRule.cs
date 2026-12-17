using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // Ember Mines (docs/70; docs/63 section 3.4, docs/40 section 5.2): a shared weapon of the weapon roster - area denial,
    // the first weapon whose damage waits on the floor. While an enemy stands within LayReach of the hero the weapon lays a
    // mine every Interval (its cadence: WeaponRuntime.TryLay, so Tempo and its own lines lay faster), flung to a spot on a
    // ring of RingRadius round the hero (Spot: a fixed turn of the ring each mine, no dice, so the scene and the simulation
    // lay the same field). A mine arms after ArmSeconds, lies LifeSeconds, and bursts when an enemy steps within
    // TriggerRadius of it: every enemy within the blast (the weapon's SplashRadius, BlastRadius widened by Area) takes the
    // weapon's damage (WeaponRuntime.Blast, through the gate boss's and the elites' shares like every landing). At most Cap
    // mines lie at once; a mine laid past the cap takes the oldest one's place (EmberMineField). A hero that kites leaves a
    // trail its chasers walk into; one that stands sets a ring its attackers step on as they close.
    //
    // docs/42 section 4's rule ("no projectile objects in V0.1") is kept in its spirit, as docs/63 section 7.3 asked of the
    // first weapon with objects: a mine is a pooled, capped point on the floor (Cap), stepped by the field the hero's
    // attacker owns, never a body the fight follows; nothing flies. The simulation plays it behind FoundryLevers.SharedWeapons,
    // the scene behind development/shared-weapons.txt (docs/70 section 13: AttackController.FireMines); every number is the
    // asset's (Weapon_EmberMines.asset) or the field's, each beside its sweep.
    public static class EmberMineRule
    {
        public const string WeaponId = "weapon_ember_mines";

        // A mine's burst and the cadence it is laid at: 34 every 1.0 s (docs/70 section 4's probes; docs/40 5.2's 28 every
        // 1.5 s left the single-target heroes' runs holding the Mines and the Lance without the Anvil at 77 / 46 / 57 % on
        // seeds 1-60, where the Cinder Saw it stands in for in the pool strikes 40 a second round the hero).
        public const float Damage = 34f;
        public const float Interval = 1f;
        public const float Fraction = 1f;
        // The weapon lays while an enemy stands within LayReach of the hero (its Range).
        public const float LayReach = 5f;
        // The burst round a mine (the weapon's SplashRadius; probed 2.0 / 2.2; Area widens it).
        public const float BlastRadius = 2.2f;
        // How close an enemy steps to set a mine off (probed 0.7 / 0.8 / 1.0), how long a mine takes to arm and how long it
        // lies (probed 0.5 / 0.3 s; 8 s), how many lie at once (probed 6 / 8), and the ring round the hero they are flung to
        // (probed 1.8 / 1.6 / 1.4): just outside the 1.5-1.7 an enemy strikes the hero from, so an enemy closing on a hero
        // that stands steps on the ring.
        public const float TriggerRadius = .8f;
        public const float ArmSeconds = .3f;
        public const float LifeSeconds = 8f;
        public const int Cap = 8;
        public const float RingRadius = 1.6f;

        // The ring's turns: a mine's spot is the hero plus RingRadius along the (laid mod 8)th of these unit directions -
        // the eight compass points taken 135 degrees apart, so four mines in a row stand on four sides of the hero.
        private const float Diagonal = .70710677f;
        private static readonly float[] TurnX = { 1f, -Diagonal, 0f, Diagonal, -1f, Diagonal, 0f, -Diagonal };
        private static readonly float[] TurnY = { 0f, Diagonal, -1f, Diagonal, 0f, -Diagonal, 1f, -Diagonal };

        // Where the laid-th mine of a run (0 for the first) lands round a hero at heroX, heroY, on a ring of ring units. One
        // body, never inlined, for the scene and the simulation.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Spot(int laid, float heroX, float heroY, float ring, out float x, out float y)
        {
            if (laid < 0)
                throw new ArgumentOutOfRangeException(nameof(laid));
            int turn = laid % TurnX.Length;
            x = heroX + TurnX[turn] * ring;
            y = heroY + TurnY[turn] * ring;
        }

        // Whether an enemy at this squared floor distance from a mine sets it off, and whether one stands inside its burst:
        // squared distance against the squared radius cast to float (PollenRule.Near's lesson: Mono kept r * r wider than
        // .NET). One body each, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Triggers(float distanceSquared, float triggerRadius) =>
            distanceSquared <= (float)(triggerRadius * triggerRadius);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool InBlast(float distanceSquared, float blastRadius) =>
            distanceSquared <= (float)(blastRadius * blastRadius);
    }

    // The mines a hero's Ember Mines have laid and that still lie on the floor: a fixed pool of at most a cap, oldest first,
    // each with its spot and its age on combat time (held with the fight while the boss's reveal holds it, as a burn is).
    // Plain state, stepped by whoever owns the weapon - the simulation's run, the scene's attacker - so both keep the same
    // field. A floor's end clears it (the mines go out with the floor they were laid on).
    public sealed partial class EmberMineField
    {
        private readonly float[] _x;
        private readonly float[] _y;
        private readonly float[] _age;
        private readonly float _armSeconds;
        private readonly float _lifeSeconds;

        public EmberMineField(int cap = EmberMineRule.Cap, float armSeconds = EmberMineRule.ArmSeconds,
            float lifeSeconds = EmberMineRule.LifeSeconds)
        {
            if (cap <= 0)
                throw new ArgumentOutOfRangeException(nameof(cap));
            if (float.IsNaN(armSeconds) || armSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(armSeconds));
            if (float.IsNaN(lifeSeconds) || lifeSeconds <= armSeconds)
                throw new ArgumentOutOfRangeException(nameof(lifeSeconds));
            _x = new float[cap];
            _y = new float[cap];
            _age = new float[cap];
            _armSeconds = armSeconds;
            _lifeSeconds = lifeSeconds;
        }

        public int Count { get; private set; }
        public int Cap => _x.Length;
        // Every mine laid on this field since it was made, the replaced and the burst included: the next spot's turn.
        public int Laid { get; private set; }
        // Mines that lay out their life without an enemy stepping on them, and mines a newer one replaced at the cap.
        public int Expired { get; private set; }
        public int Replaced { get; private set; }

        public float X(int index) => _x[Check(index)];
        public float Y(int index) => _y[Check(index)];
        public float Age(int index) => _age[Check(index)];
        public bool IsArmed(int index) => _age[Check(index)] >= _armSeconds;

        // A mine at x, y, newest last; at the cap the oldest goes to make room.
        public void Lay(float x, float y)
        {
            if (Count == _x.Length)
            {
                RemoveAt(0);
                Replaced++;
            }
            _x[Count] = x;
            _y[Count] = y;
            _age[Count] = 0f;
            Count++;
            Laid++;
        }

        // Every mine ages deltaTime, unless the fight is held; a mine past its life is gone.
        public void Step(float deltaTime, bool held = false)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (held)
                return;
            for (int i = 0; i < Count; i++)
                _age[i] += deltaTime;
            for (int i = Count - 1; i >= 0; i--)
                if (_age[i] >= _lifeSeconds)
                {
                    RemoveAt(i);
                    Expired++;
                }
        }

        // The mine at index is spent (it burst); the order of the others is kept.
        public void RemoveAt(int index)
        {
            Check(index);
            for (int i = index; i < Count - 1; i++)
            {
                _x[i] = _x[i + 1];
                _y[i] = _y[i + 1];
                _age[i] = _age[i + 1];
            }
            Count--;
        }

        public void Clear() => Count = 0;

        private int Check(int index)
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return index;
        }
    }
}
