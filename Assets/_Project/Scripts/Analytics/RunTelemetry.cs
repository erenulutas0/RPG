using System;
using System.Collections.Generic;
using System.Text;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Analytics
{
    // Records one run as schema 2 events (TelemetryJson.SchemaVersion) from the gameplay events that already exist, so
    // telemetry never needs a hook inside combat. It only reads game state: every handler builds fields from values the
    // services already expose and hands them to the session, and nothing here can raise a gameplay event. The composition
    // root creates it before its own reactions subscribe, so a checkpoint choice, kill or floor clear is logged before the
    // run ends or descends in response. Kills and progress arrive through the Record/Observe calls; the scene forwards them
    // from Unity components. Every call is cheap and allocation-free unless an event is written, because progress arrives on
    // every hit.
    public sealed partial class RunTelemetry : IDisposable
    {
        // How many seconds of the run's active time lie between two horde_sample lines.
        public const double HordeSampleSeconds = 5.0;
        // docs/57's skill slots: 1 the hero's own ability, 2 and 3 the skills the Forge forges.
        public const int SkillSlots = 3;
        // ability_refused's reasons (docs/57 5.3): the skill cooling down, the fight held (the boss's reveal), the slot
        // locked, (since 2026-12-04, schema 2 still) the hero planted - Myrr's roots refuse the Shield Rush - and (since
        // 2026-12-05, docs/62 section 13's jump probe only) the hero in the air: the Rush cannot start mid-jump.
        public const string RefusedCooling = "cooling";
        public const string RefusedHeld = "held";
        public const string RefusedLocked = "locked";
        public const string RefusedPlanted = "planted";
        public const string RefusedAirborne = "airborne";

        // docs/62 section 13's jump probe (development/outworks.txt): jump's "direction" (moving: along the walk's remembered
        // heading; standing: a hop where the hero stood), its "from" (the double tap or development/jump-button.txt's
        // button), its "landed" (ok: where it aimed; edge_stop: its aim was off the ground, so it stopped at the near edge
        // and kept its charge), and jump_refused's "reason" (no charge waiting, already in the air, outside the Outworks
        // phase, a Shield Rush travelling).
        public const string JumpMoving = "moving";
        public const string JumpStanding = "standing";
        public const string JumpFromDoubleTap = "double_tap";
        public const string JumpFromButton = "button";
        public const string JumpLandedOk = "ok";
        public const string JumpLandedEdgeStop = "edge_stop";
        public const string JumpRefusedCooldown = "cooldown";
        public const string JumpRefusedAirborne = "airborne";
        public const string JumpRefusedNotOutworks = "not_outworks";
        public const string JumpRefusedRush = "rush";

        private const string ResultCleared = "cleared";

        private enum TimeKind
        {
            Active,
            Choice,
            Pause
        }

        // Seconds split the way the report reads them: fighting and walking, choosing, and the player's own pause.
        private sealed class TimeSplit
        {
            public double Active;
            public double Choice;
            public double Pause;

            public void Add(TimeKind kind, double seconds)
            {
                switch (kind)
                {
                    case TimeKind.Pause:
                        Pause += seconds;
                        break;
                    case TimeKind.Choice:
                        Choice += seconds;
                        break;
                    default:
                        Active += seconds;
                        break;
                }
            }

            public void Reset()
            {
                Active = 0;
                Choice = 0;
                Pause = 0;
            }
        }

        private readonly TelemetrySession _session;
        private readonly RunState _run;
        private readonly RunPause _pause;
        private readonly RunChoices _choices;
        private readonly UpgradeService _upgrades;
        private readonly ForgeService _forge;
        private readonly CheckpointService _checkpoint;
        private readonly RelicShop _relics;
        // docs/54: the run's loot and the Anvil; null for a run or test without them.
        private readonly Economy.RunLoot _loot;
        private readonly Economy.RunBank _bank;
        private readonly Anvil _anvil;
        private readonly StringBuilder _lineList = new StringBuilder();
        private readonly string _heroId;
        private readonly string _weaponId;
        private readonly string _relicId;
        private readonly string _abilityId;
        // The ability id of each skill slot the run carries (slot 1's is _abilityId), null for a slot it does not carry; and
        // the uses of each, for run_end.
        private readonly string[] _skillIds = new string[SkillSlots];
        private readonly int[] _skillUses = new int[SkillSlots];
        private readonly int _forgeGold;
        private readonly int _deepestFloorCleared;
        private readonly int _seed;
        private readonly int _startFloor;
        // docs/65 B4a's open map, its layout key; null on the court, whose run_start keeps its keys exactly.
        private readonly string _openMap;
        // docs/66 M1's new floor, its key; null on the court, whose run_start keeps its keys exactly.
        private readonly string _newFloor;
        private readonly string _trialId;
        // docs/71 M3's placed new floors (development/floors-4-5.txt): the id of the floor in play, for run_end's floor_id;
        // null on every other run, whose run_start and run_end keep their keys exactly.
        private readonly Func<string> _floorId;
        // What the run wears (docs/54 section 12): the power index and the four levels, or -1 / null for an ungeared run,
        // whose run_start keeps its keys exactly.
        private readonly int _gearPower = -1;
        private readonly string _gearLevels;
        // The difficulty tier (docs/54 section 21): a Forged run's run_start keeps its keys exactly.
        private readonly DifficultyTier _tier;
        private readonly Func<string> _killerId;
        private readonly Func<float> _heroHealth;
        private readonly Func<float> _heroMaximumHealth;
        private readonly Func<int> _pulses;
        private readonly StringBuilder _choiceIds = new StringBuilder();
        private readonly StringBuilder _choiceRarities = new StringBuilder();
        private readonly StringBuilder _choiceCategories = new StringBuilder();
        // run_end's loadout lists in category mode, built one after the other.
        private readonly StringBuilder _loadoutList = new StringBuilder();

        private readonly TimeSplit _runTime = new TimeSplit();
        // Resets at each floor_complete, so a floor's time includes the checkpoint and descent that led into it.
        private readonly TimeSplit _floorTime = new TimeSplit();
        // Resets at each room_start; time between a closed room and the next one counts for the floor and run only.
        private readonly TimeSplit _roomTime = new TimeSplit();

        private bool _subscribed;
        private bool _disposed;
        private bool _begun;
        // Set once run_end or run_interrupted is written; nothing of this run is recorded afterwards.
        private bool _closed;
        private string _runId;

        private double _backgroundSeconds;
        private int _kills;
        private int _floorsCompleted;
        private int _roomsCompleted;
        private int _lastFloorCompleted;
        private int _floorRoomsCompleted;
        private bool _firstKillReported;
        private UpgradeOffer _reportedOffer;

        // The last room that started, kept after it closes so a late progress notification for it cannot reopen it.
        private bool _roomOpen;
        private int _roomFloor;
        private int _roomIndex;
        private RoomKind _roomKind;
        private int _roomKills;
        private int _roomGoldKills;
        private int _roomGoldChests;
        private string _bossId;
        // docs/76 section 3.1 (the achievements' harm): the boss room's boss is the gate's own (ObserveGateBoss: the scene
        // said so), and what its own blows - its strikes and its slams - took off the hero's health through the fight, and
        // how many of its slams landed on the hero (turned away by a guard or not). boss_end writes them only for a gate
        // boss, so a hall arena's boss, whose blows nothing reads, says nothing rather than "unharmed".
        private bool _gateBoss;
        private double _bossHarm;
        private int _bossSlamHits;

        // The ordinary wave that spawned last and has not fallen yet, and the run's active seconds when it spawned.
        private bool _waveOpen;
        private double _waveActiveAtStart;

        // The foundry's gate holding the open room for the floor's clock (EncounterController.IsHoldingForGate), and the
        // room's active seconds spent so: its room_complete's gate_hold_sec, a part of its active_sec.
        private bool _holdingForGate;
        private double _roomGateHold;

        // The foundry floor's continuous horde: whether a horde is being sampled, the run's active seconds at which its next
        // horde_sample is due, its spawns and deaths since the last sample, and the run's horde deaths for run_end.
        private bool _hordeSampling;
        private double _hordeSampleDue;
        private int _hordeSpawnedWindow;
        private int _hordeKillsWindow;
        private int _hordeKills;
        // Burn (docs/45): enemies a burn tick felled and stacks a fall passed on, written on run_end once any burned.
        private int _burnKills;
        private int _burnSpreads;
        private bool _burnSeen;
        // docs/46's Riftblade (Quicksilver Stride, Phase Dash): wounds opened, enemies a bleed tick felled, hits the dash's
        // guard turned away (and of them the gate boss's blows), and the seconds held at the gate boss's feet with the dash
        // ready through its telegraph - written last on run_end for a run whose hero has the passive (_momentumCrits set).
        private readonly Func<int> _momentumCrits;
        // docs/69's new heroes: run_end's keys for the kit's hero, written last (RunTelemetryContext.HeroKitKeys); null for
        // every other hero.
        private readonly Action<TelemetryFields> _heroKitKeys;
        private int _bleedsOpened;
        private int _bleedKills;
        private int _dashTurned;
        private int _dashSlamsTurned;
        private double _dashHold;

        // Gold attribution. The scene reports a kill before the reward service pays it and a chest after it paid, both
        // within one call chain: gold that a reported kill announced is kill gold, the rest waits for the chest report.
        private int _goldSeen;
        private int _killGoldExpected;
        private int _chestGoldPending;

        private bool _inBackground;
        // When the app left, on each of the clock's sources: a trip is timed by the boot clock where the platform has one,
        // else by the wall clock (BackgroundTrip), since the monotonic one stops while the phone sleeps.
        private double _backgroundSince;
        private DateTime _backgroundSinceUtc;
        private double _backgroundSinceBoot;
        private bool _ignoreNextTick;

        // The run's place among every run the install began (run_start's lifetime_run), when the session holds the
        // install's counters; null without them, or while they are not this build's to keep.
        private long? _lifetimeRun;

        private bool IsRecording => _begun && !_closed && !_disposed;

        // This recorder's run id, null before Begin. Kept after run_end, which clears the session's own (TelemetrySession.
        // RunId) before the result screen opens: the screen's offer is written under it (docs/58 7.3 and 7.4).
        public string RunId => _runId;

        // Validates the wiring once, at scene start, so a missing reference fails there and never inside a handler.
        public RunTelemetry(RunTelemetryContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));

            _session = Require(context.Session, nameof(context.Session));
            _run = Require(context.Run, nameof(context.Run));
            _pause = Require(context.Pause, nameof(context.Pause));
            _choices = Require(context.Choices, nameof(context.Choices));
            _upgrades = Require(context.Upgrades, nameof(context.Upgrades));
            _forge = Require(context.Forge, nameof(context.Forge));
            _checkpoint = Require(context.Checkpoint, nameof(context.Checkpoint));
            _killerId = Require(context.KillerId, nameof(context.KillerId));
            _heroHealth = Require(context.HeroHealth, nameof(context.HeroHealth));
            _heroMaximumHealth = Require(context.HeroMaximumHealth, nameof(context.HeroMaximumHealth));
            _pulses = context.Pulses;
            _momentumCrits = context.MomentumCrits;
            _heroKitKeys = context.HeroKitKeys;
            _relics = context.Relics;
            _loot = context.Loot;
            _bank = context.Bank;
            _anvil = context.Anvil;
            _heroId = RequireId(context.HeroId, nameof(context.HeroId));
            _weaponId = RequireId(context.WeaponId, nameof(context.WeaponId));
            _abilityId = RequireId(context.AbilityId, nameof(context.AbilityId));
            if (context.RelicId != null && context.RelicId.Length == 0)
                throw new ArgumentException("RunTelemetryContext.RelicId is either null or not empty.", nameof(context));
            _relicId = context.RelicId;
            if (context.SkillTwoId != null && context.SkillTwoId.Length == 0)
                throw new ArgumentException("RunTelemetryContext.SkillTwoId is either null or not empty.", nameof(context));
            if (context.SkillThreeId != null && context.SkillThreeId.Length == 0)
                throw new ArgumentException("RunTelemetryContext.SkillThreeId is either null or not empty.", nameof(context));
            _skillIds[0] = _abilityId;
            _skillIds[1] = context.SkillTwoId;
            _skillIds[2] = context.SkillThreeId;
            if (context.ForgeGold < 0)
                throw new ArgumentOutOfRangeException(nameof(context), "RunTelemetryContext.ForgeGold cannot be negative.");
            if (context.DeepestFloorCleared < 0)
                throw new ArgumentOutOfRangeException(nameof(context), "RunTelemetryContext.DeepestFloorCleared cannot be negative.");
            _forgeGold = context.ForgeGold;
            _deepestFloorCleared = context.DeepestFloorCleared;
            _seed = context.Seed;
            _startFloor = context.StartFloor > 1 ? context.StartFloor : 1;
            if (context.OpenMap != null && context.OpenMap.Length == 0)
                throw new ArgumentException("RunTelemetryContext.OpenMap is either null or not empty.", nameof(context));
            _openMap = context.OpenMap;
            if (context.NewFloor != null && context.NewFloor.Length == 0)
                throw new ArgumentException("RunTelemetryContext.NewFloor is either null or not empty.", nameof(context));
            _newFloor = context.NewFloor;
            if (context.TrialId != null && context.TrialId.Length == 0)
                throw new ArgumentException("RunTelemetryContext.TrialId is either null or not empty.", nameof(context));
            _trialId = context.TrialId;
            _floorId = context.FloorId;
            if (context.Gear != null && !context.Gear.IsEmpty)
            {
                _gearPower = context.Gear.Power;
                _gearLevels = GearLevels(context.Gear);
            }
            if (!DifficultyTiers.IsDefined((int)context.Tier))
                throw new ArgumentOutOfRangeException(nameof(context), "RunTelemetryContext.Tier is not a difficulty tier.");
            _tier = context.Tier;
            // Emitting before session_start throws in the session; refusing here keeps that out of every handler.
            if (!_session.HasStarted)
                throw new ArgumentException("Start the telemetry session before recording a run.", nameof(context));

            Subscribe();
        }

        // run_start's gear_levels: the carried weapon's basma (0 when the Anvil never touched it), then the equipped armour's,
        // amulet's and ring's (-1 for an empty slot), comma separated in that order - "9,7,-1,9".
        public static string GearLevels(GearLoadout gear)
        {
            var levels = new[] { 0, -1, -1, -1 };
            for (int i = 0; i < gear.Pieces.Count; i++)
                levels[(int)gear.Pieces[i].Slot] = gear.Pieces[i].Level;
            return string.Join(",", Array.ConvertAll(levels, l => l.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        // Starts the run's log. Call before the first wave spawns so run_start precedes every event of the run.
        public void Begin()
        {
            if (_disposed || _begun)
                return;

            _begun = true;
            _runId = _session.BeginRun();
            LifetimeTelemetry lifetime = _session.Lifetime;
            if (lifetime != null)
            {
                lifetime.CountRun();
                _lifetimeRun = lifetime.RunOrdinal;
            }
            _goldSeen = _run.Gold;
            var start = new TelemetryFields()
                .Add("run_ordinal", _session.RunOrdinal)
                .Add("hero_id", _heroId)
                .Add("weapon_id", _weaponId)
                .Add("relic_id", _relicId)
                .Add("ability_id", _abilityId)
                .Add("forge_gold", _forgeGold)
                .Add("deepest_floor", _deepestFloorCleared)
                .Add("seed", _seed);
            // A run begun on a deeper map (MapChoiceView) says so, so a reader of the floors (the V0.1 gate's device rows,
            // DevicePull) can set it apart; a floor-1 run's line stays as it was.
            if (_startFloor > 1)
                start.Add("start_floor", _startFloor);
            // A run on docs/65's open map (development/open-map.txt) names its layout, so a device pull can set it apart from
            // the court's runs; a run on the court keeps its line as it was.
            if (_openMap != null)
                start.Add("open_map", _openMap);
            // A run whose floor 1 plays docs/66's new floor (development/new-floor.txt) names it the same way.
            if (_newFloor != null)
                start.Add("new_floor", _newFloor);
            // A trial of the day (docs/89) lends its hero and bends the run: it is set apart from the player's own runs.
            if (_trialId != null)
                start.Add("trial", _trialId);
            // A run that climbs docs/71 M3's six stages (the new floors placed as floors 4 and 5) says so, so a device pull can
            // set it apart from the shipped climb's runs; every other run keeps its line as it was.
            if (_floorId != null)
                start.Add("floors_placed", true);
            // A run that wears gear says so (docs/54 section 12), so a reader of the floors (DevicePull, the gate's device
            // rows) can set it apart from the ungeared runs the simulation measures; an ungeared run's line stays as it was.
            // gear_power is the index in hundredths of a percent (4190 is +41.9 %); gear_levels the weapon's, the armour's,
            // the amulet's and the ring's basma, -1 for an empty slot.
            if (_gearLevels != null)
                start.Add("gear_power", _gearPower).Add("gear_levels", _gearLevels);
            // A run on a difficulty tier above Forged says which (docs/54 section 21: "tempered", "inferno", "abyssal"), so a
            // reader of the floors (DevicePull) can set it apart from the Forged runs the simulation's rows are read against;
            // a Forged run's line stays as it was.
            if (_tier != DifficultyTier.Forged)
                start.Add("tier", DifficultyTiers.Id(_tier));
            // The skills the run carries beyond its first (docs/57 5.3; skill 1 is ability_id, as it always was): skill 2's
            // and skill 3's ability ids, each only where the run carries it, so a run of skill 1 alone keeps its line as it
            // was. A slot opened (deepest_floor at its floor) and not written here is shown locked on the HUD.
            if (_skillIds[1] != null)
                start.Add("skill_2_id", _skillIds[1]);
            if (_skillIds[2] != null)
                start.Add("skill_3_id", _skillIds[2]);
            // docs/59 3.3, last: the run's place among every run the install began (run_ordinal restarts with each launch),
            // so lifetime_run 2 is the install's second run; null while the install's counters are not this build's to
            // keep. A session without the counters (a test's) keeps its keys exactly.
            if (lifetime != null)
                LifetimeTelemetry.AddCount(start, LifetimeTelemetry.LifetimeRunKey, _lifetimeRun);
            _session.Emit("run_start", start);

            // A run that already ended missed its Ended event; close it now so the log never shows it as still running.
            if (_run.HasEnded)
            {
                ReportRunEnd();
                return;
            }
            ReportUpgradeOfferIfNew();
        }

        // docs/75 section 12 (development/resume.txt): a climb resumed from its checkpoint starts its log here instead of at
        // Begin. It goes on under the run id the checkpoint kept (the killed launch's, whose last line of the run is its
        // run_interrupted) and writes run_resume in place of run_start: the floor it goes on at, the floor the climb began
        // on, the hero, the seed, the tier (every tier, Forged too: the line is new) and the level the gate left. run_start,
        // its run_ordinal and the install's lifetime_run stay the launch's that began the run, so a resume counts no second
        // run. Every later line is written as after run_start, through to run_end; the counters (kills, rooms and floors
        // completed, the times) are the resumed part's unless the overload below carries the gate's, and the floors above it
        // are never reported again, nor is first_kill (a gate is behind the run, so its first kill is too). Call before the
        // first wave spawns, after the run's state is restored. Once, and never after Begin.
        public void Resume(string runId, int floorNumber) => Resume(runId, floorNumber, null);

        // docs/75 section 13: the same, with the counters the gate's checkpoint kept (CaptureClimb) set back first, so run_end
        // counts the whole climb - its floors, rooms, kills and times - as an uncut run's would, first_death names the
        // install's run, and an offer the killed launch already reported is not reported again. Null or not held: the
        // resumed part's counters, as Resume(runId, floorNumber). Counters that cannot be a run's throw before anything is
        // written.
        internal void Resume(string runId, int floorNumber, ClimbStateData.TelemetryData carried)
        {
            if (string.IsNullOrEmpty(runId))
                throw new ArgumentException("A resumed run goes on under its own id.", nameof(runId));
            if (floorNumber < 2)
                throw new ArgumentOutOfRangeException(nameof(floorNumber), "A climb resumes below a gate: floor 2 or deeper.");
            if (_disposed || _begun)
                return;
            bool carries = carried != null && carried.held;
            if (carries)
                CheckCarried(carried);

            _begun = true;
            if (carries)
                SetCarried(carried);
            _runId = _session.ResumeRun(runId);
            _lastFloorCompleted = floorNumber - 1;
            _firstKillReported = true;
            _goldSeen = _run.Gold;
            _session.Emit("run_resume", new TelemetryFields()
                .Add("floor_index", floorNumber)
                .Add("start_floor", _startFloor)
                .Add("hero_id", _heroId)
                .Add("seed", _seed)
                .Add("tier", DifficultyTiers.Id(_tier))
                .Add("run_level", _run.Level));

            if (_run.HasEnded)
            {
                ReportRunEnd();
                return;
            }
            ReportUpgradeOfferIfNew();
        }

        // Called on every encounter progress notification, which includes every hit, so it only compares numbers unless
        // the room changed. A room number below 1 (between floors) is not a room.
        // Called each time a continuous swarm's ramp moves to its next step, and once as the room opens, so a run's depth
        // and the ramp it climbed can be read back. step is one-based - what a wave number used to mean - and seconds is
        // how long the hero has stood in the room. Ordinary rooms never call it.
        public void RecordSwarmStep(int step, float seconds, float difficulty)
        {
            if (!IsRecording)
                return;

            _session.Emit("swarm_step", new TelemetryFields()
                .Add("step", step)
                .Add("seconds", (double)seconds)
                .Add("difficulty", (double)difficulty)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("level", _run.Level)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // Called as the hero walks out of a swarm by standing on its exit: how long it stayed, and what it had when it went.
        public void RecordSwarmExit(float seconds, int step)
        {
            if (!IsRecording)
                return;

            _session.Emit("swarm_exit", new TelemetryFields()
                .Add("seconds", (double)seconds)
                .Add("step", step)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("level", _run.Level)
                .Add("kills", _kills)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // The foundry's map mechanics (2026-10-23/24), so a device session shows how they play: how long a marked hall took
        // to reach, which altar was taken at what level and difficulty, and what each pit eruption burnt.
        public void RecordHallReached(float walkSeconds)
        {
            if (!IsRecording)
                return;

            _session.Emit("hall_reached", new TelemetryFields()
                .Add("walk_sec", (double)walkSeconds)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("level", _run.Level)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        public void RecordAltarTaken(int altar, float difficulty)
        {
            if (!IsRecording)
                return;

            _session.Emit("altar_taken", new TelemetryFields()
                .Add("altar", altar)
                .Add("difficulty", (double)difficulty)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("level", _run.Level)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // docs/62 P0a's Outworks phase (development/outworks.txt): each of its moments - "anvil" (index the anvil captured),
        // "keeper_killed", "bell", "stair_held" - with the phase's clock, so the owner's runs can be laid beside the
        // simulation's (docs/62 section 7.3: the pilots' routing is to be checked against the owner's own telemetry).
        public void RecordOutworks(string step, int index, float clock)
        {
            if (!IsRecording)
                return;

            _session.Emit("outworks_step", new TelemetryFields()
                .Add("step", step)
                .Add("index", index)
                .Add("clock", (double)clock)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("level", _run.Level)
                .Add("floor_index", _roomFloor));
        }

        // docs/65 B4b's open phase (development/open-map.txt): each of its moments (OpenMapMoment, open_map_step's "step":
        // anvil, chest, crate, secret, challenge_start, challenge_clear, challenge_withdrawn, keeper_arrived, keeper_fell,
        // keeper_withdrew, bell, stair_open) with its index (the anvil, the chest, the crate, the Keeper's stop; 1 for a
        // stair opened by the key), the phase's clock and the floor's, so the owner's phone runs can be laid beside B5's
        // simulated ones. A court run writes none.
        public void RecordOpenMap(OpenMapMoment moment, int index, float clock, float floorClock)
        {
            if (!IsRecording)
                return;

            _session.Emit("open_map_step", new TelemetryFields()
                .Add("step", OpenMapStepName(moment))
                .Add("index", index)
                .Add("clock", (double)clock)
                .Add("floor_clock", (double)floorClock)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("level", _run.Level)
                .Add("floor_index", _roomFloor));
        }

        // The stair held on the open map: the swap to the boss room with the phase's account (BossSwap) - its clock, the
        // floor's, how the stair opened ("key" or "bell"), the seconds from the Bell to the hold (-1 without it), the anvils,
        // chests, crates and secret taken, how the challenge and the Keeper ended, the stair's top-up, the rooms the swap
        // leads to (OpenPhaseRule.RoomAfter's kinds: "forge+elite+boss" since docs/65 7.6, so a phone's log names the build's
        // rooms) - and the hero as it arrives.
        public void RecordOpenMapSwap(BossSwap swap, float floorClock)
        {
            if (!IsRecording)
                return;

            _session.Emit("open_map_swap", new TelemetryFields()
                .Add("clock", (double)swap.Seconds)
                .Add("floor_clock", (double)floorClock)
                .Add("by", swap.ByKey ? "key" : "bell")
                .Add("bell_escape", (double)swap.BellEscapeSeconds)
                .Add("anvils", swap.AnvilsCaptured)
                .Add("chests", swap.ChestsOpened)
                .Add("crates", swap.CratesBroken)
                .Add("secret", swap.SecretOpened)
                .Add("challenge", ChallengeStateName(swap.Challenge))
                .Add("keeper", KeeperStateName(swap.Keeper))
                .Add("top_up", swap.TopUpExperience)
                .Add("rooms", RoomsAfterSwapName)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("level", _run.Level)
                .Add("floor_index", _roomFloor));
        }

        // docs/62 section 13's jump (development/outworks.txt): each jump - its way, its input and how it lands (the
        // JumpMoving ... JumpLandedEdgeStop values) - and each press refused with its reason (JumpRefused...), on the floor's
        // clock, so a device session counts the jumps, the edge stops and the presses the jump did not take.
        public void RecordJump(string direction, string from, string landed, float clock)
        {
            if (!IsRecording || string.IsNullOrEmpty(direction) || string.IsNullOrEmpty(from) || string.IsNullOrEmpty(landed))
                return;

            _session.Emit("jump", new TelemetryFields()
                .Add("direction", direction)
                .Add("from", from)
                .Add("landed", landed)
                .Add("clock", (double)clock)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("level", _run.Level)
                .Add("floor_index", _roomFloor));
        }

        public void RecordJumpRefused(string reason, string from, float clock)
        {
            if (!IsRecording || string.IsNullOrEmpty(reason) || string.IsNullOrEmpty(from))
                return;

            _session.Emit("jump_refused", new TelemetryFields()
                .Add("reason", reason)
                .Add("from", from)
                .Add("clock", (double)clock)
                .Add("floor_index", _roomFloor));
        }

        public void RecordPitEruption(bool heroBurnt, int enemiesBurnt, int enemiesKilled)
        {
            if (!IsRecording)
                return;

            _session.Emit("pit_eruption", new TelemetryFields()
                .Add("hero_burnt", heroBurnt)
                .Add("enemies_burnt", enemiesBurnt)
                .Add("enemies_killed", enemiesKilled)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // docs/66 M1's floor rules (development/new-floor.txt), one line each as the rule's moment ends, so the owner's phone
        // runs can be laid beside the simulation's (M2).
        // bell_toll, the Choir of Gears' bell (BellService): a toll's wave has run to the walls - its number (1 the floor's
        // first), the floor's clock as it tolled, what its front did to the hero (BellHeroStruck, BellHeroSheltered,
        // BellHeroOutside - a chapel, the gate's alcove, the entry passage - or BellHeroUnread when it never reached the
        // hero), and the enemies it struck and felled.
        public const string BellHeroStruck = "struck";
        public const string BellHeroSheltered = "sheltered";
        public const string BellHeroOutside = "outside";
        public const string BellHeroUnread = "none";

        public void RecordBellToll(int toll, float floorClock, string hero, int enemiesStruck, int enemiesKilled)
        {
            if (!IsRecording || string.IsNullOrEmpty(hero))
                return;

            _session.Emit("bell_toll", new TelemetryFields()
                .Add("toll", toll)
                .Add("floor_clock", (double)floorClock)
                .Add("hero", hero)
                .Add("enemies_struck", enemiesStruck)
                .Add("enemies_killed", enemiesKilled)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // nine_toll, Choirmaster Nine's toll (docs/71 N2; BellService's conductor mode, WardenSlamService's count): one of
        // his waves has run to the walls (or the bell stopped under it) - his toll's number in his fight (1 the first), the
        // phase it was rung in, the pillar it hushed (-1 none), what its front did to the hero (NineHeroStruck in the open,
        // NineHeroHushed in the hushed pillar's shadow, NineHeroOutside out of the hall; BellHeroSheltered; BellHeroUnread)
        // and what it paid, whether it struck him and what he paid, the enemies it struck and felled, and his count's
        // downbeats since his last toll (marked, and those that struck the hero).
        public const string NineHeroStruck = "struck";
        public const string NineHeroHushed = "hushed";
        public const string NineHeroOutside = "outside";

        public void RecordNineToll(int toll, int phase, int hushed, string hero, float heroPaid, bool bossStruck, float bossPaid,
            int enemiesStruck, int enemiesKilled, int downbeats, int downbeatHits, float floorClock)
        {
            if (!IsRecording || string.IsNullOrEmpty(hero))
                return;

            _session.Emit("nine_toll", new TelemetryFields()
                .Add("toll", toll)
                .Add("phase", phase)
                .Add("hushed", hushed)
                .Add("hero", hero)
                .Add("hero_paid", (double)heroPaid)
                .Add("boss_struck", bossStruck)
                .Add("boss_paid", (double)bossPaid)
                .Add("enemies_struck", enemiesStruck)
                .Add("enemies_killed", enemiesKilled)
                .Add("downbeats", downbeats)
                .Add("downbeat_hits", downbeatHits)
                .Add("floor_clock", (double)floorClock)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // lens_pass, the Starved Astronomer's beam (docs/71 A2; WardenSlamService's lens): a pass of his lit beam over the hero
        // has closed - its number in his fight (1 the first), the phase, how it ended (LensPassStruck: the light rested its
        // dwell; LensPassEscaped: the hero left the light before it; LensPassShaded: a wall's shadow held it; LensPassSpent:
        // its pass already spent), the hero's longest dwell in it (seconds), whether the hero stood in the ash under it, what
        // it paid, and the floor's clock.
        public const string LensPassStruck = "struck";
        public const string LensPassEscaped = "escaped";
        public const string LensPassShaded = "shaded";
        public const string LensPassSpent = "spent";

        public void RecordLensPass(int pass, int phase, string outcome, float dwell, bool inAsh, float heroPaid, float floorClock)
        {
            if (!IsRecording || string.IsNullOrEmpty(outcome))
                return;

            _session.Emit("lens_pass", new TelemetryFields()
                .Add("pass", pass)
                .Add("phase", phase)
                .Add("outcome", outcome)
                .Add("dwell", (double)dwell)
                .Add("in_ash", inAsh)
                .Add("hero_paid", (double)heroPaid)
                .Add("floor_clock", (double)floorClock)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // called_tide, the Starved Astronomer's Starving Tide (docs/71 A2; AshTideService's called tide): his fight has ended
        // with the tide called - the floor's clock it was called at, the seconds from the call to the hero standing north of
        // the called line (-1 never), the hero's seconds in the called ash alone and while it held, its drain's ticks and the
        // health they took, and the floor's clock now.
        public void RecordCalledTide(float calledAt, float walkNorth, float heroSeconds, float heldSeconds, int ticks,
            float drained, float floorClock)
        {
            if (!IsRecording)
                return;

            _session.Emit("called_tide", new TelemetryFields()
                .Add("called_at", (double)calledAt)
                .Add("walk_north", (double)walkNorth)
                .Add("hero_seconds", (double)heroSeconds)
                .Add("held_seconds", (double)heldSeconds)
                .Add("ticks", ticks)
                .Add("drained", (double)drained)
                .Add("floor_clock", (double)floorClock)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // astronomer_fight, the Starved Astronomer's fight as it ends (docs/71 A2): whether he fell, its seconds (his reveal
        // and choices not counted) and the second he crossed half health (-1 never), his sun spots marked, landed and at his
        // feet, his beam's passes over the hero, its strikes, the passes escaped and shaded, his sextant's landings (at his
        // feet), the beam's reversals and whether he called the ash.
        public void RecordAstronomerFight(bool fell, float seconds, float phaseTwoAt, int spots, int spotHits, int feetSpots,
            int passes, int beamHits, int escapes, int shaded, int sextantHits, int sextantFeetHits, int reversals, bool called)
        {
            if (!IsRecording)
                return;

            _session.Emit("astronomer_fight", new TelemetryFields()
                .Add("fell", fell)
                .Add("seconds", (double)seconds)
                .Add("phase_two_at", (double)phaseTwoAt)
                .Add("spots", spots)
                .Add("spot_hits", spotHits)
                .Add("feet_spots", feetSpots)
                .Add("passes", passes)
                .Add("beam_hits", beamHits)
                .Add("beam_escapes", escapes)
                .Add("beam_shaded", shaded)
                .Add("sextant_hits", sextantHits)
                .Add("sextant_feet_hits", sextantFeetHits)
                .Add("reversals", reversals)
                .Add("called", called)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // ash_tide, the Ashen Observatory's ash tide (AshTideService): a tide has ebbed off the floor (or the floor's rule
        // stopped under it) - its number (0 the floor's first), the floor's clock it set out at, whether it was one of the
        // last minute's (the band), the seconds the hero stood in its ash, the health its drain took, and the floor's clock
        // now.
        public void RecordAshTide(int tide, float start, bool band, float heroSeconds, float damage, float floorClock)
        {
            if (!IsRecording)
                return;

            _session.Emit("ash_tide", new TelemetryFields()
                .Add("tide", tide)
                .Add("start", (double)start)
                .Add("band", band)
                .Add("hero_seconds", (double)heroSeconds)
                .Add("damage", (double)damage)
                .Add("floor_clock", (double)floorClock)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // An ordinary room's waves, so a floor's pacing can be read wave by wave: called as a wave spawns, after the
        // progress that opened its room, and once as its last enemy falls, before the floor moves on, so a wave's lines sit
        // between its room's room_start and room_complete. wave is one-based and waveCount counts a hall's surges too. A
        // swarm room reports swarm_step instead and never calls these.
        public void RecordWaveStart(int wave, int waveCount, int enemyCount)
        {
            if (!IsRecording)
                return;

            _waveOpen = true;
            _waveActiveAtStart = _runTime.Active;
            _session.Emit("wave_start", new TelemetryFields()
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("wave_index", wave)
                .Add("wave_count", waveCount)
                .Add("enemy_count", enemyCount)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth()));
        }

        // active_sec is the run's active time since the wave spawned; enemy_hits counts the hits its enemies took. A clear
        // without a wave this recorder saw spawn (one that began before Begin, or in a room that has since changed) is
        // not reported, since its time is unknown.
        public void RecordWaveClear(int wave, int waveCount, int enemyHits)
        {
            if (!IsRecording || !_waveOpen)
                return;

            _waveOpen = false;
            _session.Emit("wave_clear", new TelemetryFields()
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("wave_index", wave)
                .Add("wave_count", waveCount)
                .Add("active_sec", _runTime.Active - _waveActiveAtStart)
                .Add("enemy_hits", enemyHits)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth()));
        }

        // The foundry floor's continuous horde beside the node waves (HordeDirector), sampled so its crowd can be tuned
        // from the device log. The scene reports each horde enemy walking in, and each horde death after its RecordKill.
        public void RecordHordeSpawn()
        {
            if (IsRecording)
                _hordeSpawnedWindow++;
        }

        public void RecordBurnKill()
        {
            if (!IsRecording)
                return;
            _burnSeen = true;
            _burnKills++;
        }

        // docs/46's Riftblade: a wound opened (BleedStatus.Wounded), an enemy a bleed tick felled, a hit the dash's guard
        // turned away (slam: the gate boss's blow), and seconds held at the gate boss's feet with the dash ready. Counted only
        // while recording; written on run_end only for the passive's hero.
        public void RecordBleedOpened()
        {
            if (IsRecording)
                _bleedsOpened++;
        }

        public void RecordBleedKill()
        {
            if (IsRecording)
                _bleedKills++;
        }

        public void RecordDashTurned(bool slam)
        {
            if (!IsRecording)
                return;
            _dashTurned++;
            if (slam)
                _dashSlamsTurned++;
        }

        public void AddDashHold(double seconds)
        {
            if (IsRecording && seconds > 0d)
                _dashHold += seconds;
        }

        public void RecordBurnSpread()
        {
            if (!IsRecording)
                return;
            _burnSeen = true;
            _burnSpreads++;
        }

        public void RecordHordeKill()
        {
            if (!IsRecording)
                return;

            _hordeKills++;
            _hordeKillsWindow++;
        }

        // Once per frame while a horde stands, after Tick. The first call starts the cadence; horde_sample is then written
        // every HordeSampleSeconds of the run's active time, which stops for a choice, the player's pause and the
        // background, so a frozen run writes none, and only inside an open room. A long frame writes one sample, not a
        // burst. The window counts are the spawns and horde deaths since the previous sample (or since the horde began).
        // Called every frame, so it only compares numbers unless a sample is due.
        // clockSeconds: the floor's clock (HordeClock), written as "clock" when the scene passes one; negative leaves it out.
        public void ObserveHorde(HordeState state, int hordeAlive, int hordeTarget, int waveAlive, float clockSeconds = -1f)
        {
            if (!IsRecording)
                return;

            if (!_hordeSampling)
            {
                _hordeSampling = true;
                _hordeSampleDue = _runTime.Active + HordeSampleSeconds;
                return;
            }
            if (_runTime.Active < _hordeSampleDue || !_roomOpen || _inBackground || _pause.IsPlayerPaused || _pause.IsChoiceOpen)
                return;

            var fields = new TelemetryFields()
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("state", HordeStateName(state))
                .Add("horde_alive", hordeAlive)
                .Add("horde_target", hordeTarget)
                .Add("wave_alive", waveAlive)
                .Add("horde_spawned_window", _hordeSpawnedWindow)
                .Add("horde_kills_window", _hordeKillsWindow);
            if (clockSeconds >= 0f)
                fields.Add("clock", clockSeconds);
            _session.Emit("horde_sample", fields.AddHeroHealth(_heroHealth(), _heroMaximumHealth()));
            _hordeSpawnedWindow = 0;
            _hordeKillsWindow = 0;
            _hordeSampleDue += HordeSampleSeconds;
            if (_hordeSampleDue <= _runTime.Active)
                _hordeSampleDue = _runTime.Active + HordeSampleSeconds;
        }

        // The horde has left the floor (the gate opened, the floor moved on, the scene is going): sampling stops, and the
        // next horde starts its own cadence and window. Its deaths stay in the run's horde_kills.
        public void RecordHordeReleased()
        {
            _hordeSampling = false;
            _hordeSpawnedWindow = 0;
            _hordeKillsWindow = 0;
        }

        public void ObserveProgress(int floorNumber, string floorId, int roomNumber, RoomKind roomKind, string toughestEnemyId)
        {
            if (!IsRecording || floorNumber < 1 || roomNumber < 1)
                return;

            if (floorNumber != _roomFloor || roomNumber != _roomIndex)
            {
                if (_roomOpen)
                    CloseRoom(ResultCleared, false);
                OpenRoom(floorNumber, floorId, roomNumber, roomKind);
            }

            // The boss wave may spawn after the room was first seen; the first id seen names the boss.
            if (_roomOpen && _roomKind == RoomKind.Boss && _bossId == null && !string.IsNullOrEmpty(toughestEnemyId))
            {
                _bossId = toughestEnemyId;
                _session.Emit("boss_start", new TelemetryFields()
                    .Add("floor_index", _roomFloor)
                    .Add("room_index", _roomIndex)
                    .Add("enemy_id", _bossId)
                    .AddHeroHealth(_heroHealth(), _heroMaximumHealth()));
            }
        }

        // The open boss room's boss is the gate's own (EncounterController.GateBoss stands): its boss_end says what the boss's
        // own blows took (RecordGateBossHarm) and how many of its slams landed (RecordGateBossSlam), none included. Said once
        // the room is open; anything outside a boss room is ignored.
        public void ObserveGateBoss()
        {
            if (IsRecording && _roomOpen && _roomKind == RoomKind.Boss)
                _gateBoss = true;
        }

        // docs/76 section 3.1: a blow of the gate boss's own (its strike or its slam: the hero's damage whose source is the gate
        // boss) took health off the hero - what landed, after armour and a ward; a hit a guard turned away never lands, so it
        // is never here. The fight's sum is boss_end's boss_harm, which tells the achievements whether the boss hurt the hero.
        public void RecordGateBossHarm(float health)
        {
            if (!IsRecording || !_roomOpen || !_gateBoss || !(health > 0f) || float.IsInfinity(health))
                return;
            _bossHarm += health;
        }

        // A slam of the gate boss came down (WardenSlamService.Slammed); hit: it landed on the hero, turned away by a guard or
        // not. The fight's landings are boss_end's boss_slam_hits.
        public void RecordGateBossSlam(bool hit)
        {
            if (!IsRecording || !_roomOpen || !_gateBoss || !hit)
                return;
            _bossSlamHits++;
        }

        // A drop is about to pay the run: its gold is kill gold, which is how a room's report tells it from a chest's.
        public void RecordDropCollecting(int gold)
        {
            if (!IsRecording || gold <= 0)
                return;
            _killGoldExpected += gold;
        }

        // Called when an enemy is defeated, before the reward service pays for it; gold is the kill's reward, or zero for a
        // kill whose reward fell to the floor and will be reported as it is picked up.
        public void RecordKill(string enemyId, int gold)
        {
            if (!IsRecording)
                return;

            _kills++;
            if (_roomOpen)
                _roomKills++;
            if (gold > 0)
                _killGoldExpected += gold;
            if (_firstKillReported)
                return;

            _firstKillReported = true;
            _session.Emit("first_kill", new TelemetryFields()
                .Add("enemy_id", enemyId)
                .Add("active_sec", _runTime.Active)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // Called after a chest applied its reward and granted whatever book it held, so the gold it added has already
        // been seen through GoldChanged. bookId is null for the chests that held none.
        public void RecordChestOpened(ChestRewardKind reward, float healFraction, string bookId = null,
            UpgradeRarity bookRarity = UpgradeRarity.Common)
        {
            if (!IsRecording)
                return;

            int gold = reward == ChestRewardKind.Gold ? _chestGoldPending : 0;
            _chestGoldPending = 0;
            if (_roomOpen)
                _roomGoldChests += gold;
            _session.Emit("chest_opened", new TelemetryFields()
                .Add("reward", RewardName(reward))
                .Add("gold", gold)
                .Add("heal_fraction", (double)healFraction)
                .Add("book", bookId ?? "none")
                .Add("book_rarity", bookId != null ? bookRarity.ToString() : "none")
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth())
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        // Skill 1, the hero's own ability, as every run before docs/57's skills wrote it.
        public void RecordAbilityUsed() => RecordAbilityUsed(1);

        // A use of a skill slot the run carries (docs/57 5.3): its own ability id, and its slot after every key schema 1
        // wrote. A slot the run does not carry writes nothing. Counted for run_end's skill_<slot>_uses.
        public void RecordAbilityUsed(int slot)
        {
            string abilityId = SkillId(slot);
            if (!IsRecording || abilityId == null)
                return;

            _skillUses[slot - 1]++;
            _session.Emit("ability_used", new TelemetryFields()
                .Add("ability_id", abilityId)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("room_active_sec", RoomActiveSeconds)
                .Add("slot", slot));
        }

        // A tap on a skill's button that fired nothing (docs/57 5.3): reason RefusedCooling, RefusedHeld, RefusedLocked or
        // RefusedPlanted - a mis-tap, impatience, or the Rush pressed in Myrr's roots - and the seconds its cooldown still
        // had (0 for a ready skill held or planted, or a locked slot, whose ability_id is null: the run does not carry it).
        // A slot outside 1-3 or no reason writes nothing.
        public void RecordAbilityRefused(int slot, string reason, double cooldownSeconds)
        {
            if (!IsRecording || slot < 1 || slot > SkillSlots || string.IsNullOrEmpty(reason))
                return;

            _session.Emit("ability_refused", new TelemetryFields()
                .Add("slot", slot)
                .Add("ability_id", SkillId(slot))
                .Add("reason", reason)
                .Add("cooldown_sec", cooldownSeconds > 0 ? cooldownSeconds : 0.0)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("room_active_sec", RoomActiveSeconds));
        }

        // A drag that began on a skill's button (docs/57 5.3), once it moved as far as the stick's dead zone: the stick never
        // takes a touch that begins on the UI, so it walked nothing. stickHeld: another finger held the stick meanwhile (two
        // thumbs; with it false the player's one thumb meant to steer). ability_id null on a locked slot.
        public void RecordStickOnButton(int slot, bool stickHeld)
        {
            if (!IsRecording || slot < 1 || slot > SkillSlots)
                return;

            _session.Emit("stick_on_button", new TelemetryFields()
                .Add("slot", slot)
                .Add("ability_id", SkillId(slot))
                .Add("stick_held", stickHeld)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("room_active_sec", RoomActiveSeconds));
        }

        // A use whose strike found nothing in its own reach (docs/57 5.3, AbilityController.Wasted): a Burst, a Vent, a Rush
        // at the press, a glyph as it goes out. Follows the use's ability_used (the glyph's comes at its end). The hero's
        // health beside it: a Rush that escaped along a clear path strikes nothing too.
        public void RecordAbilityWasted(int slot)
        {
            string abilityId = SkillId(slot);
            if (!IsRecording || abilityId == null)
                return;

            _session.Emit("ability_wasted", new TelemetryFields()
                .Add("slot", slot)
                .Add("ability_id", abilityId)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("room_active_sec", RoomActiveSeconds)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth()));
        }

        // The ability id of a skill slot the run carries; null for a slot it does not carry or outside 1-3.
        private string SkillId(int slot) => slot >= 1 && slot <= SkillSlots ? _skillIds[slot - 1] : null;

        private static readonly string[] SkillUsesKeys = { "skill_1_uses", "skill_2_uses", "skill_3_uses" };

        // run_end's count of a slot's uses: "skill_1_uses" ... "skill_3_uses".
        public static string SkillUsesKey(int slot) => SkillUsesKeys[slot - 1];

        private double RoomActiveSeconds => _roomOpen ? _roomTime.Active : 0.0;

        // Called when a floor's last room is resolved, before the scene opens the checkpoint or ends the Descent, so
        // floor_complete precedes extract_choice and run_end. Each floor is reported once.
        public void RecordFloorCleared(int floorNumber, string floorId)
        {
            if (!IsRecording || floorNumber < 1 || floorNumber <= _lastFloorCompleted)
                return;

            if (_roomOpen)
                CloseRoom(ResultCleared, false);
            _lastFloorCompleted = floorNumber;
            _floorsCompleted++;
            _session.Emit("floor_complete", new TelemetryFields()
                .Add("floor_index", floorNumber)
                .Add("floor_id", floorId)
                .Add("active_sec", _floorTime.Active)
                .Add("choice_sec", _floorTime.Choice)
                .Add("pause_sec", _floorTime.Pause)
                .Add("rooms", _floorRoomsCompleted));
            _floorTime.Reset();
            _floorRoomsCompleted = 0;
        }

        // Whether the gate holds the open room for the floor's clock this frame: said before the frame's Tick, whose active
        // time then counts as the room's wait for the gate as well.
        public void ObserveGateHold(bool holding) => _holdingForGate = holding;

        // Once per frame. The player's pause and open choices count on unscaled time because scaled time stops for them;
        // everything else in a run counts on scaled time. Bad deltas are skipped rather than rejected: this runs in Update.
        public void Tick(float scaledDeltaTime, float unscaledDeltaTime)
        {
            if (_disposed)
                return;

            if (_ignoreNextTick)
                _ignoreNextTick = false;
            else if (IsRecording && !_inBackground)
                Accumulate(scaledDeltaTime, unscaledDeltaTime);
            _session.FlushIfDue();
        }

        // Leaving the app writes what is buffered, since the OS may end the process without another frame. Returning
        // adds the gap to background time and skips the next tick, whose delta covers the same gap. The gap is the boot
        // clock's on the Android player, else the wall clock's (BackgroundTrip): the phone's sleep counts in it.
        public void ApplicationPaused(bool paused)
        {
            if (_disposed)
                return;

            if (paused)
            {
                if (_inBackground)
                    return;

                _inBackground = true;
                _backgroundSince = _session.Clock.Seconds;
                _backgroundSinceUtc = _session.Clock.UtcNow;
                _backgroundSinceBoot = _session.Clock.BootSeconds;
                _session.Emit("app_background", new TelemetryFields().Add("run_active", IsRecording));
                _session.Flush();
                return;
            }

            if (!_inBackground)
                return;

            double gap = CurrentBackgroundGap();
            _inBackground = false;
            _ignoreNextTick = true;
            if (IsRecording)
                _backgroundSeconds += gap;
            _session.Emit("app_foreground", new TelemetryFields().Add("background_sec", gap));
        }

        // The scene is going away. An unfinished run is reported as interrupted, never as ended, so a closed app or a
        // restart does not look like a result. Unsubscribing first means nothing later reaches this recorder.
        public void Dispose()
        {
            if (_disposed)
                return;

            Unsubscribe();
            if (_begun && !_closed)
            {
                _closed = true;
                // Stamped with this run's id: the next scene may already have begun its run on the shared session.
                _session.EmitForRun(_runId, "run_interrupted", new TelemetryFields()
                    .Add("reason", "scene_unloaded")
                    .Add("floor_index", _roomFloor)
                    .Add("room_index", _roomIndex)
                    .Add("active_sec", _runTime.Active)
                    .Add("choice_sec", _runTime.Choice)
                    .Add("pause_sec", _runTime.Pause)
                    .Add("background_sec", RunBackgroundSeconds()));
                EndSessionRun();
            }
            _disposed = true;
            _session.Flush();
        }

        private void Subscribe()
        {
            _run.Ended += OnRunEnded;
            _run.GoldChanged += OnGoldChanged;
            _choices.Changed += OnChoicesChanged;
            _upgrades.OfferChanged += OnUpgradeOfferChanged;
            _upgrades.Selected += OnUpgradeSelected;
            _upgrades.WeaponAcquired += OnWeaponAcquired;
            _forge.Selected += OnForgeSelected;
            _checkpoint.Chosen += OnCheckpointChosen;
            if (_relics != null)
                _relics.Forged += OnRelicForged;
            if (_loot != null)
                _loot.Dropped += OnLootDropped;
            if (_anvil != null)
            {
                _anvil.Struck += OnAnvilStruck;
                _anvil.Rerolled += OnEfsunRerolled;
                _anvil.RerollResolved += OnEfsunResolved;
                _anvil.LineAdded += OnEfsunLineAdded;
                _anvil.Melted += OnItemMelted;
                _anvil.Inherited += OnItemInherited;
                _anvil.Equipped += OnItemEquipped;
            }
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed)
                return;

            _run.Ended -= OnRunEnded;
            _run.GoldChanged -= OnGoldChanged;
            _choices.Changed -= OnChoicesChanged;
            _upgrades.OfferChanged -= OnUpgradeOfferChanged;
            _upgrades.Selected -= OnUpgradeSelected;
            _upgrades.WeaponAcquired -= OnWeaponAcquired;
            _forge.Selected -= OnForgeSelected;
            _checkpoint.Chosen -= OnCheckpointChosen;
            if (_relics != null)
                _relics.Forged -= OnRelicForged;
            if (_loot != null)
                _loot.Dropped -= OnLootDropped;
            if (_anvil != null)
            {
                _anvil.Struck -= OnAnvilStruck;
                _anvil.Rerolled -= OnEfsunRerolled;
                _anvil.RerollResolved -= OnEfsunResolved;
                _anvil.LineAdded -= OnEfsunLineAdded;
                _anvil.Melted -= OnItemMelted;
                _anvil.Inherited -= OnItemInherited;
                _anvil.Equipped -= OnItemEquipped;
            }
            _subscribed = false;
        }

        private void Accumulate(float scaledDeltaTime, float unscaledDeltaTime)
        {
            TimeKind kind;
            float delta;
            if (_pause.IsPlayerPaused)
            {
                kind = TimeKind.Pause;
                delta = unscaledDeltaTime;
            }
            else if (_pause.IsChoiceOpen)
            {
                kind = TimeKind.Choice;
                delta = unscaledDeltaTime;
            }
            else
            {
                kind = TimeKind.Active;
                delta = scaledDeltaTime;
            }

            if (float.IsNaN(delta) || float.IsInfinity(delta) || delta < 0f)
                return;

            _runTime.Add(kind, delta);
            _floorTime.Add(kind, delta);
            if (!_roomOpen)
                return;
            _roomTime.Add(kind, delta);
            if (kind == TimeKind.Active && _holdingForGate)
                _roomGateHold += delta;
        }

        private void OpenRoom(int floorNumber, string floorId, int roomNumber, RoomKind roomKind)
        {
            _roomOpen = true;
            _roomFloor = floorNumber;
            _roomIndex = roomNumber;
            _roomKind = roomKind;
            _roomKills = 0;
            _roomGoldKills = 0;
            _roomGoldChests = 0;
            _bossId = null;
            _gateBoss = false;
            _bossHarm = 0;
            _bossSlamHits = 0;
            _waveOpen = false;
            _roomTime.Reset();
            _roomGateHold = 0;
            _session.Emit("room_start", new TelemetryFields()
                .Add("floor_index", floorNumber)
                .Add("floor_id", floorId)
                .Add("room_index", roomNumber)
                .Add("room_kind", RoomKindName(roomKind))
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth()));
        }

        // The room's earnings directly precede its room_complete, and a boss room's boss_end follows it.
        private void CloseRoom(string result, bool heroDied)
        {
            _roomOpen = false;
            if (_roomGoldKills > 0)
                ReportRoomGold("kills", _roomGoldKills);
            if (_roomGoldChests > 0)
                ReportRoomGold("chest", _roomGoldChests);

            TelemetryFields complete = new TelemetryFields()
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("room_kind", RoomKindName(_roomKind))
                .Add("result", result)
                .Add("active_sec", _roomTime.Active)
                .Add("choice_sec", _roomTime.Choice)
                .Add("pause_sec", _roomTime.Pause)
                .Add("kills", _roomKills)
                .Add("gold_kills", _roomGoldKills)
                .Add("gold_chests", _roomGoldChests)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth());
            // A room the gate held (V0.1) says how much of its active_sec was the wait, after every key a room always had.
            if (_roomGateHold > 0)
                complete.Add("gate_hold_sec", _roomGateHold);
            _session.Emit("room_complete", complete);
            if (result == ResultCleared)
            {
                _roomsCompleted++;
                _floorRoomsCompleted++;
            }

            if (_bossId == null)
                return;
            TelemetryFields end = new TelemetryFields()
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex)
                .Add("enemy_id", _bossId)
                .Add("result", heroDied ? "hero_died" : "defeated")
                .Add("active_sec", _roomTime.Active)
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth());
            // docs/76 section 3.1, a gate boss's fight only, after every key a boss_end always had: the health its own blows
            // took, and its slams that landed. A harm under the line's three decimals is written as 0.001, so a blow that took
            // health never reads as none.
            if (_gateBoss)
                end.Add("boss_harm", _bossHarm > 0 ? Math.Max(_bossHarm, BossHarmFloor) : 0.0)
                    .Add("boss_slam_hits", _bossSlamHits);
            _session.Emit("boss_end", end);
        }

        // The least boss_harm a hurt hero's line writes (TelemetryJson.Number's three decimals).
        public const double BossHarmFloor = 0.001;

        private void ReportRoomGold(string source, int amount)
        {
            _session.Emit("currency_earned", new TelemetryFields()
                .Add("currency", "run_gold")
                .Add("source", source)
                .Add("amount", amount)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        private void OnRunEnded()
        {
            if (IsRecording)
                ReportRunEnd();
        }

        // The open room closes with the run's result, then the banked gold, then run_end as the run's last line.
        private void ReportRunEnd()
        {
            _closed = true;
            RunOutcome outcome = _run.Outcome;
            if (_roomOpen)
                CloseRoom(ResultName(outcome), outcome == RunOutcome.Defeat);

            // What the profile took (docs/75 section 16): on a climb resumed over a gate banked before its kill, less than the
            // run's own gold_banked below, whose floor was played twice and banked once.
            int goldBanked = _bank != null ? _bank.GoldBanked : _run.GoldBanked;
            if (goldBanked > 0)
            {
                _session.Emit("currency_earned", new TelemetryFields()
                    .Add("currency", "forge_gold")
                    .Add("source", "run_bank")
                    .Add("amount", goldBanked));
            }
            ReportLootBanked();

            var end = new TelemetryFields()
                .Add("result", ResultName(outcome))
                .Add("cause", CauseOf(outcome))
                .Add("floors_completed", _floorsCompleted)
                .Add("rooms_completed", _roomsCompleted)
                .Add("run_level", _run.Level)
                .Add("kills", _kills)
                .Add("horde_kills", _hordeKills)
                .Add("upgrades_applied", _run.UpgradesApplied)
                .Add("pulses", _pulses != null ? _pulses() : 0)
                .Add("gold", _run.Gold)
                .Add("gold_banked", _run.GoldBanked)
                .Add("gold_lost", _run.GoldLost)
                .Add("active_sec", _runTime.Active)
                .Add("choice_sec", _runTime.Choice)
                .Add("pause_sec", _runTime.Pause)
                .Add("background_sec", RunBackgroundSeconds())
                .AddHeroHealth(_heroHealth(), _heroMaximumHealth());
            if (_upgrades.IsCategoryMode)
                AddBuild(end);
            // After the build, and only on a run where something burned, so every other run_end keeps its keys.
            if (_burnSeen)
                end.Add("burn_kills", _burnKills).Add("burn_spreads", _burnSpreads);
            // Schema 2 (docs/57 5.3), last: the uses of each skill slot the run carries - skill 1's on every run, skills 2
            // and 3 where run_start named them.
            for (int slot = 1; slot <= SkillSlots; slot++)
            {
                if (_skillIds[slot - 1] != null)
                    end.Add(SkillUsesKey(slot), _skillUses[slot - 1]);
            }
            // docs/46's Riftblade, last and only for a hero with Quicksilver Stride (behind development/nix.txt), so every
            // other run_end keeps its keys: the signals docs/44's Riftblade achievements need and the device session reads
            // against the simulation (DescentSimulation's MomentumCrits, WoundsOpened, DashTurned, DashSlamsTurned,
            // DashHoldSeconds).
            if (_momentumCrits != null)
                end.Add("momentum_crits", _momentumCrits())
                    .Add("bleeds_opened", _bleedsOpened)
                    .Add("bleed_kills", _bleedKills)
                    .Add("dash_turned", _dashTurned)
                    .Add("dash_slams_turned", _dashSlamsTurned)
                    .Add("dash_hold_sec", _dashHold);
            // docs/69's new heroes, last and only for the kit's hero (behind its development switch): the retort's, the arcs'
            // or the beacon's keys (CombatSetup.HeroKitKeys), read on the phone against the simulation's FoundryResult.
            _heroKitKeys?.Invoke(end);
            // docs/71 M3, last and only on a run with the new floors placed: the floor the run ended on by its id
            // (floor_choir_of_gears, floor_ashen_observatory, floor_final_swarm...), beside floor_complete's floor_id.
            if (_floorId != null)
                end.Add("floor_id", _floorId());
            _session.Emit("run_end", end);
            EndSessionRun();
            if (outcome == RunOutcome.Defeat)
                ReportDeath(outcome);
            _session.Flush();
        }

        // A defeat is counted over the install (LifetimeTelemetry); the install's first writes first_death (docs/59 3.3),
        // once, right after its run_end and outside any run - an install's fact, not a line of the run, which has closed:
        // its lifetime_run names the run, and where and how it fell are run_end's own. Written to the store at once, as
        // every first is (TelemetrySession.Start): its counter has saved it as taken.
        private void ReportDeath(RunOutcome outcome)
        {
            LifetimeTelemetry lifetime = _session.Lifetime;
            if (lifetime == null || !lifetime.CountDeath())
                return;
            _session.EmitForRun(null, LifetimeTelemetry.FirstDeathEvent,
                LifetimeTelemetry.AddCount(new TelemetryFields(), LifetimeTelemetry.LifetimeRunKey, _lifetimeRun)
                    .Add("floor_index", _roomFloor)
                    .Add("active_sec", _runTime.Active)
                    .Add("cause", CauseOf(outcome)));
            _session.Flush();
        }

        // The build a category-mode run ended with, after every key a legacy run_end writes: the weapons in slot order with
        // their levels, the tomes held in catalogue order with theirs, and every evolution taken (a weapon's or a general
        // card's, each of which raised the difficulty).
        private void AddBuild(TelemetryFields fields)
        {
            WeaponLoadout loadout = _upgrades.Loadout;
            _loadoutList.Clear();
            for (int i = 0; i < loadout.Count; i++)
                AppendItem(_loadoutList, i, loadout.At(i).WeaponId);
            fields.Add("weapon_ids", _loadoutList.ToString());
            _loadoutList.Clear();
            for (int i = 0; i < loadout.Count; i++)
                AppendItem(_loadoutList, i).Append(loadout.At(i).Level.ToString(System.Globalization.CultureInfo.InvariantCulture));
            fields.Add("weapon_levels", _loadoutList.ToString());

            IReadOnlyList<UpgradeOption> tomes = _upgrades.Tomes;
            _loadoutList.Clear();
            int held = 0;
            for (int i = 0; i < tomes.Count; i++)
                if (_upgrades.TomeLevel(tomes[i].Id) > 0)
                    AppendItem(_loadoutList, held++, tomes[i].Id);
            fields.Add("tome_ids", _loadoutList.ToString());
            _loadoutList.Clear();
            held = 0;
            for (int i = 0; i < tomes.Count; i++)
            {
                int level = _upgrades.TomeLevel(tomes[i].Id);
                if (level > 0)
                    AppendItem(_loadoutList, held++).Append(level.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            fields.Add("tome_levels", _loadoutList.ToString());
            fields.Add("evolutions", _upgrades.EvolutionsTaken);
        }

        // Every pulse the run's weapons fired, for RunTelemetryContext.Pulses: each slot's in a category-mode loadout, or
        // the one weapon's without a loadout. Read once, at run_end.
        public static int PulsesFired(WeaponLoadout loadout, WeaponRuntime weapon)
        {
            if (loadout == null)
                return weapon != null ? weapon.PulsesFired : 0;

            int pulses = 0;
            for (int i = 0; i < loadout.Count; i++)
                pulses += loadout.At(i).Runtime.PulsesFired;
            return pulses;
        }

        // Only this recorder's run is closed on the session, so a recorder disposed late cannot strip a newer run's id.
        private void EndSessionRun()
        {
            if (_session.RunId == _runId)
                _session.EndRun();
        }

        private void OnGoldChanged()
        {
            if (!IsRecording)
                return;

            int gained = _run.Gold - _goldSeen;
            _goldSeen = _run.Gold;
            // Securing gold at a checkpoint raises GoldChanged without adding any.
            if (gained <= 0)
                return;

            int fromKills = Math.Min(gained, _killGoldExpected);
            _killGoldExpected -= fromKills;
            if (_roomOpen)
                _roomGoldKills += fromKills;
            _chestGoldPending += gained - fromKills;
        }

        // A choice freezes the run and is where a player may leave the app, so buffered lines are written now.
        private void OnChoicesChanged()
        {
            if (!_choices.IsOpen)
                return;

            // RunChoices hears an upgrade offer before this recorder does; report it first so the flush includes it.
            ReportUpgradeOfferIfNew();
            _session.Flush();
        }

        private void OnUpgradeOfferChanged() => ReportUpgradeOfferIfNew();

        private void ReportUpgradeOfferIfNew()
        {
            UpgradeOffer offer = _upgrades.CurrentOffer;
            if (!IsRecording || offer == null || ReferenceEquals(offer, _reportedOffer))
                return;

            _reportedOffer = offer;
            // docs/75 section 13: the offer a gate left open, drawn again at its index by the resume, was reported by the
            // launch that drew it first.
            if (offer.Index == _offerReportedBeforeResume)
                return;
            bool categories = _upgrades.IsCategoryMode;
            _choiceIds.Clear();
            _choiceRarities.Clear();
            _choiceCategories.Clear();
            for (int i = 0; i < offer.Choices.Count; i++)
            {
                AppendItem(_choiceIds, i, offer.Choices[i].Id);
                AppendItem(_choiceRarities, i, offer.RarityAt(i).ToString());
                if (categories)
                    AppendItem(_choiceCategories, i, offer.Choices[i].Category.ToString());
            }

            var fields = new TelemetryFields()
                .Add("choice_ids", _choiceIds.ToString())
                .Add("run_level", _run.Level)
                .Add("pending", _run.PendingUpgrades)
                .Add("offer_index", offer.Index)
                .Add("choice_rarities", _choiceRarities.ToString());
            // Category mode only, and after every legacy key, so a legacy line keeps exactly the keys it always had.
            if (categories)
                fields.Add("choice_categories", _choiceCategories.ToString());
            _session.Emit("upgrade_offered", fields);
        }

        // A comma before every item but the first, so each list reads like choice_ids.
        private static StringBuilder AppendItem(StringBuilder list, int index)
        {
            if (index > 0)
                list.Append(',');
            return list;
        }

        private static void AppendItem(StringBuilder list, int index, string item) => AppendItem(list, index).Append(item);

        private void OnUpgradeSelected(UpgradeOption option, int slot)
        {
            if (!IsRecording || option == null)
                return;

            UpgradeOffer from = _upgrades.LastSelected;

            var fields = new TelemetryFields()
                .Add("upgrade_id", option.Id)
                .Add("choice_slot", slot)
                .Add("run_level", _run.Level)
                .Add("stacks", _upgrades.StacksOf(option))
                .Add("offer_index", from != null ? from.Index : -1)
                .Add("rarity", from != null ? from.RarityAt(slot).ToString() : "Common");
            if (_upgrades.IsCategoryMode)
                AddCategoryPick(fields, option);
            _session.Emit("upgrade_selected", fields);
        }

        // Category mode only, after every legacy key: the kind of pick and, once it is applied, the level of what it grew -
        // the weapon (named, since a line's id is the line's own) or the tome. An evolution raises no level, so its line
        // carries its weapon's level as it stands. A general card's level is its stacks, already written.
        private void AddCategoryPick(TelemetryFields fields, UpgradeOption option)
        {
            fields.Add("category", option.Category.ToString());
            switch (option.Category)
            {
                case OfferCategory.NewWeapon:
                case OfferCategory.WeaponUpgrade:
                {
                    string weaponId = WeaponIdOf(option);
                    WeaponLoadout loadout = _upgrades.Loadout;
                    int slot = weaponId != null ? loadout.IndexOf(weaponId) : -1;
                    fields.Add("weapon_id", weaponId)
                        .Add("weapon_level", slot >= 0 ? loadout.At(slot).Level : 0);
                    break;
                }
                case OfferCategory.NewTome:
                case OfferCategory.TomeUpgrade:
                    fields.Add("tome_level", _upgrades.StacksOf(option));
                    break;
            }
        }

        // The weapon a weapon card belongs to: its Acquire, one of its lines or its evolution. Null for any other card.
        private string WeaponIdOf(UpgradeOption option)
        {
            IReadOnlyList<WeaponCard> cards = _upgrades.WeaponCards;
            for (int i = 0; i < cards.Count; i++)
            {
                WeaponCard card = cards[i];
                if (option == card.Acquire || option == card.Evolution)
                    return card.Id;
                for (int j = 0; j < card.Lines.Count; j++)
                    if (option == card.Lines[j])
                        return card.Id;
            }
            return null;
        }

        // A weapon taken into the loadout. The service raises it while applying the pick, so this line precedes the
        // upgrade_selected that took it. slot is the loadout's; slot 0 is the weapon the run started with, which run_start
        // names and which no weapon_acquired reports.
        private void OnWeaponAcquired(WeaponCard card, WeaponRuntime runtime)
        {
            if (!IsRecording || card == null || !_upgrades.IsCategoryMode)
                return;

            _session.Emit("weapon_acquired", new TelemetryFields()
                .Add("weapon_id", card.Id)
                .Add("slot", _upgrades.Loadout.IndexOf(card.Id))
                .Add("run_level", _run.Level)
                .Add("floor_index", _roomFloor)
                .Add("room_index", _roomIndex));
        }

        private void OnForgeSelected(ForgeOption option, int slot)
        {
            if (!IsRecording || option == null)
                return;

            _session.Emit("forge_selected", new TelemetryFields()
                .Add("option_id", option.Id)
                .Add("choice_slot", slot)
                .Add("floor_index", _roomFloor));
        }

        private void OnCheckpointChosen(CheckpointKind kind)
        {
            if (!IsRecording)
                return;

            _session.Emit("extract_choice", new TelemetryFields()
                .Add("choice", ChoiceName(kind))
                .Add("floor_index", _roomFloor)
                .Add("gold", _run.Gold)
                .Add("gold_unsecured", _run.UnsecuredGold));
        }

        // Purchases happen in the Relic Forge after the run ended, so these lines carry no run id. Relics alone since
        // 2026-11-23: the forge's weapon rack, whose purchases were the "weapon" spends, is gone (docs/63).
        private void OnRelicForged(RelicOption relic)
        {
            if (!_disposed && relic != null)
                ReportSpent("relic", relic.Id, relic.Price);
        }

        // docs/54 section 12: one loot_dropped line for each thing a drop moment gave - a material, a booster, an item.
        private void OnLootDropped(LootDrop drop)
        {
            if (!IsRecording)
                return;
            string source = LootSourceName(drop.Source);
            if (drop.HasMaterial && drop.MaterialAmount > 0)
                EmitLoot("material", GearCurrency.Id(drop.Material), drop.MaterialAmount, null, source, drop.Floor);
            for (int i = 0; i < GearCurrency.BoosterCount; i++)
            {
                int count = drop.Booster((BoosterKind)i);
                if (count > 0)
                    EmitLoot("booster", GearCurrency.Id((BoosterKind)i), count, null, source, drop.Floor);
            }
            if (drop.Item != null)
                EmitLoot("item", drop.Item.ItemId, 1, drop.Item.Rarity.ToString(), source, drop.Floor);
        }

        private void EmitLoot(string kind, string id, int amount, string rarity, string source, int floor)
        {
            var fields = new TelemetryFields()
                .Add("kind", kind)
                .Add("id", id)
                .Add("amount", amount);
            if (rarity != null)
                fields.Add("rarity", rarity);
            _session.Emit("loot_dropped", fields
                .Add("source", source)
                .Add("floor_index", floor));
        }

        private static string LootSourceName(LootSource source)
        {
            switch (source)
            {
                case LootSource.Boss:
                    return "boss";
                case LootSource.Elite:
                    return "elite";
                case LootSource.FloorClear:
                    return "floor_clear";
                case LootSource.WalkOut:
                    return "walk_out";
                case LootSource.FirstBoss:
                    return "first_boss";
                default:
                    return "unknown";
            }
        }

        // As the run ends, after the bank settled the loot: each material and booster the profile banked from this run as a
        // currency_earned line (source run_bank), and what a death took as one loot_lost line. A run without loot writes
        // neither, so every run before docs/54 keeps its lines.
        private void ReportLootBanked()
        {
            Economy.LootSettlement settlement = _loot?.Settlement;
            if (settlement == null)
                return;
            for (int i = 0; i < GearCurrency.MaterialCount; i++)
            {
                int banked = _bank != null ? _bank.MaterialBanked((MaterialKind)i)
                    : _loot.SecuredMaterial((MaterialKind)i) + settlement.MaterialsKept[i];
                if (banked > 0)
                    _session.Emit("currency_earned", new TelemetryFields()
                        .Add("currency", GearCurrency.Id((MaterialKind)i))
                        .Add("source", "run_bank")
                        .Add("amount", banked));
            }
            for (int i = 0; i < GearCurrency.BoosterCount; i++)
            {
                int banked = _bank != null ? _bank.BoosterBanked((BoosterKind)i)
                    : _loot.SecuredBooster((BoosterKind)i) + settlement.BoostersKept[i];
                if (banked > 0)
                    _session.Emit("currency_earned", new TelemetryFields()
                        .Add("currency", GearCurrency.Id((BoosterKind)i))
                        .Add("source", "run_bank")
                        .Add("amount", banked));
            }
            if (!settlement.LostAnything)
                return;
            var lost = new TelemetryFields();
            for (int i = 0; i < GearCurrency.MaterialCount; i++)
                if (settlement.MaterialsLost[i] > 0)
                    lost.Add(GearCurrency.Id((MaterialKind)i), settlement.MaterialsLost[i]);
            for (int i = 0; i < GearCurrency.BoosterCount; i++)
                if (settlement.BoostersLost[i] > 0)
                    lost.Add(GearCurrency.Id((BoosterKind)i), settlement.BoostersLost[i]);
            _session.Emit("loot_lost", lost.Add("floor_index", _roomFloor));
        }

        // The Anvil works between runs, in the forge, so its lines carry no run id (as currency_spent's do).
        private void OnAnvilStruck(AnvilAttempt attempt)
        {
            if (_disposed || attempt == null)
                return;
            ReportSpent("anvil", attempt.Piece.ItemId, attempt.Gold);
            _session.Emit("anvil_attempt", PieceFields(attempt.Piece)
                .Add("from_level", attempt.FromLevel)
                .Add("base", attempt.BaseChancePercent)
                .Add("pity_before", attempt.PityBefore)
                .Add("seal", attempt.Seal)
                .Add("hammer", attempt.Hammer)
                .Add("chance", attempt.Strike.ChancePercent)
                .Add("success", attempt.Strike.Success)
                .Add("gold", attempt.Gold)
                .Add("material", attempt.SpentMaterial ? GearCurrency.Id(attempt.Material) : string.Empty)
                .Add("material_count", attempt.SpentMaterial ? attempt.MaterialAmount : 0)
                .Add("pity_after", attempt.Strike.PityAfter)
                .Add("ceiling_hit", attempt.Strike.CeilingHeld));

            // Every strike is counted over the install; the install's first writes first_basma (docs/59 3.3), once, right
            // after its anvil_attempt: the piece, the level it was struck from, whether it held, and how many runs the
            // install had begun by then. Written to the store at once with the lines before it, as every first is
            // (TelemetrySession.Start): its counter has saved it as taken, and the log's own flush may be ten seconds off.
            LifetimeTelemetry lifetime = _session.Lifetime;
            if (lifetime == null || !lifetime.CountAnvilAttempt(attempt.Strike.Success))
                return;
            _session.Emit(LifetimeTelemetry.FirstBasmaEvent, LifetimeTelemetry.AddCount(PieceFields(attempt.Piece)
                    .Add("from_level", attempt.FromLevel)
                    .Add("success", attempt.Strike.Success), LifetimeTelemetry.LifetimeRunKey, lifetime.RunOrdinal));
            _session.Flush();
        }

        private void OnEfsunRerolled(EfsunAttempt attempt)
        {
            if (_disposed || attempt == null)
                return;
            if (attempt.Gold > 0)
                ReportSpent("efsun", attempt.Piece.ItemId, attempt.Gold);
            _session.Emit("efsun_reroll", PieceFields(attempt.Piece)
                .Add("paid", attempt.PaidWithScroll ? "scroll" : "gold")
                .Add("cost", attempt.Gold)
                .Add("lines_before", LineList(attempt.Before))
                .Add("lines_after", LineList(attempt.After)));
        }

        private void OnEfsunResolved(ItemInstance piece, bool keptNew)
        {
            if (_disposed || piece == null)
                return;
            _session.Emit("efsun_kept", PieceFields(piece).Add("kept", keptNew ? "new" : "old"));
        }

        private void OnEfsunLineAdded(ItemInstance piece, EfsunLine line)
        {
            if (_disposed || piece == null)
                return;
            _session.Emit("efsun_line_added", PieceFields(piece)
                .Add("stat", GearStatIds.Id(line.Stat))
                .Add("tier", line.Tier));
        }

        private void OnItemMelted(ItemInstance item, int gold, int ember)
        {
            if (_disposed || item == null)
                return;
            _session.Emit("item_melted", PieceFields(item)
                .Add("gold", gold)
                .Add("ember_shards", ember));
        }

        private void OnItemInherited(ItemInstance source, ItemInstance target, int gold)
        {
            if (_disposed || source == null || target == null)
                return;
            ReportSpent("inherit", target.ItemId, gold);
            _session.Emit("item_inherited", PieceFields(target)
                .Add("source_uid", source.Uid)
                .Add("source_id", source.ItemId)
                .Add("gold", gold));
        }

        private void OnItemEquipped(ItemInstance item)
        {
            if (_disposed || item == null)
                return;
            _session.Emit("item_equipped", PieceFields(item));
        }

        // A piece's identity on an Anvil line: its uid (0 for a weapon's own gear), id, slot, rarity and level now.
        private static TelemetryFields PieceFields(ItemInstance piece) => new TelemetryFields()
            .Add("item_uid", piece.Uid)
            .Add("item_id", piece.ItemId)
            .Add("slot", SlotName(piece.Slot))
            .Add("rarity", piece.Rarity.ToString())
            .Add("level", piece.Level);

        private static string SlotName(GearSlot slot)
        {
            switch (slot)
            {
                case GearSlot.Weapon:
                    return "weapon";
                case GearSlot.Armour:
                    return "armour";
                case GearSlot.Amulet:
                    return "amulet";
                default:
                    return "ring";
            }
        }

        // "damage:3|luck:1": the stats' ids and tiers, in the item's order.
        private string LineList(EfsunLine[] lines)
        {
            _lineList.Clear();
            for (int i = 0; lines != null && i < lines.Length; i++)
            {
                if (i > 0)
                    _lineList.Append('|');
                _lineList.Append(GearStatIds.Id(lines[i].Stat)).Append(':').Append(lines[i].Tier.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            return _lineList.ToString();
        }

        private void ReportSpent(string sink, string itemId, int amount)
        {
            _session.Emit("currency_spent", new TelemetryFields()
                .Add("currency", "forge_gold")
                .Add("sink", sink)
                .Add("item_id", itemId)
                .Add("amount", amount));
        }

        // The trip still open: the boot clock's where both ends read it, else the wall clock's, never less than the
        // monotonic clock's (BackgroundTrip).
        private double CurrentBackgroundGap()
        {
            return _inBackground
                ? BackgroundTrip.Seconds(_backgroundSince, _backgroundSinceUtc, _backgroundSinceBoot, _session.Clock)
                : 0.0;
        }

        // Includes a background gap still open when the run closes, which a later return then no longer adds.
        private double RunBackgroundSeconds()
        {
            return _backgroundSeconds + CurrentBackgroundGap();
        }

        private string CauseOf(RunOutcome outcome)
        {
            switch (outcome)
            {
                case RunOutcome.Victory:
                    return "cleared";
                case RunOutcome.Extracted:
                    return "extracted";
                default:
                    string killer = _killerId();
                    return string.IsNullOrEmpty(killer) ? "killed" : "killed_by:" + killer;
            }
        }

        private static string ResultName(RunOutcome outcome)
        {
            switch (outcome)
            {
                case RunOutcome.Victory:
                    return "victory";
                case RunOutcome.Extracted:
                    return "extracted";
                default:
                    return "defeat";
            }
        }

        // The rooms after the open map's stair, as open_map_swap names them: OpenPhaseRule.RoomAfter's kinds joined by "+".
        private static readonly string RoomsAfterSwapName = RoomsAfterSwapNames();

        private static string RoomsAfterSwapNames()
        {
            var names = new string[OpenPhaseRule.RoomsAfterCount];
            for (int i = 0; i < names.Length; i++)
                names[i] = RoomKindName(OpenPhaseRule.RoomAfter(i));
            return string.Join("+", names);
        }

        private static string RoomKindName(RoomKind kind)
        {
            switch (kind)
            {
                case RoomKind.Combat:
                    return "combat";
                case RoomKind.Forge:
                    return "forge";
                case RoomKind.Elite:
                    return "elite";
                case RoomKind.Boss:
                    return "boss";
                case RoomKind.Swarm:
                    return "swarm";
                default:
                    return "unknown";
            }
        }

        private static string HordeStateName(HordeState state)
        {
            switch (state)
            {
                case HordeState.Ramp:
                    return "ramp";
                case HordeState.Horde:
                    return "horde";
                case HordeState.Pressure:
                    return "pressure";
                case HordeState.Boss:
                    return "boss";
                default:
                    return "unknown";
            }
        }

        // A swarm room's two ride on the same event as the boss checkpoint, because they are the same decision asked in
        // a different room.
        private static string ChoiceName(CheckpointKind kind)
        {
            switch (kind)
            {
                case CheckpointKind.Extract:
                    return "extract";
                case CheckpointKind.Descend:
                    return "descend";
                default:
                    return "unknown";
            }
        }

        private static string OpenMapStepName(OpenMapMoment moment)
        {
            switch (moment)
            {
                case OpenMapMoment.Anvil:
                    return "anvil";
                case OpenMapMoment.Chest:
                    return "chest";
                case OpenMapMoment.Crate:
                    return "crate";
                case OpenMapMoment.Secret:
                    return "secret";
                case OpenMapMoment.ChallengeStarted:
                    return "challenge_start";
                case OpenMapMoment.ChallengeCleared:
                    return "challenge_clear";
                case OpenMapMoment.ChallengeWithdrew:
                    return "challenge_withdrawn";
                case OpenMapMoment.KeeperArrived:
                    return "keeper_arrived";
                case OpenMapMoment.KeeperFell:
                    return "keeper_fell";
                case OpenMapMoment.KeeperWithdrew:
                    return "keeper_withdrew";
                case OpenMapMoment.Bell:
                    return "bell";
                case OpenMapMoment.StairOpened:
                    return "stair_open";
                default:
                    return "unknown";
            }
        }

        private static string ChallengeStateName(ChallengeState state)
        {
            switch (state)
            {
                case ChallengeState.Ready:
                    return "ready";
                case ChallengeState.Running:
                    return "running";
                case ChallengeState.Cleared:
                    return "cleared";
                case ChallengeState.Withdrawn:
                    return "withdrawn";
                default:
                    return "unknown";
            }
        }

        private static string KeeperStateName(KeeperState state)
        {
            switch (state)
            {
                case KeeperState.Waiting:
                    return "waiting";
                case KeeperState.Patrolling:
                    return "patrolling";
                case KeeperState.Hunting:
                    return "hunting";
                case KeeperState.Fallen:
                    return "fallen";
                case KeeperState.Withdrawn:
                    return "withdrawn";
                default:
                    return "unknown";
            }
        }

        private static string RewardName(ChestRewardKind reward)
        {
            switch (reward)
            {
                case ChestRewardKind.Heal:
                    return "heal";
                case ChestRewardKind.Gold:
                    return "gold";
                default:
                    return "unknown";
            }
        }

        private static T Require<T>(T value, string name) where T : class
        {
            if (value == null)
                throw new ArgumentException($"RunTelemetryContext.{name} is required.", "context");
            return value;
        }

        private static string RequireId(string value, string name)
        {
            if (string.IsNullOrEmpty(value))
                throw new ArgumentException($"RunTelemetryContext.{name} is required.", "context");
            return value;
        }
    }

    // The hero's health as every event writes it: the current value beside the maximum, which health cards raise, so a
    // log reads health as a share wherever it reads it.
    internal static class HeroHealthFields
    {
        public static TelemetryFields AddHeroHealth(this TelemetryFields fields, float current, float maximum) =>
            fields.Add("hero_hp", (double)current).Add("hero_max_hp", (double)maximum);
    }
}
