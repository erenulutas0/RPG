using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // How a pass of the Astronomer's lit beam over the hero ended (docs/71 A2's telemetry, lens_pass): struck (the light
    // rested its dwell), escaped (the hero stood in the light and left it before the dwell), shaded (every frame of it in a
    // solid cell's shadow), spent (in the light with its pass already spent: struck or burnt by a spot this pass).
    public enum LensPassOutcome
    {
        Struck,
        Escaped,
        Shaded,
        Spent
    }

    // docs/71 step A2 (2026-12-10): the Starved Astronomer's fight in the scene, a branch of the gate boss's service as
    // Myrr's and Nine's are (docs/71 3.5 allowed a service of his own or a branch; the branch keeps every reader of the gate
    // boss's mark - the ring, the body's tell, the bark's placement, the dash hold - on the one service). On the frame he is
    // the gate boss the Warden's clock is tuned to his sun spot (AstronomerRule.SpotEvery / SpotEveryPhaseTwo /
    // SpotTelegraph) and his lens aimed away from the hero (LensSweep.Start at AstronomerRule.BearingTenths); every running
    // frame after - frozen by the reveal and a choice, as the clock is - the simulation's AstronomerStep in its order:
    // - the clock: on Marked the gold ring at the hero's spot (MarkX, MarkY; AstronomerRule.SpotRadius) and his feet read
    //   (MyrrRule.AtHerFeet, AstronomerRule.FeetReach: his sextant free through the beat); on Slammed MyrrRule.InSnare and
    //   AstronomerRule.SpotDamage at the floor's blow scale, him the source, and the spot's burn is this pass's light for the
    //   hero (LensSweep.Burnt);
    // - the lens: LensSweep.Advance(deltaTime, phase two, the spot marked) - dark and still while a spot is marked, the
    //   flare and the reversal after each turn in phase two;
    // - the strike: LensSweep.Strikes on the hero with its dwell (AstronomerRule.DwellSeconds: the light must rest), the
    //   floor's open map for the walls' shadows (OpenMap.SolidBetween) and the seconds since his sextant landed (spacing),
    //   paying AstronomerRule.BeamDamage at the floor's blow scale with no attacker (IsBeamingHero: run_end's lens_beam);
    // - his sextant held by AstronomerRule.SextantHeld: the clock's hold but never at his feet, and a second either side of
    //   the beam's and the spot's landings.
    // At half his health he calls the floor's ash (AshTideService.CallTide: CalledTide on the floor's AshTide at the floor's
    // clock); as he falls - or the run ends, or another gate boss takes his place - the call is released and the ash ebbs
    // (AshTideService.ReleaseTide). No product is rounded to an int here; every number is AstronomerRule's, through the
    // bodies the simulation calls (DescentSimulation.Astronomer.cs). The lens is made once and started each fight; a frame
    // allocates nothing.
    public sealed partial class WardenSlamService
    {
        // run_end's killer when the beam fells the hero (its blow has no attacker).
        public const string BeamKillerId = "lens_beam";

        private StarvedAstronomer _astronomer;
        private LensSweep _lens;
        private ArenaView _arena;
        // docs/71 15.8: the attacker whose swings are his sextant's (his, while he is the gate boss; null otherwise).
        private AttackController _sextant;
        private Action<Health> _onSextantStruck;
        // His fight is on (from his walk-out to his fall or the run's end), and its scaled seconds while it ran.
        private bool _astroFighting;
        // The hero's memory of the beam's pass (LensSweep.NoStrike before the first) and its dwell in the light this pass.
        private int _heroBeam = LensSweep.NoStrike;
        private float _heroDwell;
        // His landings on the hero, scaled time (Time.time; -infinity before the first): the spot's, the beam's, the sextant's.
        private float _spotLandedAt = float.NegativeInfinity;
        private float _beamLandedAt = float.NegativeInfinity;
        private float _sextantLandedAt = float.NegativeInfinity;
        // The pass of the lit beam over the hero now open (docs/71 A2's lens_pass): struck in it, every frame shaded, the
        // longest dwell, whether the hero stood in the ash under it, what it paid.
        private bool _passOpen;
        private bool _passStruck;
        private bool _passShaded;
        private float _passDwell;
        private bool _passInAsh;
        private float _passPaid;

        // The gate boss's StarvedAstronomer while he is fought: his marks are sun spots and his lens turns. Null otherwise.
        public StarvedAstronomer Astronomer => Boss != null ? _astronomer : null;
        public bool TurnsLens => Astronomer != null;
        // His lens (null before he is first fought in this scene; it stands still between his fights).
        public LensSweep Lens => _lens;
        // Where his lens stood on the floor this frame (the beam's origin), and the open map that shades it (null off a map).
        public float LensX { get; private set; }
        public float LensY { get; private set; }
        public OpenMap LensMap => _arena != null ? _arena.OpenMap : null;
        // The hero's seconds in the beam's light this pass (0 out of it), against AstronomerRule.DwellSeconds.
        public float HeroDwell => _heroDwell;
        // Whether the lit beam's lane holds the hero now, and whether a solid cell shades it there.
        public bool HeroInLane { get; private set; }
        public bool HeroShaded { get; private set; }
        // Whether his sextant is free through this beat: the hero at his feet as the spot was marked.
        public bool SextantFree { get; private set; }
        // When his sextant last swung at the hero, on scaled time (Time.time; -infinity before the first this fight): the
        // beam's spacing reads it (LensSweep.Strikes).
        public float SextantLandedAt => _sextantLandedAt;
        // True while the beam's strike lands on the hero: it has no attacker, so the hero's damage reads the beam as its cause
        // (CombatSetup.OnHeroDamaged, run_end's lens_beam).
        public bool IsBeamingHero { get; private set; }
        // His fight's readings in this scene: the spots marked, landed and at his feet; the beam's strikes and the passes
        // escaped and shaded; his sextant's swings that struck at the hero (a swing the Phase Dash guard turned or a ward
        // absorbed counted, as the simulation counts every swing of its EnemyAttack) and those at his feet; the reversals;
        // whether he called the ash.
        public int AstroSpots { get; private set; }
        public int AstroSpotHits { get; private set; }
        public int AstroFeetSpots { get; private set; }
        public int AstroPasses { get; private set; }
        public int AstroBeamHits { get; private set; }
        public int AstroBeamEscapes { get; private set; }
        public int AstroBeamShaded { get; private set; }
        public int AstroSextantHits { get; private set; }
        public int AstroSextantFeetHits { get; private set; }
        public int AstroReversals { get; private set; }
        public bool AstroCalled { get; private set; }
        // The fight's scaled seconds while it ran (its reveal and choices not counted), and the second he crossed half health
        // (-1 before).
        public float AstroFightSeconds { get; private set; }
        public float AstroPhaseTwoAt { get; private set; } = -1f;
        // How his last fight ended: true for his fall (false for the run's end or another gate boss).
        public bool AstroFell { get; private set; }
        // The pass that last closed (lens_pass): its number in the fight, how it ended, its longest dwell, the ash, its pay.
        public LensPassOutcome PassOutcome { get; private set; }
        public float PassDwell { get; private set; }
        public bool PassInAsh { get; private set; }
        public float PassPaid { get; private set; }
        // The beam struck the hero (its pay); a pass of the lit beam over the hero closed; his fight ended.
        public event Action<float> BeamStruck;
        public event Action LensPassEnded;
        public event Action AstronomerFightEnded;
        // Phase two: the lens flared at a full turn, the beam turned back; he called the ash.
        public event Action LensFlared;
        public event Action TideCalled;

        // A new gate boss: the Astronomer's lens aimed away from the hero and his fight's account fresh (the simulation's
        // AstronomerTune). Nothing for any other.
        private void TuneAstronomer(EncounterController encounter, Health gate)
        {
            if (_astronomer == null || gate == null)
                return;
            _lens ??= new LensSweep();
            if (_arena == null)
                _arena = FindFirstObjectByType<ArenaView>();
            BossFloor(encounter, gate, out float bx, out float by);
            float heroX = _hero.transform.position.x, heroY = ArenaFloor.FloorY(_hero.transform.position.y);
            _lens.Start(AstronomerRule.BearingTenths(bx - heroX, by - heroY));
            LensX = bx;
            LensY = by;
            _heroBeam = LensSweep.NoStrike;
            _heroDwell = 0f;
            _spotLandedAt = _beamLandedAt = _sextantLandedAt = float.NegativeInfinity;
            SextantFree = false;
            HeroInLane = false;
            HeroShaded = false;
            _passOpen = false;
            AstroSpots = AstroSpotHits = AstroFeetSpots = AstroPasses = AstroBeamHits = AstroBeamEscapes = AstroBeamShaded = 0;
            AstroSextantHits = AstroSextantFeetHits = AstroReversals = 0;
            AstroCalled = false;
            AstroFightSeconds = 0f;
            AstroPhaseTwoAt = -1f;
            AstroFell = false;
            _astroFighting = true;
            // The floor's ash makes ready for his call (its called line and ash drawn from here, nothing allocated at the call).
            _setup.AshTide?.PrepareCall();
        }

        // docs/71 15.8 (the review's fix 1): the run is ending (CombatSetup's RunState.Ending, before the telemetry's run_end):
        // his fight ends now - its open pass, the called tide and the fight's account logged - not on the next frame, when
        // the telemetry has closed. Nothing for any other gate boss, or with none fought.
        internal void CloseOnRunEnding() => EndAstronomer();

        // His fight ends (his fall, the run's end, another gate boss): the pass open closes, the called ash is released to
        // ebb, the fight's account is logged. Once.
        private void EndAstronomer()
        {
            if (!_astroFighting)
                return;
            _astroFighting = false;
            if (_passOpen)
                ClosePass();
            AstroFell = !ReferenceEquals(_boss, null) && !_boss.IsAlive;
            _setup.AshTide?.ReleaseTide();
            HeroInLane = false;
            HeroShaded = false;
            _heroDwell = 0f;
            AstronomerFightEnded?.Invoke();
        }

        // Phase two (the frame he crosses half his health): the Starving Tide called on the floor's ash.
        private void AstronomerPhaseTwo()
        {
            AstroPhaseTwoAt = AstroFightSeconds;
            AshTideService ash = _setup.AshTide;
            if (ash != null && ash.CallTide())
            {
                AstroCalled = true;
                TideCalled?.Invoke();
            }
        }

        // One running frame of his fight (the simulation's AstronomerStep): the spot on the clock, then the lens (dark while
        // the spot is marked) and its strike on the hero, then his sextant's hold.
        private void StepAstronomer(EncounterController encounter, Health boss)
        {
            float deltaTime = Time.deltaTime, now = Time.time;
            AstroFightSeconds += deltaTime;
            float heroX = _hero.transform.position.x, heroY = ArenaFloor.FloorY(_hero.transform.position.y);
            BossFloor(encounter, boss, out float bx, out float by);
            LensX = bx;
            LensY = by;
            switch (_clock.Advance(deltaTime, IsEnraged))
            {
                case WardenSlamClock.Step.Marked:
                    MarkX = heroX;
                    MarkY = heroY;
                    SextantFree = AstronomerRule.FeetReach > 0f && MyrrRule.AtHerFeet(MarkX, MarkY, bx, by, AstronomerRule.FeetReach);
                    AstroSpots++;
                    if (SextantFree)
                        AstroFeetSpots++;
                    Marked?.Invoke();
                    break;
                case WardenSlamClock.Step.Slammed:
                    IsLandingBlow = true;
                    LastSlamDistance = Mathf.Sqrt(ArenaFloor.FloorDistanceSquared(heroX, heroY, MarkX, MarkY));
                    LastSlamHit = _hero.IsAlive && MyrrRule.InSnare(heroX, heroY, MarkX, MarkY, AstronomerRule.SpotRadius);
                    if (LastSlamHit)
                    {
                        AstroSpotHits++;
                        if (_hero.State.Guarded)
                            SlamTurned?.Invoke();
                        // He is the source, so the result screen names him if the spot is the last.
                        _hero.ApplyDamage(new DamageContext(
                            AstronomerRule.SpotDamage(_hero.Maximum, AstronomerRule.SpotShare, BlowScale), boss));
                        // The rule of the two: the spot's burn is this pass's light for the hero it found.
                        _lens.Burnt(ref _heroBeam);
                        _spotLandedAt = now;
                    }
                    IsLandingBlow = false;
                    Slammed?.Invoke(LastSlamHit);
                    break;
            }
            switch (_lens.Advance(deltaTime, IsEnraged, _clock.IsMarked))
            {
                case LensSweep.Step.Flare:
                    LensFlared?.Invoke();
                    break;
                case LensSweep.Step.Reversed:
                    AstroReversals++;
                    break;
            }

            // The light rests on the hero its dwell, out of a solid cell's shadow, not within the spacing of his sextant.
            OpenMap map = LensMap;
            HeroInLane = _hero.IsAlive && _lens.Lit && _lens.InBeam(heroX, heroY, bx, by);
            HeroShaded = HeroInLane && _lens.Shaded(map, heroX, heroY, bx, by);
            bool struck = false;
            float paid = 0f;
            if (_hero.IsAlive && _lens.Strikes(ref _heroBeam, ref _heroDwell, deltaTime, heroX, heroY, bx, by, map,
                    now - _sextantLandedAt))
            {
                struck = true;
                AstroBeamHits++;
                paid = AstronomerRule.BeamDamage(_hero.Maximum, AstronomerRule.BeamShare, BlowScale);
            }
            // The pass's account before the strike lands (docs/71 15.8): a beam that fells the hero ends the run inside the
            // blow, and the pass closes then (CloseOnRunEnding) as struck.
            WatchPass(struck, paid);
            if (struck)
            {
                IsBeamingHero = true;
                try
                {
                    _hero.ApplyDamage(new DamageContext(paid));
                }
                finally
                {
                    IsBeamingHero = false;
                }
                _beamLandedAt = now;
                BeamStruck?.Invoke(paid);
            }

            Hold(AstronomerRule.SextantHeld(_clock.HoldsWeapon, SextantFree, now - _beamLandedAt,
                _clock.IsMarked && MyrrRule.InSnare(heroX, heroY, MarkX, MarkY, AstronomerRule.SpotRadius), _clock.BlowDueIn,
                now - _spotLandedAt, AstronomerRule.SpacingSeconds));
        }

        // A pass of the lit beam over the hero: open from the frame its lane holds the hero (lit) to the frame it does not.
        private void WatchPass(bool struck, float paid)
        {
            if (!HeroInLane)
            {
                if (_passOpen)
                    ClosePass();
                return;
            }
            if (!_passOpen)
            {
                _passOpen = true;
                _passStruck = false;
                _passShaded = true;
                _passDwell = 0f;
                _passInAsh = false;
                _passPaid = 0f;
                AstroPasses++;
            }
            if (!HeroShaded)
                _passShaded = false;
            // The dwell as it stood before a strike spent it.
            float dwell = struck ? AstronomerRule.DwellSeconds : _heroDwell;
            if (dwell > _passDwell)
                _passDwell = dwell;
            if (struck)
            {
                _passStruck = true;
                _passPaid += paid;
            }
            AshTideService ash = _setup.AshTide;
            if (ash != null && ash.HeroInAsh)
                _passInAsh = true;
        }

        private void ClosePass()
        {
            _passOpen = false;
            PassOutcome = _passStruck ? LensPassOutcome.Struck
                : _passShaded ? LensPassOutcome.Shaded
                : _passDwell > 0f ? LensPassOutcome.Escaped
                : LensPassOutcome.Spent;
            if (PassOutcome == LensPassOutcome.Escaped)
                AstroBeamEscapes++;
            else if (PassOutcome == LensPassOutcome.Shaded)
                AstroBeamShaded++;
            PassDwell = _passDwell;
            PassInAsh = _passInAsh;
            PassPaid = _passPaid;
            LensPassEnded?.Invoke();
        }

        // docs/71 15.8 (the review's fix 2): his sextant heard off his own attacker (AttackController.Struck), a swing that
        // reached the hero whatever became of it - landed, turned by the Phase Dash guard or absorbed by a ward, none of
        // which the hero's Damaged hears - as the simulation marks the landing on every swing of its EnemyAttack. Subscribed
        // as he becomes the gate boss, given up as the gate boss changes again and as the service goes.
        private void WatchSextant(AttackController attack)
        {
            if (ReferenceEquals(attack, _sextant))
                return;
            if (!ReferenceEquals(_sextant, null))
                _sextant.Struck -= _onSextantStruck;
            _sextant = attack;
            if (!ReferenceEquals(attack, null))
                attack.Struck += _onSextantStruck ??= OnSextantStruck;
        }

        // His sextant swung at the hero: the spacing reads the landing.
        private void OnSextantStruck(Health target)
        {
            if (!_astroFighting || _astronomer == null || !ReferenceEquals(target, _hero))
                return;
            _sextantLandedAt = Time.time;
            AstroSextantHits++;
            float heroX = _hero.transform.position.x, heroY = ArenaFloor.FloorY(_hero.transform.position.y);
            if (MyrrRule.AtHerFeet(heroX, heroY, LensX, LensY, AstronomerRule.FeetReach))
                AstroSextantFeetHits++;
        }

        private void OnDestroy() => WatchSextant(null);
    }
}
