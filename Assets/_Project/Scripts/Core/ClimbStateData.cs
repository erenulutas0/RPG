using System;

namespace Cryptforge.Core
{
    // docs/75 section 9, the lead's first step (2026-12-17): the part of section 2's state the scene writes into a climb's
    // checkpoint (RunCheckpoint.State), as JsonUtility's object. Written at every gate behind development/resume.txt
    // (DevelopmentStart.Resume); nothing reads it back yet. The restore is the next step, and until it ships a field may be
    // added or changed freely: the envelope's game version already drops another build's checkpoint, and Version guards the
    // layout within one build.
    [Serializable]
    public sealed class ClimbStateData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;

        // RunState.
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
        // FoundryMap.OutworksChannelOpen (docs/75 section 4): a static, so a resumed process must be told.
        public bool outworksChannelOpen;

        // The hero's health and stamina at the gate (there is no heal at the gate).
        public float health;
        public float maximumHealth;
        public float stamina;

        // The weapon loadout's slots in order: each weapon's id and level (empty on the legacy hall's single weapon).
        public string[] weaponIds = new string[0];
        public int[] weaponLevels = new int[0];

        // RunLoot: the loot stream's index and what the gates secured, by kind.
        public int lootMoments;
        public int[] securedMaterials = new int[0];
        public int[] securedBoosters = new int[0];

        // RunBank's ledger, so the run's end does not deposit twice (RunBank.RestoreLedger).
        public int bankDeposited;
        public int[] materialsDeposited = new int[0];
        public int[] boostersDeposited = new int[0];

        // The depth record when the run began, and the run's telemetry id (a resume writes a continue event, not run_start).
        public int deepestFloorClearedAtStart;
        public string runId = "";
    }
}
