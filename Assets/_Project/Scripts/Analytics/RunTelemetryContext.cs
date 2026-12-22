using System;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Analytics
{
    // Everything one run's recorder observes, gathered by the composition root. Plain fields so the scene can fill it in
    // one place; RunTelemetry copies and validates them once, so a later change here never reaches a recorder.
    public sealed class RunTelemetryContext
    {
        public TelemetrySession Session;
        public RunState Run;
        public RunPause Pause;
        public RunChoices Choices;
        public UpgradeService Upgrades;
        public ForgeService Forge;
        public CheckpointService Checkpoint;
        // The Relic Forge's shop; null when a test or scene has no forge. It sells relics alone: the weapon rack is gone
        // (docs/63).
        public RelicShop Relics;
        // The run's loot and the Anvil (docs/54); either may be null, and a run without them writes none of their lines.
        public Economy.RunLoot Loot;
        // The run's bank, made before the recorder: the run_bank lines are what the profile really took (docs/75 section 16).
        // Null in a test without one, whose lines are the run's own numbers.
        public Economy.RunBank Bank;
        public Anvil Anvil;

        // Stable content ids of the run's loadout. RelicId is null when no relic is equipped. AbilityId is skill 1's, the
        // hero's own; SkillTwoId and SkillThreeId the skills the run carries in slots 2 and 3 (docs/57: forged at the Forge,
        // or development/skills.txt), null for a slot it does not carry.
        public string HeroId;
        public string WeaponId;
        public string RelicId;
        public string AbilityId;
        public string SkillTwoId;
        public string SkillThreeId;

        // PlayerProfile.Gold and DeepestFloorCleared as they were when the run started.
        public int ForgeGold;
        public int DeepestFloorCleared;
        // RunState.Seed, recorded so the run's offers can be reproduced from the log.
        public int Seed;
        // The floor the run begins on: 1 (or 0, read as 1), or the deeper map the player chose (MapChoiceView); run_start
        // writes it as start_floor only when it is deeper than 1.
        public int StartFloor;
        // docs/65 B4a: the open map's layout key ("A", "B", "C") a run plays on (development/open-map.txt), or null on the
        // court; run_start writes it as open_map only when there is one.
        public string OpenMap;
        // docs/66 M1: the new floor a run plays floor 1 on ("choir", "observatory"; development/new-floor.txt), or null;
        // run_start writes it as new_floor only when there is one.
        public string NewFloor;
        // docs/89: the kind of the trial of the day the run is (development/daily.txt), or null for a run of the player's own;
        // run_start writes it as trial only when there is one.
        public string TrialId;
        // docs/71 M3: on a run with the new floors placed (development/floors-4-5.txt), the id of the floor in play (the
        // encounter's), read as the run ends: run_start writes floors_placed and run_end floor_id only when it is set; null on
        // every other run.
        public Func<string> FloorId;
        // What the run wears (docs/54 phase 5): run_start writes gear_power and gear_levels when it wears anything that
        // changes the run (GearLoadout.IsEmpty false); null or empty for an ungeared run, whose run_start keeps its keys.
        public GearLoadout Gear;
        // The difficulty tier the run is played on (docs/54 section 21): run_start writes it as tier when it is not Forged.
        public DifficultyTier Tier;

        // The id of the enemy that last hit the hero, or null; read once when a defeat ends the run.
        public Func<string> KillerId;
        // The hero's current and maximum health, read together wherever an event reports health, so a log can read it as a
        // share of a maximum that health cards raise.
        public Func<float> HeroHealth;
        public Func<float> HeroMaximumHealth;
        // Pulses the hero's weapons have fired, for run_end: every slot's in category mode (RunTelemetry.PulsesFired).
        // Optional: a scene without a pulse reports none.
        public Func<int> Pulses;
        // docs/46's Riftblade (behind development/nix.txt): Quicksilver Stride's primed crits spent so far (MomentumState.
        // Spent), for run_end's momentum_crits; null for every hero without the passive, whose run_end keeps its keys.
        public Func<int> MomentumCrits;
        // docs/69's new heroes (behind development/bastion.txt, voltwright.txt and beaconkeeper.txt): writes run_end's keys
        // for the kit's hero - the retort's, the arcs' or the beacon's - last; null for every other hero, whose run_end keeps
        // its keys.
        public Action<TelemetryFields> HeroKitKeys;
    }
}
