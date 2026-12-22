using System;

namespace Cryptforge.Core
{
    // docs/75 section 9, the lead's first step (2026-12-17): the part of section 2's state the scene writes into a climb's
    // checkpoint (RunCheckpoint.State), as JsonUtility's object, at every gate behind development/resume.txt
    // (DevelopmentStart.Resume). Until the resume ships a field may be added or changed freely: the envelope's game version
    // already drops another build's checkpoint, and Version guards the layout within one build.
    //
    // docs/75 section 10 (step 2a): the run's state restored, not replayed. Each pure class captures its own part into a
    // section below and sets it back (its Resume.cs file): sums and clocks as they stood, floats by their bits (ClimbBits) so
    // the text round trip is exact, definitions by id. Public fields and arrays only: JsonUtility keeps no dictionaries,
    // properties or nulls (a section always exists; `held` says whether the run had one). Tools/CombatChecks'
    // ClimbRestoreTests proves them in the simulation.
    //
    // docs/75 section 11 (step 2b, version 3): the scene fills every section at the gate (CombatSetup.WriteClimbCheckpoint)
    // and reads them back as it resumes (CombatSetup.RestoreClimbState). Step 1's flat copies of the health, the bar and the
    // weapons are gone: healthState, staminaState and loadout hold them by their bits. The scene's own part is `chest` and
    // `placesNewFloors`.
    //
    // docs/75 section 13 (step 2d, version 4): `telemetry`, RunTelemetry's counters at the gate (RunTelemetry.CaptureClimb),
    // so a resumed run's run_end counts the whole climb and its first_death names the install's run.
    //
    // docs/75 section 16 (version 5): what the killed part did that only the run's end or a floor's clear reads - `feats`,
    // `counters`, the items a full bag melted - and `gates`, each gate's own deposit, so a resume banks what the profile's
    // file lost and telemetry says what the profile really took.
    [Serializable]
    public sealed class ClimbStateData
    {
        public const int CurrentVersion = 5;

        public int version = CurrentVersion;

        // RunState (RunState.CaptureClimb).
        public int experience;
        public int level;
        public int bonusUpgrades;
        public int upgradesApplied;
        public int gold;
        public int securedGold;

        // EncounterController: where the climb started and what the floors above it held.
        public int startFloor;
        public int roomsOnEarlierFloors;
        public int hallsOnEarlierFloors;
        // FoundryMap.OutworksChannelOpen at the gate (docs/75 section 4): shut at every gate, the Outworks' phase opening and
        // shutting it. A resume never sets the static; it refuses a checkpoint where this is true (docs/75 section 14).
        public bool outworksChannelOpen;
        // Whether the climb has the new floors placed (development/floors-4-5.txt, EncounterController.PlacesNewFloors): the
        // chain of floors below the gate. A resume under the other chain is refused.
        public bool placesNewFloors;

        // RunLoot: the loot stream's index and what the gates secured, by kind (RunLoot.CaptureClimb).
        public int lootMoments;
        public int[] securedMaterials = new int[0];
        public int[] securedBoosters = new int[0];
        // RunLoot: the first floor-1 boss's armour still owed, the floor whose clear was rolled last, and the items dropped.
        public bool lootGiftOwed;
        public int lootLastFloorCleared;
        public ItemData[] lootItems = new ItemData[0];

        // RunBank: what each gate of the climb secured, in order (RunBank.CaptureClimb), and the items a full bag melted, as
        // indices into lootItems.
        public GateData[] gates = new GateData[0];
        public int[] lootItemsMelted = new int[0];
        // The profile as the checkpoint was written: its revision (ProfileStore.RevisionInHand; one read back at a lower one is
        // an older copy) and the heroes unlocked in it, which that copy may lack (ClimbResumeRule, docs/75 section 16).
        public int profileRevision;
        public string[] unlockedHeroIds = new string[0];

        // The depth record when the run began, and the run's id (CombatSetup.RunId), which a resumed run keeps. A resume
        // writes no run_start but run_resume under this id (docs/75 section 12).
        public int deepestFloorClearedAtStart;
        public string runId = "";

        // Step 2a's sections, one a class (docs/75 section 10).
        public HeroStatsData heroStats = new HeroStatsData();
        public UpgradesData upgrades = new UpgradesData();
        public LoadoutData loadout = new LoadoutData();
        public HealthData healthState = new HealthData();
        public StaminaData staminaState = new StaminaData();
        public MotionData motion = new MotionData();
        // The run's skills in slot order: the scene's AbilityController slots (1-3); the simulation's skill 1, then its
        // skills 2 and 3.
        public AbilityData[] abilities = new AbilityData[0];
        public RelicData relic = new RelicData();
        public MomentumData momentum = new MomentumData();
        // The hero's dashes: the scene's one (AbilityController.Dash: Phase Dash or the Shield Rush); the simulation's Phase
        // Dash, Shield Rush and Ground Out, in that order.
        public DashData[] dashes = new DashData[0];
        public RetortData retort = new RetortData();
        // The Beaconkeeper's kindling: the scene's one, the simulation's one a slot.
        public KindleData[] kindles = new KindleData[0];
        // PitEruptionClock.Seconds: the pit's clock runs on across the gate.
        public int pitSecondsBits;
        public DropsData drops = new DropsData();
        public EncounterData encounter = new EncounterData();
        // The Ember Mines' field (AttackController's in the scene), where the run holds the weapon.
        public MinesData mines = new MinesData();
        // The scene's chests (ChestSpawner): their stream index and the counters. The simulation's stand-in is its own
        // (_chestIndex, _chestY), carried apart.
        public ChestData chest = new ChestData();
        // RunTelemetry's counters at the gate (docs/75 section 13); `held` false where the scene recorded nothing.
        public TelemetryData telemetry = new TelemetryData();
        // The hero unlocks' feats so far (UnlockFeats) and what the kit, the skills and the shared weapons did over the run
        // (run_end's keys; docs/75 section 16).
        public FeatsData feats = new FeatsData();
        public CountersData counters = new CountersData();

        // The trial of the day the climb is (docs/89); `held` false for a run of the player's own.
        public TrialData trial = new TrialData();

        // ModifiableStat's three sums (ModifiableStat.CaptureClimb).
        [Serializable]
        public sealed class StatData
        {
            public int flatBits;
            public int percentBits;
            public int factorBits = ClimbBits.Of(1f);
        }

        [Serializable]
        public sealed class HeroStatsData
        {
            public StatData maxHealth = new StatData();
            public StatData armor = new StatData();
            public StatData moveSpeed = new StatData();
            public StatData staminaBar = new StatData();
            public StatData luck = new StatData();
            public StatData difficulty = new StatData();
            public int guardBits;
        }

        // UpgradeService: each card's stacks and each tome's level by id, the evolutions taken by weapon id, the offers'
        // stream index and the counters. An offer open at the gate is drawn again at its index (offerOpen).
        [Serializable]
        public sealed class UpgradesData
        {
            public string[] stackIds = new string[0];
            public int[] stacks = new int[0];
            public int offersCreated;
            public bool offerOpen;
            public string[] tomeIds = new string[0];
            public int[] tomeLevels = new int[0];
            public string[] evolved = new string[0];
            public int booksGranted;
            public int evolutionsTaken;
            public int overlevelsTaken;
            public bool held;
            public bool sitting;
            public bool crowdOnly;
        }

        // WeaponLoadout: the slots in order, the tomes' global record (replayed onto a weapon picked up later) and the gear's
        // share factor.
        [Serializable]
        public sealed class LoadoutData
        {
            public WeaponData[] slots = new WeaponData[0];
            public int[] globalStats = new int[0];
            public int[] globalOperations = new int[0];
            public int[] globalAmountBits = new int[0];
            public int targetShareFactorBits = ClimbBits.Of(1f);
        }

        // One slot: its weapon's id and level, and its WeaponRuntime - each stat's sums, the clock, the crit stream's index,
        // the seed and the counters.
        [Serializable]
        public sealed class WeaponData
        {
            public string weaponId = "";
            public int level;
            public StatData damage = new StatData();
            public StatData attackSpeed = new StatData();
            public StatData range = new StatData();
            public StatData critChance = new StatData();
            public StatData pulseDamage = new StatData();
            public StatData critSplash = new StatData();
            public StatData killBurst = new StatData();
            public StatData area = new StatData();
            public int cooldownBits;
            public int gateBossShareBits;
            public int eliteShareBits;
            public int seed;
            public int attacksMade;
            public int pulsesFired;
            public int splintersFired;
            public int killBurstsFired;
            public int minesLaid;
            public int minesBurst;
            public bool lastStrikeCritical;
            public bool lastStrikePrimed;
            public int lastLandingBits;
        }

        [Serializable]
        public sealed class HealthData
        {
            public int maximumBits;
            public int currentBits;
            public int damageReductionBits;
            public int wardBits;
            public bool guarded;
            public int healingReceivedBits = ClimbBits.Of(1f);
        }

        [Serializable]
        public sealed class StaminaData
        {
            public int barBits;
            public int currentBits;
        }

        // HeroMotion: where the hero stood and its walk.
        [Serializable]
        public sealed class MotionData
        {
            public int xBits;
            public int yBits;
            public int speedBits;
        }

        // One AbilityRuntime: its kind (checked on the restore), the gear's cooldown, what is left of it, the effect's
        // seconds and the uses.
        [Serializable]
        public sealed class AbilityData
        {
            public bool held;
            public int kind;
            public int cooldownBits;
            public int remainingBits;
            public int activeLeftBits;
            public int usesMade;
        }

        [Serializable]
        public sealed class RelicData
        {
            public bool held;
            public string relicId = "";
            public bool secondWindSpent;
            public int triggers;
        }

        // The Riftblade's Quicksilver Stride (MomentumState).
        [Serializable]
        public sealed class MomentumData
        {
            public bool held;
            public int walkedBits;
            public int sinceSpentBits;
            public int spent;
        }

        // A HeroDash: Phase Dash's, or a kit's.
        [Serializable]
        public sealed class DashData
        {
            public bool held;
            public int travelLeftBits;
            public int guardLeftBits;
            public bool guarded;
            public int headingXBits;
            public int headingYBits;
            public int dashes;
        }

        // The Bastion's halo bank (RetortState).
        [Serializable]
        public sealed class RetortData
        {
            public bool held;
            public int bankBits;
            public int bankedBits;
            public int flares;
        }

        // The Beaconkeeper's kindling (KindleState): the stacks and the shots. Its target is an enemy, gone with its floor.
        [Serializable]
        public sealed class KindleData
        {
            public bool held;
            public int stacks;
            public int kindledShots;
        }

        // GroundDrops: the next drop's serial, the magnet's first serial and the two reaches. The drops themselves are swept
        // at the gate.
        [Serializable]
        public sealed class DropsData
        {
            public int added;
            public int magnetFrom;
            public int pickupRadiusBits;
            public int magnetRadiusBits;
        }

        // EmberMineField: the mines laid over the climb (the next spot's turn), expired and replaced. None lies at a gate.
        [Serializable]
        public sealed class MinesData
        {
            public bool held;
            public int laid;
            public int expired;
            public int replaced;
        }

        // EncounterProgress: the encounters begun over the climb and the last one's clock.
        [Serializable]
        public sealed class EncounterData
        {
            public int encounterNumber;
            public int hitsTaken;
            public int elapsedBits;
            public bool cleared;
            public int waitedBits;
        }

        // ChestSpawner at the gate: the chests placed over the climb (the index the seed decides each one's reward and book
        // by), and the chests opened and the books they held. A chest left closed at the gate is not kept (docs/75 section
        // 11): the resumed floor's first room places its own at once.
        [Serializable]
        public sealed class ChestData
        {
            public bool held;
            public int index = -1;
            public int opened;
            public int booksTaken;
        }

        // RunTelemetry at the gate (docs/75 section 13): what run_end counts over the whole run, the floor's time since the
        // last floor_complete, the install's run number (first_death's lifetime_run) and the offer it reported last if that
        // offer is still open. Times are doubles by their bits (ClimbBits.OfDouble), so the text round trip is exact.
        [Serializable]
        public sealed class TelemetryData
        {
            public bool held;
            public int kills;
            public int floorsCompleted;
            public int roomsCompleted;
            public int floorRoomsCompleted;
            public int hordeKills;
            public long activeBits;
            public long choiceBits;
            public long pauseBits;
            public long backgroundBits;
            public long floorActiveBits;
            public long floorChoiceBits;
            public long floorPauseBits;
            public bool burnSeen;
            public int burnKills;
            public int burnSpreads;
            public int bleedsOpened;
            public int bleedKills;
            public int dashTurned;
            public int dashSlamsTurned;
            public long dashHoldBits;
            public int[] skillUses = new int[0];
            // run_start's lifetime_run; lifetimeRunKnown false where it was null (no install counters).
            public bool lifetimeRunKnown;
            public long lifetimeRun;
            // The open offer's index (UpgradeOffer.Index) whose upgrade_offered the killed launch already wrote; -1 for none.
            public int offerReported = -1;
        }

        // The hero unlocks' feats (UnlockFeats.CaptureClimb).
        [Serializable]
        public sealed class FeatsData
        {
            public int slamsTaken;
            public int threeKillStrikes;
            public int swiftElites;
        }

        // What the hero's kit (HeroKits), its skills (AbilityController), the shared weapons (SharedWeaponsKit) and Mirror
        // Riposte did over the run, each for run_end alone: nothing in the fight reads them. What a state class already
        // carries is not here (the retort's flares, the kindled shots).
        [Serializable]
        public sealed class CountersData
        {
            public int passiveKills;
            public int armourPreventedBits;
            public int retortDealtBits;
            public int arcJumps;
            public int arcDealtBits;
            public int overclockSecondsBits;
            public int kindleDealtBits;
            public int marks;
            public int markDealtBits;
            public int markedKills;

            public int kitSkillDealtBits;
            public int retortCashedBits;
            public int barrageShells;
            public int barrageHits;
            public int barrageDealtBits;
            public int anchorDealtBits;
            public int flareDealtBits;
            public int dashesMade;

            public int anvilDazed;
            public int anvilDazeSecondsBits;
            public int lancePierced;
            public int minesLaid;
            public int minesBurst;
            public int mineCaught;

            public int riposteTurned;
        }

        // The run's DailyTrial as it began - never read again from the calendar, so a climb resumed after midnight, or by a
        // build whose calendar moved, goes on with the trial it is - and how far its goal had come (TrialProgress).
        [Serializable]
        public sealed class TrialData
        {
            public bool held;
            public int day;
            public string kindId = "";
            public int goal;
            public int target;
            public int value;
            public bool met;
        }

        // One gate's deposit: its floor, what the run secured there, and whether the profile took it (false for a gate banked
        // before a kill, whose floor was replayed: the killed part's deposit stands).
        [Serializable]
        public sealed class GateData
        {
            public int floor;
            public bool banked;
            public int gold;
            public int[] materials = new int[0];
            public int[] boosters = new int[0];
        }

        // An ItemDrop: its template's id and name, slot, rarity, first lines, floor and source, and the loot moment it
        // dropped at (the profile's climb ledger counts them).
        [Serializable]
        public sealed class ItemData
        {
            public int moment;
            public string itemId = "";
            public string displayName = "";
            public int slot;
            public int rarity;
            public int[] lineStats = new int[0];
            public int[] lineTiers = new int[0];
            public int floor;
            public int source;
        }
    }

    // A float as its bits and back (docs/75 section 10): JsonUtility writes a float as text, the bits as an integer, so the
    // checkpoint's round trip is exact.
    public static class ClimbBits
    {
        public static int Of(float value) => BitConverter.SingleToInt32Bits(value);
        public static float Float(int bits) => BitConverter.Int32BitsToSingle(bits);
        // A counter and a sum of a run's as a checkpoint holds them (docs/75 section 16): neither can be below 0.
        public static int Count(int count) =>
            count >= 0 ? count : throw new ArgumentOutOfRangeException(nameof(count), "a counter below 0");
        public static float Sum(int bits)
        {
            float sum = Float(bits);
            if (float.IsNaN(sum) || float.IsInfinity(sum) || sum < 0f)
                throw new ArgumentOutOfRangeException(nameof(bits), "a sum that is no run's");
            return sum;
        }
        // A double the same way (docs/75 section 13: telemetry's seconds), as a long JsonUtility writes as an integer.
        public static long OfDouble(double value) => BitConverter.DoubleToInt64Bits(value);
        public static double Double(long bits) => BitConverter.Int64BitsToDouble(bits);
    }
}
