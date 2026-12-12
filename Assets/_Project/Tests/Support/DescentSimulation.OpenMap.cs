using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/65 step B5: the Foundry's open floor in the foundry simulation - floor 1 played on the open map (OpenMap, one of
    // the owner's three layouts or the seed's) through its open phase (OpenPhase), then the swap to today's court and its
    // three rooms, the Forge, the Captain's post (docs/65 7.6) and the Warden as tuned today; floors 2-3 and the Final Swarm
    // go on as today's hall route. Off by default (FoundryLevers.OpenFloor), so every shipped number stays what it was;
    // nothing here runs unless a run asks for it. P0a's Outworks partial (DescentSimulation.Outworks.cs) stays as it was
    // beside it.
    //
    // What it mirrors, frame by frame, in OpenPhase's order (docs/65 5.1's "the frame", the scene's B4 the same calls):
    // 1. the walk step: a jump the pilot pressed launches (HeroJump on the open map: the landing the map's CanLand, an edge
    //    stop keeping the charge), a jump or a pad's leap in the air has the step (HeroJump.Move, HeroLeap.Move), a pad
    //    stood on launches after the walk (HeroLeap over phase.Pads), the jump's charge comes back; a landing - the jump's,
    //    an edge stop's or the pad's - tells phase.Spawns.Landed;
    // 2. the packs: the Keeper's walks to phase.KeeperGoal's point (its patrol at the patrol share of its pace, the hero,
    //    or back to its loop past the leash), any other wave at the hero;
    // 3. the horde: its state phase.HordeState, its spots phase.Spawns.Fill's - the first a body clear of the horde - with
    //    the landing's grace reading the nearest follower's walk; a horde enemy past the leash on foot for its seconds
    //    retires to the pool (OpenMapNav.StepLeash: the place vacated, no kill counted) and the director fills its place;
    //    the drops picked up;
    // 4. phase.Step(the frame, the hero's ground track) unless a choice is open, and its events in their bits' order: the
    //    Bell (the Keeper's pack and a running challenge released, the swarm rising in the wave's pack over OutworksRule's
    //    ladder, its spots Fill's with the stair's share, a body clear of the horde and the pack), the Keeper's walk-on (the
    //    floor's first elite room's first wave round KeeperStart's stop by IFloorMap.PlacePack, its Captain at
    //    OpenPhaseRule's shares - an elite wave, its strikes a count of the hero's weapon, ability and skill hits), a card
    //    for an anvil (RunState.GrantBonusUpgrade), a chest's reward (OpenPhaseRule.ChestRewardFor by its order and the
    //    run's chest ordinal: a heal, gold, a book), a cache's cluster (CacheField.Drop's spots, GroundDrops.Add), the
    //    challenge's wave (the floor's ChallengeHall-th combat room's ChallengeWave-th wave round the ring at the hall's
    //    strength and pay; its fall pays phase.ChallengeCleared's chest or card), and last the swap.
    // The swap (docs/65 2.4 and 6.1): any jump lands, the swarm, the wave and the horde's bodies go - the horde's director and
    // its clock stay, one floor clock as P0a's - whatever lies on the open map flies to the hero (as a floor's clear sweeps
    // it; a reading for B4), the court is the map again with the hero at the floor's origin (OpenPhaseRule.ArriveX, ArriveY),
    // and floor 1 plays OpenPhaseRule.RoomAfter's rooms (OpenMapRun.RoomsAfterSwap, the scene's list): the Forge (Mend, the
    // autopilot's pick), the floor's first elite room as today's floor 1 plays it (docs/65 7.6, the owner's answer of
    // 2026-12-05: the Captain's post at its district, the horde at Pressure behind its three halls, its chest a heal), then
    // the Warden out of the gate with no gate hold (OpenPhaseRule.GateNotBeforeSeconds) - its health, its slam, its horde as
    // tuned today, the boss room's chest its shipped room's (the shaped floor's seventh, a heal). Floors 2-3 take their
    // districts from the authored floor 1 (docs/65 1.2 row 14) and play as they always did.
    //
    // While the phase runs the court is not there: its pit neither runs nor holds a pack, its altars take no one (their
    // court points mean nothing on the open map). A horde enemy - the Bell's swarm too - pays OpenPhaseLevers'
    // HordeExperienceShare. The pilot is OpenMapPilot (one body for the scene's autopilot later): leaving first (the Bell,
    // or the key when its cohort is done), after the kite its objective by its cohort's habits, the pad or the lip's jump
    // where either saves walk, a crate beside the way; the jump pressed at the lip's take-off, by the ledge camper's hop, or
    // as an escape when the crowd stands on three sides (its cohort's share, the realistic pilot's mistimed press on dice of
    // its own); mid-air the stick is let go. The jump has no guard (docs/62 13.4: a blow lands on the shadow); the pad's leap
    // keeps P0a's (Airborne, HeroDamaged).
    internal static partial class DescentSimulation
    {
        // FoundryResult.DeathPhase of a death in the open phase: before the Bell, or after it.
        public const string OpenPhaseName = "open";
        public const string OpenBellPhaseName = "open bell";
        // The realistic pilot's notices of the open map's objectives, and the jump decisions of every pilot (a cohort's
        // share of shortcuts and escapes, a mistimed press), purposes of their own (PilotDice is 4101, P0a's notice 4162).
        public const int OpenNoticePurpose = 4163;
        public const int OpenJumpPurpose = 4164;

        internal sealed partial class FoundryLevers
        {
            // docs/65 B5: floor 1 is the open floor - the open map's phase, then the swap to the Forge, the Captain's post and
            // the Warden (docs/65 7.6). Off by default; OpenFloorLevers sets the rest.
            public bool OpenFloor;
            // The layout: "A" (Crane Way), "B" (Broken Spine), "C" (Cross Scaffold), or null for the seed's
            // (OpenMapLayouts.ForSeed, the scene's one draw).
            public string OpenFloorLayout;
            // The phase's numbers (OpenPhaseRule's when null): the research's lever set (docs/65 7.2).
            public OpenPhaseLevers OpenFloorPhase;
            // An exploit pilot's objective rule in place of the cohort's (docs/65 7.1 item 6; reported, not gated).
            public OpenMapPilot.Exploit OpenFloorExploit;
            // The realistic pilot's chance to notice an objective off the screen (OpenMapPilot.NoticeShare); 1 notices all.
            public float OpenFloorNoticeShare = OpenMapPilot.NoticeShare;
        }

        // The shipped levers with floor 1 the open floor (docs/65 6.1): the phase at OpenPhaseRule's numbers on the layout
        // named (null: the seed's), and the gate's hold OpenPhaseRule's 0 - the Warden walks out as the Forge is left.
        // Floors 2-3 read their own assets' knobs as always (LaterFloorLevers).
        internal static FoundryLevers OpenFloorLevers(FoundryLevers shipped, string layout = null, string name = "open",
            OpenPhaseLevers phase = null)
        {
            FoundryLevers levers = (shipped ?? new FoundryLevers()).Copy(name);
            levers.OpenFloor = true;
            levers.OpenFloorLayout = layout;
            levers.OpenFloorPhase = (phase ?? new OpenPhaseLevers()).Copy();
            levers.GateNotBeforeSeconds = OpenPhaseRule.GateNotBeforeSeconds;
            return levers;
        }

        // Why the pilot pressed the jump.
        internal enum OpenJump
        {
            None = 0,
            Shortcut = 1,
            Escape = 2,
            Hop = 3
        }

        // What an enemy of the open phase's wave pack is: the Keeper's pack (its first, the Captain, carries the key), the
        // Bell's swarm, or the challenge's hall wave.
        private enum OpenRole
        {
            None = 0,
            Keeper = 1,
            Bell = 2,
            Challenge = 3
        }

        internal sealed partial class FoundryResult
        {
            // The open floor (docs/65 B5), -1, 0 or null where it was not played. Reused from P0a with the same meaning:
            // AnvilsCaptured, KeeperSpawned, KeeperKilled, KeeperKilledAt, KeyUsed, BellRung, BellEntered,
            // BellEscapeSeconds, PadLaunches, LevelAtStair, HealthAtStair, BellSpawned, HitsTurnedAirborne.
            //
            // The layout played; the phase from the floor's first frame to the stair held; the chests, crates and secret
            // opened; how the challenge ended (ChallengeState); the Keeper's leashes; the horde enemies the leash retired.
            public string OpenLayout;
            public float OpenSeconds = -1f;
            public int OpenChests;
            public int OpenCrates;
            public bool OpenSecret;
            public int OpenChallenge = -1;
            public int KeeperLeashes;
            public int OpenLeashed;
            public int OpenKills;
            // Experience dropped in the phase by its source - the horde, the Keeper's pack, the challenge's wave, the Bell's
            // swarm, the crates and the secret - and the experience and gold the run gained over the phase (collected; what
            // lay on the ground at the swap swept to the hero with it).
            public int OpenXpHorde;
            public int OpenXpKeeper;
            public int OpenXpChallenge;
            public int OpenXpBell;
            public int OpenXpCaches;
            // docs/65 B6: the stair's top-up for leaving by the key before the Bell (BossSwap.TopUpExperience), in
            // OpenExperience too.
            public int OpenXpTopUp;
            public int OpenExperience = -1;
            public int OpenGold = -1;
            // Jumps: launched and landed (an edge stop apart), edge stops, refused presses; by why - the lip's shortcut, an
            // escape, the ledge camper's hop; and presses a human mistimed.
            public int Jumps;
            public int JumpEdgeStops;
            public int JumpRefusals;
            public int JumpShortcuts;
            public int JumpEscapes;
            public int JumpHops;
            public int JumpsMistimed;
            // The chest scene's reading (docs/65 7.2): after each landing of the lip's shortcut, the seconds to the first
            // enemy strike and the striker's role; the landings no strike met before the swap.
            public List<float> ShortcutStrikeSeconds;
            public List<string> ShortcutStrikers;
            public int ShortcutUnstruck;
            // The longest the hero went unharmed after the Bell, in seconds (docs/65 7.2: an exploit pilot not more than 30).
            public float OpenUnharmedAfterBell = -1f;
            // At the Warden's walk-out (every run, shipped too): the picks earned - the level's offers and the bonus offers
            // (anvils, altars, a challenge's card) - and the bonus offers alone.
            public int PicksAtGate = -1;
            public int BonusAtGate = -1;
            // The court's altars taken on floor 1 (every run).
            public int AltarsAtGate = -1;
            // The run's gold as the floor ended (every run): on a cleared floor, what its checkpoint extracts (docs/65 7.2).
            // The level the floor ended at is Level: on floor 1, the level floor 2 begins at.
            public int GoldAtEnd = -1;
            // The picks earned as the floor ended (every run; the level's offers and the bonus ones, as PicksAtGate): on floor
            // 1, the picks floor 2 begins with - docs/65 7.6's floor-2 entry target (the owner's answer 4: picks, not level 31).
            public int PicksAtEnd = -1;
        }

        private sealed partial class Foe
        {
            // Of the open phase's wave pack: the Keeper's, the Bell's or the challenge's. And a horde enemy's seconds past the
            // leash (OpenMapNav.StepLeash).
            public OpenRole Open;
            public float LeashSeconds;
        }

        private sealed partial class FoundryRun
        {
            private OpenMap _openMap;
            private OpenPhase _openPhase;
            private OpenMapPilot _openPilot;
            private HeroJump _jump;
            private SwarmDirector _openBell;
            private readonly List<SwarmDirector.Spawn> _openBellSpawns = new List<SwarmDirector.Spawn>(PackLayout.MaxPackSize);
            private bool _openKeeperPack;
            private int _openKeeperStrikes;
            private bool _openKeeperPatrols;
            private bool _openChallengePack;
            private int _openBellOrdinal;
            private RunRandom _openDice;
            // The rooms after the stair at their places on today's floor 1 (OpenSwap: OpenMapRun.RoomsAfterSwap's indices into
            // the shaped floor) and that floor's kinds.
            private int[] _openShipped;
            private RoomKind[] _openShippedKinds;
            private bool _openSwapped;
            private int _openExperienceFrom;
            private int _openGoldFrom;
            private float _openBellAtRun = -1f;
            private int _secretsDropped;
            // The press the pilot made this frame, launched at the next walk step, its heading and why; the kind of the jump
            // in the air; whether the jump and the pad flew as the walk step began (a landing's grace).
            private bool _jumpPressed;
            private float _jumpHeadingX;
            private float _jumpHeadingY;
            private OpenJump _jumpWhy;
            private OpenJump _jumpFlying;
            private bool _jumpWasAirborne;
            private bool _leapWasAirborne;
            // The objective whose way the pilot priced last, whether its dice let it take the lip's shortcut there, and the
            // lip's jump the way goes by; an escape's surround and whether its dice let it jump out.
            private int _shortcutFor = int.MinValue;
            private bool _shortcutTaken;
            private OpenMapPilot.LipJump _shortcutLip;
            private bool _surrounded;
            private bool _escapeTaken;
            // When the last shortcut landed (run seconds), waiting for its first strike; -1 for none.
            private float _shortcutLandedAt = -1f;

            private bool InOpenPhase => _openPhase != null && !_openPhase.Left;
            private bool JumpAirborne => _jump != null && _jump.IsAirborne;

            // The point the hero's spawns and packs read: its ground track, or the pad's landing mid-leap.
            private float GroundX => Airborne ? _leap.LandingX : HeroX;
            private float GroundY => Airborne ? _leap.LandingY : HeroY;

            // CombatSetup with the open floor (B4's start): on the run's first floor the open map is the map, the hero
            // stands at its entry, and the phase begins instead of the first hall. False, and nothing touched, without the
            // lever or on a later floor.
            private bool BeginOpenMap()
            {
                if (!_levers.OpenFloor || _floor.FloorNumber != 1 || _openPhase != null)
                    return false;
                OpenMapLayout layout = string.IsNullOrEmpty(_levers.OpenFloorLayout)
                    ? OpenMapLayouts.ForSeed(_run.Seed)
                    : OpenMapLayouts.ByKey(_levers.OpenFloorLayout);
                if (layout == null)
                    throw new ArgumentException("No open map layout " + _levers.OpenFloorLayout + ".");
                _openMap = layout.Build();
                _openMap.Nav.PrepareSiteFields();
                _openPhase = new OpenPhase(_openMap, _levers.OpenFloorPhase);
                // The phase plays on the court's floor 1: its sites stay the court's (docs/66 M0), whose rooms the stair leads
                // to, as the scene's ArenaView.ShowOpenMap keeps them.
                _map = new ArenaGeometry(_openMap.OriginY, _openMap.OriginY + _openMap.Rows, _openMap.Columns / 2f, _openMap,
                    FoundryMap.Court);
                OpenMapSite entry = _openMap.Sites[_openMap.SiteIndex(OpenMapSiteKind.Entry, 1)];
                _heroMotion.Place(entry.X, entry.Y, Map);
                _leap = new HeroLeap(_openPhase.Pads);
                _jump = new HeroJump();
                _openPilot = new OpenMapPilot(_openPhase, OpenMapPilot.Of(_levers.Cohort), _levers.OpenFloorExploit);
                _openDice = RunRandom.Stream(_run.Seed, OpenJumpPurpose, 0);
                if (_realism != null && _levers.OpenFloorNoticeShare < 1f)
                {
                    RunRandom notice = RunRandom.Stream(_run.Seed, OpenNoticePurpose, 0);
                    foreach (int site in _openPilot.NoticeSites())
                        if (!(Unit(notice) < _levers.OpenFloorNoticeShare))
                            _openPilot.Miss(site);
                }
                _openExperienceFrom = _run.Experience;
                _openGoldFrom = _run.Gold;
                _result.OpenLayout = layout.Key;
                if (_trace != null)
                    Emit($"open_start layout={layout.Key} x={N(HeroX)} y={N(HeroY)} level={_run.Level} hp={N(_heroHealth.Current)}");
                return true;
            }

            private static float Unit(RunRandom random) => (random.Next() >> 8) * (1f / 16777216f);

            // A cohort's share decided on the jump's dice: always at 1 and never at 0, without a draw.
            private bool Takes(float share) => share >= 1f || (share > 0f && Unit(_openDice) < share);

            // ---- The walk step -------------------------------------------------------------------------------------

            // HeroMovementInput's TryJump, before the walk step: the press the pilot made last frame launches now on the open
            // map, or is refused. Nothing without the open floor.
            private void OpenJumpLaunch()
            {
                if (_jump == null)
                    return;
                _jumpWasAirborne = _jump.IsAirborne;
                _leapWasAirborne = Airborne;
                if (!_jumpPressed)
                    return;
                _jumpPressed = false;
                JumpRefusal refusal = _jump.TryLaunch(JumpSource.DoubleTap, InOpenPhase, Airborne, false, HeroX, HeroY, true,
                    _jumpHeadingX, _jumpHeadingY, Ground);
                if (refusal != JumpRefusal.None)
                {
                    _result.JumpRefusals++;
                    return;
                }
                _jumpFlying = _jumpWhy;
                if (_jump.IsEdgeStop)
                    _result.JumpEdgeStops++;
                else
                {
                    _result.Jumps++;
                    if (_jumpWhy == OpenJump.Shortcut)
                        _result.JumpShortcuts++;
                    else if (_jumpWhy == OpenJump.Escape)
                        _result.JumpEscapes++;
                    else if (_jumpWhy == OpenJump.Hop)
                        _result.JumpHops++;
                }
                if (_trace != null)
                    Emit($"jump why={_jumpWhy} edge_stop={_jump.IsEdgeStop} x={N(HeroX)} y={N(HeroY)} to_x={N(_jump.LandingX)} to_y={N(_jump.LandingY)} hp={N(_heroHealth.Current)}");
            }

            // HeroMovementInput: a jump in the air has the walk step, the pilot's stick let go (OpenPilotJump). True while
            // it flies.
            private bool JumpWalk()
            {
                if (_jump == null || !_jump.IsAirborne)
                    return false;
                _jump.Move(_heroMotion, _steerX, _steerY, Step, Ground);
                return true;
            }

            // After the walk and the pad: the jump's charge comes back on the game's clock, and a landing - the jump's, an
            // edge stop's or the pad's - starts the spawns' grace (docs/65 3.4); a shortcut's landing starts the chest
            // scene's clock.
            private void OpenWalkEnd()
            {
                if (_jump == null)
                    return;
                _jump.Tick(Step);
                if (!InOpenPhase)
                    return;
                bool jumped = _jumpWasAirborne && !_jump.IsAirborne;
                if (jumped || (_leapWasAirborne && !Airborne))
                    _openPhase.Spawns.Landed();
                if (jumped && _jumpFlying == OpenJump.Shortcut && !_jump.IsEdgeStop)
                {
                    if (_shortcutLandedAt >= 0f)
                        _result.ShortcutUnstruck++;
                    _shortcutLandedAt = _seconds;
                }
                if (jumped)
                    _jumpFlying = OpenJump.None;
            }

            // ---- The phase's frame ---------------------------------------------------------------------------------

            // EncounterController's open phase, after the packs, the horde and the drops: nothing advances behind an open
            // choice; then OpenPhase.Step and its events in their order. True while the phase runs, so the rest of the
            // floor's frame (a hall, the gate, the advance) waits - and the frame of the swap, whose rooms begin next frame.
            private bool OpenMapFrame()
            {
                if (!InOpenPhase)
                    return false;
                if (_choices.IsOpen)
                    return true;
                OpenPhaseEvent events = _openPhase.Step(Step, HeroX, HeroY);
                if ((events & OpenPhaseEvent.BellRang) != 0)
                    OpenBell(events);
                if ((events & OpenPhaseEvent.HordePayEnded) != 0)
                    OpenHordePayEnded();
                if ((events & OpenPhaseEvent.StairOpened) != 0 && _trace != null)
                    Emit($"stair_open clock={N(_openPhase.Seconds)} key={_openPhase.KeyHeld} bell={_openPhase.BellRung}");
                if ((events & OpenPhaseEvent.KeeperDue) != 0)
                    SpawnOpenKeeper();
                if ((events & OpenPhaseEvent.AnvilCaptured) != 0)
                {
                    _result.AnvilsCaptured++;
                    if (_trace != null)
                        Emit($"anvil_capture anvil={_openPhase.FrameAnvil} clock={N(_openPhase.Seconds)} level={_run.Level} hp={N(_heroHealth.Current)}");
                    _run.GrantBonusUpgrade();
                }
                if ((events & OpenPhaseEvent.ChestOpened) != 0)
                    OpenChest(_openPhase.FrameChest);
                if ((events & OpenPhaseEvent.CrateBroken) != 0)
                    OpenCache(_openPhase.Crates, _openPhase.FrameCrate, false);
                if ((events & OpenPhaseEvent.SecretOpened) != 0)
                    for (; _secretsDropped < _openPhase.Secret.Count; _secretsDropped++)
                        if (_openPhase.Secret.IsBroken(_secretsDropped))
                            OpenCache(_openPhase.Secret, _secretsDropped, true);
                if ((events & OpenPhaseEvent.ChallengeStarted) != 0)
                    SpawnOpenChallenge();
                if ((events & OpenPhaseEvent.SwapToBoss) != 0)
                {
                    OpenReadings();
                    OpenSwap();
                    return true;
                }
                // The Bell's swarm, every frame it stands: its places fill as SwarmDirector says.
                if (_openBell != null)
                {
                    _openBell.Tick(Step, _waveAlive, _openBellSpawns);
                    for (int i = 0; i < _openBellSpawns.Count; i++)
                        SpawnOpenBellFoe(_openBellSpawns[i]);
                }
                OpenReadings();
                return true;
            }

            // The phase's readings a frame: the longest unharmed stretch after the Bell, and a shortcut's first strike.
            private void OpenReadings()
            {
                if (!_heroHealth.IsAlive)
                    return;
                if (_openBellAtRun >= 0f)
                {
                    float unharmed = _seconds - Math.Max(_lastHeroHit, _openBellAtRun);
                    if (unharmed > _result.OpenUnharmedAfterBell)
                        _result.OpenUnharmedAfterBell = unharmed;
                }
                if (_shortcutLandedAt >= 0f && _lastHeroHit >= _shortcutLandedAt)
                {
                    (_result.ShortcutStrikeSeconds ??= new List<float>(2)).Add(_lastHeroHit - _shortcutLandedAt);
                    (_result.ShortcutStrikers ??= new List<string>(2)).Add(_lastAttacker != null ? _lastAttacker.Definition.Name : "-");
                    _shortcutLandedAt = -1f;
                }
            }

            // ---- The horde -----------------------------------------------------------------------------------------

            // EncounterController.TickHorde in the phase: the state by its clock (OpenPhase.HordeState).
            private bool OpenHordeState(out HordeState state)
            {
                state = HordeState.Ramp;
                if (!InOpenPhase)
                    return false;
                state = _openPhase.HordeState;
                return true;
            }

            // The horde's leash (docs/65 3.4): a horde enemy past OpenMapNav.LeashUnits of walk from the hero for
            // OpenMapNav.LeashSeconds leaves - its place vacated, no kill counted - and the director fills it again.
            private void StepOpenLeash()
            {
                if (!InOpenPhase || _hordeMotion == null)
                    return;
                LeashHorde(_openMap.Nav);
            }

            // One frame of the horde's leash on an open map (OpenMapNav.StepLeash): the open phase's, and docs/66 M2's new
            // floors' (StepFloorLeash).
            private void LeashHorde(OpenMapNav nav)
            {
                float heroX = HeroX, heroY = HeroY;
                for (int i = 0; i < _hordeFoes.Count; i++)
                {
                    Foe foe = _hordeFoes[i];
                    if (foe.Defeated || foe.Released || !foe.IsAlive)
                        continue;
                    // docs/72's Void Moth flies: nothing cuts it off.
                    if (_hordeMotion.IsFlying(foe.Slot))
                        continue;
                    if (!nav.StepLeash(ref foe.LeashSeconds, foe.X, foe.Y, heroX, heroY, Step))
                        continue;
                    foe.Released = true;
                    foe.Defeated = true;
                    _hordeMotion.Vacate(foe.Slot);
                    _hordeAlive--;
                    _result.OpenLeashed++;
                }
            }

            // A spawn's spot on the open map (EncounterController's open spawns): OpenSpawns.Fill's candidates in their
            // order, the first a body's spacing clear of the living horde - and, for the Bell's swarm, of the wave's pack - with
            // the landing's grace reading the nearest follower's walk. False when none is clear.
            private bool OpenSpawnSpot(int ordinal, bool bell, out float x, out float y)
            {
                OpenSpawns spawns = _openPhase.Spawns;
                int follower = spawns.GraceActive ? NearestFollowerCost() : OpenMapField.Unreached;
                int count = spawns.Fill(ordinal, HeroX, HeroY, bell, follower);
                for (int c = 0; c < count; c++)
                {
                    spawns.Spot(c, out x, out y);
                    if (ClearOfBodies(x, y, bell))
                        return true;
                }
                x = y = 0f;
                return false;
            }

            private bool ClearOfBodies(float x, float y, bool wave)
            {
                float clearSquared = BodySpacing * BodySpacing;
                for (int i = 0; i < _hordeFoes.Count; i++)
                {
                    Foe other = _hordeFoes[i];
                    if (!other.Defeated &&
                        ArenaFloor.FloorDistanceSquared(x, y, _hordeMotion.XOf(other.Slot), _hordeMotion.YOf(other.Slot)) < clearSquared)
                        return false;
                }
                if (!wave || _waveMotion == null)
                    return true;
                for (int i = 0; i < _wave.Count; i++)
                {
                    Foe other = _wave[i];
                    if (!other.Defeated && !other.Released &&
                        ArenaFloor.FloorDistanceSquared(x, y, _waveMotion.XOf(other.Slot), _waveMotion.YOf(other.Slot)) < clearSquared)
                        return false;
                }
                return true;
            }

            // The nearest living follower's walk to the hero, in field cost (the hero's field at its node); Unreached for
            // none.
            private int NearestFollowerCost()
            {
                OpenMapNav nav = _openMap.Nav;
                int best = OpenMapField.Unreached;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (!IsValid(foe))
                        continue;
                    int cost = nav.PathCost(foe.X, foe.Y, HeroX, HeroY);
                    if (cost < best)
                        best = cost;
                }
                return best;
            }

            // The horde's experience in the phase, by its source.
            private void OpenHordeFell(Foe foe)
            {
                if (InOpenPhase)
                    _result.OpenXpHorde += foe.Experience;
            }

            // ---- The Keeper ----------------------------------------------------------------------------------------

            // The Keeper walks on (KeeperDue): the floor's first elite room's first wave round the stop KeeperStart chose,
            // placed by the map (IFloorMap.PlacePack in sight of the stop), its Captain at the Keeper's shares of health and
            // pay, the pack at its patrol pace - an elite wave (the Daggers' share, the elite's loot) that raises no room.
            private void SpawnOpenKeeper()
            {
                int start = _openPhase.KeeperStart(GroundX, GroundY);
                _openPhase.KeeperArrived(start);
                _result.KeeperSpawned = true;
                int eliteRoom = Array.IndexOf(_floor.Kinds, RoomKind.Elite);
                Enemy[] definitions = _floor.Rooms[eliteRoom][0];
                ReleaseWave();
                _nonCombat = false;
                float scale = _heroStats.Difficulty;
                float damageBonus = FloorScaling.DamageBonus(FloorScaling.Tiered(_floor.ClimbDamage, _tierDamage) * scale,
                    _floor.ModifierDamagePercent);
                float floorHealth = FloorScaling.Tiered(_floor.ClimbHealth, _tierHealth);
                _openPhase.KeeperStopSpot(start, out float kx, out float ky);
                int count = definitions.Length;
                _waveMotion = new PackMotion(BodySpacing, PackLayout.HalfWidth * FormationSpacing, Map, kx, ky);
                Ground.PlacePack(_waveOrdinal, count, kx, ky, BodySpacing, _placements);
                for (int i = 0; i < count; i++)
                {
                    Enemy definition = definitions[i];
                    bool captain = i == 0;
                    float healthScale = floorHealth * scale * (captain ? OpenPhaseRule.KeeperHealthShare : 1f);
                    Foe foe = CreateFoe(definition,
                        FloorScaling.Health(definition.Health, healthScale, _floor.ModifierHealthPercent), damageBonus, false);
                    int gold = FloorScaling.Gold(definition.Gold, _floor.ModifierGoldPercent, _tier);
                    foe.Gold = captain ? OutworksRule.KeeperGold(gold) : gold;
                    foe.Experience = captain
                        ? OutworksRule.KeeperExperience(definition.Experience, _openPhase.Levers.KeeperExperienceShare)
                        : definition.Experience;
                    foe.Motion = _waveMotion;
                    foe.Slot = _waveMotion.Add(foe, _placements[i], definition.Speed * OpenPhaseRule.KeeperPatrolShare,
                        foe.Weapon.Range);
                    foe.Elite = true;
                    foe.EliteLeader = captain;
                    foe.Open = OpenRole.Keeper;
                    if (captain)
                        _elites.Add(foe);
                    _wave.Add(foe);
                }
                _eliteWave = true;
                _gateBossWave = false;
                _openKeeperPack = true;
                _openKeeperStrikes = 0;
                _openKeeperPatrols = true;
                _openChallengePack = false;
                _waveAlive = count;
                _waveOrdinal++;
                _fight.Begin();
                _waveStartedAt = _seconds;
                if (_trace != null)
                    Emit($"keeper_spawn stop={start + 1} clock={N(_openPhase.Seconds)} x={N(kx)} y={N(ky)} level={_run.Level}");
            }

            // EncounterController.MovePack in the phase: the Keeper's pack walks to KeeperGoal's point - its loop at the
            // patrol share of its pace, the hero once it has turned, back to its loop past the leash. Its Captain fallen, the
            // escort hunts on as a wave (false: the caller's goal, the hero).
            private bool OpenPackGoal(out float goalX, out float goalY)
            {
                goalX = goalY = 0f;
                if (!InOpenPhase || !_openKeeperPack || _wave.Count == 0)
                    return false;
                Foe captain = _wave[0];
                if (captain.Defeated)
                {
                    OpenKeeperPace(false);
                    return false;
                }
                if (!_openPhase.KeeperGoal(captain.X, captain.Y, HeroX, HeroY, _openKeeperStrikes, Step, out goalX, out goalY))
                    return false;
                OpenKeeperPace(_openPhase.Keeper == KeeperState.Patrolling);
                return true;
            }

            private void OpenKeeperPace(bool patrol)
            {
                if (patrol == _openKeeperPatrols || _waveMotion == null)
                    return;
                _openKeeperPatrols = patrol;
                for (int i = 0; i < _wave.Count; i++)
                    if (!_wave[i].Defeated && _wave[i].Open == OpenRole.Keeper)
                        _waveMotion.SetSpeed(_wave[i].Slot,
                            patrol ? _wave[i].Definition.Speed * OpenPhaseRule.KeeperPatrolShare : _wave[i].Definition.Speed);
            }

            // A hit of the hero's on the Keeper's pack - a weapon's, the ability's or a skill's; a burn's or a bleed's tick is
            // no strike - counts for KeeperGoal (a rise turns it, and holds the leash).
            private void OpenFoeStruck(Foe foe)
            {
                if (foe.Open == OpenRole.Keeper && InOpenPhase && foe.Health.IsAlive &&
                    (_source == DamageSource.Weapon || _source == DamageSource.Ability || _source == DamageSource.Skill))
                    _openKeeperStrikes++;
            }

            // ---- The Bell ------------------------------------------------------------------------------------------

            // The Bell (BellRang): a standing Keeper and a running challenge withdraw with their pack, and the swarm rises in
            // the wave's pack - SwarmDirector over OutworksRule's ladder, its spots the open spawns' with the stair's share.
            private void OpenBell(OpenPhaseEvent events)
            {
                _result.BellRung = true;
                _result.BellEntered = _heroHealth.IsAlive;
                _openBellAtRun = _seconds;
                if (_trace != null)
                    Emit($"bell clock={N(_openPhase.Seconds)} level={_run.Level} hp={N(_heroHealth.Current)} key={_openPhase.KeyHeld} keeper_withdrew={(events & OpenPhaseEvent.KeeperWithdrew) != 0} challenge_withdrew={(events & OpenPhaseEvent.ChallengeWithdrew) != 0}");
                ReleaseWave();
                _openKeeperPack = false;
                _openChallengePack = false;
                _eliteWave = false;
                _gateBossWave = false;
                _openBell = new SwarmDirector(OutworksRule.BellSizes());
                _waveMotion = new PackMotion(BodySpacing, PackLayout.HalfWidth * FormationSpacing, Map, GroundX, GroundY);
                _waveAlive = 0;
                _openBell.Open(_openBellSpawns);
                for (int i = 0; i < _openBellSpawns.Count; i++)
                    SpawnOpenBellFoe(_openBellSpawns[i]);
                _fight.Begin();
                _waveStartedAt = _seconds;
            }

            // docs/65 B6 (HordePayEnded): the horde and the swarm stop paying - every one still standing pays nothing when it
            // falls, as every one walking in from now (OpenPhase.HordeExperienceNow). The scene's AnswerOpenPhase alike.
            private void OpenHordePayEnded()
            {
                for (int i = 0; i < _hordeFoes.Count; i++)
                    if (!_hordeFoes[i].Defeated)
                        _hordeFoes[i].Experience = 0;
                for (int i = 0; i < _wave.Count; i++)
                    if (!_wave[i].Defeated && _wave[i].Open == OpenRole.Bell)
                        _wave[i].Experience = 0;
                if (_trace != null)
                    Emit($"horde_pay_ended clock={N(_openPhase.Seconds)} level={_run.Level}");
            }

            // One enemy of the Bell's swarm into one place: the horde's role the ladder names, as fodder as the horde's (its
            // shares, the floor's clock grown) hardened by the swarm's ramp, paying the phase's horde share and no gold; its
            // spot the open spawns' (the stair's share first by its ordinal), else the first candidate however crowded, else
            // round the hero by the map (a place the director counts must fill).
            private void SpawnOpenBellFoe(SwarmDirector.Spawn spawn)
            {
                int role = OutworksRule.BellRole(spawn.Wave, spawn.Index, _floor.HordeRoles.Length);
                Enemy definition = _floor.HordeRoles[role];
                int ordinal = _openBellOrdinal++;
                if (!OpenSpawnSpot(ordinal, true, out float x, out float y))
                {
                    if (_openPhase.Spawns.Count > 0)
                        _openPhase.Spawns.Spot(0, out x, out y);
                    else
                    {
                        Ground.PlacePack(ordinal, 1, GroundX, GroundY, BodySpacing, _placements);
                        x = _placements[0].X;
                        y = _placements[0].Y;
                    }
                }
                float scale = spawn.Difficulty * _heroStats.Difficulty;
                float healthNow = _horde != null ? HordeHealthNow : 1f;
                float damageNow = _horde != null ? HordeDamageNow : 1f;
                float damageBonus = FloorScaling.DamageBonus(
                    FloorScaling.Tiered(_floor.ClimbDamage, _tierDamage) * scale * HordeRule.DamageShare * damageNow,
                    _floor.ModifierDamagePercent);
                Foe foe = CreateFoe(definition,
                    FloorScaling.Health(definition.Health,
                        FloorScaling.Tiered(_floor.ClimbHealth, _tierHealth) * scale * _levers.HordeHealthShare * healthNow,
                        _floor.ModifierHealthPercent),
                    damageBonus, false);
                foe.Gold = 0;
                foe.Experience = _horde != null && !HordeClock.PaysExperience(HordeClockNow)
                    ? 0
                    : _openPhase.HordeExperienceNow(definition.Experience);
                foe.Open = OpenRole.Bell;
                foe.Motion = _waveMotion;
                foe.Slot = spawn.Slot;
                var placement = new EntryPlacement(EntrySides.SideOf(ordinal, 0), 0f, x, y);
                if (spawn.Slot < _waveMotion.Count)
                {
                    _wave[spawn.Slot].Released = true;
                    _waveMotion.Replace(spawn.Slot, foe, placement, definition.Speed, foe.Weapon.Range);
                    _wave[spawn.Slot] = foe;
                }
                else
                {
                    _waveMotion.Add(foe, placement, definition.Speed, foe.Weapon.Range);
                    _wave.Add(foe);
                }
                _waveAlive++;
                _result.BellSpawned++;
            }

            // ---- The objectives' rewards ---------------------------------------------------------------------------

            // A chest opened (ChestOpened): OpenPhaseRule.ChestRewardFor by the order it opened in and the run's chest
            // ordinal - a heal, gold (the floor's modifier and the tier) or a book on top.
            private void OpenChest(int chest)
            {
                _chestIndex++;
                ChestReward reward = OpenPhaseRule.ChestRewardFor(_openPhase.Chests.OrderOf(chest), _chestIndex, _run.Seed,
                    _openPhase.Levers.ChestHealFraction);
                _result.OpenChests++;
                if (_trace != null)
                    Emit($"chest_opened chest={chest + 1} order={_openPhase.Chests.OrderOf(chest)} reward={reward.Kind} book={reward.HoldsBook} hp={N(_heroHealth.Current)}");
                if (reward.Kind == ChestRewardKind.Heal)
                    _heroHealth.Heal(_heroHealth.Maximum * reward.HealFraction);
                else
                    _run.AddGold(FloorScaling.Gold(reward.Gold, _floor.ModifierGoldPercent, _tier));
                if (reward.HoldsBook)
                    _upgrades.TryGrantBook(_chestIndex, out _, out _);
            }

            // A crate or the secret broken: its cluster lies on the ground, each drop paying the cache's experience and gold.
            private void OpenCache(CacheField field, int cache, bool secret)
            {
                for (int d = 0; d < field.Drops; d++)
                {
                    field.Drop(cache, d, out float x, out float y);
                    _drops.Add(x, y, field.Experience, field.Gold);
                }
                _result.OpenXpCaches += field.Drops * field.Experience;
                if (secret)
                    _result.OpenSecret = true;
                else
                    _result.OpenCrates++;
                if (_trace != null)
                    Emit($"{(secret ? "secret_opened" : "crate_broken")} cache={cache + 1} clock={N(_openPhase.Seconds)}");
            }

            // The challenge started (ChallengeStarted): the floor's ChallengeHall-th combat room's ChallengeWave-th wave rises
            // round the ring - in view, the player's own start - at the hall's strength and pay.
            private void SpawnOpenChallenge()
            {
                int hall = -1;
                for (int i = 0, ordinal = 0; i < _floor.Kinds.Length && hall < 0; i++)
                    if (_floor.Kinds[i] == RoomKind.Combat && ordinal++ == OpenPhaseRule.ChallengeHall)
                        hall = i;
                if (hall < 0)
                    hall = Array.LastIndexOf(_floor.Kinds, RoomKind.Combat);
                Enemy[] wave = _floor.Rooms[hall][Math.Min(OpenPhaseRule.ChallengeWave, _floor.Rooms[hall].Length - 1)];
                ReleaseWave();
                _nonCombat = false;
                float scale = _heroStats.Difficulty;
                float damageBonus = FloorScaling.DamageBonus(FloorScaling.Tiered(_floor.ClimbDamage, _tierDamage) * scale,
                    _floor.ModifierDamagePercent);
                float floorHealth = FloorScaling.Tiered(_floor.ClimbHealth, _tierHealth);
                float cx = _openPhase.Challenge.X, cy = _openPhase.Challenge.Y;
                int count = wave.Length;
                _waveMotion = new PackMotion(BodySpacing, PackLayout.HalfWidth * FormationSpacing, Map, cx, cy);
                Ground.PlacePack(_waveOrdinal, count, cx, cy, BodySpacing, _placements);
                for (int i = 0; i < count; i++)
                {
                    Enemy definition = wave[i];
                    Foe foe = CreateFoe(definition,
                        FloorScaling.Health(definition.Health, floorHealth * scale * _levers.NodeHealthScale,
                            _floor.ModifierHealthPercent), damageBonus, false);
                    foe.Gold = FloorScaling.Gold(definition.Gold, _floor.ModifierGoldPercent, _tier);
                    foe.Experience = definition.Experience;
                    foe.Motion = _waveMotion;
                    foe.Slot = _waveMotion.Add(foe, _placements[i], definition.Speed, foe.Weapon.Range);
                    foe.Open = OpenRole.Challenge;
                    _wave.Add(foe);
                }
                _eliteWave = false;
                _gateBossWave = false;
                _openKeeperPack = false;
                _openChallengePack = true;
                _waveAlive = count;
                _waveOrdinal++;
                _fight.Begin();
                _waveStartedAt = _seconds;
                if (_trace != null)
                    Emit($"challenge_start hall={hall + 1} enemies={count} clock={N(_openPhase.Seconds)} hp={N(_heroHealth.Current)}");
            }

            // FoeDied for the phase's wave pack: the Keeper's Captain hands over the key, a Bell enemy's place fills again
            // after its breath, the challenge's last enemy pays its reward; every kill drops as a wave's. False, and nothing
            // done, for any other enemy.
            private bool OpenFoeDied(Foe foe)
            {
                if (foe.Open == OpenRole.None)
                    return false;
                bool inPhase = InOpenPhase;
                if (inPhase)
                    _result.OpenKills++;
                if (foe.Open == OpenRole.Keeper && foe.EliteLeader && inPhase && _openPhase.KeeperStands)
                {
                    _openPhase.KeeperFell();
                    _result.KeeperKilled = true;
                    _result.KeeperKilledAt = _openPhase.Seconds;
                    if (_trace != null)
                        Emit($"keeper_killed clock={N(_openPhase.Seconds)} level={_run.Level} hp={N(_heroHealth.Current)}");
                }
                _waveAlive--;
                _result.WaveKills++;
                if (foe.Open == OpenRole.Bell && _openBell != null)
                    _openBell.Fell(foe.Slot);
                if (_waveAlive == 0 && foe.Open != OpenRole.Bell)
                    _fight.Clear();
                if (_rewards.TryDropKill(foe, foe.Experience, foe.Gold, foe.X, foe.Y, _drops) && inPhase)
                {
                    if (foe.Open == OpenRole.Keeper)
                        _result.OpenXpKeeper += foe.Experience;
                    else if (foe.Open == OpenRole.Bell)
                        _result.OpenXpBell += foe.Experience;
                    else
                        _result.OpenXpChallenge += foe.Experience;
                }
                if (foe.Open == OpenRole.Challenge && _waveAlive == 0 && inPhase && _openChallengePack)
                {
                    _openChallengePack = false;
                    if (_openPhase.ChallengeCleared(out ChallengeReward reward))
                    {
                        if (reward == ChallengeReward.Card)
                            _run.GrantBonusUpgrade();
                        if (_trace != null)
                            Emit($"challenge_cleared reward={reward} clock={N(_openPhase.Seconds)} hp={N(_heroHealth.Current)}");
                    }
                }
                return true;
            }

            // A death in the phase: before the Bell, or after it.
            private bool RecordOpenDeath()
            {
                if (!InOpenPhase)
                    return false;
                _result.DeathPhase = _openPhase.BellRung ? OpenBellPhaseName : OpenPhaseName;
                return true;
            }

            // ---- The swap ------------------------------------------------------------------------------------------

            // The stair held (SwapToBoss): the phase's account onto the row, then docs/65 2.4's transition - any flight
            // landed, the swarm, the wave and the horde's bodies gone (its director and clock kept), the drops swept to the
            // hero, the court the map again with the hero at the arrival - and floor 1's rooms after the swap, the Forge, the
            // first elite room and the boss's, each at its place on today's floor (its district, its chest, the horde's state).
            private void OpenSwap()
            {
                BossSwap swap = _openPhase.Swap;
                _result.OpenSeconds = FloorTime;
                _result.KeyUsed = swap.ByKey;
                _result.BellEscapeSeconds = swap.BellEscapeSeconds;
                _result.LevelAtStair = _run.Level;
                _result.HealthAtStair = _heroHealth.Current / Math.Max(1f, _heroHealth.Maximum);
                _result.OpenChallenge = (int)swap.Challenge;
                _result.KeeperLeashes = _openPhase.KeeperLeashes;
                if (_shortcutLandedAt >= 0f)
                    _result.ShortcutUnstruck++;
                _shortcutLandedAt = -1f;
                if (_trace != null)
                    Emit($"stair_held clock={N(swap.Seconds)} key={swap.ByKey} bell={swap.BellRung} escape={N(swap.BellEscapeSeconds)} anvils={swap.AnvilsCaptured} chests={swap.ChestsOpened} crates={swap.CratesBroken} secret={swap.SecretOpened} challenge={swap.Challenge} keeper={swap.Keeper} level={_run.Level} hp={N(_heroHealth.Current)}");

                if (JumpAirborne)
                    _jump.Land(_heroMotion);
                if (Airborne)
                    _leap.Land(_heroMotion);
                _jumpPressed = false;
                _openBell = null;
                _openKeeperPack = false;
                _openChallengePack = false;
                ReleaseWave();
                _eliteWave = false;
                _gateBossWave = false;
                for (int i = 0; i < _hordeFoes.Count; i++)
                    _hordeFoes[i].Released = true;
                _hordeFoes.Clear();
                _hordeAlive = 0;
                _result.DropsSwept += _drops.CollectAll();
                // The stair's top-up for leaving by the key (docs/65 B6), after the sweep: CombatSetup.OnOpenMapSwapped's.
                _result.OpenXpTopUp = swap.TopUpExperience;
                _run.AddExperience(swap.TopUpExperience);
                _result.OpenExperience = _run.Experience - _openExperienceFrom;
                _result.OpenGold = _run.Gold - _openGoldFrom;

                _map = ArenaGeometry.Foundry;
                _heroMotion.Place(swap.ArriveX, swap.ArriveY, Map);
                _steerX = 0f;
                _steerY = 0f;
                if (_horde != null)
                    _hordeMotion = new PackMotion(BodySpacing, PackLayout.HalfWidth * FormationSpacing, Map, HeroX, HeroY);
                _openSwapped = true;

                // The rooms after the stair (OpenMapRun.RoomsAfterSwap, the scene's OpenMapRooms): the Forge, the first elite
                // room, the boss's - picked from the floor as today's foundry plays it (the shaped floor, its extra elite
                // before the gate), each keeping its place there for its district, its chest and the horde's state.
                var picked = new int[OpenPhaseRule.RoomsAfterCount];
                int count = OpenMapRun.RoomsAfterSwap(_floor.Kinds, picked);
                var rooms = new Enemy[count][][];
                var kinds = new RoomKind[count];
                _openShipped = new int[count];
                _openShippedKinds = _floor.Kinds;
                for (int i = 0; i < count; i++)
                {
                    rooms[i] = _floor.Rooms[picked[i]];
                    kinds[i] = _floor.Kinds[picked[i]];
                    _openShipped[i] = picked[i];
                }
                _floor = _floor.Reshaped(rooms, kinds);
                _result.Kinds = _floor.Kinds;
                _result.RoomSeconds = Filled(kinds.Length, -1f);
                _result.WalkSeconds = Filled(kinds.Length, -1f);
                _result.WaveSeconds = Filled(kinds.Length, -1f);
                _result.SiteX = Filled(kinds.Length, float.NaN);
                _result.SiteY = Filled(kinds.Length, float.NaN);
                _result.ReachedX = Filled(kinds.Length, float.NaN);
                _result.ReachedY = Filled(kinds.Length, float.NaN);
                EnterFloor();
                _roomIndex = -1;
                _waveIndex = -1;
                if (_trace != null)
                    Emit($"swap x={N(HeroX)} y={N(HeroY)} rooms={string.Join("+", kinds)} level={_run.Level} hp={N(_heroHealth.Current)}");
                AdvanceFloor();
            }

            // ChestSpawner's room index for a room's chest (EncounterController.ChestRoomIndex): on the open floor after the
            // swap, the room's place on today's floor 1 - the Captain's post's (a heal) and the Warden's (a heal) - so its
            // chest stands and pays as today's (docs/65 6.1 and 7.6: the fights every shipped confirmation read).
            private int ChestRoomOf(int roomIndex) => OpenRoomsPlayed ? _openShipped[roomIndex] : roomIndex;

            // Whether floor 1's rooms are the open floor's after the stair (OpenSwap): their districts, chests and the horde's
            // halls cleared are read at their places on today's floor (_openShipped), the scene's PlaysOpenMapRooms.
            private bool OpenRoomsPlayed => _openSwapped && _floor.FloorNumber == 1;

            // EncounterController.TryRoomSite after the open map's stair: the room's district on today's floor 1
            // (OpenMapRun.SiteAfterSwap - the Captain's post's, the third after the first hall's).
            private bool OpenRoomSite(int roomIndex, out float x, out float y)
            {
                // On the floor's sites after the swap, the court's (docs/66 M0).
                if (!OpenMapRun.SiteAfterSwap(_openShippedKinds, _openShipped[roomIndex], _hallsOnEarlierFloors, Sites, out x, out y))
                    return false;
                _siteRadius = Sites.RoomSiteRadius;
                return true;
            }

            // EncounterController.HallsCleared after the open map's stair: the halls the room stands behind on today's floor
            // 1 (OpenMapRun.HallsBefore - the Captain's post three, so the horde's Pressure, as shipped).
            private int OpenHallsCleared(int roomIndex) => OpenMapRun.HallsBefore(_openShippedKinds, _openShipped[roomIndex]);

            // ---- The pilot -----------------------------------------------------------------------------------------

            // DevelopmentAutopilot in the phase, first of all: leaving - the stair before the kite, as P0a's - by the pad or
            // the lip's jump where either saves walk.
            private bool OpenLeaveGoal(float x, float y, out float gx, out float gy, out float stop)
            {
                gx = x;
                gy = y;
                stop = OpenMapPilot.StairStop;
                if (!InOpenPhase || JumpAirborne || Airborne)
                    return false;
                _openPilot.Notice(x, y);
                if (!_openPilot.Leaving(x, y, _heroMotion.Speed))
                    return false;
                gx = _openPhase.StairX;
                gy = _openPhase.StairY;
                OpenWay(x, y, _openPilot.StairSite, ref gx, ref gy, ref stop);
                _doing = PilotDoing.Walk;
                return true;
            }

            // ...and after the kite: the cohort's objective (OpenMapPilot.Choose) by its way (the pad, the lip's jump, a
            // crate beside it), the drops beside the way as between halls; with nothing to go for, the drops in sight, else
            // hold ground and fight where it stands. Mid-air nothing: the stick is let go (OpenPilotJump).
            private bool OpenObjectiveGoal(float x, float y, out float gx, out float gy, out float stop)
            {
                gx = x;
                gy = y;
                stop = PilotArrived;
                if (!InOpenPhase)
                    return false;
                if (JumpAirborne || Airborne)
                {
                    _doing = PilotDoing.Walk;
                    return true;
                }
                _openPilot.Notice(x, y);
                bool keeperStands = _openKeeperPack && _wave.Count > 0 && !_wave[0].Defeated && _openPhase.KeeperStands;
                float keeperX = keeperStands ? _wave[0].X : 0f;
                float keeperY = keeperStands ? _wave[0].Y : 0f;
                OpenMapPilot.Objective objective = _openPilot.Choose(x, y, _heroMotion.Speed, keeperStands, keeperX, keeperY,
                    out float wx, out float wy, out stop, out int site);
                if (objective == OpenMapPilot.Objective.None || objective == OpenMapPilot.Objective.Camp)
                {
                    _shortcutLip = null;
                    if (DropDetourRule.Nearest(_drops, x, y, PilotDropDetour, out gx, out gy))
                    {
                        stop = DropRule.PickupRadius * .5f;
                        _doing = PilotDoing.Drop;
                        return true;
                    }
                    gx = x;
                    gy = y;
                    stop = PilotArrived;
                    _doing = _waveAlive + _hordeAlive > 0 ? PilotDoing.Fight : PilotDoing.Still;
                    return true;
                }
                gx = wx;
                gy = wy;
                OpenMapPilot.Way way = objective == OpenMapPilot.Objective.Ledge
                    ? OpenMapPilot.Way.Walk
                    : OpenWay(x, y, site, ref gx, ref gy, ref stop);
                // Drops beside the way to an objective, not while charging in a ring, at a post, nor on the pad's or the
                // lip's way.
                bool inRing = objective == OpenMapPilot.Objective.Anvil &&
                              OutworksRule.Within(x, y, wx, wy, _openPhase.Levers.AnvilRadius);
                bool holds = objective == OpenMapPilot.Objective.Ledge || objective == OpenMapPilot.Objective.StairWait ||
                             objective == OpenMapPilot.Objective.Challenge || objective == OpenMapPilot.Objective.Keeper;
                if (way == OpenMapPilot.Way.Walk && !inRing && !holds &&
                    _detour.Choose(_drops, x, y, gx, gy, Step, out float dx, out float dy))
                {
                    gx = dx;
                    gy = dy;
                    stop = DropRule.PickupRadius * .5f;
                    _doing = PilotDoing.Drop;
                    return true;
                }
                _doing = objective == OpenMapPilot.Objective.Keeper || objective == OpenMapPilot.Objective.Challenge
                    ? PilotDoing.Fight
                    : PilotDoing.Walk;
                return true;
            }

            // The way to a site (OpenMapPilot.Route): the cohort's dice say once an objective whether it takes the lip's
            // shortcut there (its ShortcutShare).
            private OpenMapPilot.Way OpenWay(float x, float y, int site, ref float gx, ref float gy, ref float stop)
            {
                if (site != _shortcutFor)
                {
                    _shortcutFor = site;
                    _shortcutTaken = site >= 0 && Takes(_openPilot.Habit.ShortcutShare);
                }
                OpenMapPilot.Way way = _openPilot.Route(x, y, site, _shortcutTaken, ref gx, ref gy, ref stop,
                    out OpenMapPilot.LipJump lip);
                _shortcutLip = way == OpenMapPilot.Way.Shortcut ? lip : null;
                return way;
            }

            // The pilot's jump, after its goal: mid-air the stick let go; on the ground with a charge, the press at the lip's
            // take-off on a shortcut's way, the ledge camper's hop, or an escape once the crowd stands on three sides (its
            // cohort's share, once a surround). A press launches at the next walk step (OpenJumpLaunch).
            private void OpenPilotJump(float x, float y)
            {
                if (!InOpenPhase || _jump == null)
                    return;
                if (JumpAirborne)
                {
                    _steerX = 0f;
                    _steerY = 0f;
                    return;
                }
                if (Airborne || _jump.ChargesLeft <= 0 || _jumpPressed)
                    return;
                if (_shortcutLip != null && OpenMapPilot.AtTakeOff(_shortcutLip, x, y))
                {
                    Press(_shortcutLip.HeadingX, _shortcutLip.HeadingY, OpenJump.Shortcut);
                    return;
                }
                if (_openPilot.Kind == OpenMapPilot.Exploit.LedgeCamper && _openPilot.Hop(x, y, NearestFollowerCost()))
                {
                    OpenMapPilot.LipJump post = _openPilot.Post(x, y);
                    Press(post.HeadingX, post.HeadingY, OpenJump.Hop);
                    return;
                }
                if (!(_openPilot.Habit.EscapeShare > 0f) || !Surround(x, y, out float pushX, out float pushY))
                {
                    _surrounded = false;
                    return;
                }
                if (!_surrounded)
                {
                    _surrounded = true;
                    _escapeTaken = Takes(_openPilot.Habit.EscapeShare);
                }
                if (!_escapeTaken || !OpenMapPilot.EscapeHeading(Ground, x, y, pushX, pushY, out float hx, out float hy))
                    return;
                _escapeTaken = false;
                Press(hx, hy, OpenJump.Escape);
            }

            // A press along the heading. A human's mistimed press (the cohort's MistimeShare, the realistic pilot's dice)
            // flies 40 degrees off it, and a mistimed shortcut is not tried again for that objective: the pilot walks round.
            private void Press(float headingX, float headingY, OpenJump why)
            {
                if (_realism != null && _openPilot.Habit.MistimeShare > 0f && Unit(_openDice) < _openPilot.Habit.MistimeShare)
                {
                    const float cos = .76604444f, sin = .64278761f;
                    float hx = headingX * cos - headingY * sin, hy = headingX * sin + headingY * cos;
                    headingX = hx;
                    headingY = hy;
                    _result.JumpsMistimed++;
                    if (why == OpenJump.Shortcut)
                    {
                        _shortcutTaken = false;
                        _shortcutLip = null;
                    }
                }
                _jumpPressed = true;
                _jumpHeadingX = headingX;
                _jumpHeadingY = headingY;
                _jumpWhy = why;
            }

            // The kite's threats round the hero (Threat's reading: in each enemy's reach for the cohort, noticed): whether
            // they stand on SurroundQuadrants of the four quadrants, and their push away from them.
            private bool Surround(float x, float y, out float pushX, out float pushY)
            {
                pushX = pushY = 0f;
                AutopilotCohort cohort = _levers.Cohort;
                int quadrants = 0;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe enemy = TargetAt(i);
                    if (!IsValid(enemy) || Harmless(enemy))
                        continue;
                    float d = ArenaFloor.FloorDistanceSquared(x, y, enemy.X, enemy.Y);
                    float reach = cohort.ThreatReach(PilotKiteReach, enemy.Definition.Reach, false);
                    if (d >= reach * reach || d < 1e-6f)
                        continue;
                    if (_realism != null && !Perceived(float.IsNaN(enemy.NoticedAt) ? _seconds : enemy.NoticedAt,
                            _realism.FoeReaction))
                        continue;
                    quadrants |= 1 << OpenMapPilot.Quadrant(enemy.X - x, enemy.Y - y);
                    pushX += (x - enemy.X) / d;
                    pushY += (y - enemy.Y) / d;
                }
                return OpenMapPilot.Surrounded(quadrants);
            }
        }
    }
}
