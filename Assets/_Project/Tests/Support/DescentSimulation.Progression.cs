using System;
using Cryptforge.Combat;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/67's progression and time pressure in the foundry simulation (research, 2026-12-06): the lever
    // (FoundryLevers.Progression, the scene's development/progression.txt), the pilots the owner's session asked for
    // (FoundryLevers.ProgressionPilot: the farmer, the no-pickup rusher, the slow human) and the floor's accounting the
    // research reads (FoundryLevers.CountsProgression). Each off by default: a run without them plays and reports exactly what
    // it did before this file (the default batch is byte-identical, docs/67 section 9).
    internal static partial class DescentSimulation
    {
        // How a docs/67 pilot walks on top of its cohort's habits (AutopilotCohort): research only, never the scene's
        // autopilot, which keeps the cohorts.
        internal sealed class ProgressionPilot
        {
            public string Name = "cohort";
            // It never walks to a drop: no detour on the way to a hall and no walk to a drop in sight - it picks up only what
            // lies where its feet pass (the kite, the walk). With the first-card cohort, docs/67's no-pickup rusher.
            public bool NoPickup;
            // The slow human: at every marked hall it stays this many seconds from the hall's marking - fighting the horde
            // where it stands, gathering what drops lie near (unless NoPickup) - before it walks there; or, with LingerBudget
            // above 0, that many seconds a floor shared among the floor's marked halls (floor 1's four, a later floor's three).
            public float LingerSeconds;
            public float LingerBudget;
            // The farmer: at the last marked hall before the gate it stays - fighting the horde, gathering the drops - while
            // the hero's health is at least FarmHealth of its maximum and, with FarmUntilClock above 0, the floor's clock is
            // under it; then it leaves for the hall, and the gate after it. 0 is no farm.
            public float FarmHealth;
            public float FarmUntilClock;
            // A farmer gathers every drop within this reach while it farms (DescentSimulation.PilotDropDetour's 4 otherwise).
            public float FarmDropReach = 8f;

            public bool Farms => FarmHealth > 0f;
        }

        internal sealed partial class FoundryLevers
        {
            // docs/67's lever: the danger curve, the horde's pay past the clock, the overlevel and the sweep's share
            // (ProgressionLever). Null - the default - is today's game.
            public ProgressionLever Progression;
            // docs/67's pilots (ProgressionPilot); null is the cohort's own walk.
            public ProgressionPilot ProgressionPilot;
            // docs/67's accounting: each level's floor second, the offers by their number of cards, the levels left without
            // an offer, the droughts. Off, as every other report runs; accounting only, nothing played moves.
            public bool CountsProgression;
            // docs/67 section 14's rejected variant (research only, never the scene): with the lever, the gate boss's reveal
            // pulls every drop still lying to the hero, beside the magnet.
            public bool RevealPullsDrops;
        }

        internal sealed partial class FoundryResult
        {
            // docs/67's accounting (FoundryLevers.CountsProgression, or a lever or pilot of docs/67). The floor's level-ups,
            // each event once - several levels at once (a sweep) are one event - and of the stretches between them (from
            // the floor's first second, to its end) the longest, and the longest in which the hero kept killing at
            // DroughtKillRate a second or more: a drought the owner felt.
            public int LevelUps;
            public float LongestGap = -1f;
            public float LongestDrought = -1f;
            public int LongestDroughtKills;
            public float LongestDroughtFrom = -1f;
            // The level-up offers by their number of cards (0-3), and the levels left without one at the floor's end - the
            // owner's levels 58-62.
            public int[] OffersByCards = new int[4];
            public int StuckLevels;
            // Overlevel picks on this floor and champions walked in (the picks at the gate are PicksAtGate, docs/65's).
            public int Overlevels;
            public int Champions;
            // The farmer's stay at the last hall before the gate: the floor's clock as it began and as it ended, the seconds
            // stayed, the hero's level and health share as it left; -1 where it never farmed. The slow human's lingering, in
            // seconds over the floor.
            public float FarmFromClock = -1f;
            public float FarmToClock = -1f;
            public float FarmSeconds;
            public int FarmFromLevel = -1;
            public int FarmToLevel = -1;
            public int FarmKneeLevel = -1;
            public float FarmToHealth = -1f;
            public float LingerTotal;
            // The highest danger rank (FloorDanger.Level) the floor's horde walked in at, with the lever; -1 without.
            public int DangerAtEnd = -1;
        }

        // A drought is a stretch of the floor with this many kills a second or more and no level-up (docs/67 section 6).
        public const float DroughtKillRate = .5f;

        private sealed partial class FoundryRun
        {
            private float _lastLevelUpAt;
            private int _killsAtLastLevelUp;
            private bool _farmEnded;
            private int _progressionFloor = -1;

            private bool CountsProgression =>
                _levers.CountsProgression || _levers.Progression != null || _levers.ProgressionPilot != null;

            private FloorDanger Danger => _levers.Progression?.Danger;

            // The constructor's hook, after the floor is entered: the accounting's listeners (nothing without it).
            private void BeginProgression()
            {
                if (!CountsProgression)
                    return;
                _run.LevelChanged += NoteLevelUp;
                _upgrades.OfferChanged += NoteOffer;
            }

            // A floor's own accounting begins at its first event: the floor's number differs from the last one counted (every
            // floor of the climb has its own, and Finish forgets the last).
            private void ProgressionFloor()
            {
                _progressionFloor = _floor.FloorNumber;
                _lastLevelUpAt = 0f;
                _killsAtLastLevelUp = 0;
                _farmEnded = false;
            }

            private void NoteLevelUp()
            {
                if (_progressionFloor != _floor.FloorNumber)
                    ProgressionFloor();
                CloseGap(FloorTime);
                _result.LevelUps++;
            }

            // The stretch since the last level-up closes at `at`: the longest kept, and the longest the hero killed through.
            private void CloseGap(float at)
            {
                float gap = at - _lastLevelUpAt;
                int kills = FloorKills - _killsAtLastLevelUp;
                if (gap > _result.LongestGap)
                    _result.LongestGap = gap;
                if (kills >= gap * DroughtKillRate && gap > _result.LongestDrought)
                {
                    _result.LongestDrought = gap;
                    _result.LongestDroughtKills = kills;
                    _result.LongestDroughtFrom = _lastLevelUpAt;
                }
                _lastLevelUpAt = at;
                _killsAtLastLevelUp = FloorKills;
            }

            private void NoteOffer()
            {
                UpgradeOffer offer = _upgrades.CurrentOffer;
                if (offer == null)
                    return;
                _result.OffersByCards[Math.Min(3, offer.Choices.Count)]++;
            }

            // Finish's hook: the last stretch closed, the levels no offer answers, the floor's overlevels and the danger's rank.
            private void NoteProgressionFinish()
            {
                if (!CountsProgression)
                    return;
                if (_progressionFloor != _floor.FloorNumber)
                    ProgressionFloor();
                CloseGap(FloorTime);
                // Levels no offer answers while the run goes on (a run that ended - a death, the finale walked out of - leaves
                // its last sweep's levels unanswered, which no player would see).
                _result.StuckLevels = !_run.HasEnded && _upgrades.CurrentOffer == null ? Math.Max(0, _run.PendingUpgrades) : 0;
                _result.Overlevels = _upgrades.OverlevelsTaken - _overlevelsBefore;
                _overlevelsBefore = _upgrades.OverlevelsTaken;
                _progressionFloor = -1;
            }

            private int _overlevelsBefore;

            // ---------------------------------------------------------------------------------------------------------
            // The horde under the lever
            // ---------------------------------------------------------------------------------------------------------

            // Whether a horde enemy walking in now pays its experience: always under the lever, else HordeClock's rule.
            private bool HordePaysNow => Danger != null ? Danger.Pays(HordeClockNow) : HordeClock.PaysExperience(HordeClockNow);

            // Whether this spawn walks in as a champion (FloorDanger.IsChampion): never without the lever.
            private bool HordeChampion(HordeDirector.Spawn spawn)
            {
                if (Danger == null)
                    return false;
                // The highest rank the floor's horde walked in at (FloorDanger.Level), for the report.
                int rank = Danger.Level(_horde.DangerSeconds);
                if (rank > _result.DangerAtEnd)
                    _result.DangerAtEnd = rank;
                if (!Danger.IsChampion(spawn.Ordinal, _horde.DangerSeconds))
                    return false;
                _result.Champions++;
                return true;
            }

            // A champion's multipliers and pay; 1 and the pay itself without the lever.
            private float ChampionHealthNow(bool champion) => Danger != null ? Danger.ChampionHealthOf(champion) : 1f;
            private float ChampionDamageNow(bool champion) => Danger != null ? Danger.ChampionDamageOf(champion) : 1f;
            private int ChampionPay(int paid, bool champion) => Danger != null ? Danger.Experience(paid, champion) : paid;

            // CombatSetup.OnFloorCleared's sweep: whole, or the lever's share of the experience (GroundDrops.CollectAll), the
            // gate's magnet taken away first.
            private int SweepDrops()
            {
                if (_levers.Progression == null)
                    return _drops.CollectAll();
                _drops.SetMagnet(0f);
                return _drops.CollectAll(_levers.Progression.SweepExperienceShare);
            }

            // docs/67's magnet (ProgressionLever.MagnetRadius, 2026-12-07), EncounterController.SpawnWave's: as the gate boss
            // walks out the hero's reach widens to the magnet's until the floor's sweep (SweepDrops); any other wave - a hall's,
            // the gate wait's siege - keeps the hero's own. With FoundryLevers.RevealPullsDrops (research only) the boss's
            // reveal also pulls every drop still lying to the hero. Nothing without the lever.
            private void GateMagnet(bool atGate)
            {
                ProgressionLever lever = _levers.Progression;
                if (lever == null)
                    return;
                _drops.SetMagnet(atGate ? lever.MagnetRadius : 0f);
                if (atGate && _levers.RevealPullsDrops)
                    _result.DropsCollected += _drops.CollectAll();
            }

            // ---------------------------------------------------------------------------------------------------------
            // The pilots
            // ---------------------------------------------------------------------------------------------------------

            // Whether the pilot walks to drops at all (ProgressionPilot.NoPickup): always without a docs/67 pilot.
            private bool PilotPicksUp => _levers.ProgressionPilot == null || !_levers.ProgressionPilot.NoPickup;

            // Whether the pilot stays where it is rather than walk to the marked hall this frame (DecideLinger, at the head of
            // PilotGoal): it holds off the hall's circle meanwhile (Encounter reads _lingering), as a player steers round it.
            private bool _lingering;

            private bool PilotLingers() => _lingering;

            // PilotGoal's hook, every frame the pilot steers: nothing without a docs/67 pilot.
            private void DecideLinger()
            {
                if (_levers.ProgressionPilot != null)
                    _lingering = Lingers();
            }

            // The farmer at the last hall before the gate, the slow human at every hall.
            private bool Lingers()
            {
                ProgressionPilot pilot = _levers.ProgressionPilot;
                if (pilot == null || !_roomSiteOpen)
                    return false;
                if (_progressionFloor != _floor.FloorNumber)
                    ProgressionFloor();
                int room = _siteStep.RoomIndex;
                bool last = room + 1 < _floor.Kinds.Length && _floor.Kinds[room + 1] == RoomKind.Boss;
                if (pilot.Farms && last)
                {
                    if (_farmEnded)
                        return false;
                    float clock = _horde != null ? _horde.Seconds : FloorTime;
                    bool stays = _heroHealth.Current >= _heroHealth.Maximum * pilot.FarmHealth &&
                                 (pilot.FarmUntilClock <= 0f || clock < pilot.FarmUntilClock);
                    if (_result.FarmFromClock < 0f)
                    {
                        _result.FarmFromClock = clock;
                        _result.FarmFromLevel = _run.Level;
                    }
                    // The level as the stay crosses the overrun's moment (HordeClock.TargetSeconds), for its levels a minute past it.
                    if (_result.FarmKneeLevel < 0 && clock >= HordeClock.TargetSeconds)
                        _result.FarmKneeLevel = _run.Level;
                    if (stays)
                    {
                        _result.FarmSeconds += Step;
                        return true;
                    }
                    _farmEnded = true;
                    _result.FarmToClock = clock;
                    _result.FarmToLevel = _run.Level;
                    _result.FarmToHealth = _heroHealth.Current / Math.Max(1f, _heroHealth.Maximum);
                    return false;
                }
                float linger = pilot.LingerBudget > 0f ? pilot.LingerBudget / Math.Max(1, MarkedHalls()) : pilot.LingerSeconds;
                if (linger > 0f && _siteWait < linger)
                {
                    _result.LingerTotal += Step;
                    return true;
                }
                return false;
            }

            // The floor's marked halls: its halls and elites as the levers shape it, less the first, which opens round the hero.
            private int MarkedHalls()
            {
                int halls = 0;
                for (int i = 0; i < _floor.Kinds.Length; i++)
                    if (_floor.Kinds[i] == RoomKind.Combat || _floor.Kinds[i] == RoomKind.Elite)
                        halls++;
                return Math.Max(0, halls - 1);
            }

            // While the pilot lingers or farms, the drops it gathers: within the farmer's reach while it farms, the careful
            // pilot's detour reach otherwise.
            private float PilotDropReach =>
                _levers.ProgressionPilot != null && _levers.ProgressionPilot.Farms && !_farmEnded && _roomSiteOpen
                    ? _levers.ProgressionPilot.FarmDropReach
                    : PilotDropDetour;
        }
    }
}
