using System;

namespace Cryptforge.Progression.Achievements
{
    // docs/73 task 50: the one body between what a run did and the engine's events. Its two front-ends hand it a run's
    // moments in the order they happened - the game's telemetry lines (AchievementTelemetry: the phone, a device pull, the
    // closed test's report) and the simulation's record of a run (Tools/CombatChecks' AchievementRecord) - and it writes
    // the events: the kind, the subject, the tags, the floor, the run's sequence and its game time, the same for both. So
    // the same catalogue counts the same way on the phone, in the simulation and in the report.
    //
    // A front-end calls only the moments its source holds. A moment a source cannot tell is left out, never guessed: a
    // condition that needs one ("no harm from the boss") is granted only on a boss kill that says the harm was read
    // (AchievementCatalogue.HarmRead), so a source without it never grants it.
    public sealed partial class AchievementRunFeed
    {
        // HazardResolved's subject for the foundry pit's spill (PitEruptionRule).
        public const string Pit = "pit";
        // ExtractCompleted's subjects: the gate's Extract, and walking out of the Final Swarm.
        public const string Gate = "gate";
        public const string Swarm = "swarm";
        // RunEnded's subjects.
        public const string Death = "death";
        public const string End = "end";

        private readonly Action<AchievementEvent> _sink;
        private readonly bool _relic;
        private readonly bool _partial;
        private long _sequence;
        private long _gameMs;
        private int _eruptions;

        public string RunId { get; }
        public string HeroId { get; }
        // The floor in play: its number in the climb (0 before the first) and its id.
        public int Floor { get; private set; }
        public string FloorId { get; private set; }
        // The events written so far: the run's last sequence number.
        public long Sequence => _sequence;

        // relic: the run carries a relic (run_start's relic_id), so an extract is "with a relic equipped".
        // partial: the run's beginning is not in the source, so what it did "never in the run" is not known (the engine refuses
        // a run-wide "none of X" on its events).
        public AchievementRunFeed(string runId, string heroId, bool relic, Action<AchievementEvent> sink, bool partial = false)
        {
            if (string.IsNullOrEmpty(runId))
                throw new ArgumentException("A run needs its id.", nameof(runId));
            RunId = runId;
            HeroId = heroId;
            _relic = relic;
            _partial = partial;
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }

        public void Started(long gameMs) => Write(AchievementEvents.RunStarted, gameMs);

        // A floor begins (its first room, or a resumed floor played again from its start): the floor's counters end here.
        public void EnteredFloor(int floor, string floorId, long gameMs)
        {
            Floor = floor;
            FloorId = floorId;
            Write(AchievementEvents.FloorEntered, gameMs, floorId);
        }

        public void TookAltar(long gameMs) => Write(AchievementEvents.AltarTaken, gameMs);

        public void OpenedChest(long gameMs) => Write(AchievementEvents.ChestOpened, gameMs);

        public void UsedForge(long gameMs) => Write(AchievementEvents.ForgeUsed, gameMs);

        public void Cast(string abilityId, long gameMs) => Write(AchievementEvents.AbilityCast, gameMs, abilityId);

        // A level-up's card taken, and its stacks after the pick.
        public void Picked(string upgradeId, long stacks, long gameMs) =>
            Write(AchievementCatalogue.UpgradeSelected, gameMs, upgradeId, value: stacks);

        // One spill of the pit: what it felled (one group an eruption), and whether it burnt the hero.
        public void Erupted(int killed, bool heroBurnt, long gameMs)
        {
            _eruptions++;
            Write(AchievementEvents.HazardResolved, gameMs, Pit, group: Pit + _eruptions.ToString(System.Globalization.CultureInfo.InvariantCulture),
                value: Math.Max(0, killed));
            if (heroBurnt)
                Write(AchievementEvents.PlayerDamaged, gameMs, Pit, tags: new[] { "hazard" });
        }

        // An enemy felled by a burn tick (BurnStatus.BurnKill).
        public void BurnKill(string enemy, long gameMs) => Write(AchievementEvents.EnemyKilled, gameMs, enemy, tags: new[] { "by_burn" });

        // The gate boss's own blows on the hero (its strikes or its slam), for a source that reads them.
        public void HurtByBoss(long gameMs) => Write(AchievementEvents.PlayerDamaged, gameMs, tags: new[] { "boss" });

        // A slam of the gate boss that landed on the hero.
        public void Slammed(string bossId, long gameMs) => Write(AchievementCatalogue.SlamHit, gameMs, bossId);

        // The gate boss felled. harmRead: the source read the boss's blows on the hero (HurtByBoss, Slammed) through the
        // fight, so "no harm from it" can be judged.
        public void FelledBoss(string bossId, bool harmRead, long gameMs) =>
            Write(AchievementEvents.BossKilled, gameMs, bossId, tags: harmRead ? new[] { AchievementCatalogue.HarmRead } : null);

        // The run's active seconds so far (whole seconds).
        public void Survived(double seconds, long gameMs) => Write(AchievementEvents.Survived, gameMs, value: Whole(seconds));

        public void ClearedFloor(long gameMs) => Write(AchievementEvents.FloorCompleted, gameMs, FloorId);

        // Walking out of the Final Swarm after seconds in it.
        public void WalkedOut(double seconds, long gameMs) => Write(AchievementEvents.ExtractCompleted, gameMs, Swarm, value: Whole(seconds));

        // The gate's Extract: tagged with the run's relic, and "under_quarter" below a quarter of the hero's health.
        public void Extracted(bool underQuarter, long gameMs)
        {
            string[] tags = _relic && underQuarter ? new[] { "relic", "under_quarter" }
                : _relic ? new[] { "relic" }
                : underQuarter ? new[] { "under_quarter" }
                : null;
            Write(AchievementEvents.ExtractCompleted, gameMs, Gate, tags: tags);
        }

        public void Evolved(long gameMs) => Write(AchievementEvents.WeaponEvolved, gameMs);

        public void Ended(bool died, long gameMs) => Write(AchievementEvents.RunEnded, gameMs, died ? Death : End);

        // Whole seconds, read at the telemetry's three decimals (TelemetryJson.Number) first: a clock of 1/60 s float steps lands
        // a hair under a whole second (66.99997), which a line writes as 67.000, so both front-ends read 67.
        private static long Whole(double seconds) =>
            double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0 ? 0 : (long)Math.Floor(Math.Round(seconds, 3));

        // Game time never runs back within a run, so a window reads the run's own order.
        private void Write(string kind, long gameMs, string subject = null, string group = null, long value = 0, string[] tags = null)
        {
            _gameMs = Math.Max(_gameMs, gameMs);
            _sink(new AchievementEvent(kind, RunId, ++_sequence, _gameMs, HeroId, FloorId, subject, null, group, value, tags, _partial));
        }
    }
}
