using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // docs/72: the acts of floors 4 and 5's own enemies in the scene - the Husher's hush (HusherRule), the Bell Thrall's ring
    // (BellThrallRule), the Lens Stalker's spot and leap (LensStalkerRule). Each running frame it steps every standing one's
    // clock (not on the frame it walks in), roots it and holds its weapon while its act does, pays the hero's blow and leaves
    // what the body shows (ActingEnemy, EnemyActView). The clocks hold whenever the encounter holds - an open choice, the
    // boss's reveal, the player's pause - as the Bloom's and the Warden's do. Only on a new floor's map: anywhere else none
    // of them is stepped and each fights as authored.
    //
    // It runs after GloamService (-38) and before every script of the default order, the AttackControllers among them, and
    // BellService after those (12), the point of the frame where the foundry simulation steps them (DescentSimulation.NewFloorEnemies.cs): a
    // weapon is held from the very frame its act begins, and the great bell reads a pillar hushed this frame.
    [DefaultExecutionOrder(-37)]
    public sealed class NewFloorEnemyService : MonoBehaviour
    {
        // The share of the spot's warning after which the lens blazes (focus-1).
        private const float LensBlazesAt = .45f;
        // How high the leap carries the Stalker's body over the straight line between its two grounds.
        public const float LeapHeight = 1.1f;

        private CombatSetup _setup;
        private Health _hero;
        private ArenaView _arena;

        // A Thrall's ring struck the hero, a Stalker's spot burnt (struck or not), with the health it took (0 for none).
        public event Action<BellThrall, float> RingStruck;
        public event Action<LensStalker, float> SpotBurnt;
        public int RingsStruck { get; private set; }
        public int SpotsStruck { get; private set; }

        internal void Initialize(CombatSetup setup, Health hero)
        {
            _setup = setup;
            _hero = hero;
            _arena = FindFirstObjectByType<ArenaView>();
        }

        // The pillar the standing Husher holds out, -1 for none (BellService reads it as its clock steps).
        public int HushedPillar
        {
            get
            {
                for (int i = 0; i < ActingEnemy.StandingCount; i++)
                    if (ActingEnemy.StandingAt(i) is Husher husher && husher.HushedPillar >= 0)
                        return husher.HushedPillar;
                return -1;
            }
        }

        private void Update()
        {
            if (_setup == null || _setup.Run == null || _setup.Run.HasEnded || ActingEnemy.StandingCount == 0)
                return;
            EncounterController encounter = _setup.Encounters;
            if (Time.deltaTime <= 0f || _setup.Choices.IsOpen || encounter.IsRevealHeld || !encounter.IsOnNewFloor)
                return;
            int frame = Time.frameCount;
            // A blow that fells the hero ends the run, and one of them may leave the floor with it: the count is read again.
            for (int i = 0; i < ActingEnemy.StandingCount; i++)
            {
                ActingEnemy enemy = ActingEnemy.StandingAt(i);
                Health body = enemy.Body;
                if (enemy.StoodUpFrame == frame || body == null || !body.IsAlive ||
                    !encounter.TryFloorPositionOf(body, out float x, out float y))
                    continue;
                enemy.IsActing = true;
                enemy.Hero = _hero;
                bool held;
                switch (enemy)
                {
                    case BellThrall thrall:
                        held = StepThrall(encounter, thrall, x, y);
                        break;
                    case LensStalker stalker:
                        held = StepStalker(encounter, stalker, x, y);
                        break;
                    case Husher husher:
                        held = StepHusher(encounter, husher, x, y);
                        break;
                    default:
                        continue;
                }
                if (enemy.TryGetComponent(out AttackController weapon))
                    weapon.IsHeld = held;
            }
        }

        private bool StepThrall(EncounterController encounter, BellThrall thrall, float x, float y)
        {
            BellThrallClock clock = thrall.Clock;
            float away = ArenaFloor.FloorDistanceSquared(encounter.HeroFloorX, encounter.HeroFloorY, x, y);
            BellThrallClock.Step step = clock.Advance(Time.deltaTime, away);
            encounter.SetWalkShare(thrall.Body, clock.Speed(1f));
            thrall.ActFrame = clock.IsWarning ? 0 : clock.IsRinging ? 1 : -1;
            if (step == BellThrallClock.Step.Struck && _hero.IsAlive)
            {
                float pay = BellThrallRule.HeroDamage(_hero.Maximum, clock.Levers.HeroShare);
                RingsStruck++;
                // The Thrall is the source, so the result screen names him if the ring is the last hit.
                _hero.ApplyDamage(new DamageContext(pay, thrall.Body));
                RingStruck?.Invoke(thrall, pay);
            }
            return clock.HoldsWeapon;
        }

        private bool StepStalker(EncounterController encounter, LensStalker stalker, float x, float y)
        {
            LensStalkerClock clock = stalker.Clock;
            LensStalkerClock.Step step = clock.Advance(Time.deltaTime, x, y, encounter.HeroFloorX, encounter.HeroFloorY, _arena.OpenMap);
            if (clock.Leap == LensStalkerLeap.Air)
                encounter.PlaceWaveEnemy(stalker.Body, clock.AirX, clock.AirY, true);
            else if (step == LensStalkerClock.Step.Landed)
                encounter.PlaceWaveEnemy(stalker.Body, clock.ToX, clock.ToY, false);
            encounter.SetWalkShare(stalker.Body, clock.Speed(1f));
            stalker.FacesPoint = clock.IsFocusing;
            stalker.FacedPoint = new Vector2(clock.SpotX, clock.SpotY);
            stalker.ActFrame = clock.IsFocusing ? clock.SpotProgress < LensBlazesAt ? 0 : 1
                : clock.Leap == LensStalkerLeap.Crouch ? 2 : clock.Leap == LensStalkerLeap.Air ? 3 : -1;
            stalker.Lift = clock.Leap == LensStalkerLeap.Air ? FlightLift(clock) : 0f;
            if (step == LensStalkerClock.Step.Burnt || step == LensStalkerClock.Step.Struck)
            {
                float pay = 0f;
                if (step == LensStalkerClock.Step.Struck && _hero.IsAlive)
                {
                    pay = LensStalkerRule.SpotDamage(_hero.Maximum, clock.Levers.SpotShare);
                    SpotsStruck++;
                    _hero.ApplyDamage(new DamageContext(pay, stalker.Body));
                }
                SpotBurnt?.Invoke(stalker, pay);
            }
            return clock.HoldsWeapon;
        }

        // The leap's arc over the straight line from the ground he left to the ground he lands on: the map lifts his root by
        // the ground he passes over (FoundryVisibilityView), so the body is told the difference.
        private float FlightLift(LensStalkerClock clock)
        {
            float p = clock.LeapProgress;
            OpenMap map = _arena.OpenMap;
            float line = map != null
                ? Mathf.Lerp(map.Height(clock.FromX, clock.FromY), map.Height(clock.ToX, clock.ToY), p) - map.Height(clock.AirX, clock.AirY)
                : 0f;
            return line + 4f * LeapHeight * p * (1f - p);
        }

        private bool StepHusher(EncounterController encounter, Husher husher, float x, float y)
        {
            HusherClock clock = husher.Clock;
            BellService bell = _setup.Bell;
            BellHall hall = bell != null ? bell.Hall : null;
            if (hall == null)
                return false;
            // The forge holds the horde frozen, and him in it.
            if (encounter.IsInNonCombatRoom)
                return husher.Clock.HoldsWeapon;
            clock.Advance(Time.deltaTime, hall, x, y, encounter.HeroFloorX, encounter.HeroFloorY, bell.IsConducted);
            encounter.SetHordeWalkShare(husher.Body, clock.Speed(1f));
            husher.ActFrame = clock.IsHushing ? 1 : clock.IsRising ? 0 : -1;
            husher.FacesPoint = clock.IsStopped;
            if (clock.IsStopped)
                husher.FacedPoint = new Vector2(hall.PillarX(clock.Pillar), hall.PillarY(clock.Pillar));
            return clock.HoldsWeapon;
        }
    }
}
