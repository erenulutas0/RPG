using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;

namespace Cryptforge.Tests
{
    // docs/71 step A1 (2026-12-10): the Starved Astronomer, the Ashen Observatory's gate boss (AstronomerRule, LensSweep,
    // CalledTide), in the simulation only, behind a research lever of his own: FoundryLevers.NewFloorAstronomer (off: the
    // Warden stand-in). A sibling of Nine's FoundryLevers.NewFloorBoss rather than its extension, so N1's reads (Nine on with
    // the stand-in at floor 5) stay what they were; the whole climb with both bosses sets both. With it, a floor that plays
    // the Observatory (B0's floor 5, NewFloorsPlacedOf; or M2's floor 1, NewFloorOf) has the Astronomer at its gate in the
    // stand-in's place, his two Cinder Mites kept, at AstronomerGateShare of his authored 300 (AstronomerFloorOneShare on
    // floor 1, set by the caller as floor 1's levers), and:
    // - his sun spot is the Warden's mark on the Warden's clock, tuned to his beat (StepWarden's _slam), so everything that
    //   reads the gate boss's mark reads it (the pilots' escape at MyrrRule.EscapeReach(SpotRadius), the skills' footwork);
    // - his lens sweep (LensSweep) turns where the slam clock steps, dark and still while the spot's telegraph runs; its
    //   strike on the hero is the floor's hazard path (AstronomerBeamHarm), the spot's the slam's (AstronomerSpotHarm);
    // - at half his health he calls the floor's ash (CalledTide on the floor's AshTide; StepAsh drains and NewFloorPace
    //   slows through it), held until his fall;
    // - his sextant is held from each spot's mark to the recovery after its burn (the slam clock's hold), never for a hero
    //   at his feet as the mark went down (MyrrRule.HoldsHook, GateBossHeld).
    // The pilots (docs/71 3.6, on the new floor's habit dice): careful and standing read every pass of the beam - when the
    // wedge will reach the hero's bearing within reach + 0.6, inside 4.5 of him they walk on round him in the beam's
    // direction, farther they step out past 6.6; while the beam is dark they cross behind its back when the walk fits the
    // dark; the spot is the Warden's mark; at the call's warning they walk to the nearest stairway top north of the line.
    // docs/71 A1b (2026-12-10): the beam strikes once its light has rested on the hero AstronomerRule.DwellSeconds, out of
    // a solid cell's shadow (OpenMap.SolidBetween), never within a second of his sextant (AstronomerRule.SextantHeld); the
    // pilot crosses the lit beam too when the crossing is shorter than the dwell, reads the walls' shadows, keeps its beam
    // walk out of a marked spot and its spot walk out of the ring by the blow.
    // The first-card pilot reads 3 passes in 4 and the call at once; the clumsy pilot half the passes, half a second late,
    // and the call a second late, leaving the called ash a second after it stands in it (M2's); the auto-farmer never. Every
    // behaviour keys on his definition, which only the lever puts at a gate: without it the run is the run it was.
    internal static partial class DescentSimulation
    {
        // His body (docs/71 3.4): the Warden's 300, the Glass Rod's 5 every 1.8 s as his sextant, walk 0.9.
        public static readonly Enemy StarvedAstronomer = new Enemy { Name = "Starved Astronomer", Health = 300f, Damage = 5f, Interval = 1.8f, InitialDelay = 1f, EnrageAt = .5f, Gold = 50, Experience = 10, Speed = .9f, Reach = 1.7f };

        // FoundryResult.Killer of his spot, his beam and his called ash (the floor's own ash is AshHarm).
        public const string AstronomerSpotHarm = "astronomer spot";
        public const string AstronomerBeamHarm = "astronomer beam";
        public const string CalledAshHarm = "called ash";

        // His share of his authored 300 at B0b's floor 5 (FoundryLevers.NewFloorsTiered: x2.1609 health, the gate boss's
        // x1.520875) with his blow and his sextant at the two scales below: docs/82 section 9.2's fit, every hero's careful
        // fight with human hands in 45-65 s.
        public const float AstronomerGateShare = 3.7f;
        public const float AstronomerGateBlowScale = .64f;
        public const float AstronomerGateWeaponScale = .64f;
        // Before it: fitted on seeds 1-200 so the careful pilot's fight sits at the band's middle with his blow and sextant at
        // 1 (docs/71 section 12: 56.4 s pooled, the stand-in's 3.6 reading 56.1 s; swept 3.0-3.8, about +16 s a unit): 300 x
        // 3.4 x 2.1609 x 1.520875 = 3,352 health against the stand-in's 3,549. The sextant then went to MothHordeSextantScale
        // with docs/72's horde of moths.
        public const float AstronomerFittedShare = 3.4f;
        // ...and on M2's floor 1 (new-floor.txt's greybox placement: floor 1's tier, its blow and weapon at floor 1's own):
        // Nine's floor-1 share as a start, not fitted for him (docs/71 12.8: A2 fits it if the greybox places him on floor 1).
        public const float AstronomerFloorOneShare = 9f;

        // How a cohort reads his beam and his call (docs/71 3.6): the share of the beam's passes it answers and how late
        // (seconds on top of a realistic pilot's mark reaction), and how late it answers the call's warning.
        internal readonly struct AstronomerHabits
        {
            public readonly float BeamShare;
            public readonly float BeamDelay;
            public readonly float CallDelay;

            public AstronomerHabits(float beamShare, float beamDelay, float callDelay)
            {
                BeamShare = beamShare;
                BeamDelay = beamDelay;
                CallDelay = callDelay;
            }

            public const float FirstCardBeamShare = .75f;
            public const float ClumsyBeamShare = .5f;
            public const float ClumsyBeamDelay = .5f;
            public const float ClumsyCallDelay = 1f;

            public static AstronomerHabits Of(AutopilotCohort cohort)
            {
                // The auto-farmer has no dodge: it reads neither the beam nor the call.
                if (cohort == null || !cohort.Shelters)
                    return new AstronomerHabits(0f, 0f, 0f);
                switch (cohort.Name)
                {
                    case "first-card": return new AstronomerHabits(FirstCardBeamShare, 0f, 0f);
                    case "clumsy": return new AstronomerHabits(ClumsyBeamShare, ClumsyBeamDelay, ClumsyCallDelay);
                    default: return new AstronomerHabits(1f, 0f, 0f);
                }
            }
        }

        internal sealed partial class FoundryLevers
        {
            // docs/71 A1: the Starved Astronomer at the Observatory's gate (off: the Warden stand-in). Read only on a floor that
            // plays the Observatory.
            public bool NewFloorAstronomer;
            // Research only: his numbers (null: AstronomerRule's), his share on B0's floor 5 (0: AstronomerGateShare) and his
            // blow and sextant against the rule's (0: AstronomerGateBlowScale, AstronomerGateWeaponScale; 1 is the rule's own).
            public AstronomerLevers AstronomerLevers;
            public float AstronomerHealthShare;
            public float AstronomerBlowScale;
            public float AstronomerWeaponScale;
        }

        // The Astronomer at a placed floor's gate where the levers ask for him (NewFloorsPlacedOf): the Observatory's gate boss
        // replaced in its rooms, the floor's share and scales his. Nothing without the lever, or on a floor that is not the
        // Observatory.
        internal static void AstronomerAtGate(FoundryFloor floor, FoundryLevers levers)
        {
            if (levers == null || !levers.NewFloorAstronomer || floor == null || floor.Rule != NewFloor.Observatory)
                return;
            SwapGateBossFor(floor, StarvedAstronomer);
            floor.GateHealthShare = levers.AstronomerHealthShare > 0f ? levers.AstronomerHealthShare : AstronomerGateShare;
            floor.GateBlowScale = levers.AstronomerBlowScale > 0f ? levers.AstronomerBlowScale : AstronomerGateBlowScale;
            floor.GateWeaponScale = levers.AstronomerWeaponScale > 0f ? levers.AstronomerWeaponScale : AstronomerGateWeaponScale;
        }

        // M2's floor 1 on the Observatory with the Astronomer at its gate (NewFloorOf): only his body; floor 1's share and
        // scales are the run's levers (WardenHealthShare and its kin, AstronomerFloorOneShare for the research).
        internal static void AstronomerAtFloorOne(FoundryFloor floor, FoundryLevers levers)
        {
            if (levers == null || !levers.NewFloorAstronomer || floor == null || floor.Rule != NewFloor.Observatory)
                return;
            SwapGateBossFor(floor, StarvedAstronomer);
        }

        private static void SwapGateBossFor(FoundryFloor floor, Enemy boss)
        {
            var rooms = new Enemy[floor.Rooms.Length][][];
            for (int r = 0; r < rooms.Length; r++)
            {
                if (floor.Rooms[r] == null)
                    continue;
                rooms[r] = new Enemy[floor.Rooms[r].Length][];
                for (int w = 0; w < rooms[r].Length; w++)
                {
                    Enemy[] wave = (Enemy[])floor.Rooms[r][w].Clone();
                    if (floor.Kinds[r] == RoomKind.Boss && wave.Length > 0)
                        wave[0] = boss;
                    rooms[r][w] = wave;
                }
            }
            floor.Rooms = rooms;
        }

        internal sealed partial class FoundryResult
        {
            // docs/71 A1's readings (0, or -1, on a floor without the Astronomer). His fight: fought, the run second his phase
            // two began (from the gate wave's start), his maximum health; his spots marked, landed, at his feet; the beam's
            // passes of the hero's bearing within its reach, its strikes on the hero (in the ash) and what they took; the
            // pilot's readings of the passes - decided, answered, let pass, crossed while dark; the reversals; his sextant's
            // landings (at his feet); two of his landings (spot, beam, sextant) within a second of each other; the call - its
            // second (from the gate wave's start), the hero's walk north of the line after it, the seconds in the called ash
            // (beyond the floor's own; while it held), its drain's ticks and their health; the floor's own tides set out in his
            // fight.
            public int AstroFought;
            public float AstroPhaseTwoAt = -1f;
            public float AstroMaximum;
            public int AstroSpots;
            public int AstroSpotHits;
            public int AstroFeetSpots;
            public float AstroSpotTaken;
            public int AstroPasses;
            public int AstroBeamHits;
            // docs/71 A1b: the beam's strikes on a hero within his spot's radius of him (at his feet).
            public int AstroBeamFeetHits;
            public int AstroBeamHitsInAsh;
            public float AstroBeamTaken;
            public int AstroDecided;
            public int AstroAnswered;
            public int AstroIgnored;
            public int AstroCrossed;
            public int AstroReversals;
            public int AstroSextantHits;
            public int AstroSextantFeetHits;
            public int AstroDoubles;
            public float AstroCalledAt = -1f;
            public float AstroCallWalk = -1f;
            public float AstroCalledSeconds;
            public float AstroCalledHoldSeconds;
            public int AstroCalledTicks;
            public float AstroCalledTaken;
            public int AstroFloorTides;
        }

        private sealed partial class FoundryRun
        {
            // His lens while he is the gate boss (null otherwise) and its levers; whether his sextant is free through this
            // beat (the hero at his feet as the spot was marked); the hero's beam memory (LensSweep.Strikes); the called tide
            // (null until he calls it on this floor; it outlives him for its ebb); his last landing of each source (spot,
            // beam, sextant) for the doubles; the floor's last tide seen in his fight; the call's run second and whether the
            // walk out of it is counted.
            private LensSweep _lens;
            private AstronomerLevers _astroLevers;
            private bool _astroFree;
            private int _heroBeam = LensSweep.NoStrike;
            // docs/71 A1b: the hero's seconds in the beam's light this pass (LensSweep.Strikes' dwell).
            private float _heroDwell;
            private CalledTide _called;
            private readonly float[] _astroLanded = new float[3];
            private int _astroTideSeen = -1;
            private float _astroCallSeconds = float.NaN;
            private bool _astroCallOut;
            // The pilot: its habits; whether it decided on the coming pass and answers it; when the threat began (NaN while
            // none); the last pass's bearing (the beam's ahead angle) to see the beam cross it; when it stepped into the called
            // ash (NaN while out).
            private AstronomerHabits _astroHabits;
            private bool _astroDecided;
            private bool _astroAnswers;
            private bool _astroCrossing;
            private float _astroThreatAt = float.NaN;
            private double _astroAhead = double.NaN;
            private int _astroAheadDirection;
            private float _astroCalledSince = float.NaN;
            // The beam escape's point last frame (NaN for none).
            private float _astroGoalX = float.NaN;
            private float _astroGoalY = float.NaN;

            private static bool IsAstronomer(Foe foe) =>
                foe != null && (ReferenceEquals(foe.Definition, StarvedAstronomer) || foe.Definition.Name == StarvedAstronomer.Name);

            // ---- His fight --------------------------------------------------------------------------------------------

            // StepWarden's new gate boss: his spot's beat on the slam clock, his lens aimed away from the hero; nothing for any
            // other (his last fight's end given back first: the called tide ebbs from his fall).
            private void AstronomerTune(Foe gate)
            {
                if (_lens != null)
                {
                    _lens = null;
                    _astroFree = false;
                    _called?.Release(_ruleClock);
                }
                if (gate == null || !IsAstronomer(gate))
                    return;
                _astroLevers = (_levers.AstronomerLevers ?? new AstronomerLevers()).Copy();
                _slam.Tune(_astroLevers.SpotEvery, _astroLevers.SpotEveryPhaseTwo, _astroLevers.SpotTelegraph);
                _lens = new LensSweep(_astroLevers);
                _lens.Start(AstronomerRule.BearingTenths(gate.X - HeroX, gate.Y - HeroY));
                _heroBeam = LensSweep.NoStrike;
                _heroDwell = 0f;
                _astroFree = false;
                for (int i = 0; i < _astroLanded.Length; i++)
                    _astroLanded[i] = float.NegativeInfinity;
                _astroTideSeen = _ash != null ? _ash.TideAt(_ruleClock) : -1;
                _astroCallSeconds = float.NaN;
                _astroCallOut = false;
                _astroHabits = AstronomerHabits.Of(_levers.Cohort);
                _astroDecided = false;
                _astroAnswers = false;
                _astroCrossing = false;
                _astroGoalX = float.NaN;
                _astroThreatAt = float.NaN;
                _astroAhead = double.NaN;
                _astroCalledSince = float.NaN;
                _result.AstroFought++;
                _result.AstroMaximum = gate.Health.Maximum;
                if (_trace != null)
                    Emit($"astro_reveal beam={_lens.Tenths} x={N(HeroX)} y={N(HeroY)} boss_x={N(gate.X)} boss_y={N(gate.Y)}");
            }

            // Phase two (StepWarden, the frame he crosses half his health): the Starving Tide called on the floor's ash.
            private void AstronomerPhaseTwo()
            {
                _result.AstroPhaseTwoAt = _seconds - _waveStartedAt;
                if (_astroLevers.Calls && _ash != null && _called == null)
                {
                    _called = new CalledTide(_ash, _astroLevers);
                    _called.Call(_ruleClock);
                    _astroCallSeconds = _seconds;
                    _result.AstroCalledAt = _seconds - _waveStartedAt;
                }
                if (_trace != null)
                    Emit($"astro_phase_two called={_called != null} front={N(_ash != null ? _ash.FrontY(_ruleClock, _ashLength) : 0f)} hp={N(_heroHealth.Current)} x={N(HeroX)} y={N(HeroY)}");
            }

            // StepWarden for the Astronomer, every running frame of his fight: the spot on the slam clock, then the lens (dark
            // while the spot is marked) and its strike on the hero, then the readings.
            private void AstronomerStep(Foe boss)
            {
                switch (_slam.Advance(Step, _slamEnraged))
                {
                    case WardenSlamClock.Step.Marked:
                        _markX = HeroX;
                        _markY = HeroY;
                        WatchMark(boss);
                        _result.AstroSpots++;
                        _astroFree = _astroLevers.FeetReach > 0f &&
                                     MyrrRule.AtHerFeet(_markX, _markY, boss.X, boss.Y, _astroLevers.FeetReach);
                        if (_astroFree)
                            _result.AstroFeetSpots++;
                        if (_trace != null)
                            Emit($"astro_spot_mark x={N(_markX)} y={N(_markY)} feet={_astroFree} beam={_lens.Tenths} hp={N(_heroHealth.Current)}");
                        break;
                    case WardenSlamClock.Step.Slammed:
                    {
                        _result.Slams++;
                        WatchBlow();
                        bool hit = _heroHealth.IsAlive && MyrrRule.InSnare(HeroX, HeroY, _markX, _markY, _astroLevers.SpotRadius);
                        if (hit)
                        {
                            _result.SlamHits++;
                            _result.AstroSpotHits++;
                            float lost = _heroHealth.Current;
                            _harmIsSlam = true;
                            _hero.ApplyDamage(new DamageContext(AstronomerRule.SpotDamage(_heroHealth.Maximum,
                                _astroLevers.SpotShare, _levers.WardenBlowScale), boss));
                            _harmIsSlam = false;
                            _result.AstroSpotTaken += lost - _heroHealth.Current;
                            // The rule of the two: the spot's burn is this pass's light for the walker it found.
                            _lens.Burnt(ref _heroBeam);
                            AstronomerLanded(0);
                        }
                        if (_trace != null)
                            Emit($"astro_spot hit={hit} hp={N(_heroHealth.Current)}");
                        break;
                    }
                }
                bool wasLit = _lens.Lit;
                switch (_lens.Advance(Step, _slamEnraged, _slam.IsMarked))
                {
                    case LensSweep.Step.Flare:
                        if (_trace != null)
                            Emit($"astro_flare beam={_lens.Tenths} x={N(HeroX)} y={N(HeroY)}");
                        break;
                    case LensSweep.Step.Reversed:
                        _result.AstroReversals++;
                        break;
                }
                if (_trace != null && !wasLit && _lens.Lit)
                    Emit($"astro_relit beam={_lens.Tenths} x={N(HeroX)} y={N(HeroY)} boss_x={N(boss.X)} boss_y={N(boss.Y)}");
                // docs/71 A1b: once the light has rested on the hero its dwell, out of a solid cell's shadow, and not within the
                // spacing of his sextant's last landing.
                if (_heroHealth.IsAlive && _lens.Strikes(ref _heroBeam, ref _heroDwell, Step, HeroX, HeroY, boss.X, boss.Y,
                        Ground as OpenMap, _seconds - _astroLanded[2]))
                {
                    _result.AstroBeamHits++;
                    float fx = HeroX - boss.X, fy = HeroY - boss.Y;
                    if (fx * fx + fy * fy <= _astroLevers.SpotRadius * _astroLevers.SpotRadius)
                        _result.AstroBeamFeetHits++;
                    bool inAsh = _ash != null && InAshNow(HeroX, HeroY);
                    if (inAsh)
                        _result.AstroBeamHitsInAsh++;
                    float lost = _heroHealth.Current;
                    _hazardHarm = AstronomerBeamHarm;
                    _harmIsSlam = false;
                    _hero.ApplyDamage(new DamageContext(AstronomerRule.BeamDamage(_heroHealth.Maximum, _astroLevers.BeamShare,
                        _levers.WardenBlowScale)));
                    _hazardHarm = null;
                    _result.AstroBeamTaken += lost - _heroHealth.Current;
                    AstronomerLanded(1);
                    if (_trace != null)
                        Emit($"astro_beam_hit beam={_lens.Tenths} dir={_lens.Direction} ash={inAsh} hp={N(_heroHealth.Current)} x={N(HeroX)} y={N(HeroY)} boss_x={N(boss.X)} boss_y={N(boss.Y)} r={N((float)Math.Sqrt(fx * fx + fy * fy))} threat={!float.IsNaN(_astroThreatAt)} answers={_astroAnswers} goal_x={N(_astroGoalX)} goal_y={N(_astroGoalY)} doing={_doing}");
                }
                AstronomerWatch(boss);
            }

            // A landing of one of his sources (0 the spot, 1 the beam, 2 the sextant): a double if another landed within a second.
            private void AstronomerLanded(int source)
            {
                for (int i = 0; i < _astroLanded.Length; i++)
                    if (i != source && _seconds - _astroLanded[i] <= 1f)
                    {
                        _result.AstroDoubles++;
                        if (_trace != null)
                            Emit($"astro_double source={source} other={i} hp={N(_heroHealth.Current)}");
                        break;
                    }
                _astroLanded[source] = _seconds;
            }

            // The readings each frame of his fight: the beam's passes of the hero's bearing, the floor's tides, the called ash.
            private void AstronomerWatch(Foe boss)
            {
                float dx = HeroX - boss.X, dy = HeroY - boss.Y;
                int direction = _lens.Direction;
                double ahead = AheadTenths(dx, dy, direction);
                if (!double.IsNaN(_astroAhead) && _astroAheadDirection == direction && _astroAhead < 900.0 && ahead > 2700.0)
                {
                    // The beam (or the hero) crossed the hero's bearing: a pass, the pilot's decision spent.
                    if (_lens.Lit && dx * dx + dy * dy <= _lens.Reach * _lens.Reach)
                        _result.AstroPasses++;
                    _astroDecided = false;
                }
                if (_astroAheadDirection != direction)
                    _astroDecided = false;
                _astroAhead = ahead;
                _astroAheadDirection = direction;
                if (_ash != null)
                {
                    int tide = _ash.TideAt(_ruleClock);
                    if (tide > _astroTideSeen)
                    {
                        _result.AstroFloorTides += tide - _astroTideSeen;
                        _astroTideSeen = tide;
                    }
                }
                if (_called == null || !_heroHealth.IsAlive)
                    return;
                if (_called.InCalledAshOnly(_ruleClock, _ashLength, HeroX, HeroY))
                {
                    _result.AstroCalledSeconds += Step;
                    if (_called.Holds(_ruleClock, _ashLength))
                        _result.AstroCalledHoldSeconds += Step;
                }
                if (!_astroCallOut && HeroY >= _called.LineY)
                {
                    _astroCallOut = true;
                    _result.AstroCallWalk = _seconds - _astroCallSeconds;
                }
            }

            // Whether his sextant is held now (GateBossHeld): the slam clock's hold, but never when it is free; and within the
            // spacing after the beam or the spot struck, and before the spot's blow on a hero in its ring (docs/71 A1b).
            private bool AstronomerSextantHeld() =>
                AstronomerRule.SextantHeld(_slam.HoldsWeaponFor(_levers.WardenRecoverySeconds), _astroFree,
                    _seconds - _astroLanded[1],
                    _slam.IsMarked && MyrrRule.InSnare(HeroX, HeroY, _markX, _markY, _astroLevers.SpotRadius),
                    _slam.BlowDueIn, _seconds - _astroLanded[0], _astroLevers.SpacingSeconds);

            // EnemyAttack's hook: his sextant landed on the hero.
            private void AstronomerSextantStruck(Foe boss)
            {
                _result.AstroSextantHits++;
                if (MyrrRule.AtHerFeet(HeroX, HeroY, boss.X, boss.Y, AstronomerRule.FeetReach))
                    _result.AstroSextantFeetHits++;
                AstronomerLanded(2);
            }

            // ---- The ash with his call (NewFloors.cs's StepAsh, NewFloorPace, NewFloorRefusesSpot) -----------------------

            // Whether the point is in the ash now, the called ash included (it slows; the horde does not spawn there): the
            // floor's AshTide.InAsh without his call.
            private bool InAshNow(float x, float y) =>
                _called != null ? _called.InAsh(_ruleClock, _ashLength, x, y) : _ash.InAsh(_ruleClock, _ashLength, x, y);

            // Whether the point drains now: the floor's ash, or the called ash while it holds.
            private bool AshDrainsAt(float x, float y) =>
                _called != null ? _called.Drains(_ruleClock, _ashLength, x, y) : _ash.InAsh(_ruleClock, _ashLength, x, y);

            // The killing blow of a drain tick at the point: the called ash where only the call drains, else the floor's.
            private string AshHarmAt(float x, float y) =>
                _called != null && !_ash.InAsh(_ruleClock, _ashLength, x, y) ? CalledAshHarm : AshHarm;

            // StepAsh's hook after a tick paid: the called ash's ticks and their health counted (nothing without his call).
            private void CalledAshPaid(string harm, float taken)
            {
                if (_called == null || !ReferenceEquals(harm, CalledAshHarm))
                    return;
                _result.AstroCalledTicks++;
                _result.AstroCalledTaken += taken;
            }

            // ---- The pilot --------------------------------------------------------------------------------------------

            // How far past the beam's reach the pilot stands, and the margin round its lane (docs/71 3.6's reach + 0.6); how far
            // past the beam's back it crosses, while dark or (docs/71 A1b) through its light.
            private const float AstroMargin = .6f;
            private const int AstroCrossPastTenths = 100;
            private const double TenthsPerRadian = 1800.0 / Math.PI;

            // The hero's bearing from him, as tenths ahead of the beam in direction (0 on the beam, growing ahead of it).
            private double AheadTenths(float dx, float dy, int direction)
            {
                double bearing = Math.Atan2(dy, dx) * TenthsPerRadian;
                double ahead = (bearing - _lens.Tenths) * direction % 3600.0;
                return ahead < 0.0 ? ahead + 3600.0 : ahead;
            }

            // The beam's lane and the margin round it (margin 0: the lane itself), as an angle either side of its line at r from
            // him (tenths).
            private double HalfTenths(float r, float margin = AstroMargin)
            {
                float half = _lens.HalfWidth + margin;
                return r <= half ? 900.0 : Math.Asin(half / r) * TenthsPerRadian;
            }

            // NewFloorShelterGoal's first word on the Observatory: from the call's warning, a hero south of the called line
            // (and a unit past it) walks to the nearest stairway top north of it - a reaction after the warning (and the
            // habit's lateness), or after stepping back under the line (the clumsy pilot a second after). False, and nothing
            // touched, without his call.
            private bool AstronomerCallGoal(float x, float y, ref float gx, ref float gy, ref float stop)
            {
                if (_called == null || _lens == null || _astroHabits.BeamShare <= 0f || !_habits.LeavesAsh)
                    return false;
                CalledTidePhase phase = _called.Phase(_ruleClock, _ashLength);
                if (phase != CalledTidePhase.Warning && phase != CalledTidePhase.Rising && phase != CalledTidePhase.Holding)
                    return false;
                if (y >= _called.LineY + AshMargin)
                {
                    _astroCalledSince = float.NaN;
                    return false;
                }
                float onset, reaction = _realism != null ? _realism.GlowReaction : 0f;
                if (!_astroCallOut)
                {
                    // The warning, answered (this pilot's lateness on top).
                    onset = _astroCallSeconds;
                    reaction += _astroHabits.CallDelay;
                }
                else
                {
                    // Back under the line after the walk out: as the floor's ash is left (M2's lateness).
                    if (float.IsNaN(_astroCalledSince))
                        _astroCalledSince = _seconds;
                    onset = _astroCalledSince;
                    reaction += _habits.AshDelay;
                }
                if (reaction > 0f && !Perceived(onset, reaction))
                    return false;
                var map = (OpenMap)Ground;
                OpenMapNav nav = map.Nav;
                nav.TrackHero(x, y);
                OpenMapField field = nav.HeroField;
                float topY = AshenObservatoryLayout.SecondBreakY + AshenObservatoryLayout.StairDepth + .5f;
                int bestCost = int.MaxValue;
                foreach (float west in AshenObservatoryLayout.StairWestX)
                {
                    float centre = west + AshenObservatoryLayout.StairWidth / 2f;
                    int node = map.NodeOf(centre, topY);
                    int cost = node >= 0 && map.Clear(node) ? field[node] : OpenMapField.Unreached;
                    if (cost == OpenMapField.Unreached || cost >= bestCost)
                        continue;
                    bestCost = cost;
                    gx = centre;
                    gy = topY;
                }
                if (bestCost == int.MaxValue)
                    return false;
                stop = .3f;
                return true;
            }

            // NewFloorShelterGoal's last word on the Observatory (after the floor's own ash): the beam's pass read (docs/71 3.6).
            // When the wedge will reach the hero's bearing within reach + 0.6 - the hero inside the wedge and the lane's margin
            // ahead of the beam - or the hero stands just off its lit back (where a kite would walk into it), a pilot that
            // answers this pass (its habit's share, decided once a pass) and has seen it (a mark reaction after, and its
            // lateness) walks where the beam reaches last (BeamEscape): on round him in the beam's direction, out past its
            // reach, or while it is dark behind its back - as the walls allow. False, and nothing touched, without him.
            private bool AstronomerBeamGoal(float x, float y, ref float gx, ref float gy, ref float stop)
            {
                Foe boss = _slamBoss;
                if (_lens == null || boss == null || !boss.IsAlive || _astroHabits.BeamShare <= 0f)
                    return false;
                float dx = x - boss.X, dy = y - boss.Y;
                float r = (float)Math.Sqrt(dx * dx + dy * dy);
                float outer = _lens.Reach + AstroMargin;
                int direction = _lens.NextDirection;
                double ahead = AheadTenths(dx, dy, direction);
                double half = HalfTenths(r);
                // Ahead of it inside the wedge and the lane's margin; or just behind its lit back (the lane's margin), where a
                // kite would walk into it.
                bool coming = r <= outer && r >= _lens.From && ahead <= _lens.WedgeTenths + half + _lens.Rate * AstroLeadSeconds;
                bool behind = r <= outer && _lens.Lit && !_lens.Flaring && ahead >= 3600.0 - half;
                if (!coming && !behind)
                {
                    _astroCrossing = false;
                    _astroGoalX = float.NaN;
                    return false;
                }
                if (coming && !_astroDecided)
                {
                    // Once a pass: decided, and seen from here on (a reaction after) until the beam crosses its bearing; off its
                    // back after the crossing the pass's answer holds.
                    _astroDecided = true;
                    _astroThreatAt = _seconds;
                    _result.AstroDecided++;
                    _astroAnswers = TakesOnNewFloor(_astroHabits.BeamShare);
                    if (_astroAnswers)
                        _result.AstroAnswered++;
                    else
                        _result.AstroIgnored++;
                    if (_trace != null)
                        Emit($"astro_threat r={N(r)} ahead={N((float)ahead)} half={N((float)half)} lit={_lens.Lit} beam={_lens.Tenths} dir={direction} answers={_astroAnswers}");
                }
                if (!_astroAnswers || float.IsNaN(_astroThreatAt))
                    return false;
                float reaction = (_realism != null ? _realism.MarkReaction : 0f) + _astroHabits.BeamDelay;
                if (reaction > 0f && !Perceived(_astroThreatAt, reaction))
                    return false;
                float pace = _heroMotion.Speed * _stamina.SpeedFactor;
                if (!(pace > 0f))
                    return false;
                if (!BeamEscape((OpenMap)Ground, boss, x, y, r, direction, pace, out gx, out gy, out bool crossing))
                    return false;
                if (crossing && !_astroCrossing)
                    _result.AstroCrossed++;
                _astroCrossing = crossing;
                stop = 0f;
                return true;
            }

            // PilotGoal's escape from his sun spot (Foundry.cs, before the Warden's mark's): a pilot that leaves the Warden's mark
            // away from him (AutopilotCohort.Sidesteps: careful, standing, first-card) steps out of the spot to the point round
            // the mark (reach from it, every AstroSpotDirections) where the dark beam, relit, reaches last - docs/71 3.3's "step
            // out of the spot across it to its safe side" - by BeamEscape's slack, on its own level and clear of his sextant's
            // reach; a point in the beam's lane as it relights is never taken. False without him, and for the clumsy pilot
            // (it leaves the spot the nearest way, as it leaves the Warden's mark).
            private bool AstronomerEscapesSpot(AutopilotCohort cohort, float x, float y, float reach, out float gx, out float gy)
            {
                gx = x;
                gy = y;
                Foe boss = _slamBoss;
                if (_lens == null || boss == null || !boss.IsAlive || cohort == null || !cohort.Sidesteps)
                    return false;
                float pace = _heroMotion.Speed * _stamina.SpeedFactor;
                if (!(pace > 0f))
                    return false;
                var map = (OpenMap)Ground;
                float outer = _lens.Reach + AstroMargin;
                float wait = !_lens.Lit ? (1f - _slam.TelegraphProgress) * _slam.Telegraph
                    : _lens.Flaring ? _lens.FlareSecondsLeft : 0f;
                float feet = StarvedAstronomer.Reach + AstroSextantMargin;
                double best = double.NegativeInfinity;
                for (int k = 0; k < AstroSpotDirections; k++)
                {
                    double a = k * 2.0 * Math.PI / AstroSpotDirections;
                    float px = _markX + (float)(reach * Math.Cos(a)), py = _markY + (float)(reach * Math.Sin(a));
                    float bx = px - boss.X, by = py - boss.Y;
                    if (bx * bx + by * by < feet * feet)
                        continue;
                    if (!map.Contains(px, py, HeroMotion.EdgeMargin) || !map.Segment(x, y, px, py, HeroMotion.EdgeMargin))
                        continue;
                    float walk = (float)Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                    // docs/71 A1b: out of the ring (and a margin) by the blow - a walk across the spot that is still in it as
                    // the spot burns is not taken.
                    float due = _slam.BlowDueIn;
                    if (!float.IsPositiveInfinity(due) && walk > 1e-4f)
                    {
                        float share = Math.Min(1f, due * pace / walk);
                        float hx = x + (px - x) * share - _markX, hy = y + (py - y) * share - _markY;
                        float clear = _astroLevers.SpotRadius + AstroSpotMargin;
                        if (hx * hx + hy * hy < clear * clear)
                            continue;
                    }
                    double slack = WalkSlack(boss, x, y, px, py, walk / pace, wait, _lens.Rate, _lens.NextDirection, outer, out double end,
                        out double light);
                    if (double.IsNegativeInfinity(slack))
                        continue;
                    double score = Math.Min(end, AstroSlackCap) - AstroWalkWeight * walk / pace - AstroLightWeight * light -
                                   AshPenalty(px, py);
                    if (score > best)
                    {
                        best = score;
                        gx = px;
                        gy = py;
                    }
                }
                return !double.IsNegativeInfinity(best);
            }

            // The spot's escape's directions round the mark, and its margin past his sextant's reach.
            private const int AstroSpotDirections = 16;
            private const float AstroSextantMargin = .3f;
            // How far out of the spot's ring its escape walk keeps the hero as the spot burns (docs/71 A1b).
            private const float AstroSpotMargin = .3f;

            // What a point in the ash costs a beam or spot escape's score (seconds of slack): the floor's ash or the called ash
            // now, or under the called line (a unit past it) while the call warns, rises or holds - the pilot keeps to the dry
            // floor the call leaves (its walk north is AstronomerCallGoal's) unless no dry point keeps the beam off.
            private const float AstroAshPenalty = 3f;

            private double AshPenalty(float x, float y)
            {
                if (_ash == null)
                    return 0.0;
                if (InAshNow(x, y))
                    return AstroAshPenalty;
                if (_called == null || y >= _called.LineY + AshMargin)
                    return 0.0;
                CalledTidePhase phase = _called.Phase(_ruleClock, _ashLength);
                return phase == CalledTidePhase.Warning || phase == CalledTidePhase.Rising || phase == CalledTidePhase.Holding
                    ? AstroAshPenalty
                    : 0.0;
            }

            // The beam goal's walk (docs/71 3.6's three moves, chosen where the floor's walls allow them): the points round him
            // at the hero's radius, a step in or out, and past his reach (AstroRadii), at bearings from a little behind to half
            // a turn ahead in the beam's direction (AstroTurns), and the points just behind the beam's back - crossed while it
            // is dark, or (docs/71 A1b) through its light in less than its dwell. A point counts if the hero walks to it in a
            // straight line on its own level (OpenMap.Contains, Segment) and the beam does not strike it on the way (WalkSlack).
            // The point kept is, first among the walks that keep out of the light and AstroSafeSlack clear of its margin all the
            // way, then among those that pass through the light or the margin and end AstroSafeSlack clear (docs/71 A1b), the
            // one whose slack at its end (how long it stays clear once reached), capped at AstroSlackCap, less its walk's
            // seconds at AstroWalkWeight and its seconds in the light at AstroLightWeight is the greatest - staying put when that
            // is the hero's own spot; else the one with the most slack. crossing: the point is behind the beam's back.
            private bool BeamEscape(OpenMap map, Foe boss, float x, float y, float r, int direction, float pace, out float gx,
                out float gy, out bool crossing)
            {
                gx = x;
                gy = y;
                crossing = false;
                float outer = _lens.Reach + AstroMargin;
                float wait = !_lens.Lit ? (1f - _slam.TelegraphProgress) * _slam.Telegraph
                    : _lens.Flaring ? _lens.FlareSecondsLeft : 0f;
                float rate = _lens.Rate;
                double bearing = Math.Atan2(y - boss.Y, x - boss.X) * TenthsPerRadian;
                double ahead = AheadTenths(x - boss.X, y - boss.Y, direction);
                double half = HalfTenths(r);
                int bestTier = -1;
                double bestScore = double.NegativeInfinity;
                // While his sun spot is marked the walk keeps out of its ring and the pilot's margin (the hero out of it
                // already: the spot's escape comes first, PilotGoal).
                float spot = _slam.IsMarked ? MyrrRule.EscapeReach(_astroLevers.SpotRadius) : 0f;
                for (int i = 0; i < AstroRadii.Length; i++)
                {
                    float radius = float.IsPositiveInfinity(AstroRadii[i]) ? outer + .4f : Math.Max(1f, r + AstroRadii[i]);
                    for (int j = 0; j <= AstroTurns.Length; j++)
                    {
                        bool cross = j == AstroTurns.Length;
                        double turn = cross ? -(ahead + half + AstroCrossPastTenths) : AstroTurns[j];
                        double a = (bearing + direction * turn) / TenthsPerRadian;
                        float px = boss.X + (float)(radius * Math.Cos(a)), py = boss.Y + (float)(radius * Math.Sin(a));
                        bool here = i == 0 && j == AstroStayTurn;
                        if (here)
                        {
                            px = x;
                            py = y;
                        }
                        else if (!map.Contains(px, py, HeroMotion.EdgeMargin) || !map.Segment(x, y, px, py, HeroMotion.EdgeMargin))
                            continue;
                        else if (spot > 0f && SegmentNear(x, y, px, py, _markX, _markY, spot))
                            continue;
                        float walk = (float)Math.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                        double slack = WalkSlack(boss, x, y, px, py, walk / pace, wait, rate, direction, outer, out double end,
                            out double light);
                        if (double.IsNegativeInfinity(slack))
                            continue;
                        // With no dwell (A1 as built) a walk that brushes the margin is read by its least slack: the light is
                        // no way through.
                        int tier = light <= 0.0 && slack >= AstroSafeSlack ? 2
                            : _astroLevers.DwellSeconds > 0f && end >= AstroSafeSlack ? 1 : 0;
                        double score = (tier > 0
                            ? Math.Min(end, AstroSlackCap) - AstroWalkWeight * walk / pace - AstroLightWeight * light
                            : slack) - AshPenalty(px, py);
                        // The way it took last frame, kept unless another is clearly better (no zigzag between two).
                        if (!float.IsNaN(_astroGoalX) && (px - _astroGoalX) * (px - _astroGoalX) + (py - _astroGoalY) * (py - _astroGoalY) <= 1f)
                            score += AstroKeepBonus;
                        if (tier > bestTier || (tier == bestTier && score > bestScore))
                        {
                            bestTier = tier;
                            bestScore = score;
                            gx = px;
                            gy = py;
                            crossing = cross;
                        }
                    }
                }
                bool found = bestTier >= 0;
                _astroGoalX = found ? gx : float.NaN;
                _astroGoalY = found ? gy : float.NaN;
                return found;
            }

            // A straight walk from (x, y) to (px, py) taking seconds, read against the beam at AstroWalkSeconds steps (at least
            // AstroWalkSamples) from the hero's own point to its end: at each, where the beam stands then - dark or still for
            // wait first (the focus, the flare), then turning at rate - against the point's bearing. A point in the lit lane
            // (with AstroLaneMargin) is in the light: the light's run grows (from the hero's own dwell at its start) and the
            // walk is struck - negative infinity - once the run comes within AstroDwellMargin of the beam's dwell (at once
            // with no dwell), or if it ends in the light; a point out of it breaks the run. Elsewhere the point's slack is the
            // seconds before the lane's margin (HalfTenths) reaches it - ahead of the beam, or behind it after the beam's
            // turn - and the least is returned. end: the slack at the walk's end (infinity past the reach or in a solid cell's
            // shadow) - how long the point stays clear once reached; light: the walk's seconds in the light.
            private double WalkSlack(Foe boss, float x, float y, float px, float py, float seconds, float wait, float rate,
                int direction, float outer, out double end, out double light)
            {
                double least = double.PositiveInfinity;
                end = double.PositiveInfinity;
                light = 0.0;
                var map = Ground as OpenMap;
                float wx = px - x, wy = py - y;
                int samples = Math.Max(AstroWalkSamples, (int)Math.Ceiling(seconds / AstroWalkSeconds));
                double step = seconds / samples;
                double allowance = _astroLevers.DwellSeconds - AstroDwellMargin;
                double run = _heroDwell;
                for (int s = 0; s <= samples; s++)
                {
                    bool last = s == samples;
                    float share = s / (float)samples;
                    float qx = x + wx * share - boss.X, qy = y + wy * share - boss.Y;
                    float rq = (float)Math.Sqrt(qx * qx + qy * qy);
                    float at = seconds * share;
                    if (rq > outer || rq < _lens.From - AstroLaneMargin)
                    {
                        run = 0.0;
                        continue;
                    }
                    double aq = AheadTenths(qx, qy, direction), hq = HalfTenths(rq), lane = HalfTenths(rq, AstroLaneMargin);
                    double signed = aq > 1800.0 ? aq - 3600.0 : aq;
                    double rel = signed - rate * Math.Max(0.0, at - wait);
                    bool lit = _lens.Lit || at >= wait - AstroSafeSlack;
                    bool inLight = lit && rel > -lane && rel < lane;
                    double slack = Math.Max(0.0, wait - at) + (rel >= 0.0 ? rel - hq : rel + 3600.0 - hq) / rate;
                    // docs/71 A1b: in a solid cell's shadow from his lens the beam does not reach it (as past its reach).
                    if ((inLight || slack < AstroSlackCap) && _lens.Shaded(map, qx + boss.X, qy + boss.Y, boss.X, boss.Y))
                    {
                        run = 0.0;
                        continue;
                    }
                    if (inLight)
                    {
                        if (s > 0)
                        {
                            run += step;
                            light += step;
                        }
                        if (last || run >= allowance)
                            return double.NegativeInfinity;
                        continue;
                    }
                    run = 0.0;
                    least = Math.Min(least, slack);
                    if (last)
                        end = slack;
                }
                return least;
            }

            // Whether the walk from (x, y) to (px, py) passes within reach of (cx, cy) - beyond where it starts.
            private static bool SegmentNear(float x, float y, float px, float py, float cx, float cy, float reach)
            {
                float wx = px - x, wy = py - y, length = wx * wx + wy * wy;
                float share = length > 1e-6f ? Math.Max(0f, Math.Min(1f, ((cx - x) * wx + (cy - y) * wy) / length)) : 0f;
                float nx = x + wx * share - cx, ny = y + wy * share - cy;
                float start = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                return nx * nx + ny * ny < Math.Min(reach * reach, start - 1e-4f);
            }

            // The points a walk is read at (its end the last), and the time between two at most.
            private const int AstroWalkSamples = 8;
            private const float AstroWalkSeconds = .08f;
            // How far short of the beam's dwell a walk's run in the light must stay (a walk's step and a frame), and
            // what a second in the light costs a walk's score (seconds of slack).
            private const float AstroDwellMargin = .1f;
            private const float AstroLightWeight = 2f;

            // The beam goal's radii (0 the hero's own; a step in or out; infinity past the reach) and bearings (tenths ahead in
            // the beam's direction; the hero's own spot is AstroStayTurn at its own radius), how much slack it keeps, and the
            // margin round the lane itself a walk must not cross while it is lit (the hero's step in a frame).
            private static readonly float[] AstroRadii = { 0f, -1.5f, 1.5f, 3f, float.PositiveInfinity };
            private static readonly int[] AstroTurns = { 0, -300, -150, 150, 300, 450, 600, 900, 1200, 1800 };
            private const int AstroStayTurn = 0;
            private const float AstroSafeSlack = .3f;
            private const float AstroSlackCap = 4f;
            // A second of walk weighs half a second of slack: the pilot leaves the beam's way early rather than hold its spot
            // to the last (docs/71 3.6's pilot, cornered against a ledge, met the beam it read too late).
            private const float AstroWalkWeight = .5f;
            // The pilot reads the beam itself this long before its wedge reaches the hero (the beam is always on screen).
            private const float AstroLeadSeconds = 1f;
            private const float AstroLaneMargin = .15f;
            // The bonus that keeps last frame's way (within a unit of it).
            private const float AstroKeepBonus = .5f;
        }
    }
}
