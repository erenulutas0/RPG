using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using Cryptforge.Progression.Trials;

namespace Cryptforge.Tests
{
    // The foundry's horde floor, as an opt-in beside the Descent (docs/41 steps 2 and 5): floor 1 of the scene's foundry
    // played by the scene's development autopilot, at 60 Hz, through the game's own pure rules. Nothing here is reached
    // by DescentSimulation.Run, so every number the hall arena and the Descent pin stays what it was.
    //
    // What it mirrors, frame by frame, in the scene's order: HeroMovementInput (-60) walks the hero on the steer the
    // autopilot held last frame; EncounterController (-50) steps the node wave's pack, then the horde's pack and its
    // HordeDirector, picks up the drops where the hero stands, waits for a marked hall to be reached, holds the opened gate,
    // runs the forge's transition and the advance delay; WardenSlamService (-40) marks, lands the blow and holds the gate
    // boss's weapon before anything attacks; then the default-order scripts: the hero's AttackController (every weapon in
    // slot order, Ember Memory on each strike), its AbilityController's cooldown, every enemy's AttackController, the burns,
    // AltarService, PitEruptionService, the chest, and DevelopmentAutopilot, which fires the ability and chooses next
    // frame's steer. An offer that opens is answered at the frame's end with the autopilot's own card score, and the frame
    // after it the hero stands, as the scene's autopilot releases the stick while a panel is open. The boss's arrival holds
    // the encounter, and every AttackController with it, for BossRevealView's turn, hold and turn back.
    //
    // The order of the default-order scripts is Unity's to choose and is not part of the game's contract; this one puts
    // the hero first and the enemies after it, as the Descent always has. A seed here is the same seed as the scene's -
    // the same offers, crits and horde draws for the same picks - but a run is not bit for bit the scene's: the autopilot's
    // vector arithmetic is UnityEngine's there and System.Math here, and the script order differs in places, so the
    // trajectories part within seconds and agreement is a matter of distributions (FoundryParity in the batch report).
    internal static partial class DescentSimulation
    {
        // Scene values the foundry floor reads that live on MonoBehaviours this assembly cannot compile under .NET. The
        // Unity-side FoundrySceneValueTests hold each to its source.
        // HeroMovementInput.FoundryPace: the foundry's walk is this much faster than the hall's.
        public const float FoundryPace = 1.4f;
        // EncounterController.GateMarchFactor and GateMarchRange: the gate boss crosses the court at 3.5 times its speed
        // until within 4 units of the hero.
        public const float GateMarchFactor = 3.5f;
        public const float GateMarchRange = 4f;
        // BossRevealView.TurnSeconds and HoldSeconds: the camera turns to the gate boss, holds, and turns back.
        public const float RevealTurnSeconds = 0.7f;
        public const float RevealHoldSeconds = 1.2f;
        // DevelopmentAutopilot's private policy constants.
        public const float PilotLureDepth = 1.3f;
        public const float PilotShelterDepth = PitEruptionRule.Reach + 1.4f;
        public const float PilotArrived = .35f;
        public const float PilotDropDetour = 4f;
        public const float PilotDetourSlack = 2f;
        public const float PilotDetourBudget = 12f;
        public const float PilotKiteReach = 1.6f;
        // 35 degrees as UnityEngine.Mathf.Deg2Rad (PI * 2 / 360 in float) turns it.
        public const float PilotKiteTurn = 35f * (3.14159274f * 2f / 360f);
        public const float PilotKiteStride = 2f;
        public const int PilotAbilityCrowd = 3;
        // PrototypeEconomy.asset's category-mode offers: three cards (EconomyConfig.CategoryChoiceCount).
        public const int FoundryChoiceCount = 3;
        // HordePacingMeasurement: the Editor measurement's frame and its floor limit.
        public const float FoundryFloorLimitSeconds = 900f;
        // The lead's engaged uptime (HordePacingMeasurement; docs/41, 2026-11-11): a strike of any weapon the hero holds
        // landed, or a hit taken, this recently - docs/40 section 8.4's attack and target-finding uptime, the "attack
        // uptime" of section 9.6. Before 2026-11-11 it read an enemy within the first weapon's reach and EngagedMargin
        // more, or a hit taken this recently; FoundryEngagement keeps that reading for the research.
        public const float EngagedSeconds = 1.5f;
        public const float EngagedMargin = 1f;
        // FoundryResult.DeathPhase of a death while the cleared room before the gate holds for the floor's clock.
        public const string GateWaitPhase = "gate wait";
        // What the careful pilot's wait for the gate farms a second on floor 1 (research 2026-11-11, GateCallResearch on
        // main 158c9f3d: the experience of the wait over its seconds, P50 4.82 of the careful clears of seeds 1-200, both
        // heroes, frame-perfect and with human hands): the rate an early call's experience is paid at
        // (FoundryLevers.GateCallExperienceShare).
        public const float GateWaitExperienceRate = 4.8f;
        // The 30-second buckets of docs/40's time_bucket_summary.
        public const float FoundryBucketSeconds = 30f;

        // A hero as the foundry plays it: its definition's health, starting weapon (on its category base, as every
        // foundry run builds by category, docs/42) and ability, and Ember Memory for the Cinder Arcanist. docs/69's new heroes
        // carry a kit of their own (DescentSimulation.NewHeroes.cs).
        internal sealed partial class FoundryHero
        {
            public string Id;
            public string Name;
            public float MaximumHealth;
            public HeroWeapon Weapon;
            public HeroAbility Ability;
            public bool EmberMemory;
            // The Riftblade's kit (docs/46; research 2026-11-11, built in the scene 2026-12-06): Quicksilver Stride on its
            // Daggers and its research levers; its Phase Dash is its Ability (AbilityKind.Dash), or Sever's clock in the
            // research's variant. Null for the Vanguard and Ilya, whose runs it leaves as they were.
            public RiftbladeKit Rift;
            // What the hero wears (docs/54 phase 5): the profile's gear as CombatSetup reads it, applied at the run's start
            // through the scene's own body (GearStats.Apply). None for every shipped test, the batch and the gate, whose
            // runs it leaves as they were; FoundryGear's geared cohorts set it (research, section 13).
            public GearLoadout Gear = GearLoadout.None;
            // The difficulty tier the run is played on (docs/54 section 21), as CombatSetup reads it from the profile: every
            // enemy's health and damage on every floor through the scene's own bodies (FloorScaling.TierHealth and
            // TierDamage), and its gold times the tier's reward. Forged for every shipped test, the batch and the gate,
            // whose runs it leaves as they were; DifficultyTiersResearch sets it.
            public DifficultyTier Tier = DifficultyTier.Forged;
            // Research only (DifficultyTiersResearch's candidates): the tier's enemy health and damage multipliers played
            // in place of its own (DifficultyTiers.EnemyHealth and EnemyDamage) through the same body; NaN for the tier's.
            public float TierHealthOverride = float.NaN;
            public float TierDamageOverride = float.NaN;
            // docs/89's trial of the day (TrialRun), through the scene's own body (TrialTwist.Apply); null for every other run.
            public TrialKind Trial;
        }

        // Data/Heroes/Hero_Vanguard.asset: 100 health, the Sword, the Forge Burst.
        public static FoundryHero Vanguard() => new FoundryHero
        {
            Id = "hero_vanguard", Name = "Vanguard", MaximumHealth = 100f, Weapon = Sword(), Ability = ForgeBurst()
        };

        // Data/Heroes/Hero_CinderArcanist.asset: Ilya Kest, 90 health, the Staff, Crucible Vent and Ember Memory.
        public static FoundryHero CinderArcanist() => new FoundryHero
        {
            Id = "hero_cinder_arcanist", Name = "Ilya", MaximumHealth = 90f, Weapon = Staff(), Ability = CrucibleVent(),
            EmberMemory = true
        };

        // docs/46's third hero, the Riftblade (Nix Vane): Resources/DevelopmentHeroes/Hero_Riftblade.asset, built in the
        // scene behind development/nix.txt on 2026-12-06 (measured here first, 2026-11-11). 85 health, the Daggers at the
        // start (its own weapon only, as Ilya's Staff), Phase Dash in skill 1's slot (PhaseDash, Ability_PhaseDash.asset) and
        // Quicksilver Stride on the Daggers (RiftbladeKit), through the scene's own bodies: MomentumState on the Daggers'
        // WeaponRuntime, BleedState, HeroDash with its guard and HealthState's guard. Its research stays research: no batch,
        // gate or cohort report plays it unless asked by name (RiftbladeResearch).
        public static FoundryHero Riftblade() => new FoundryHero
        {
            Id = "hero_riftblade", Name = "Nix", MaximumHealth = 85f, Weapon = Daggers(), Ability = PhaseDash(),
            Rift = new RiftbladeKit()
        };

        // Data/Abilities/Ability_PhaseDash.asset: 3 floor units in 0.2 s, every 9 s, no damage, its ring the dash's length.
        public static HeroAbility PhaseDash() => new HeroAbility
        {
            Damage = 0f, Radius = PhaseDashRule.Length, Cooldown = PhaseDashRule.CooldownSeconds, Kind = AbilityKind.Dash,
            Duration = PhaseDashRule.TravelSeconds, Amount = PhaseDashRule.Length
        };

        // The Riftblade's active (docs/46 question 2): Phase Dash as built (its Ability), Sever (the variant: the Ability
        // set aside), or none - the denominator of its R_skill.
        internal enum RiftActive
        {
            PhaseDash,
            Sever,
            None
        }

        // The Riftblade's kit and its research levers, each default the game's (docs/46 sections 2 and 4), read by the
        // simulation alone: Quicksilver Stride on the Daggers or on every weapon (question 3), the wound's share, the
        // active, and the late escape's hold at the Warden through its telegraph (off: the dash is an escape only).
        // HoldsWhileReady, off as built, holds at the Warden's feet whenever the dash is ready rather than through the
        // telegraph alone - docs/46 section 2's estimate's reading, a player closing in by hand. The dash's cooldown is its
        // Ability's (HeroAbility.Cooldown).
        internal sealed class RiftbladeKit
        {
            public bool StrideOnEveryWeapon;
            public float WoundShare = BleedRule.WoundShare;
            public RiftActive Active = RiftActive.PhaseDash;
            public bool HoldsForTheDash = true;
            public bool HoldsWhileReady;
            // docs/46's skills 2 and 3 (Quicksilver Flurry, Mirror Riposte) were research levers here (2026-12-06); built
            // since 2026-12-09 (docs/46 section 9), they are carried by FoundryLevers.Skills as docs/57's are (SkillsOf,
            // DescentSimulation.HeroSkills.cs) - RiftbladeResearch's "flurry" and "riposte" words set those levers.

            public RiftbladeKit Copy() => (RiftbladeKit)MemberwiseClone();
        }

        // Data/Abilities/Ability_CrucibleVent.asset.
        public static HeroAbility CrucibleVent() =>
            new HeroAbility { Damage = 8f, Radius = 3f, Cooldown = 14f, Kind = AbilityKind.Vent };

        // A foundry floor: its rooms (a forge is null), their kinds, the horde's roles in table order and the climb's floor
        // number, which ClimbScaling reads for the floor's tier.
        internal sealed partial class FoundryFloor
        {
            public string Id;
            public Enemy[][][] Rooms;
            public RoomKind[] Kinds;
            public Enemy[] HordeRoles;
            public int FloorNumber = 1;
            // Its modifier (FloorDefinition.Modifier) as FloorScaling reads it: enemy health and damage, and gold.
            public float ModifierHealthPercent;
            public float ModifierDamagePercent;
            public float ModifierGoldPercent;
            // Its foundry knobs (FloorDefinition.FoundryHallSurges, FoundryExtraElites, FoundryGateNotBeforeSeconds,
            // FoundryGateHealthShare - 0 for WardenRule.GateHealthShare, WardenRule.GateHealthShareOn). A floor after the
            // first plays these; the first plays the run's levers instead, whose defaults are its own.
            public int HallSurges;
            public int ExtraElites;
            public float GateNotBeforeSeconds;
            public float GateHealthShare;
            // Its gate boss's blow against its rule's (FloorDefinition.FoundryGateBlowScale - 0 for the rule's own blow,
            // WardenRule.GateBlowScaleOn; docs/63 section 17). A floor after the first plays it; the first plays the run's
            // WardenBlowScale, whose default is its own.
            public float GateBlowScale;
            // Its gate boss's own weapon against its authored damage before the floor's hardening
            // (FloorDefinition.FoundryGateWeaponScale - 0 for the authored, WardenRule.GateWeaponScaleOn; docs/63 section
            // 17.3). A floor after the first plays it; the first plays the run's WardenWeaponScale.
            public float GateWeaponScale;
            // The floor its checkpoint descends to (FloorDefinition.NextFloor): floor 2's is floor 3 (FoundryFloorThree),
            // floor 3's the finale's swarm room (FoundryFinale), whose own is null - the climb ends there.
            public FoundryFloor Next;

            // This floor with the rooms a run's levers give it.
            public FoundryFloor Reshaped(Enemy[][][] rooms, RoomKind[] kinds)
            {
                var shaped = (FoundryFloor)MemberwiseClone();
                shaped.Rooms = rooms;
                shaped.Kinds = kinds;
                return shaped;
            }
        }

        // Data/Floors/Floor_EmberHalls.asset as the foundry plays it: the Descent's six rooms (EmberHalls, which the floor
        // tests already hold to the asset), climb-scaled from floor 1, its horde's three roles, its V0.1 knobs and its gate
        // boss's share and scales (as the shipped levers' defaults too: the first floor plays the run's levers) and floor 2
        // below it.
        public static FoundryFloor FoundryFloorOne() => new FoundryFloor
        {
            Id = "floor_ember_halls",
            Rooms = EmberHalls.Rooms,
            Kinds = new[] { RoomKind.Combat, RoomKind.Combat, RoomKind.Combat, RoomKind.Forge, RoomKind.Elite, RoomKind.Boss },
            HordeRoles = new[] { Mite, Grunt, Runner },
            HallSurges = 2,
            ExtraElites = 1,
            GateNotBeforeSeconds = 210f,
            GateHealthShare = FloorOneGateShare,
            GateBlowScale = FloorOneGateBlowScale,
            GateWeaponScale = FloorOneGateWeaponScale,
            Next = FoundryFloorTwo()
        };

        // Floor_EmberHalls' _foundryGateHealthShare, _foundryGateBlowScale and _foundryGateWeaponScale since docs/82 section 9
        // (its g3h, first docs/70 section 7's): the Forge Warden at share 15, its slam and its hammer at 0.4, so that every
        // hero's careful fight stands in 45-65 s and the longer fight does not cost more. The gate before it, docs/63 section
        // 18.6's 10 with both at 0.85, is GatesBeforeSoftBosses'. WardenRule.GateHealthShare keeps the measured 8.5: the
        // rule's share where a floor sets none, and the research's `legacy` and `roster-pre-c4` (GatesBeforeC4).
        public const float FloorOneGateShare = 15f;
        public const float FloorOneGateBlowScale = .4f;
        public const float FloorOneGateWeaponScale = .4f;

        // Data/Floors/Floor_QuicksilverVaults.asset, the climb's floor 2, as the foundry plays it: the Descent's floor 2
        // (QuicksilverVaults) - three halls, the Deep Forge, the Sentry Hall and the Warden's Vault, whose Glass Regent walks
        // out of the gate with two Cinder Mites - climb-scaled at floor 2, floor 1's three horde roles, Cursed Gold (+20%
        // enemy damage, +50% gold), none of V0.1's surges or extra elite, and floor 1's gate time: the gate holds for the
        // floor's clock to read 210 s (docs/47, built 2026-11-11; before it the gate opened as its room cleared).
        // Its gate boss's share and scales are its own (FloorTwoGateShare, FloorTwoGateBlowScale and FloorTwoGateWeaponScale,
        // the asset's): the Regent at 13.5 with its lane and its rod at 0.36 since docs/82 section 9, at 11 and 7 / 11 since
        // docs/63 section 18.6, at 7.0 (FloorTwoRegentShare) unscaled from 2026-11-12, the Forge Warden's 8.5 / 1.4
        // (FloorTwoWardenShare) before.
        public static FoundryFloor FoundryFloorTwo() => new FoundryFloor
        {
            Id = "floor_quicksilver_vaults",
            Rooms = QuicksilverVaults.Rooms,
            Kinds = new[] { RoomKind.Combat, RoomKind.Combat, RoomKind.Combat, RoomKind.Forge, RoomKind.Elite, RoomKind.Boss },
            HordeRoles = new[] { Mite, Grunt, Runner },
            FloorNumber = 2,
            GateNotBeforeSeconds = 210f,
            GateHealthShare = FloorTwoGateShare,
            GateBlowScale = FloorTwoGateBlowScale,
            GateWeaponScale = FloorTwoGateWeaponScale,
            ModifierHealthPercent = 0f,
            ModifierDamagePercent = QuicksilverVaults.ModifierDamagePercent,
            ModifierGoldPercent = QuicksilverVaults.ModifierGoldPercent,
            Next = FoundryFloorThree()
        };

        // Data/Floors/Floor_GloamGardens.asset, the climb's floor 3 (docs/48, phase 1), as the foundry plays it: floor 2's
        // six rooms again under the garden's names (GloamGardens), climb-scaled at floor 3 - ClimbScaling's x1.96 health and
        // x1.8032 damage, and its first boss growth (ClimbScaling.Boss(3), x1.15) on the Warden's Grove - floor 1's three
        // horde roles with the Pollen Wraith in the Mite's (since 2026-11-17: the Mite reskinned, PollenWraith), no modifier,
        // none of V0.1's surges or extra elite, the gate held for the floor's clock to read 180 s (FloorThreeGateSeconds),
        // and the finale below it. Its gate boss, Rootmother Myrr since 2026-11-25 (docs/64), walks out at the floor's own
        // share and scales (FloorThreeGateShare, FloorThreeGateBlowScale, FloorThreeGateWeaponScale), set to keep her fight in
        // docs/40 section 9.6's 45-65 s.
        public static FoundryFloor FoundryFloorThree() => new FoundryFloor
        {
            Id = "floor_gloam_gardens",
            Rooms = GloamGardens.Rooms,
            Kinds = new[] { RoomKind.Combat, RoomKind.Combat, RoomKind.Combat, RoomKind.Forge, RoomKind.Elite, RoomKind.Boss },
            HordeRoles = new[] { PollenWraith, Grunt, Runner },
            FloorNumber = 3,
            GateNotBeforeSeconds = FloorThreeGateSeconds,
            GateHealthShare = FloorThreeGateShare,
            GateBlowScale = FloorThreeGateBlowScale,
            GateWeaponScale = FloorThreeGateWeaponScale,
            Next = FoundryFinale()
        };

        // Floor_QuicksilverVaults' _foundryGateHealthShare: the Glass Regent walks out with this share of its authored 300
        // (times the climb's x1.4 and the run's difficulty), WardenRule.GateHealthShareOn - 13.5 since docs/82 section 9, with
        // its _foundryGateBlowScale and _foundryGateWeaponScale at 0.36. Before it docs/63 section 18.6's C5a: 11 with both at
        // 7 / 11 (GatesBeforeSoftBosses).
        public const float FloorTwoGateShare = 13.5f;
        public const float FloorTwoGateBlowScale = .36f;
        public const float FloorTwoGateWeaponScale = .36f;

        // The Glass Regent's share as docs/50 round 2 measured it on the open catalogue, unscaled - the floor's own from
        // 2026-11-12 until docs/63 section 18.6. Seeds 201-400 (VaultsEnemiesResearch, typical hands): careful P50 49 / 46 s,
        // 69 % / 60 % of the fights in 45-65 s, against the Forge Warden's 50 / 46 at its 8.5 / 1.4 (FloorTwoWardenShare):
        // the lead's decision 2026-11-12. The research's `legacy` and `roster-pre-c4` play it (GatesBeforeC4), and the
        // research's gate words take floor 2's scales against it, as floor 1's against WardenRule.GateHealthShare.
        public const float FloorTwoRegentShare = 7f;

        // The Forge Warden's share on floor 2 before the Regent (docs/41, status 2026-11-10 later): 8.5 / 1.4, the climb's
        // x1.4 cancelled on its gate boss. FoundryLevers.VaultsWarden puts it back for a comparison on the same seeds.
        public const float FloorTwoWardenShare = 6.071429f;

        // Floor_GloamGardens' _foundryGateHealthShare: Rootmother Myrr at floor 3's tier walks out with this share of her
        // authored 300 (times ClimbScaling's x1.96 and x1.15 and the run's difficulty), WardenRule.GateHealthShareOn - 7.2
        // since docs/82 section 9, with her roots and her hook at 0.46 (_foundryGateBlowScale, _foundryGateWeaponScale).
        public const float FloorThreeGateShare = 7.2f;
        public const float FloorThreeGateBlowScale = .46f;
        public const float FloorThreeGateWeaponScale = .46f;

        // Her share before it, unscaled: docs/64 section 10's candidate `mr:share=4.7:sap=0`, confirmed on seeds 18001-19200
        // against the Forge Warden (section 15): the careful pilot's gate fight P50 61.9 / 59.2 s, about 2 s over the Warden's
        // at its own share. GatesBeforeSoftBosses plays it, and the research's gate words take floor 3's scales against it.
        public const float FloorThreeMyrrShare = 4.7f;

        // The Forge Warden's share on floor 3 before Myrr (FoundryLevers.GloamWarden puts it back): 11.5 times its authored
        // 300 against floor 1's and floor 2's 8.5 (11.5 / (1.96 x 1.15)). docs/48's status 2026-11-12 (ThirdFloorResearch,
        // seeds 1-200, human hands): floor 2's 8.5 put the standing cohort's fight at 41-42 s, under the band; 11.5 put every
        // playing cohort's P50 at 47-62 s for both heroes.
        public const float FloorThreeWardenShare = 5.102041f;

        // Floor_GloamGardens' _foundryGateNotBeforeSeconds: floor 3's gate holds for its clock's 3:00, half a minute before
        // floors 1 and 2 open theirs (the lead's round 2, docs/48 status 2026-11-12): measured at the 11.5 share, 13 fewer
        // floor-3 deaths in 2,000 runs than at 3:30, the Warden's band held, the Descent P10 13.8 min.
        public const float FloorThreeGateSeconds = 180f;

        // The floor's knobs, as parameters of a run rather than edits of the game: each default is the shipped value, read
        // from the game's own constant where there is one, so a run with no levers is the scene's floor.
        internal sealed partial class FoundryLevers
        {
            public string Name = "shipped";
            // Who plays the floor (AutopilotCohort, as development/autopilot.txt names one in the scene): the careful pilot,
            // or one of docs/41 step 5's and docs/40 section 9.4's cohorts - the same floor in another hand.
            public AutopilotCohort Cohort = AutopilotCohort.Careful;
            // FloorDefinition.FoundryHallSurges: surge waves each combat hall gains after its authored ones (HallSurgeRule).
            public int HallSurges = 2;
            // More copies of the floor's elite room before the gate; the district round gives the first the north court.
            public int ExtraElites = 1;
            // More combat halls after the floor's last, copies of its second and third halls in turn.
            public int ExtraHalls;
            // The gate boss's health against its authored on floor 1 (WardenRule.GateHealthShareOn of Floor_EmberHalls' own,
            // FloorOneGateShare). A floor after the first plays its own (FoundryFloor.GateHealthShare), or
            // LaterWardenHealthShare below.
            public float WardenHealthShare = FloorOneGateShare;
            // The gate boss's blow against its rule's on floor 1 (WardenRule.GateBlowScaleOn of Floor_EmberHalls' own,
            // FloorOneGateBlowScale: the slam at 0.4 of WardenRule.HeroShare since docs/82 section 9);
            // WardenSlamService and the slam below take the blow through WardenRule.BlowShare. A floor after the first plays
            // its own (FoundryFloor.GateBlowScale, LaterFloorLevers). docs/63 section 17's cost-neutral fight: the share up,
            // the blow down by the old share over the new.
            public float WardenBlowScale = FloorOneGateBlowScale;
            // The gate boss's own weapon on floor 1 - the Warden's hammer - against its authored damage, hardened by the floor
            // and the run as every enemy's (WardenRule.GateWeaponMultiplier, as EncounterController.SpawnWave hardens it;
            // Floor_EmberHalls' own, FloorOneGateWeaponScale: 0.4 since docs/82 section 9). docs/63 section
            // 17.3: with the blow, the boss's harm a second scaled as a whole. A floor after the first plays its own
            // (FoundryFloor.GateWeaponScale, LaterFloorLevers; the research's RegentWeaponScale and MyrrWeaponScale set
            // floors 2 and 3).
            public float WardenWeaponScale = FloorOneGateWeaponScale;
            // How long after a blow the Warden still holds its weapon (WardenRule.RecoverySeconds; it always holds it
            // through the telegraph); below zero it never holds it, as the floor was before 2026-11-03.
            public float WardenRecoverySeconds = WardenRule.RecoverySeconds;
            // docs/41 step 4's other candidates, off at the shipped floor (2026-11-03). Health that grows with the floor's
            // clock as the Warden walks out, as a horde enemy's does before the overrun (HordeClock.HealthGrowth), so that a
            // gate opening at WardenClockFrom seconds gives WardenHealthShare; 0 is off.
            public float WardenClockFrom;
            // A vulnerability window as damage: outside the WardenGuardOpenSeconds after each blow the Warden takes only
            // this share of what lands on it; 1 is off.
            public float WardenGuardShare = 1f;
            public float WardenGuardOpenSeconds;
            // A horde enemy's share of its authored experience (HordeRule.ExperienceShare) and of its health
            // (HordeRule.HealthShare).
            public float HordeExperienceShare = HordeRule.ExperienceShare;
            public float HordeHealthShare = HordeRule.HealthShare;
            // The crowd each director state aims for (HordeRule.TargetByState), null for the shipped one, and the fill rate
            // at the floor's first second (HordeRule.MaxSpawnsPerSecond, which the clock doubles by its end).
            public int[] HordeTargets;
            public float HordeFillRate = HordeRule.MaxSpawnsPerSecond;
            // Node waves' health against their authored, the boss's excepted.
            public float NodeHealthScale = 1f;
            // Hall objective timers: a combat hall's waves repeat in order until the hall has run this long, and the wave
            // standing then is finished; 0 is off. The elite and the boss are never held.
            public float HallHoldSeconds;
            // The gate does not open before the floor's clock reads this; 0 is off.
            public float GateNotBeforeSeconds = 210f;
            // docs/41's open decision 2 (2026-11-04): what else may open the gate, and what may fill its wait; each off at
            // the shipped floor. The gate opens once the floor's kills (horde and node waves) reach GateKillQuota, or once
            // the hero's level reaches GateOpenLevel - whichever comes first beside the clock above. With the clock off,
            // the gate holds for the quota or the level alone, and opens at the overrun (HordeClock.TargetSeconds) at the
            // latest. 0 is off.
            public int GateKillQuota;
            public int GateOpenLevel;
            // A siege while the gate holds: each time the standing wave is down, the floor's n-th combat hall (1-based)
            // sends its waves again in turn, its surges included; 0 is off, and the wait is the horde's alone.
            public int GateSiegeHall;
            // Research only (docs/41's open decision 2, 2026-11-11: the gate's wait - an early call): while the cleared
            // room before the gate holds, the player may call the Warden now - the gate's bell, the HUD's "Gate opens in"
            // turned into a prompt - rather than wait out the hold. With GateCalls the pilot calls on the first frame of the
            // hold on which the hero's level is at least GateCallLevel (0: any) and its health at least GateCallHealth of its
            // maximum (0: any); a realistic pilot (PilotRealism) a reaction after the prompt shows or the condition comes
            // true, and never while it looks away or a choice is open. The hold ends the next frame, as a press reaches
            // EncounterController. Off by default: no call, the gate opens on its clock.
            public bool GateCalls;
            public int GateCallLevel;
            public float GateCallHealth;
            // What the call pays, at the call; each 0 is off. A heal of this share of the hero's maximum health; this many
            // upgrade choices (the forge's Temper, RunState.GrantBonusUpgrade); and experience for each second of the hold
            // skipped (the gate's time less the floor's clock at the call): GateCallExperienceShare of
            // GateWaitExperienceRate, what the careful pilot's wait farms a second.
            public float GateCallHeal;
            public int GateCallUpgrades;
            public float GateCallExperienceShare;
            // How much the horde's standing crowd grows by the overrun (HordeClock.TargetGrowth, 0.5): the crowd aims for
            // (1 + this * clock / 300) times its state's target.
            public float HordeTargetGrowth = HordeClock.TargetGrowth;
            public float LimitSeconds = FoundryFloorLimitSeconds;
            // How many floors of the climb a run plays: 1, floor 1 alone, as every report did before 2026-11-04; 2 goes on
            // after a floor-1 clear, as the autopilot answers the checkpoint with Descend, into floor 2 (FoundryFloor.Next),
            // whose result is floor 1's NextFloor. The knobs above are floor 1's: a floor after it plays its own asset's -
            // the gate boss's share among them - under the Warden's other levers and the horde's (LaterFloorLevers). 3 goes
            // on after a floor-2 clear into floor 3 (FoundryFloorThree, Gloam Gardens since docs/48), and 4
            // (FinaleFloor) after a floor-3 clear into the finale's swarm (FoundryFinale, DescentSimulation.FoundryFinale.cs).
            // Before floor 3 was built (2026-11-12) the finale was floor 2's next floor and 3 reached it.
            public int Floors = 1;
            // Research only (docs/41's open question of floor 2's Warden; FoundryBatch.FloorTwoWardenLevers,
            // FOUNDRY_LEVERS=8): the gate boss on the floors after the first, instead of the floor's own share
            // (FoundryFloor.GateHealthShare) and the run's WardenRecoverySeconds, and the forge's Mend there healing this
            // share of the hero's maximum instead of Forge_Mend's 0.4. Each off by default (a share or a Mend at or below
            // 0, a recovery NaN): every floor after the first plays its asset's share, the run's recovery and the asset's
            // Mend.
            public float LaterWardenHealthShare = -1f;
            public float LaterWardenRecoverySeconds = float.NaN;
            public float LaterMendAmount = -1f;
            // Research only (docs/cloud/2026-11-04-sword-role.md, FoundryBatch.SwordLevers): a foundry-only Sword pattern,
            // read by this simulation alone and never by the scene, the hall arena or the Descent, whose Sword stays
            // Weapon_Sword.asset (docs/26, docs/30). Every default is the shipped Sword. The Sword's reach (0 keeps 2.1).
            public float SwordReach;
            // A sweep: every enemy within SwordSweepRadius of the hero and within SwordSweepArcDegrees (the whole arc,
            // centred on the target) takes SwordSweepShare of the strike, the target its full damage; 0 keeps the cleave.
            public float SwordSweepRadius;
            public float SwordSweepArcDegrees = 360f;
            public float SwordSweepShare = .6f;
            // The sweep only once the Sword has evolved (Resonant Edge); before it the shipped cleave.
            public bool SwordSweepAtEvolution;
            // The Sword's strike interval against the shipped 0.8 s (0.75 strikes a third more often).
            public float SwordIntervalScale = 1f;
            // Resonant Edge's pulse share against the shipped tiers.
            public float SwordEvolutionPulseScale = 1f;
            // A cleave on kill: each enemy a Sword strike fells bursts for this share onto the enemies near it
            // (KillBurstRule's circle, the Staff evolution's mechanic on the Sword from the start); 0 is off.
            public float SwordKillCleaveShare;
            // Knockback, modelled as a stagger: an enemy the Sword lands on (not the Warden) cannot strike for this many
            // units of its own walk (units / its speed seconds); 0 is off. The simulation's packs cannot be displaced.
            public float SwordKnockbackUnits;
            // What the Sword's landings deal, its procs included, by what they land on: the horde, the node waves
            // (halls and elites) and the Warden. The Warden's is on top of the shipped WardenRule.SwordShare (1.5 since
            // 2026-11-10): FoundryBatch.SwordLevers names absolute shares and divides them by it.
            public float SwordHordeDamage = 1f;
            public float SwordNodeDamage = 1f;
            public float SwordWardenDamage = 1f;

            // Research only, for the question what the Daggers would need: their reach (0 keeps 1.8) and their damage on
            // the Warden.
            public float DaggersReach;
            public float DaggersWardenDamage = 1f;
            // Research only, the Daggers' role (docs/41, status 2026-11-10 night; FoundryBatch.DaggersLevers): what the
            // Daggers' landings on the elites (an elite room's node wave) deal, and what their critical landings there deal,
            // on top of what they deal now. 1 is off.
            public float DaggersEliteDamage = 1f;
            public float DaggersEliteCritDamage = 1f;
            // The two above on an elite room's leader alone, its Grunt Captain, rather than its whole pack.
            public bool DaggersEliteLeaderOnly;
            // Research only, the Daggers' design options (docs/41, status 2026-11-11; FoundryBatch.DaggersLevers): shapes a
            // player can see, each off by default and read by this simulation alone. A throw: with no enemy within the
            // Daggers' reach, a ready Daggers throws one blade at the nearest enemy within DaggersThrowReach, at most one
            // throw every DaggersThrowEvery seconds (a strike of the Daggers' own: its damage, its crit rhythm). 0 is off.
            public float DaggersThrowReach;
            public float DaggersThrowEvery = 1f;
            // The throw at the enemy of most maximum health within its reach (the elite room's Captain, a hall's Tank, the
            // Warden) rather than the nearest.
            public bool DaggersThrowHeaviest;
            // A fan: the throw is this many blades, its target's and one more at each next-nearest enemy within the throw's
            // reach, each dealing what the target's blade dealt; 1 is a single blade.
            public int DaggersThrowBlades = 1;
            // The gate boss deflects thrown blades: a throw never takes it for its target or a blade of its fan (the Daggers'
            // strikes within their reach land on it as ever).
            public bool DaggersThrowSparesGateBoss;
            // A lunge: with no enemy within the Daggers' reach, a ready Daggers dashes the hero at an enemy within
            // DaggersLungeReach - the nearest, or with DaggersLungeHeaviest the one of most maximum health - until it stands
            // DaggersLungeStop from it, and strikes it; at most once every DaggersLungeCooldown seconds. 0 is off.
            public float DaggersLungeReach;
            public float DaggersLungeStop = 1.4f;
            public float DaggersLungeCooldown = 2f;
            public bool DaggersLungeHeaviest;
            // A bleed: each landing of a Daggers strike (not a proc) opens a wound on what it struck that deals
            // DaggersBleedShare of the landing over DaggersBleedSeconds, a frame at a time; wounds stack. 0 is off.
            public float DaggersBleedShare;
            public float DaggersBleedSeconds = 3f;
            // The gate boss does not bleed: no wound opens on it.
            public bool DaggersBleedSparesGateBoss;
            // An exposing mark: a Daggers landing marks what it struck for DaggersMarkSeconds, and every weapon's landing on
            // a marked enemy deals DaggersMarkShare more - the extra the Daggers' work, the mark's weapon. 0 is off.
            public float DaggersMarkShare;
            public float DaggersMarkSeconds = 3f;
            // An execute: a Daggers landing on an enemy under DaggersExecuteBelow of its maximum health deals
            // DaggersExecuteDamage times as much. 0 is off.
            public float DaggersExecuteBelow;
            public float DaggersExecuteDamage = 2f;

            public bool ReachesForDaggers => DaggersThrowReach > 0f || DaggersLungeReach > 0f;

            public bool ReshapesSword => SwordReach > 0f || SwordSweepRadius > 0f || SwordIntervalScale != 1f ||
                                         SwordEvolutionPulseScale != 1f || SwordKillCleaveShare > 0f;

            // Research 2026-11-04 (docs/cloud/2026-11-04-difficulty.md), simulation only and off at the shipped floor.
            // A human's reaction, aim and attention on the cohort's habits (PilotRealism); null is the frame-perfect pilot.
            public PilotRealism Realism;
            // Structural candidates that separate a player who reads the floor from one who does not, each a mark on the
            // floor that lands a telegraph after it goes down, read by a cohort that EscapesMarks as it reads the
            // Warden's. The Warden's echo: after each blow a second mark where the hero stands then, landing this many
            // seconds later, with the slam's radius and WardenEchoShare of the hero's maximum health; 0 is off.
            public float WardenEchoTelegraph;
            public float WardenEchoShare = WardenRule.HeroShare;
            // Research 2026-11-11 (the echo's second round): the echo only after the blows the Warden lands enraged
            // (WardenRule.IsEnraged, as the slam clock reads it); off, every blow has its echo.
            public bool WardenEchoEnragedOnly;
            // Slag lobbed from the foundry's furnaces at the hero in the halls and the elite rooms (not at the Warden):
            // every SlagEvery seconds while a wave or the horde stands outside the Warden's fight, a mark of SlagRadius
            // where the hero stands, SlagShare of its maximum health a SlagTelegraph later - range does not help,
            // standing still does not either. 0 is off.
            public float SlagEvery;
            public float SlagTelegraph = 1f;
            public float SlagRadius = 1.6f;
            public float SlagShare = .08f;
            // The elite's stomp: an elite room's first enemy (the Grunt Captain), whenever the hero stands within
            // EliteStompReach of it and EliteStompEvery seconds have passed since its last, marks EliteStompRadius round
            // itself and deals EliteStompShare a telegraph later - a hero who trades at its reach must step out, one who
            // kites wide is never marked. Its first a second after it walks in. 0 is off.
            public float EliteStompEvery;
            public float EliteStompTelegraph = .9f;
            public float EliteStompRadius = 2.6f;
            public float EliteStompReach = 2.4f;
            public float EliteStompShare = .15f;
            // Surges that cut off the kite: a combat hall's surge waves enter AmbushDistance ahead of where the hero is
            // walking (behind it when it stands), its pack drawn in round that point, instead of the arena's corners.
            public bool AmbushSurges;
            public float AmbushDistance = 4f;
            // The difficulty research's tables only: count FoundryResult.TakenBy, the health the hero lost by place and blow.
            // Off, as every other report runs, TakenBy stays null and a hit on the hero builds no key; accounting only, no
            // number of the floor moves either way.
            public bool CountsHarmByPlace;
            // The careful pilot's cards (research 2026-11-10, CardScoreResearch): log every level-up offer - its cards, their
            // tiers, the one taken, and the hero's health, armour, level and holdings then - in FoundryResult.PickLog. Off,
            // as every other report runs, PickLog stays null; accounting only. And Picker, a picker in place of a cohort's
            // own scoring (AutopilotCohort.Pick) for that research's candidates, for a cohort that ScoresCards; null, the
            // default, plays the cohort's own.
            public bool LogsPicks;
            public Func<FoundryPick, UpgradeService, int> Picker;
            // Engaged uptime (research 2026-11-11, EngagedResearch): count FoundryResult.Engagement, the floor's seconds by
            // phase under each reading of engaged (FoundryEngagement.Rules). Off, as every other report runs, Engagement
            // stays null; accounting only.
            public bool CountsEngagement;
            // The pit's clock through a stop (PitEruptionClock.Stop; shipped since 2026-12-04): a fight that stops inside the
            // warning - its last enemy down, a swarm room - starts the warning over, whole, when it comes back, as
            // PitEruptionService does. True (research, for a comparison on the same seeds) is the clock before: the warning
            // kept its progress through the stop and came back part-spent (StepPit).
            public bool PitWarningHeldThroughStop;
            // docs/77 section 4 (docs/73 task 58): floor 1's spill - its warning and what it takes from the hero - through the
            // clock the scene steps (PitEruptionClock.Tuning). The game's own by default; research sets another.
            public PitEruptionTuning PitFloorOne = PitEruptionRule.FloorOne;
            // docs/77 section 4, research: the weapon the pilot passes over whenever a card offers it (null, none): it takes
            // the best of the other cards, by its cohort's own order.
            public string DeclinesWeapon;
            // Skill 1 through the boss's reveal (AbilityRuntime.Tick's held; shipped since 2026-12-05): the reveal's hold
            // holds skill 1's cooldown, the Forge Burst's or the Crucible Vent's, as it holds skills 2 and 3, every weapon
            // and burn, in AbilityController and the frame alike. True (research, for a comparison on the same seeds) is the
            // game before: skill 1's cooldown ran on through the reveal's ~2.6 s.
            public bool SkillOneThroughReveal;
            // The forge's frozen horde (HordeRule.HoldsStrike; shipped since 2026-12-05): from the forge's offer until the
            // floor moves on from it - its pick and the advance delay's second after it - the horde stands frozen and holds
            // its strikes too, as EncounterController's horde attackers do. True (research, for a comparison on the same
            // seeds) is the game before: a frozen horde enemy in reach went on striking the hero (EnemyAttack).
            public bool FrozenHordeStrikes;

            public bool HasHazards => WardenEchoTelegraph > 0f || SlagEvery > 0f || EliteStompEvery > 0f || VaultsClerks;

            public bool TunesDirector => HordeTargets != null || HordeFillRate != HordeRule.MaxSpawnsPerSecond ||
                                         HordeTargetGrowth != HordeClock.TargetGrowth;

            public bool HoldsGate => GateNotBeforeSeconds > 0f || GateKillQuota > 0 || GateOpenLevel > 0;

            public FoundryLevers Copy(string name)
            {
                var copy = (FoundryLevers)MemberwiseClone();
                copy.Name = name;
                copy.HordeTargets = HordeTargets != null ? (int[])HordeTargets.Clone() : null;
                return copy;
            }
        }

        internal enum FoundryOutcome
        {
            Cleared,
            Died,
            Timeout
        }

        // Where the hero was hurt (research 2026-11-04; FoundryResult.LowestPhase and TakenBy): the Warden's fight, a
        // room's node fight, or the walk between (a room's hall marked, or nothing standing but the horde). None before a
        // hit.
        internal enum HarmPlace
        {
            None,
            Boss,
            Room,
            Between
        }

        // A HarmPlace by name, with its 1-based room: "boss", "room 3", "room 3 between"; null for None.
        internal static string PlaceName(HarmPlace place, int room)
        {
            if (place == HarmPlace.None)
                return null;
            if (place == HarmPlace.Boss)
                return "boss";
            string name = "room " + room.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return place == HarmPlace.Between ? name + " between" : name;
        }

        // One enemy's life, for the observed TTK: its kind, whether it was the horde's, from walking in to falling, and
        // from the first damage it took to falling (the time it stood under fire). And the killing blow, for docs/40
        // section 17.3's weapon_effectiveness: the weapon id that landed it (KilledByBurn, KilledByAbility or KilledByPit
        // otherwise), whether its evolution's proc landed it (the pulse, the splinter, the kill burst), and when.
        internal readonly struct FoundryKill
        {
            public const string KilledByBurn = "burn";
            public const string KilledByAbility = "ability";
            public const string KilledByPit = "pit";
            // The Riftblade's bleed (research 2026-11-11): its damage is its weapon's work, its kills read the bleed.
            public const string KilledByBleed = "bleed";
            // docs/57's skills 2 and 3: the Rush's strike.
            public const string KilledBySkill = "skill";

            public readonly string Kind;
            public readonly bool Horde;
            public readonly float Lifetime;
            public readonly float UnderFire;
            public readonly string By;
            public readonly bool Proc;
            public readonly float At;
            // Whether a Daggers landing reached it before it fell (docs/41, status 2026-11-11: an elite's time under fire
            // where the Daggers' share on it took part).
            public readonly bool DaggersLanded;

            public FoundryKill(string kind, bool horde, float lifetime, float underFire, string by = null, bool proc = false,
                float at = -1f, bool daggersLanded = false)
            {
                Kind = kind;
                Horde = horde;
                Lifetime = lifetime;
                UnderFire = underFire;
                By = by;
                Proc = proc;
                At = at;
                DaggersLanded = daggersLanded;
            }
        }

        // One weapon of the hero's loadout over a floor (docs/40 section 17.3's weapon_effectiveness): when it joined the
        // loadout and when its evolution was taken, in the floor's active seconds (-1 for never; a weapon carried down to
        // floor 2 joins it, evolved or not, on its first frame); its strikes and their own landings
        // (the target, the splash or the cleave), its evolution's proc landings; and what it took off the horde, the node
        // waves and the Warden, the procs' part of it, and what it dealt after it evolved. Accounting only: the run plays
        // the same with or without it. Its kills are the FoundryKills whose By is its Id.
        internal sealed class FoundryWeaponWork
        {
            public string Id;
            public float HeldFrom;
            public float EvolvedAt = -1f;
            public int Strikes;
            public int Landings;
            public int ProcLandings;
            public float DealtHorde;
            public float DealtNode;
            public float DealtWarden;
            // Of DealtNode, what it took off the elites: the node waves of the floor's elite rooms (RoomKind.Elite), the
            // Grunt Captain's pack - the third job the Daggers' research reads (FoundryBatch.RoleJobsOf).
            public float DealtElite;
            // Of DealtElite, what it took off the elite rooms' leaders, their Grunt Captains (research, docs/41 2026-11-10
            // night: the elite alone rather than its pack).
            public float DealtEliteLeader;
            public float DealtByProcs;
            public float DealtAfterEvolving;
            // Of what it dealt, its wounds' ticks (the Riftblade's bleed, research 2026-11-11: docs/40 section 8.4's
            // originating weapon), in all, on the Warden and on the elite rooms' Captains. 0 for every other hero.
            public float DealtByBleed;
            public float BleedWarden;
            public float BleedEliteLeader;

            public float Dealt => DealtHorde + DealtNode + DealtWarden;
        }

        // The floor's active seconds by phase, and under each reading of engaged the seconds of each phase it counts
        // (FoundryLevers.CountsEngagement, research 2026-11-11). A phase: the walk to a marked hall, a node wave standing,
        // between (a room's advance delay, the forge, the descent), the gate's wait, the Warden's fight (its reveal
        // included) and the walk to the gate after it. Beside them, for the frames the reading before 2026-11-11 does not
        // count, how far the nearest enemy stood.
        internal sealed class FoundryEngagement
        {
            public const int Walk = 0;
            public const int Node = 1;
            public const int Between = 2;
            public const int Wait = 3;
            public const int Warden = 4;
            public const int Exit = 5;
            public static readonly string[] Phases = { "walk", "node fight", "between", "gate wait", "Warden", "exit" };

            // NearFirst is the gate's reading before 2026-11-11, Striking the gate's since (FoundryResult.Engaged).
            public const int NearFirst = 0;
            public const int Longest = 1;
            public const int Authored = 2;
            public const int InReach = 3;
            public const int Striking = 4;
            public const int Alive = 5;
            public const int NearOnly = 6;
            public const int HitOnly = 7;
            public static readonly string[] Rules =
            {
                "before 2026-11-11: an enemy within the first weapon's reach + 1, or a hit taken in the last 1.5 s",
                "an enemy within the longest weapon's reach + 1, or a hit taken in the last 1.5 s",
                "an enemy within the first weapon's authored reach + 1 (no reach line), or a hit taken in the last 1.5 s",
                "an enemy within the longest weapon's reach, or a hit taken in the last 1.5 s",
                "since 2026-11-11 (the gate's): a strike of any weapon landed, or a hit taken, in the last 1.5 s",
                "an enemy alive (combat uptime)",
                "an enemy within the first weapon's reach + 1 alone",
                "a hit taken in the last 1.5 s alone"
            };

            // The nearest enemy on the frames the reading before 2026-11-11 leaves out: none standing, then within each
            // distance.
            public static readonly float[] Distances = { 4f, 5f, 6f, 8f, float.PositiveInfinity };

            public readonly float[] Seconds = new float[Phases.Length];
            public readonly float[,] Engaged = new float[Rules.Length, Phases.Length];
            public readonly float[] Outside = new float[Distances.Length + 1];
            // The first weapon's reach and the longest weapon's reach as the floor ended.
            public float FirstReach;
            public float LongestReach;

            public float Total
            {
                get
                {
                    float sum = 0f;
                    for (int i = 0; i < Seconds.Length; i++)
                        sum += Seconds[i];
                    return sum;
                }
            }

            public float EngagedSeconds(int rule)
            {
                float sum = 0f;
                for (int i = 0; i < Phases.Length; i++)
                    sum += Engaged[rule, i];
                return sum;
            }

            public float Share(int rule)
            {
                float total = Total;
                return total > 0f ? EngagedSeconds(rule) / total : 0f;
            }
        }

        // One level-up offer as the pilot met it, and the card it took (FoundryLevers.LogsPicks, research 2026-11-10): the
        // floor's active seconds, the run's level, the room (1-based) and whether the gate boss was out, the hero's health,
        // maximum and armour, the weapons and tomes held, the offer's cards and tiers, and the slot taken (-1 until taken).
        internal sealed class FoundryPick
        {
            public float Seconds;
            public int Level;
            public int Room;
            public bool AtWarden;
            public float Health;
            public float Maximum;
            public float Armor;
            public int WeaponsHeld;
            public int TomesHeld;
            public UpgradeOffer Offer;
            public int Taken = -1;

            public bool Low => Health < Maximum * .5f;
            public UpgradeOption Card => Taken >= 0 ? Offer.Choices[Taken] : null;
            public UpgradeRarity Rarity => Taken >= 0 ? Offer.RarityAt(Taken) : UpgradeRarity.Common;
        }

        // What one foundry floor did, in the Editor measurement's terms (HordePacingMeasurement and the telemetry's
        // room_start, hall_reached, wave_clear and boss lines) and the report's (docs/41 step 5).
        internal sealed partial class FoundryResult
        {
            public int Seed;
            public string Hero;
            public string Levers;
            // The climb's floor this is, and the next floor's result when the run went down to it (FoundryLevers.Floors):
            // null when it did not - one floor asked for, this one not cleared, or none below it.
            public int Floor = 1;
            public FoundryResult NextFloor;
            public FoundryOutcome Outcome;
            // Active seconds from the floor's first frame - a later floor's, the checkpoint's Descend - to the gate held, a
            // death or the limit.
            public float FloorSeconds;
            // A later floor's descent: active seconds from the checkpoint to its first room's wave (EncounterController's
            // advance delay), part of FloorSeconds and of no room. 0 on floor 1.
            public float DescentSeconds;
            // Per room, by index: active seconds from the room's start to the next room's (or the floor's end), the walk to
            // its district (hall_reached), and its node-wave seconds; -1 for a room never entered.
            public float[] RoomSeconds;
            public float[] WalkSeconds;
            public float[] WaveSeconds;
            public RoomKind[] Kinds;
            // The Warden: its fight from walking out of the gate to falling, its health, what was left of it at the end,
            // and the walk from its fall to the gate held. -1 where the floor never got there.
            public float BossSeconds = -1f;
            // The Warden's own fight, from walking out of the gate to its fall: BossSeconds where it walks out alone, as on
            // floor 1; floor 2's walks out with two Cinder Mites, and its wave ends with the last of the three.
            public float WardenSeconds = -1f;
            public float WardenHealth;
            public float BossLeft = -1f;
            public float ExitSeconds = -1f;
            public float GateWaitSeconds;
            // The room before the gate cleared (whether or not the gate then held): the floor's clock, its kills and the
            // hero's level at that moment; -1 where the floor never got there.
            public float GateReadyClock = -1f;
            public int GateReadyKills = -1;
            public int GateReadyLevel = -1;
            // ...and the hero's health then, as a share of its maximum (research 2026-11-11); -1 likewise.
            public float GateReadyHealth = -1f;
            // What filled the gate's wait (docs/41's open decision 2), in active seconds of it: a strike landed or a hit
            // taken in the last 1.5 s (the engaged rule, EngagedSeconds), and what the autopilot's steer was doing -
            // kiting, walking to a drop, fighting a node wave where it stood or drew it, walking elsewhere, or standing
            // still with nothing to do. And over the wait: the kills, the levels gained, the health lost, the drops
            // collected, the siege's waves (FoundryLevers.GateSiegeHall).
            public float WaitEngaged;
            public float WaitKite;
            public float WaitDrop;
            public float WaitFight;
            public float WaitWalk;
            public float WaitStill;
            public int WaitKills;
            public int WaitLevels;
            public float WaitTaken;
            public int WaitDrops;
            public int WaitSiegeWaves;
            // And the experience the wait farmed (the call's own excepted), and the call (FoundryLevers.GateCalls, research
            // 2026-11-11): whether the pilot called the gate early, the floor's clock then and the seconds of the hold it
            // skipped (-1 and 0 without a call), and the experience the call paid.
            public int WaitExperience;
            public bool GateCalled;
            public float GateCallClock = -1f;
            public float GateCallSkipped;
            public int GateCallExperience;
            // The level as the Warden walked out, and at the end after the floor's sweep (the measurement's "level").
            public int LevelAtGate = -1;
            public int Level;
            public float HeroHealth;
            public float HeroMaximum;
            // Combat uptime, the share of the floor's active seconds with an enemy alive; engaged uptime, the share with a
            // strike landed or a hit taken in the last EngagedSeconds.
            public float Uptime;
            public float Engaged;
            public int WaveKills;
            public int HordeKills;
            public int HordeSpawned;
            public int HordeSpawnsDropped;
            public float HordeMeanAlive;
            public int HordeMaxAlive;
            public float HordeMeanTarget;
            public float ClockAtGate = -1f;
            public float Clock;
            public int Slams;
            public int SlamHits;
            public int Eruptions;
            public int EruptionsOnHero;
            public int AbilityUses;
            // What the autopilot's steer was doing, in active seconds (its cohort's habits, AutopilotCohort): kiting,
            // leaving the Warden's mark, sheltering from a spill, drawing a node fight to the rim. Accounting only.
            public float KiteSeconds;
            public float EscapeSeconds;
            public float ShelterSeconds;
            public float LureSeconds;
            // Seconds the pilot held a single elite or the gate boss at its best weapon's reach (Habit.StepsIn).
            public float StepInSeconds;
            // The Daggers' design levers' throws and lunges (research 2026-11-11). Accounting only.
            public int DaggersThrows;
            public int DaggersLunges;
            // The Riftblade (0 for every other hero): Quicksilver Stride's primed crits landed, the wounds opened, the primed
            // crits whose strike splintered (Rift Echo), the dashes and the hits their guard turned away (the Warden's slams
            // among them), the seconds the pilot held at the Warden's feet for a ready dash, and Sever's presses (research).
            // Accounting only.
            public int MomentumCrits;
            public int WoundsOpened;
            public int PrimedSplinters;
            public int Dashes;
            public int DashTurned;
            public int DashSlamsTurned;
            public float DashHoldSeconds;
            public int Severs;
            // docs/46's skills 2 and 3, the research's proposal (0 as built): Quicksilver Flurry's presses and the primed
            // crits its windows gave, Mirror Riposte's presses and the hits it turned away.
            public int FlurryUses;
            public int FlurryCrits;
            public int RiposteUses;
            public int RiposteTurned;
            public int AltarsTaken;
            public int ChestsOpened;
            public int DropsCollected;
            public int DropsSwept;
            // Where a death happened: its room (1-based), the phase (walk, wave, forge, boss, exit) and what dealt the blow.
            public int DeathRoom = -1;
            public string DeathPhase;
            // Whether the run died at the Warden: after it walked out (the reveal included), before the exit - a hero felled
            // by the eruption that fells the Warden too among them, which the boss's wave clearing records as BossSeconds.
            public bool DiedAtWarden =>
                Outcome == FoundryOutcome.Died && LevelAtGate >= 0 && DeathPhase == "boss";
            public string Killer;
            // The first strike the hero landed, in active seconds; -1 when it never landed one.
            public float FirstStrikeSeconds = -1f;
            // The first strike as the reports read the gate's first combat: a run that never struck counts as the whole
            // floor, never as -1 below every real strike (the 2026-11-04 parity review's O5).
            public float FirstCombatSeconds => FirstStrikeSeconds >= 0f ? FirstStrikeSeconds : FloorSeconds;
            // Damage the hero took, by what dealt it, and the damage it dealt, by what dealt it.
            public float TakenFromWave;
            public float TakenFromHorde;
            public float TakenFromWarden;
            public float TakenFromSlams;
            public float TakenFromPit;
            public float DealtByWeapons;
            public float DealtByBurn;
            public float DealtByAbility;
            public float DealtByPit;
            // The Riftblade's bleed (research 2026-11-11), apart from the weapons' landings, and its part on the Warden; its
            // Sever's extra is the ability's (DealtByAbility, WardenFromAbility).
            public float DealtByBleed;
            public float WardenFromBleed;
            // The Warden's fight as docs/41 step 4 budgets its health (HP_boss = D_focus * uptime * damageable_seconds):
            // what each source took off it; the seconds of the fight after the reveal, and of those the seconds it stood
            // within the reach of the hero's longest weapon; the hero's health as it walked out; and what the hero took in
            // the fight from the horde, the pit and the Warden's escort - floor 2's two Mites - (the Warden's own blows are
            // TakenFromWarden and TakenFromSlams).
            public float WardenFromWeapons;
            public float WardenFromBurn;
            public float WardenFromAbility;
            public float WardenFromPit;
            public float WardenFought;
            public float WardenInReach;
            // The elites' fights: active seconds an elite room's node wave stood with the hero alive, its walk-in included,
            // over the floor's elite rooms - what FoundryWeaponWork.DealtElite is read a second of.
            public float EliteFought;
            public float HeroHealthAtGate = -1f;
            public float HeroMaximumAtGate = -1f;
            public float FightTakenFromHorde;
            public float FightTakenFromPit;
            public float FightTakenFromEscort;
            // What the horde took off the hero while the forge held it frozen (from the forge's offer until the floor moved
            // on), and in how many strikes: none since 2026-12-05 (HordeRule.HoldsStrike); FoundryLevers.FrozenHordeStrikes
            // (research) has the game before, whose frozen horde struck on.
            public float ForgeTakenFromHorde;
            public int ForgeHordeStrikes;
            // The seconds of the boss's reveal that found skill 1 cooling down: held since 2026-12-05, so each is a second
            // later that skill 1 readies; FoundryLevers.SkillOneThroughReveal (research) has the game before, where these
            // seconds ran off its cooldown.
            public float RevealSkillOneSeconds;
            // Offers and what was taken, by OfferCategory; weapons and tomes held at the gate and at the end.
            public int Offers;
            public int[] PicksByCategory = new int[OfferWeights.CategoryCount];
            public int[] OfferedByCategory = new int[OfferWeights.CategoryCount];
            public List<string> Picks = new List<string>();
            public int WeaponsAtGate = -1;
            public int TomesAtGate = -1;
            public string Weapons;
            public string Tomes;
            public int Evolutions;
            public float Difficulty;
            // The run's difficulty as the Warden walked out: what its health was multiplied by.
            public float DifficultyAtGate = -1f;
            public List<FoundryKill> Kills = new List<FoundryKill>();
            // Each weapon the hero held, in loadout order: the starting weapon first.
            public List<FoundryWeaponWork> WeaponWork = new List<FoundryWeaponWork>();
            // docs/40's time_bucket_summary, per FoundryBucketSeconds of active time: damage dealt, mean enemies standing,
            // kills, and the level at the bucket's end.
            public float[] BucketDamage;
            public float[] BucketAlive;
            public int[] BucketKills;
            public int[] BucketLevel;
            public int Buckets;

            // Research 2026-11-04: the hazards' marks (FoundryLevers' echo, slag, stomp) put down, those that landed on the
            // hero and what they took; the realistic pilot's lapses (PilotRealism); the hero's lowest health as a share of
            // its maximum, with the room (the 1-based room index, as DeathRoom), the phase and the blow that took it
            // there; and the health the hero lost, by place and blow ("room 3|horde Grunt", "boss|pit"), counted only when
            // a report asks for it (FoundryLevers.CountsHarmByPlace) and null otherwise.
            public int HazardMarks;
            public int HazardHits;
            public float TakenFromHazards;
            public int Lapses;
            public float LowestHealthShare = 1f;
            public int LowestRoom = -1;
            // The place of the lowest health, named as it is read ("boss", "room 3", "room 3 between"; null before a hit),
            // so that a hit builds no string.
            public string LowestPhase => PlaceName(LowestPlace, LowestRoom);
            public HarmPlace LowestPlace;
            public string LowestHarm;
            public Dictionary<string, float> TakenBy;
            // Every level-up offer and the card taken, when a report asks for it (FoundryLevers.LogsPicks); null otherwise.
            public List<FoundryPick> PickLog;
            // The floor's seconds by phase under each reading of engaged, when a report asks for it
            // (FoundryLevers.CountsEngagement); null otherwise.
            public FoundryEngagement Engagement;

            public bool Cleared => Outcome == FoundryOutcome.Cleared;

            public float WalkTotal
            {
                get
                {
                    float sum = 0f;
                    for (int i = 0; i < WalkSeconds.Length; i++)
                        if (WalkSeconds[i] > 0f)
                            sum += WalkSeconds[i];
                    return sum;
                }
            }

            // The non-boss rooms' active seconds less their walks and the gate wait: the node fights with their advance
            // delays, and the forge's second, as the research's floor_breakdown splits the telemetry (less room_complete's
            // gate_hold_sec). The wait is the room before the gate's, which its RoomSeconds include.
            public float NodeSeconds
            {
                get
                {
                    float sum = 0f;
                    for (int i = 0; i < RoomSeconds.Length; i++)
                    {
                        if (RoomSeconds[i] < 0f || Kinds[i] == RoomKind.Boss)
                            continue;
                        sum += RoomSeconds[i] - Math.Max(0f, WalkSeconds[i]);
                    }
                    return sum - GateWaitSeconds;
                }
            }
        }

        // One foundry floor for this hero on this seed, and the floors below it the levers ask for (FoundryLevers.Floors).
        // Null levers and floor are the scene's floor 1. trace, when given, hears the run as the scene's telemetry would
        // write it - one line an event, in the telemetry's own names and fields - so a seed can be laid beside the
        // Editor's copy of its events and the first difference found.
        public static FoundryResult RunFoundry(FoundryHero hero, int seed, FoundryLevers levers = null,
            FoundryFloor floor = null, Action<string> trace = null) =>
            new FoundryRun(hero ?? Vanguard(), floor ?? FoundryFloorOne(), levers ?? new FoundryLevers(), seed, trace).Play();

        // The levers a floor after the first plays: the run's Warden and horde levers, which stand for WardenRule's and
        // HordeRule's constants that the scene reads alike on every floor, with the floor's own asset knobs and none of the
        // floor-1 experiments (extra halls, held halls, node health).
        public const string SwordId = "weapon_sword";
        public const string DaggersId = "weapon_daggers";

        // FoundryLevers' Sword pattern on a weapon of the run (the hero's own or the catalogue's card): the Sword reshaped by
        // the research levers, any other weapon - and the Sword at the shipped levers - as it is. The sweep is an area
        // pattern whose circle HeroAttacks draws round the hero rather than the target.
        internal static HeroWeapon FoundrySword(HeroWeapon weapon, FoundryLevers levers)
        {
            if (weapon != null && weapon.Id == DaggersId && levers.DaggersReach > 0f)
            {
                HeroWeapon daggers = weapon.Copy();
                daggers.Range = levers.DaggersReach;
                return daggers;
            }
            if (weapon == null || weapon.Id != SwordId || !levers.ReshapesSword)
                return weapon;
            HeroWeapon sword = weapon.Copy();
            if (levers.SwordReach > 0f)
                sword.Range = levers.SwordReach;
            if (levers.SwordSweepRadius > 0f)
                sword.Pattern = new AttackPattern(WeaponBehavior.Area, levers.SwordSweepRadius, levers.SwordSweepShare);
            if (levers.SwordIntervalScale != 1f)
            {
                sword.Interval = ScaleOf(weapon.Interval, levers.SwordIntervalScale);
                sword.CategoryInterval = ScaleOf(weapon.CategoryInterval, levers.SwordIntervalScale);
            }
            if (levers.SwordEvolutionPulseScale != 1f)
            {
                float s = levers.SwordEvolutionPulseScale;
                sword.Evolution = Tiered("evolution_sword", "Resonant Edge",
                    "Every 4th strike bursts for {0:0%} damage nearby, and a harder world", UpgradeStat.PulseDamage,
                    ModifierOperation.Flat, ScaleOf(.4f, s), ScaleOf(.65f, s), ScaleOf(1f, s), ScaleOf(1.33f, s), 1);
            }
            if (levers.SwordKillCleaveShare > 0f)
                sword.KillBurstShare = levers.SwordKillCleaveShare;
            return sword;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static float ScaleOf(float value, float scale) => value * scale;

        // The early call's experience (FoundryLevers.GateCallExperienceShare, research 2026-11-11): the share of what the
        // careful pilot's wait farms a second (GateWaitExperienceRate) for each second of the hold skipped, rounded down;
        // none for none skipped.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static int GateCallExperienceFor(float skipped, float share) =>
            skipped > 0f && share > 0f ? (int)(skipped * GateWaitExperienceRate * share) : 0;

        internal static FoundryLevers LaterFloorLevers(FoundryLevers run, FoundryFloor floor)
        {
            FoundryLevers levers = run.Copy(run.Name);
            levers.HallSurges = floor.HallSurges;
            levers.ExtraElites = floor.ExtraElites;
            levers.GateNotBeforeSeconds = floor.GateNotBeforeSeconds;
            levers.ExtraHalls = 0;
            levers.HallHoldSeconds = 0f;
            levers.NodeHealthScale = 1f;
            levers.GateKillQuota = 0;
            levers.GateOpenLevel = 0;
            levers.GateSiegeHall = 0;
            // The floor's own gate share, as EncounterController.SpawnWave reads it, unless a research lever overrides it.
            levers.WardenHealthShare = run.LaterWardenHealthShare > 0f
                ? run.LaterWardenHealthShare
                : WardenRule.GateHealthShareOn(floor.GateHealthShare);
            if (!float.IsNaN(run.LaterWardenRecoverySeconds))
                levers.WardenRecoverySeconds = run.LaterWardenRecoverySeconds;
            // The floor's own blow scale, as WardenSlamService reads it (WardenRule.GateBlowScaleOn).
            levers.WardenBlowScale = WardenRule.GateBlowScaleOn(floor.GateBlowScale);
            levers.WardenWeaponScale = WardenRule.GateWeaponScaleOn(floor.GateWeaponScale);
            return levers;
        }

        // EncounterController.LaterHalls: the districts a floor adds to the climb's round - its authored combat and elite
        // rooms after the first, the foundry's extra elites not counted (FoundryMap.RoomSite).
        internal static int LaterHalls(FoundryFloor floor)
        {
            int halls = 0;
            for (int i = 0; i < floor.Kinds.Length; i++)
                if (floor.Kinds[i] == RoomKind.Combat || floor.Kinds[i] == RoomKind.Elite)
                    halls++;
            return Math.Max(0, halls - 1);
        }

        // The floor a run's levers make: extra halls after the last, extra elites before the gate.
        private static FoundryFloor Shape(FoundryFloor floor, FoundryLevers levers)
        {
            if (levers.ExtraHalls <= 0 && levers.ExtraElites <= 0)
                return floor;
            var rooms = new List<Enemy[][]>();
            var kinds = new List<RoomKind>();
            int lastHall = -1, elite = -1, boss = -1;
            for (int i = 0; i < floor.Kinds.Length; i++)
            {
                if (floor.Kinds[i] == RoomKind.Combat)
                    lastHall = i;
                if (floor.Kinds[i] == RoomKind.Elite && elite < 0)
                    elite = i;
                if (floor.Kinds[i] == RoomKind.Boss)
                    boss = i;
            }
            for (int i = 0; i < floor.Kinds.Length; i++)
            {
                if (i == boss)
                    for (int e = 0; e < levers.ExtraElites && elite >= 0; e++)
                    {
                        rooms.Add(floor.Rooms[elite]);
                        kinds.Add(RoomKind.Elite);
                    }
                rooms.Add(floor.Rooms[i]);
                kinds.Add(floor.Kinds[i]);
                if (i == lastHall)
                    for (int h = 0; h < levers.ExtraHalls; h++)
                    {
                        int source = 1 + h % Math.Max(1, lastHall);
                        rooms.Add(floor.Rooms[Math.Min(source, lastHall)]);
                        kinds.Add(RoomKind.Combat);
                    }
            }
            return floor.Reshaped(rooms.ToArray(), kinds.ToArray());
        }

        // The hero, as the enemies' weapons and the pit see it: its health, with the last thing that hurt it remembered for
        // the death report.
        private sealed class FoundryHeroBody : IDamageable
        {
            public HealthState State;
            public FoundryRun Run;

            public bool IsAlive => State.IsAlive;

            public void ApplyDamage(DamageContext context) => Run.HeroDamaged(context);
        }

        // One enemy on the foundry floor: the scene's Health and the components on its prefab - its weapon, its enrage
        // and, once it first catches fire, its BurnStatus - with where it stands read from its own pack.
        private sealed partial class Foe : IDamageable
        {
            public Enemy Definition;
            public HealthState Health;
            public WeaponRuntime Weapon;
            public EnrageRule Enrage;
            public BurnState Burn;
            public bool BurnFresh;
            public bool Horde;
            public bool GateBoss;
            // Walked out of the gate beside the gate boss: floor 2's two Cinder Mites.
            public bool Escort;
            // Of an elite room's node wave (RoomKind.Elite): the Grunt Captain and its pack; and its first, the Captain.
            public bool Elite;
            public bool EliteLeader;
            public PackMotion Motion;
            public int Slot;
            public int Experience;
            public int Gold;
            public bool Defeated;
            // Its body has left the floor (the horde released, the next wave formed): nothing reports for it any more.
            public bool Released;
            public int SpawnFrame;
            public float SpawnedAt;
            public float FirstHitAt = -1f;
            // FoundryLevers.SwordKnockbackUnits (research): no strike before this run second.
            public float StaggeredUntil;
            // A Daggers landing has reached it (FoundryKill.DaggersLanded).
            public bool DaggersLanded;
            // A realistic pilot's notice of it (PilotRealism): when it came within the kite reach, and when it last left it;
            // NaN for neither. And the elite's stomp clock (FoundryLevers.EliteStompEvery).
            public float NoticedAt = float.NaN;
            public float LostAt = float.NaN;
            public float StompClock = float.NaN;
            // The Daggers' design levers (research 2026-11-11): its open wounds - what each deals a second and the run second
            // it closes - and the run second its mark ends.
            public List<float> WoundRates;
            public List<float> WoundEnds;
            public float MarkedUntil = float.NegativeInfinity;
            // The Riftblade (research 2026-11-11): its bleed, a pool a weapon slot whose crits wound (the Daggers' slot 0 as
            // proposed), fresh on the frame its first wound opened as a status added in an Update; and the run second its
            // Sever's mark ends.
            public BleedState[] Bleeds;
            public bool BleedFresh;
            public float SeveredUntil = float.NegativeInfinity;
            public FoundryRun Run;

            public bool IsAlive => Health.IsAlive;
            public float X => Motion.XOf(Slot);
            public float Y => Motion.YOf(Slot);

            public void ApplyDamage(DamageContext context) => Run.FoeDamaged(this, context);
        }

        // What dealt the damage being applied now, for the report's attribution.
        private enum DamageSource
        {
            Weapon,
            Burn,
            Ability,
            Pit,
            // The Riftblade's wounds' ticks (research 2026-11-11).
            Bleed,
            // docs/57's skills 2 and 3: the Rush's strike (DescentSimulation.HeroSkills.cs).
            Skill
        }

        // A hazard's mark on the floor (FoundryLevers' echo, slag and stomp; research 2026-11-04): where it lands, how wide,
        // when it went down and lands, what it takes and from where it came (an escape steps away from that), and the
        // realistic pilot's misplaced step for it, drawn once.
        private sealed class HazardMark
        {
            public float X;
            public float Y;
            public float Radius;
            public float Onset;
            public float LandsAt;
            public float Share;
            public string Harm;
            public float SourceX;
            public float SourceY;
            public bool Aimed;
            public float AimX;
            public float AimY;
        }

        // The horde's director: the game's HordeDirector, or the tuned copy when a lever changes what it reads as constants.
        private sealed class HordeDriver
        {
            private readonly HordeDirector _shipped;
            private readonly TunedHordeDirector _tuned;

            public HordeDriver(FoundryLevers levers, int roles, int seed)
            {
                if (levers.TunesDirector)
                    _tuned = new TunedHordeDirector(HordeRule.SceneCap, roles, seed, levers.HordeTargets,
                        levers.HordeFillRate / HordeRule.MaxSpawnsPerSecond, levers.HordeTargetGrowth);
                else
                    // docs/67's danger curve in HordeClock's place under FoundryLevers.Progression (null: HordeClock's).
                    _shipped = new HordeDirector(HordeRule.SceneCap, roles, seed, true, levers.Progression?.Danger);
                for (HordeState state = HordeState.Ramp; state <= HordeState.Boss; state++)
                {
                    var weights = new int[roles];
                    for (int role = 0; role < roles; role++)
                        weights[role] = HordeRule.Weight(state, role);
                    if (_tuned != null)
                        _tuned.SetRoleWeights(state, weights);
                    else
                        _shipped.SetRoleWeights(state, weights);
                }
            }

            public float Seconds => _tuned?.Seconds ?? _shipped.Seconds;
            // docs/67: the clock the danger curve reads (HordeDirector.DangerSeconds: held from the gate's opening).
            public float DangerSeconds => _tuned?.Seconds ?? _shipped.DangerSeconds;
            public HordeState State => _tuned?.State ?? _shipped.State;
            public int TargetNow => _tuned?.TargetNow ?? _shipped.TargetNow;
            public float HealthMultiplier => _tuned?.HealthMultiplier ?? _shipped.HealthMultiplier;
            public float DamageMultiplier => _tuned?.DamageMultiplier ?? _shipped.DamageMultiplier;
            public int Spawned => _tuned?.Spawned ?? _shipped.Spawned;

            public void SetState(HordeState state)
            {
                if (_tuned != null)
                    _tuned.SetState(state);
                else
                    _shipped.SetState(state);
            }

            public void Fell()
            {
                if (_tuned != null)
                    _tuned.Fell();
                else
                    _shipped.Fell();
            }

            public void Tick(float deltaTime, int alive, int otherAlive, List<HordeDirector.Spawn> spawns)
            {
                if (_tuned != null)
                    _tuned.Tick(deltaTime, alive, otherAlive, spawns);
                else
                    _shipped.Tick(deltaTime, alive, otherAlive, spawns);
            }
        }

        private sealed partial class FoundryRun : INeighbourhood
        {
            private const float Step = 1f / 60f;
            // The run's active map (docs/65 section 3.7), as the scene's is ArenaView.Geometry: the foundry court from
            // the run's first frame until a floor on another map swaps it (the open map's stair, docs/65 B5). Map is
            // what the walk, the packs and the entries take; Ground, its map, is what the horde's spots, the Keeper's
            // pack and every floor test of the pilots ask. A map that keeps state about the hero is the run's own.
            private ArenaGeometry _map = ArenaGeometry.Foundry;
            private ArenaGeometry Map => _map;
            private IFloorMap Ground => _map.Map;

            private readonly FoundryHero _heroDefinition;
            // The floor being played: as its asset authors it, as the levers shape it, and the levers it plays (the run's
            // on floor 1, LaterFloorLevers below it); its result; and where the floor began on the run's active seconds.
            private FoundryFloor _authored;
            private FoundryFloor _floor;
            private FoundryLevers _levers;
            private readonly FoundryLevers _runLevers;
            private FoundryResult _result;
            private float _floorStartedAt;

            private readonly RunState _run;
            private readonly RewardService _rewards;
            private readonly GroundDrops _drops;
            private readonly WeaponLoadout _loadout;
            private readonly UpgradeService _upgrades;
            private readonly ForgeService _forge;
            private readonly RunChoices _choices;
            private readonly HeroStats _heroStats;
            private readonly HealthState _heroHealth;
            private readonly FoundryHeroBody _hero;
            private readonly HeroMotion _heroMotion;
            private readonly HeroStamina _stamina;
            private readonly AbilityRuntime _ability;
            // The floor's altars (AltarService's field): built on the floor's sites, again when a descent changes them.
            private AltarField _altars;
            private readonly PitEruptionClock _pit = new PitEruptionClock();
            private bool _pitRunning;
            private readonly WardenSlamClock _slam = new WardenSlamClock();
            private Foe _slamBoss;
            private bool _slamEnraged;
            private float _markX;
            private float _markY;

            // The floor's flow, as EncounterController keeps it.
            private FloorProgress _progress;
            private readonly EncounterProgress _fight = new EncounterProgress(AdvanceDelay);
            private int[] _wavesPerRoom;
            private bool _nonCombat;
            private float _transitionWait;
            // The checkpoint's Descend waits the advance delay before the next floor's first room; the districts the run's
            // earlier floors opened (EncounterController._hallsOnEarlierFloors).
            private bool _descending;
            // The cleared room before the gate holding for the floor's clock (FoundryLevers.GateNotBeforeSeconds; GateHolds,
            // its siege's waves included), for the death report: a death then is the gate's wait's, not its room's.
            private bool _gateHeld;
            private int _hallsOnEarlierFloors;
            private bool _roomSiteOpen;
            private float _siteX;
            private float _siteY;
            private float _siteWait;
            private FloorStep _siteStep;
            private bool _gateExitOpen;
            private float _exitX;
            private float _exitY;
            private ExitDwell _exitDwell;
            private float _lastHeroX;
            private float _lastHeroY;
            private bool _cleared;
            private int _waveOrdinal;
            private bool _gateBossWave;
            // The node wave standing is an elite room's (FoundryResult.EliteFought), and its Captain while it stands, the
            // elites EncounterController.Elites hands the hero's attacker (EliteRule).
            private bool _eliteWave;
            private readonly List<Foe> _elites = new List<Foe>(1);
            private int _waveIndex = -1;
            private int _roomIndex = -1;
            private float _waveStartedAt;
            // A held hall (FoundryLevers.HallHoldSeconds): when it began, and the next wave its repeat sends.
            private float _hallStartedAt;
            private int _hallRepeatWave = -1;

            private readonly List<Foe> _wave = new List<Foe>(PackLayout.MaxPackSize);
            private PackMotion _waveMotion;
            private int _waveAlive;
            private readonly EntryPlacement[] _placements = new EntryPlacement[PackLayout.MaxPackSize];
            private readonly List<Enemy> _waveEnemies = new List<Enemy>(PackLayout.MaxPackSize);

            private HordeDriver _horde;
            private PackMotion _hordeMotion;
            private readonly List<Foe> _hordeFoes = new List<Foe>(PackLayout.MaxPackSize);
            private int _hordeAlive;
            private bool _bossEnraged;
            private readonly List<HordeDirector.Spawn> _hordeSpawns = new List<HordeDirector.Spawn>(8);
            private readonly Func<float, float, bool> _pitHeld;

            // Every enemy that has caught fire, in the order its BurnStatus was added; and what every burn ticks at, the gear's
            // burn-damage factor (GearStats.BurnFactor, 1 without one).
            private readonly List<Foe> _burning = new List<Foe>();
            private readonly float _burnFactor = 1f;
            // The run's difficulty tier (FoundryHero.Tier; Forged leaves every enemy and coin as it was).
            private readonly DifficultyTier _tier;
            private readonly float _tierHealth = 1f;
            private readonly float _tierDamage = 1f;
            // The Daggers' design levers (research 2026-11-11): every enemy with a wound open, in the order it was first
            // wounded; the run second the next throw and the next lunge may come; and a wound's tick landing now.
            private readonly List<Foe> _bleeding = new List<Foe>();
            private float _nextThrow;
            private float _nextLunge;
            private bool _bleedTick;
            // The throw striking now, and what its target's blade dealt (the fan's other blades deal the same).
            private bool _throwing;
            private float _thrownBlade;
            private readonly List<IDamageable> _fan = new List<IDamageable>();

            // The Riftblade (docs/46; all null, empty or off for every other hero). Its kit; the stride tracker of
            // Quicksilver Stride (MomentumState, the scene's); Phase Dash's body (HeroDash with its guard, the scene's; its
            // cooldown is _ability's, AbilityKind.Dash), the press the next walk step takes and the last heading walked;
            // Sever's clock (the research's variant; null otherwise); and every enemy with a bleed, in the order its first
            // wound opened.
            private readonly RiftbladeKit _rift;
            private readonly MomentumState _stride;
            private readonly HeroDash _dash;
            private readonly ActiveClock _active;
            private bool _dashPressed;
            private float _dashHeadingX;
            private float _dashHeadingY;
            private float _lastHeadingX;
            private float _lastHeadingY;
            private readonly List<Foe> _wounded = new List<Foe>();
            // The slot a wound's tick is paid for.
            private int _bleedSlot = -1;
            // A realistic pilot's notice of the dash's and Sever's moments (PilotRealism): since when the late escape's blow
            // has been due, a surround has stood and a target worth Sever has stood in its reach; NaN while not.
            private float _lateSince = float.NaN;
            private float _surroundSince = float.NaN;
            private float _severSince = float.NaN;
            // docs/46's Mirror Riposte (the Riftblade's skill 3, where the run carries it): its runtime, read at the walk step
            // into the hero's guard and as a turned hit's owner; null on every other run.
            private AbilityRuntime _riposte;

            // BossRevealView: the encounter holds, and the hero's movement waits, for this many more frames.
            private readonly int _revealFrames;
            private int _revealLeft;
            private bool _revealHold;
            private bool _revealStarted;

            // The autopilot's route - the active map's pursuit (IFloorMap.NewPursuit), made anew when the map changes,
            // as DevelopmentAutopilot's - and the steer the hero holds into the next frame.
            private IPursuit _route;
            private IFloorMap _routeMap;
            private float _steerX;
            private float _steerY;
            // The autopilot's drops across a walk (DropDetourRule.Walk).
            private readonly DropDetourRule.Walk _detour =
                new DropDetourRule.Walk(PilotDropDetour, PilotDetourSlack, PilotDetourBudget);
            // While the pit's band glows the autopilot steps into it only to leave the Warden's mark (PilotSteer).
            private bool _bandGuard;

            // The one chest, as ChestSpawner keeps it: a new one for each room of each floor, counted across the climb.
            private int _chestIndex = -1;
            private int _chestRoom = -1;
            private int _chestFloor = -1;
            private bool _chestPlaced;
            private bool _chestOpen;
            private float _chestX;
            private float _chestY;
            private ChestReward _chestReward;

            // Research 2026-11-04: the realistic pilot (FoundryLevers.Realism, null for the frame-perfect one), its dice and
            // its attention - the stick held until _lapseUntil, the next lapse - and its misplaced steps: for the Warden's
            // mark (by the slams counted when it was drawn), for a shelter (by the eruptions counted) and for a kite stride
            // (until _kiteAimUntil). The hazards' marks on the floor, the slag's clock, and the next wave's ambush.
            private readonly PilotRealism _realism;
            private readonly PilotDice _dice;
            private float _lapseUntil = float.NegativeInfinity;
            private float _nextLapseAt = float.PositiveInfinity;
            private int _markAimFor = -1;
            private float _markAimX;
            private float _markAimY;
            private int _shelterAimFor = -1;
            private float _shelterAimX;
            private float _shelterAimY;
            private float _kiteAimUntil = float.NegativeInfinity;
            private float _kiteAimX;
            private float _kiteAimY;
            private readonly List<HazardMark> _marks = new List<HazardMark>();
            private float _slagClock;
            private bool _ambushNext;
            private string _hazardHarm;

            private int _frame;
            private float _seconds;
            private float _lastHeroHit = float.NegativeInfinity;
            // The hero's last landed strike, of any weapon it holds: the engaged rule's (EngagedSeconds).
            private float _lastStrike = float.NegativeInfinity;
            private DamageSource _source;
            // The weapon striking now, for weapon_effectiveness: its work, its runtime and the procs it had fired before
            // this strike (a proc's counter rises before its damage lands, so any landing after it is the proc's).
            private FoundryWeaponWork _striking;
            private WeaponRuntime _strikingWeapon;
            private int _procsBeforeStrike;
            private Foe _lastAttacker;
            private string _lastHarm;
            private double _hordeAliveSum;
            private double _hordeTargetSum;
            private int _hordeFrames;
            private float _fighting;
            private float _engaged;
            // The gate's wait (FoundryLevers.HoldsGate, GateSiegeHall): whether this frame was part of it, whether it has
            // begun and a siege wave stands, and the run's tallies as it began.
            private bool _waitFrame;
            private bool _waitBegan;
            private bool _waitEnded;
            private bool _sieging;
            private int _siegeWave;
            private int _waitKillsFrom;
            private int _waitLevelFrom;
            private float _waitTakenFrom;
            private int _waitDropsFrom;
            private int _waitExperienceFrom;
            // The early call (FoundryLevers.GateCalls, research 2026-11-11): made this floor, and since when the pilot's
            // condition for it has held (NaN while it does not) - what a realistic pilot answers a reaction after.
            private bool _gateCalled;
            private float _callSince = float.NaN;
            // What the autopilot's steer did this frame (PilotGoal), for the wait's accounting.
            private PilotDoing _doing;

            private enum PilotDoing
            {
                Still,
                Kite,
                Drop,
                Fight,
                Walk
            }

            private readonly List<IDamageable> _nearby = new List<IDamageable>();
            private readonly List<IDamageable> _pulse = new List<IDamageable>();
            private readonly List<IDamageable> _crit = new List<IDamageable>();
            private readonly List<IDamageable> _burst = new List<IDamageable>();
            private readonly List<IDamageable> _spread = new List<IDamageable>();
            private readonly List<IDamageable> _abilityTargets = new List<IDamageable>();
            private readonly List<IDamageable> _ventSplash = new List<IDamageable>();
            private readonly List<float> _distances = new List<float>();
            private readonly Action<string> _trace;
            private int _roomKills;

            private void Emit(string line)
            {
                if (_trace != null)
                    _trace(_seconds.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + line);
            }

            private static string N(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

            // floor is the run's first floor as its asset authors it; levers shape it (Shape) and set the run.
            public FoundryRun(FoundryHero hero, FoundryFloor floor, FoundryLevers levers, int seed, Action<string> trace)
            {
                // docs/66 M2: floor 1 on a new floor's map where the levers name one (the same floor without the lever).
                floor = NewFloorOf(floor, levers);
                // docs/71 B0: floors 4 and 5 on the new floors, the finale as floor 6 (the same chain without the lever).
                floor = NewFloorsPlacedOf(floor, levers);
                _trace = trace;
                _heroDefinition = hero;
                _authored = floor;
                _runLevers = levers;
                _levers = levers;
                _floor = Shape(floor, levers);
                _result = NewResult(seed);

                // CombatSetup.Awake on the foundry, in its order.
                _run = new RunState(ExperiencePerLevel, 0.5f, ExperienceGrowth, seed);
                _rewards = new RewardService(_run);
                _heroHealth = new HealthState(hero.MaximumHealth);
                _hero = new FoundryHeroBody { State = _heroHealth, Run = this };
                _stamina = HeroStamina.ForCurrentRules();
                // docs/69's new heroes walk at their kit's pace (the Bastion's 0.85, BastionRule.Walk); every other hero the
                // foundry's.
                _heroMotion = new HeroMotion(hero.Kit != null ? hero.Kit.Pace(HeroSpeed * FoundryPace) : HeroSpeed * FoundryPace);
                // docs/66 M0: the floor's map and sites (FoundryFloor.Layout; the court's without one), and the hero at their
                // entry - the court's origin on the court.
                EnterFloorMap(floor);
                Sites.Entry(out float entryX, out float entryY);
                _heroMotion.Place(entryX, entryY, Map);
                // docs/69's Bastion wears its plate on the armour pool (BastionRule.PlateArmor); no other hero has any.
                _heroStats = new HeroStats(hero.MaximumHealth, _heroMotion.Speed, _stamina.Bar, hero.Kit != null ? hero.Kit.Armor : 0f);
                _heroStats.Changed += () => HeroStatsBinding.Apply(_heroStats, _heroHealth, _heroMotion, _stamina);
                HeroStatsBinding.Apply(_heroStats, _heroHealth, _heroMotion, _stamina);
                // The Sword as the research levers shape it (FoundrySword; the shipped Sword at the shipped levers).
                HeroWeapon first = FoundrySword(hero.Weapon, levers);
                WeaponRuntime weapon = first.CreateCategoryRuntime();
                weapon.Seed = seed;
                _loadout = new WeaponLoadout(seed);
                _loadout.TryAdd(first.Id, weapon);
                // docs/63's roster as shipped (FoundryLevers.WeaponRoster, on by default since docs/63 section 15), or the
                // open catalogue every hero drew from before (off: the research's `legacy`).
                HeroWeapon[] catalogue = CatalogueFor(first.Id, levers);
                var cards = new WeaponCard[catalogue.Length];
                for (int i = 0; i < cards.Length; i++)
                    cards[i] = FoundrySword(catalogue[i], levers).CreateCard();
                // docs/63's crowd-weapon guarantee (FoundryLevers.CrowdWeaponGuarantee, on by default with the roster), the
                // scene's same body; docs/67's overlevel under FoundryLevers.Progression (0, off, without it).
                _upgrades = new UpgradeService(_run, weapon, Pool(), FoundryChoiceCount, _heroStats, _stamina.Enabled,
                    _loadout, cards, Tomes(), levers.CrowdWeaponGuarantee,
                    levers.Progression != null ? levers.Progression.OverlevelShare : 0f);
                _upgrades.OfferChanged += OnOfferChanged;
                _forge = new ForgeService(_run, _heroHealth);
                _choices = new RunChoices(_upgrades, _forge);
                _drops = new GroundDrops(_run);
                // CombatSetup makes its AbilityRuntime first of all; made here, before the gear, it is the same object - the
                // Riftblade's Phase Dash (AbilityKind.Dash) among them, whose cooldown the gear's line shortens as any skill 1's.
                _ability = hero.Ability?.CreateRuntime();
                // CombatSetup's gear, at the same moment - the drops made - and through the same body (docs/54 section
                // 20): nothing for None. Its burn line is read where a burn is lit (Ignite).
                GearStats.Apply(hero.Gear, _heroStats, _loadout, weapon, _heroHealth, _ability, _drops);
                // docs/89's trial of the day, right after the gear as CombatSetup has it; nothing for null.
                TrialTwist.Apply(hero.Trial, _heroStats, _loadout, weapon);
                _burnFactor = GearStats.BurnFactor(hero.Gear);
                // The tier EncounterController.Initialize is given (CombatSetup.Tier), and its multipliers.
                _tier = hero.Tier;
                _tierHealth = float.IsNaN(hero.TierHealthOverride) ? DifficultyTiers.EnemyHealth(hero.Tier) : hero.TierHealthOverride;
                _tierDamage = float.IsNaN(hero.TierDamageOverride) ? DifficultyTiers.EnemyDamage(hero.Tier) : hero.TierDamageOverride;
                _rift = hero.Rift;
                // docs/57's skills 2 and 3 (FoundryLevers.Skills; DescentSimulation.HeroSkills.cs): none at the default.
                BuildSkills();
                // docs/69's new heroes' kits (DescentSimulation.NewHeroes.cs): nothing for any other hero.
                BuildKit();
                if (_rift != null)
                {
                    _stride = new MomentumState();
                    // CombatSetup.StartQuicksilverStride: the Daggers the Riftblade carries reach further (RiftbladeReachRule,
                    // docs/70 section 15) - its starting pair now, a pair a card hands over as it is acquired.
                    if (first.Id == DaggersId)
                        RiftbladeReachRule.Extend(weapon);
                    _upgrades.WeaponAcquired += (card, runtime) =>
                    {
                        if (card.Id == DaggersId)
                            RiftbladeReachRule.Extend(runtime);
                    };
                    // AbilityController.Initialize: Phase Dash's body with its guard, the hit it turns counted here
                    // (HealthState.Turned, read in the one place every hit on the hero comes through).
                    if (_ability != null && _ability.Kind == AbilityKind.Dash && _rift.Active == RiftActive.PhaseDash)
                    {
                        _dash = new HeroDash(_ability.Amount, _ability.Duration, PhaseDashRule.GuardSeconds);
                        _heroHealth.Turned += HeroTurned;
                    }
                    else if (_rift.Active == RiftActive.Sever)
                    {
                        _active = new ActiveClock(SeverRule.CooldownSeconds);
                    }
                    // docs/46's skills 2 and 3 (BuildSkills made them where FoundryLevers.Skills says so; CombatSetup.
                    // StartQuicksilverStride wires the scene's the same): Quicksilver Flurry's seconds on the stride,
                    // Mirror Riposte's on the walk step's guard and on the hits it turns.
                    _stride.Flurry = SkillOf(AbilityKind.QuicksilverFlurry);
                    _riposte = SkillOf(AbilityKind.MirrorRiposte);
                    if (_dash == null && _riposte != null)
                        _heroHealth.Turned += HeroTurned;
                }
                // AltarService.Initialize: the floor's altars on its sites (docs/66 M0; the court's FoundryMap.AltarSite).
                _altars = AltarsOn(Sites);
                // PitEruptionService.Initialize: the rim's slag holds the packs while the pit warns, from the state its
                // Update left last frame, since EncounterController steps the packs before the pit's Update runs.
                _pitHeld = (x, y) => _pitRunning && _pit.IsWarning && PitEruptionRule.InBand(x, y);
                _revealFrames = RevealFrames();
                _realism = levers.Realism;
                if (_realism != null)
                {
                    _dice = new PilotDice(seed);
                    if (_realism.Lapses)
                        _nextLapseAt = _dice.Wait(_realism.LapsesPerMinute);
                }

                EnterFloor();
                NoteFloorStart();
                // docs/66 M2: the new floor's rule and pilot habits (DescentSimulation.NewFloors.cs); nothing without the lever.
                BeginNewFloor();
                // docs/67's accounting (DescentSimulation.Progression.cs); nothing without its lever, pilot or count.
                BeginProgression();
            }

            // What one floor did, sized to the floor as the levers shape it.
            private FoundryResult NewResult(int seed)
            {
                var result = new FoundryResult
                {
                    Seed = seed, Hero = _heroDefinition.Id, Levers = _levers.Name, Floor = _floor.FloorNumber,
                    Kinds = _floor.Kinds, RoomSeconds = Filled(_floor.Kinds.Length, -1f),
                    WalkSeconds = Filled(_floor.Kinds.Length, -1f), WaveSeconds = Filled(_floor.Kinds.Length, -1f),
                    SiteX = Filled(_floor.Kinds.Length, float.NaN), SiteY = Filled(_floor.Kinds.Length, float.NaN),
                    ReachedX = Filled(_floor.Kinds.Length, float.NaN), ReachedY = Filled(_floor.Kinds.Length, float.NaN),
                    TakenBy = _levers.CountsHarmByPlace ? new Dictionary<string, float>() : null,
                    PickLog = _levers.LogsPicks ? new List<FoundryPick>() : null,
                    Engagement = _levers.CountsEngagement ? new FoundryEngagement() : null
                };
                int buckets = (int)Math.Ceiling(_levers.LimitSeconds / FoundryBucketSeconds) + 1;
                result.BucketDamage = new float[buckets];
                result.BucketAlive = new float[buckets];
                result.BucketKills = new int[buckets];
                result.BucketLevel = new int[buckets];
                return result;
            }

            // EncounterController.EnterFloor: the floor's waves room by room (a combat hall's surges after its authored
            // waves), its progress through them, and its packs entering from the first corner again.
            private void EnterFloor()
            {
                _wavesPerRoom = new int[_floor.Rooms.Length];
                for (int i = 0; i < _wavesPerRoom.Length; i++)
                    _wavesPerRoom[i] = _floor.Rooms[i] == null ? 0 : _floor.Rooms[i].Length + SurgesIn(i);
                _progress = new FloorProgress(_wavesPerRoom, EndlessRooms());
                _waveOrdinal = 0;
                _sentryFloor = HoldsASentry(_floor);
            }

            // The checkpoint's Descend (CombatSetup.OnCheckpointChosen): the run's gold secured, then
            // EncounterController.DescendToNextFloor - the districts go on from this floor's authored halls, the next
            // floor's rooms, and the advance delay before its first room, through which no horde stands - and AltarService's
            // altars answer again on the new floor. Nothing else changes: the hero stands where it held the gate, with its
            // health, level, weapons, tomes and difficulty; the pit's clock stays where it stopped (a stop inside the warning
            // started the warning over, PitEruptionClock.Stop); the chests count on
            // across the climb; and the horde, gone with the gate's opening, comes back with the floor's first room on a
            // clock of its own.
            private void Descend()
            {
                _run.SecureGold();
                // docs/57's glyph and docs/69's Coil Anchor go out with the floor they were laid on (CombatSetup.
                // OnCheckpointChosen); nothing without them.
                TraceSkillClocks("skills_descend");
                SkillsLeaveFloor();
                // docs/70's Ember Mines go out with their floor (nothing without them).
                SharedWeaponsLeaveFloor();
                _hallsOnEarlierFloors += LaterHalls(_authored);
                _authored = _authored.Next;
                _levers = LaterFloorLevers(_runLevers, _authored);
                _floor = Shape(_authored, _levers);
                EnterFloor();
                _descending = true;
                _transitionWait = 0f;
                // docs/66 M0: a floor on another map than the one above it starts at its entry, its altars its own; on the
                // same map the hero stands where it held the gate and the altars answer again.
                if (EnterFloorMap(_authored))
                {
                    Sites.Entry(out float entryX, out float entryY);
                    _heroMotion.Place(entryX, entryY, Map);
                    _altars = AltarsOn(Sites);
                }
                else
                    _altars.Reset();
                // The checkpoint was a choice: the autopilot let go of the stick while it stood open.
                _steerX = 0f;
                _steerY = 0f;

                // The new floor's own accounting.
                _cleared = false;
                _roomIndex = -1;
                _waveIndex = -1;
                _roomKills = 0;
                _bossFellAt = -1f;
                _floorStartedAt = _seconds;
                _fighting = 0f;
                _engaged = 0f;
                _waitBegan = false;
                _waitEnded = false;
                _gateCalled = false;
                _callSince = float.NaN;
                _sieging = false;
                _siegeWave = 0;
                _hordeAliveSum = 0;
                _hordeTargetSum = 0;
                _hordeFrames = 0;
                _result = NewResult(_run.Seed);
                NoteFloorStart();
                if (_trace != null)
                    Emit($"floor_descend floor={_floor.FloorNumber} level={_run.Level} hp={N(_heroHealth.Current)}");
                // docs/71 B0: a floor placed on a new floor begins its rule and habits; nothing on the court.
                BeginNewFloor();
            }

            private float HeroX => _heroMotion.X;
            private float HeroY => _heroMotion.Y;

            // Active seconds since the floor began: since the run's start on floor 1, since the checkpoint below it.
            private float FloorTime => _seconds - _floorStartedAt;

            public FoundryResult Play()
            {
                // EncounterController.Initialize: the floor's first wave forms up round the hero before the first frame - or,
                // with the Outworks (docs/62 P0a, DescentSimulation.Outworks.cs), the phase begins before it; with the open
                // floor (docs/65 B5, DescentSimulation.OpenMap.cs), the open map's phase instead of the halls.
                if (!BeginOpenMap() && !BeginOutworks())
                    AdvanceFloor();
                FoundryResult first = PlayFloor(), last = first;
                // CombatSetup.OnFloorCleared opens the checkpoint on a floor with a next one, once the sweep's level-ups are
                // answered (RunChoices offers them first), and the autopilot answers it with Descend.
                for (int floors = 1; floors < _runLevers.Floors && last.Cleared && _authored.Next != null; floors++)
                {
                    Descend();
                    last.NextFloor = PlayFloor();
                    last = last.NextFloor;
                }
                return first;
            }

            // The floor's frames until its gate is held, the hero falls or the floor's limit.
            private FoundryResult PlayFloor()
            {
                while (!_cleared && _heroHealth.IsAlive && FloorTime < _levers.LimitSeconds)
                    Frame();
                return Finish();
            }

            private void Frame()
            {
                _frame++;
                _seconds += Step;
                _revealStarted = false;

                // The Riftblade's stride clock runs on combat time, held with the stick through the boss's reveal
                // (HeroMovementInput's walk step, switched off then).
                if (_stride != null && _heroHealth.IsAlive && !_revealHold)
                    _stride.Tick(Step);
                // HeroMovementInput: the steer held from last frame, unless the boss's arrival has the stick - or, for the
                // Riftblade, its dash's step, and the walk fed to its stride.
                // docs/64's Myrr: a hero her roots caught stands planted (never without her).
                if (!_revealHold && _heroHealth.IsAlive && !Planted)
                {
                    // docs/65 B5's jump on the open map: a press the pilot made launches before the walk step
                    // (HeroMovementInput's TryJump); nothing without the open floor.
                    OpenJumpLaunch();
                    // docs/62 P0a's pad, mid-arc, has the walk step (LeapWalk); never without the Outworks or the open floor.
                    if (LeapWalk())
                    {
                    }
                    // ...and the open map's jump in the air (JumpWalk); never without the open floor.
                    else if (JumpWalk())
                    {
                    }
                    else if (_rift == null)
                    {
                        // docs/57's Shield Rush, travelling, has the walk step (RushWalk); never at the default levers.
                        // docs/66 M2: slowed in the Observatory's ash (NewFloorPace; the step itself without the lever).
                        // docs/69's research Ground Out alike (KitWalk; never without a new hero's research skill).
                        if ((_rush == null || !RushWalk()) && !KitWalk())
                            _heroMotion.Move(_steerX, _steerY, NewFloorPace(Step * _stamina.SpeedFactor), Map);
                    }
                    else
                        RiftWalk();
                    // ...and a pad under the hero's feet launches it after the walk (nothing without the Outworks or the open
                    // floor); then the jump's charge and a landing's grace (nothing without the open floor).
                    LeapLaunch();
                    OpenWalkEnd();
                }
                // docs/57's Shield Rush where the hero cannot walk - the reveal holds the fight, or the roots plant it: the dash
                // in flight stops (AbilityController stops the scene's); never at the default levers. The Riftblade's Phase
                // Dash alike (the same HeroDash.Stop; its guard keeps its own clock).
                else if (_rush != null && (_revealHold || Planted))
                    StopRush();
                else if (_dash != null && (_revealHold || Planted))
                {
                    _dashPressed = false;
                    _dash.Stop();
                }
                else if (_kitDash != null && (_revealHold || Planted))
                    KitStopDash();

                if (!_revealHold && _heroHealth.IsAlive)
                    Encounter();
                StepWarden();
                StepVaults();
                StepGloam();
                if (_levers.HasHazards)
                    StepHazards();

                // AttackController.FightHold: nothing strikes while the boss's reveal holds the encounter - not the hero's
                // weapons, not an enemy in reach of a hero who cannot step away - and no weapon readies meanwhile.
                if (!_revealHold)
                    HeroAttacks();
                if (_heroHealth.IsAlive)
                {
                    // AbilityController: skill 1's cooldown holds with the fight while the boss's reveal holds it, as skills
                    // 2 and 3 do (2026-12-05; FoundryLevers.SkillOneThroughReveal, research only, lets it run as before) -
                    // the Riftblade's Phase Dash's too. Sever's research clock runs as docs/46 measured it.
                    if (_ability != null)
                    {
                        if (_revealHold && !_ability.IsReady)
                            _result.RevealSkillOneSeconds += Step;
                        _ability.Tick(Step, _revealHold && !_levers.SkillOneThroughReveal);
                    }
                    else
                    {
                        _active?.Tick(Step);
                    }
                    // docs/57's skills 2 and 3 (null at the default levers).
                    if (_skills != null)
                        TickSkills();
                    // docs/69's new heroes: skill 1's effect, the research skills' clocks (nothing for any other hero).
                    if (_kit != null)
                        TickKit();
                    // docs/70's Gravity Anvil: the pinned enemies' clocks where no skill steps them (nothing before a pin).
                    TickWeaponTouches();
                }
                if (!_revealHold)
                    EnemyAttacks();
                TickBurns();
                if (_bleeding.Count > 0)
                    TickBleeds();
                if (_wounded.Count > 0)
                    TickWounds();
                StepAltars();
                StepPit();
                // docs/66 M2: the new floor's rule where the pit's runs - the Choir's bell, the Observatory's ash (nothing
                // without the lever).
                StepNewFloor();
                StepChest();
                Pilot();
                AnswerChoices();

                // The reveal's coroutine, after the frame's Updates.
                if (_revealHold && !_revealStarted && --_revealLeft <= 0)
                {
                    _revealHold = false;
                    _steerX = 0f;
                    _steerY = 0f;
                    // The skills' clocks as the reveal gives the fight back (traced: skill 1's, and skills 2 and 3's in a run
                    // carrying them).
                    TraceSkillClocks("skills_free");
                }
                for (int i = 0; i < _burning.Count; i++)
                    _burning[i].BurnFresh = false;
                for (int i = 0; i < _wounded.Count; i++)
                    _wounded[i].BleedFresh = false;
                Sample();
            }

            // ---------------------------------------------------------------------------------------------------------
            // The Riftblade (docs/46, research 2026-11-11): its walk step, its wounds, its pilot
            // ---------------------------------------------------------------------------------------------------------

            // HeroMovementInput for the Riftblade: a pressed dash begins at this step along the steer the pilot holds, or
            // the last heading walked with no finger down; its guard is read for the frame (HeroDash.StepGuard into
            // HealthState.SetGuarded) and while it travels it moves the hero its step through the floor's walls
            // (HeroDash.Move, the scene's one body), the stick ignored; otherwise the hero walks on the steer as any hero.
            // The hero's real displacement feeds the stride (MomentumRule.Stride), the dash's travel included.
            private void RiftWalk()
            {
                float fromX = HeroX;
                float fromY = HeroY;
                if (_dash != null)
                {
                    if (_dashPressed)
                    {
                        _dashPressed = false;
                        bool held = _steerX * _steerX + _steerY * _steerY >= .05f * .05f;
                        _dash.Begin(held ? _steerX : _lastHeadingX, held ? _steerY : _lastHeadingY);
                        _result.Dashes++;
                        if (_trace != null)
                            Emit($"dash x={N(_dash.HeadingX)} y={N(_dash.HeadingY)} hp={N(_heroHealth.Current)}");
                    }
                    _dash.StepGuard(Step);
                    _heroHealth.SetGuarded(RiftbladeSkillRule.Guarded(_dash.Guarded, _riposte));
                }
                else if (_riposte != null)
                    _heroHealth.SetGuarded(RiftbladeSkillRule.Guarded(false, _riposte));
                if (_dash != null && _dash.IsDashing)
                    _dash.Move(_heroMotion, Map, Step);
                else if (_heroMotion.Move(_steerX, _steerY, NewFloorPace(Step * _stamina.SpeedFactor), Map))
                {
                    _lastHeadingX = _steerX;
                    _lastHeadingY = _steerY;
                }
                _stride.Walk(MomentumRule.Stride(fromX, fromY, HeroX, HeroY));
            }

            // Phase Dash's guard turned a hit away (HealthState.Turned): counted, the gate boss's blows apart. Outside the
            // dash's guard it was Mirror Riposte's (RiftbladeSkillRule.TurnedByRiposte; CombatSetup.RiposteStruck): its
            // striker takes a wound of the skill's share of the hit.
            private void HeroTurned(DamageContext hit)
            {
                if (RiftbladeSkillRule.TurnedByRiposte(_riposte, _dash != null && _dash.Guarded))
                {
                    _result.RiposteTurned++;
                    if (hit.Source is Foe striker)
                        OpenWound(striker, 0, BleedRule.WoundOf(hit.Amount, _riposte.Amount));
                    return;
                }
                _result.DashTurned++;
                if (_harmIsSlam)
                    _result.DashSlamsTurned++;
                if (_trace != null)
                    Emit($"dash_turned slam={_harmIsSlam} hp={N(_heroHealth.Current)}");
            }

            // Whether Quicksilver Stride rides on this weapon: the Daggers as proposed, every weapon with the lever.
            private bool StridesWith(string weaponId) => _rift != null && (_rift.StrideOnEveryWeapon || weaponId == DaggersId);

            // A crit's wound on what it struck: a pool for the weapon's slot, the enemy's bleed status added with its first.
            private void OpenWound(Foe foe, int slot, float worth)
            {
                if (worth <= 0f || slot < 0 || foe.Released || !foe.IsAlive)
                    return;
                if (foe.Bleeds == null)
                {
                    foe.Bleeds = new BleedState[WeaponLoadout.MaxSlots];
                    foe.BleedFresh = true;
                }
                if (!Bleeding(foe))
                    _wounded.Add(foe);
                if (foe.Bleeds[slot] == null)
                    foe.Bleeds[slot] = new BleedState();
                foe.Bleeds[slot].Wound(worth);
                _result.WoundsOpened++;
            }

            private static bool Bleeding(Foe foe)
            {
                if (foe.Bleeds == null)
                    return false;
                for (int s = 0; s < foe.Bleeds.Length; s++)
                    if (foe.Bleeds[s] != null && foe.Bleeds[s].IsBleeding)
                        return true;
                return false;
            }

            // Every bleeding enemy's pools, in the order their first wounds opened: each tick paid as the hero's damage, the
            // work of the weapon whose crits opened the pool; a status added this frame first ticks next frame, and the
            // bleeds stop with the enemy or the hero.
            private void TickWounds()
            {
                int count = _wounded.Count;
                for (int i = 0; i < count; i++)
                {
                    Foe foe = _wounded[i];
                    if (foe.BleedFresh)
                        continue;
                    for (int s = 0; s < foe.Bleeds.Length; s++)
                    {
                        BleedState bleed = foe.Bleeds[s];
                        if (bleed == null || !bleed.IsBleeding)
                            continue;
                        if (foe.Released || !foe.IsAlive || !_heroHealth.IsAlive)
                        {
                            bleed.Clear();
                            continue;
                        }
                        // BleedStatus: the reveal's hold (FightHold) holds the bleed, which keeps its pool and its ticks.
                        float damage = bleed.Tick(Step, _revealHold);
                        if (damage <= 0f)
                            continue;
                        _source = DamageSource.Bleed;
                        _bleedSlot = s;
                        foe.ApplyDamage(new DamageContext(damage, _hero));
                        _bleedSlot = -1;
                    }
                }
                _wounded.RemoveAll(foe => !Bleeding(foe));
            }

            // The Daggers the hero holds, null before they joined the loadout.
            private WeaponRuntime DaggersRuntime()
            {
                int slot = _loadout.IndexOf(DaggersId);
                return slot >= 0 ? _loadout.At(slot).Runtime : null;
            }

            // The pit's glow as the pilot sees it: a realistic pilot reads it a reaction after it began (PilotGoal's own).
            private bool GlowSeen()
            {
                bool glowing = _pitRunning && _pit.IsWarning;
                if (glowing && _realism != null &&
                    !Perceived(_seconds - _pit.WarningProgress * _pit.Tuning.Warning, _realism.GlowReaction))
                    glowing = false;
                return glowing;
            }

            // The Riftblade's active, for a cohort that uses the ability: Phase Dash's late escape and its way out of a
            // surround, or Sever on the heaviest enemy within its reach; nothing with none. Phase Dash is skill 1's
            // AbilityRuntime, so no press while the boss's reveal holds the fight (AbilityController.FightHold).
            private void PilotRift()
            {
                // A dash is refused while the reveal holds the fight or Myrr's roots plant the hero (SkillRule.RefusedWhilePlanted).
                bool ready = _dash != null ? DashReady && !_revealHold && !SkillRule.RefusedWhilePlanted(AbilityKind.Dash, Planted)
                    : _active != null && _active.IsReady;
                if (!ready || !_heroHealth.IsAlive)
                {
                    _lateSince = _surroundSince = _severSince = float.NaN;
                    return;
                }
                if (_dash != null)
                    PilotDash();
                else
                    PilotSever();
            }

            // Phase Dash ready to press: its cooldown out (skill 1's AbilityRuntime).
            private bool DashReady => _dash != null && _ability != null && _ability.IsReady;

            // The late escape: the Warden's mark down round the hero, the pilot holding at its feet (PilotGoal,
            // HoldsAtTheWarden), and the blow due within the guard - out along the escape's heading. Out of a surround: four
            // or more enemies within their own reach and the hero under half its health - out along the kite's heading. A
            // realistic pilot presses a reaction after the moment came (PilotRealism), as it answers every threat.
            private void PilotDash()
            {
                if (_dash.IsDashing || _dashPressed)
                    return;
                AutopilotCohort cohort = _levers.Cohort;
                float x = HeroX;
                float y = HeroY;
                bool glowing = GlowSeen();
                float hx = 0f, hy = 0f;
                bool due = false;
                if (cohort.EscapesMarks && _slamBoss != null && _slamBoss.IsAlive && GateMarked &&
                    SkillFootwork.BlowDueWithin(GateTelegraphProgress, GateTelegraph, PhaseDashRule.GuardSeconds, Step))
                {
                    float mx = x - _markX;
                    float my = y - _markY;
                    // docs/64's Myrr's snare is a ring of its own radius (DescentSimulation.Myrr.cs), as is docs/71's Nine's
                    // downbeat (DescentSimulation.Nine.cs).
                    float reach = MarkEscapeReach();
                    if (mx * mx + my * my < reach * reach &&
                        cohort.EscapeMark(Ground, x, y, _markX, _markY, reach + .4f, _slamBoss.X, _slamBoss.Y, glowing, out float gx, out float gy))
                    {
                        hx = gx - x;
                        hy = gy - y;
                        due = true;
                    }
                }
                if (!due)
                    _lateSince = float.NaN;
                else if (float.IsNaN(_lateSince))
                    _lateSince = _seconds;
                bool press = due && (_realism == null || Perceived(_lateSince, _realism.MarkReaction));

                if (!press)
                {
                    int within = 0;
                    for (int i = 0; i < TargetCount; i++)
                    {
                        Foe foe = TargetAt(i);
                        if (IsValid(foe) &&
                            ArenaFloor.FloorDistanceSquared(x, y, foe.X, foe.Y) <= foe.Weapon.Range * foe.Weapon.Range)
                            within++;
                    }
                    bool surrounded = PhaseDashRule.Surrounded(within, _heroHealth.Current, _heroHealth.Maximum) &&
                                      Threat(cohort, x, y, out float tx, out float ty) &&
                                      KiteHeading(cohort, x, y, tx, ty, glowing, out hx, out hy);
                    if (!surrounded)
                        _surroundSince = float.NaN;
                    else if (float.IsNaN(_surroundSince))
                        _surroundSince = _seconds;
                    press = surrounded && (_realism == null || Perceived(_surroundSince, _realism.FoeReaction));
                }
                if (!press || !_ability.TrySpend())
                    return;
                _dashPressed = true;
                _dashHeadingX = hx;
                _dashHeadingY = hy;
                Normalize(ref _dashHeadingX, ref _dashHeadingY);
                _lateSince = _surroundSince = float.NaN;
                _result.AbilityUses++;
                if (_trace != null)
                    Emit($"ability_used room={_roomIndex + 1} room_active={N(_seconds - _roomStartedAt)} dash late={due}");
            }

            // The kite's heading from (x, y) against the push (tx, ty): the cohort's kite stride where it has room, else
            // straight along the push.
            private bool KiteHeading(AutopilotCohort cohort, float x, float y, float tx, float ty, bool glowing,
                out float hx, out float hy)
            {
                if (cohort.Kite(Ground, x, y, tx, ty, PilotKiteTurn, PilotKiteStride, glowing, out float gx, out float gy))
                {
                    hx = gx - x;
                    hy = gy - y;
                }
                else
                {
                    hx = tx;
                    hy = ty;
                }
                return hx * hx + hy * hy > 1e-6f;
            }

            // Sever: the heaviest enemy within its reach, when it is more than the horde - a node wave's enemy, an elite
            // room's, the gate boss - marked for SeverRule.MarkSeconds; a realistic pilot a reaction after it stood there.
            private void PilotSever()
            {
                Foe target = AcquireHeaviest(SeverRule.Reach);
                if (target == null || target.Horde)
                {
                    _severSince = float.NaN;
                    return;
                }
                if (float.IsNaN(_severSince))
                    _severSince = _seconds;
                if (_realism != null && !Perceived(_severSince, _realism.FoeReaction))
                    return;
                if (!_active.TrySpend())
                    return;
                _severSince = float.NaN;
                target.SeveredUntil = _seconds + SeverRule.MarkSeconds;
                _result.Severs++;
                _result.AbilityUses++;
                if (_trace != null)
                    Emit($"ability_used room={_roomIndex + 1} room_active={N(_seconds - _roomStartedAt)} sever={target.Definition.Name}");
            }

            // The late escape's hold (docs/46 section 3 step 6): with the dash ready, a cohort that uses its ability holds the
            // hero at the Daggers' reach of the gate boss through the telegraph - FootworkRule.StepIn with the mark left to the
            // dash, so still safe only at half health or more and with the pit's band dark - rather than walking out early.
            private bool HoldsAtTheWarden(AutopilotCohort cohort, float x, float y, bool glowing, out float gx, out float gy)
            {
                gx = x;
                gy = y;
                if (!cohort.UsesTheAbility || !DashReady || _dash.IsDashing || _dashPressed)
                    return false;
                WeaponRuntime daggers = DaggersRuntime();
                Foe boss = GateBoss;
                if (daggers == null || boss == null || !boss.IsAlive)
                    return false;
                return FootworkRule.StepIn(Ground, x, y, boss.X, boss.Y, daggers.Range, false, glowing, _heroHealth.Current,
                    _heroHealth.Maximum, out gx, out gy);
            }

            // ---------------------------------------------------------------------------------------------------------
            // EncounterController
            // ---------------------------------------------------------------------------------------------------------

            private void Encounter()
            {
                MovePack();
                if (SwarmFrame())
                    return;
                TickHorde();
                _result.DropsCollected += _drops.CollectNear(HeroX, HeroY);
                // docs/62 P0a's Outworks phase before the halls (DescentSimulation.Outworks.cs): nothing without it.
                if (OutworksFrame())
                    return;
                // docs/65 B5's open phase on the open map (DescentSimulation.OpenMap.cs): nothing without the open floor.
                if (OpenMapFrame())
                    return;

                if (_roomSiteOpen)
                {
                    _siteWait += Step;
                    // docs/67's lingering pilot (DescentSimulation.Progression.cs; never at the default levers) keeps out of
                    // the marked hall's circle while it stays, as a player steers round it.
                    if (!_choices.IsOpen && !_lingering &&
                        ExitRule.IsWithinReach(HeroX, HeroY, _siteX, _siteY, _siteRadius))
                    {
                        _roomSiteOpen = false;
                        _result.WalkSeconds[_siteStep.RoomIndex] = _siteWait;
                        NoteSiteReached(_siteStep.RoomIndex);
                        if (_trace != null)
                            Emit($"hall_reached walk={N(_siteWait)} level={_run.Level} hp={N(_heroHealth.Current)}");
                        // docs/66 M0: a marked Forge (IFloorSites.ForgeSite) opens as the hero reaches it.
                        if (_siteStep.Kind == FloorStepKind.NonCombatRoom)
                            EnterForge();
                        else
                            StartWave(_siteStep.RoomIndex, _siteStep.WaveIndex);
                    }
                    return;
                }

                if (_gateExitOpen)
                {
                    if (!_choices.IsOpen)
                        TickGateExit();
                    return;
                }

                bool canAdvance = !_choices.IsOpen;
                if (_descending || _nonCombat)
                {
                    if (!canAdvance)
                        return;
                    _transitionWait += Step;
                    if (_transitionWait < AdvanceDelay)
                        return;
                    if (_descending)
                    {
                        _descending = false;
                        _result.DescentSeconds = FloorTime;
                    }
                    AdvanceFloor();
                    return;
                }

                if (_progress.IsComplete)
                    return;
                bool ready = _fight.Tick(Step, canAdvance);
                // A siege wave of the gate's wait standing, or falling: the wait goes on.
                if (_sieging)
                {
                    _waitFrame = true;
                    _result.GateWaitSeconds += Step;
                }
                if (!ready)
                    return;
                if (_result.GateReadyClock < 0f && NextIsGate())
                {
                    _result.GateReadyClock = _horde != null ? _horde.Seconds : FloorTime;
                    _result.GateReadyKills = FloorKills;
                    _result.GateReadyLevel = _run.Level;
                    _result.GateReadyHealth = _heroHealth.Current / Math.Max(1f, _heroHealth.Maximum);
                }
                // FoundryLevers.GateNotBeforeSeconds, GateKillQuota, GateOpenLevel: the floor waits at the room before the
                // gate until its clock, its kills or the hero's level say so; GateSiegeHall sends waves meanwhile.
                if (GateHolds())
                {
                    if (!_waitBegan)
                        BeginWait();
                    if (!_sieging)
                    {
                        _waitFrame = true;
                        _result.GateWaitSeconds += Step;
                    }
                    _gateHeld = true;
                    if (_levers.GateSiegeHall > 0)
                        SiegeWave();
                    return;
                }
                _sieging = false;
                EndWait();
                AdvanceFloor();
            }

            private int FloorKills => _result.HordeKills + _result.WaveKills;

            private bool GateHolds()
            {
                if (!_levers.HoldsGate || _horde == null || !NextIsGate() || _gateCalled)
                    return false;
                float clock = _horde.Seconds;
                if (_levers.GateNotBeforeSeconds > 0f)
                {
                    if (clock >= _levers.GateNotBeforeSeconds)
                        return false;
                }
                else if (HordeClock.IsOvertime(clock))
                    return false;
                if (_levers.GateKillQuota > 0 && FloorKills >= _levers.GateKillQuota)
                    return false;
                if (_levers.GateOpenLevel > 0 && _run.Level >= _levers.GateOpenLevel)
                    return false;
                return true;
            }

            private void BeginWait()
            {
                _waitBegan = true;
                _waitKillsFrom = FloorKills;
                _waitLevelFrom = _run.Level;
                _waitTakenFrom = Taken;
                _waitDropsFrom = _result.DropsCollected;
                _waitExperienceFrom = _run.Experience;
            }

            private void EndWait()
            {
                if (!_waitBegan || _waitEnded)
                    return;
                _waitEnded = true;
                _result.WaitKills = FloorKills - _waitKillsFrom;
                _result.WaitLevels = _run.Level - _waitLevelFrom;
                _result.WaitTaken = Taken - _waitTakenFrom;
                _result.WaitDrops = _result.DropsCollected - _waitDropsFrom;
                _result.WaitExperience = _run.Experience - _waitExperienceFrom - _result.GateCallExperience;
            }

            // FoundryLevers.GateCalls (research 2026-11-11): the pilot calls the Warden while the gate holds, once the
            // hero's level and health meet its condition - a realistic pilot a reaction after it first held - and the call
            // pays its reward at once. EncounterController reads the call the next frame (GateHolds) and opens the gate.
            private void PilotCallsGate()
            {
                if (_gateCalled || !_gateHeld || _horde == null)
                {
                    _callSince = float.NaN;
                    return;
                }
                bool ready = _run.Level >= _levers.GateCallLevel &&
                             (_levers.GateCallHealth <= 0f || _heroHealth.Current >= _heroHealth.Maximum * _levers.GateCallHealth);
                if (!ready)
                {
                    _callSince = float.NaN;
                    return;
                }
                if (float.IsNaN(_callSince))
                    _callSince = _seconds;
                if (_realism != null && !Perceived(_callSince, _realism.MarkReaction))
                    return;
                _gateCalled = true;
                float clock = _horde.Seconds;
                _result.GateCalled = true;
                _result.GateCallClock = clock;
                _result.GateCallSkipped = Math.Max(0f, _levers.GateNotBeforeSeconds - clock);
                if (_trace != null)
                    Emit($"gate_called clock={N(clock)} skipped={N(_result.GateCallSkipped)} level={_run.Level} hp={N(_heroHealth.Current)}");
                if (_levers.GateCallHeal > 0f)
                    _heroHealth.Heal(_heroHealth.Maximum * _levers.GateCallHeal);
                for (int i = 0; i < _levers.GateCallUpgrades; i++)
                    _run.GrantBonusUpgrade();
                if (_levers.GateCallExperienceShare > 0f)
                {
                    int experience = GateCallExperienceFor(_result.GateCallSkipped, _levers.GateCallExperienceShare);
                    _result.GateCallExperience = experience;
                    _run.AddExperience(experience);
                }
            }

            private float Taken => _result.TakenFromWave + _result.TakenFromHorde + _result.TakenFromWarden +
                                   _result.TakenFromSlams + _result.TakenFromPit + _result.TakenFromHazards;

            // FoundryLevers.GateSiegeHall: the hall's waves in turn, a new one as the last falls, as a held hall repeats its
            // own (RepeatsHall) - the floor's progress stays at the room before the gate meanwhile.
            private void SiegeWave()
            {
                int hall = -1;
                for (int i = 0, ordinal = 0; i < _floor.Kinds.Length; i++)
                {
                    if (_floor.Kinds[i] != RoomKind.Combat)
                        continue;
                    hall = i;
                    if (++ordinal == _levers.GateSiegeHall)
                        break;
                }
                if (hall < 0)
                    return;
                SpawnWave(WaveEnemies(hall, _siegeWave % _wavesPerRoom[hall]), false, false, false);
                _siegeWave++;
                _sieging = true;
                _result.WaitSiegeWaves++;
                if (_trace != null)
                    Emit($"gate_siege wave={_siegeWave} hall={hall + 1} clock={N(_horde.Seconds)}");
            }

            private void AdvanceFloor()
            {
                _gateHeld = false;
                if (RepeatsHall())
                    return;

                FloorStep step = _progress.Advance();
                switch (step.Kind)
                {
                    case FloorStepKind.Wave:
                        if (step.WaveIndex == 0)
                            BeginRoom(step.RoomIndex);
                        if (BeginsSwarm(step))
                            break;
                        if (step.WaveIndex == 0 && TryRoomSite(step.RoomIndex, out _siteX, out _siteY))
                            MarkRoomSite(step);
                        else
                        {
                            StartWave(step.RoomIndex, step.WaveIndex);
                        }
                        break;
                    case FloorStepKind.NonCombatRoom:
                        BeginRoom(step.RoomIndex);
                        // docs/66 M0: on a map whose sites place the Forge (EncounterController.TryForgeSite), the forge
                        // room waits there as a hall does.
                        if (TryForgeSite())
                            MarkRoomSite(step);
                        else
                            EnterForge();
                        break;
                    default:
                        _nonCombat = false;
                        OpenGateExit();
                        break;
                }
            }

            // A held hall has sent its last wave before its time is up: its waves begin again in order, and the floor stays
            // until a wave falls with the time run out. The floor's progress waits on the hall's last wave meanwhile, so the
            // advance that follows the time running out moves on to the next room.
            private bool RepeatsHall()
            {
                if (_levers.HallHoldSeconds <= 0f || _roomIndex < 0 || _progress.IsComplete ||
                    _floor.Kinds[_roomIndex] != RoomKind.Combat || _waveIndex < 0 || _gateBossWave)
                    return false;
                bool repeating = _hallRepeatWave >= 0;
                if (!repeating && _waveIndex != _wavesPerRoom[_roomIndex] - 1)
                    return false;
                if (_seconds - _hallStartedAt >= _levers.HallHoldSeconds)
                    return false;
                int next = repeating ? _hallRepeatWave : 0;
                _hallRepeatWave = (next + 1) % _wavesPerRoom[_roomIndex];
                StartWave(_roomIndex, next);
                return true;
            }

            // Whether the next step is the gate boss's wave: the room before it has sent its last wave.
            private bool NextIsGate()
            {
                int room = _progress.RoomIndex;
                return room >= 0 && room + 1 < _floor.Kinds.Length && _floor.Kinds[room + 1] == RoomKind.Boss &&
                       _progress.WaveIndex == _wavesPerRoom[room] - 1;
            }

            private void BeginRoom(int roomIndex)
            {
                if (_roomIndex >= 0 && _result.RoomSeconds[_roomIndex] < 0f)
                {
                    _result.RoomSeconds[_roomIndex] = _seconds - _roomStartedAt;
                    if (_trace != null)
                        Emit($"room_complete room={_roomIndex + 1} active={N(_seconds - _roomStartedAt)} kills={_roomKills} hp={N(_heroHealth.Current)}");
                }
                _roomKills = 0;
                if (_trace != null)
                    Emit($"room_start room={roomIndex + 1} kind={_floor.Kinds[roomIndex]} hp={N(_heroHealth.Current)}");
                _roomIndex = roomIndex;
                _roomStartedAt = _seconds;
                _hallRepeatWave = -1;
            }

            private float _roomStartedAt;

            // EncounterController.TryRoomSite: a hall or elite after the floor's first opens at its own district, the round
            // going on from the districts the run's earlier floors opened.
            private bool TryRoomSite(int roomIndex, out float x, out float y)
            {
                // docs/65 7.6: after the open map's stair, the room's district on today's floor 1 (the scene's body).
                if (OpenRoomsPlayed)
                    return OpenRoomSite(roomIndex, out x, out y);
                x = y = 0f;
                if (!IsHallKind(_floor.Kinds[roomIndex]))
                    return false;
                int ordinal = 0;
                for (int i = 0; i < roomIndex; i++)
                    if (IsHallKind(_floor.Kinds[i]))
                        ordinal++;
                // docs/66 M0: on the floor's sites (IFloorSites.RoomSite: the court's FoundryMap.RoomSite); sites without a
                // district open every hall round the hero.
                if (ordinal == 0 || Sites.RoomSiteCount == 0)
                    return false;
                Sites.RoomSite(_hallsOnEarlierFloors, ordinal, out x, out y);
                _siteRadius = Sites.RoomSiteRadius;
                return true;
            }

            private static bool IsHallKind(RoomKind kind) => kind == RoomKind.Combat || kind == RoomKind.Elite;

            private int SurgesIn(int roomIndex) => _floor.Kinds[roomIndex] == RoomKind.Combat ? _levers.HallSurges : 0;

            // EncounterController.WaveEnemies: an authored wave as authored, a surge as the wave it repeats with that wave's
            // last enemy added up to the surge's size.
            private List<Enemy> WaveEnemies(int roomIndex, int waveIndex)
            {
                _waveEnemies.Clear();
                Enemy[][] room = _floor.Rooms[roomIndex];
                int authored = room.Length;
                int surge = waveIndex - authored;
                Enemy[] wave = room[surge < 0 ? waveIndex : HallSurgeRule.SourceWave(authored, surge)];
                for (int e = 0; e < wave.Length; e++)
                    _waveEnemies.Add(wave[e]);
                if (surge >= 0)
                    for (int e = wave.Length; e < HallSurgeRule.Size(wave.Length, surge); e++)
                        _waveEnemies.Add(wave[wave.Length - 1]);
                return _waveEnemies;
            }

            private void StartWave(int roomIndex, int waveIndex)
            {
                RoomKind kind = _floor.Kinds[roomIndex];
                bool boss = kind == RoomKind.Boss;
                _ambushNext = _levers.AmbushSurges && kind == RoomKind.Combat && waveIndex >= _floor.Rooms[roomIndex].Length;
                SpawnWave(WaveEnemies(roomIndex, waveIndex), boss, boss, kind == RoomKind.Elite);
                _ambushNext = false;
                _waveIndex = waveIndex;
                if (waveIndex == 0 && _hallRepeatWave < 0)
                    _hallStartedAt = _seconds;
            }

            // EncounterController.SpawnWave on the foundry; elite, an elite room's wave (FoundryResult.EliteFought).
            private void SpawnWave(List<Enemy> definitions, bool atGate, bool boss, bool elite)
            {
                ReleaseWave();
                _nonCombat = false;
                int n = _floor.FloorNumber;
                float scale = _heroStats.Difficulty;
                // EncounterController.FloorDamageMultiplier and FloorHealthMultiplier: the climb's tier, then the run's
                // difficulty tier through the scene's own body (Forged: the climb's).
                float damageBonus = FloorScaling.DamageBonus(FloorScaling.Tiered(_floor.ClimbDamage, _tierDamage) * scale,
                    _floor.ModifierDamagePercent);
                float floorHealth = FloorScaling.Tiered(_floor.ClimbHealth * (boss ? ClimbScaling.Boss(n) : 1f), _tierHealth);
                int count = definitions.Count;
                float heroX = HeroX;
                float heroY = HeroY;
                _waveMotion = new PackMotion(BodySpacing, PackLayout.HalfWidth * FormationSpacing, Map, heroX, heroY);
                EntrySides.Place(_waveOrdinal, count, heroX, heroY, Map, EntryDepth, FormationSpacing, BodySpacing,
                    _placements);
                _gateBossWave = atGate;
                // docs/67's magnet (DescentSimulation.Progression.cs): on as the gate boss walks out, off with any other wave;
                // nothing without the lever.
                GateMagnet(atGate);
                // The boss walks out of the floor's gate (docs/66 M0, IFloorSites.PlaceAtGate: the court's
                // FoundryMap.PlaceAtGate).
                if (atGate)
                {
                    Sites.PlaceAtGate(count, _placements);
                    NoteGateBoss(_placements[0]);
                }
                else if (_ambushNext)
                    Ambush(count, heroX, heroY);
                for (int i = 0; i < count; i++)
                {
                    Enemy definition = definitions[i];
                    float healthScale = floorHealth * scale * (atGate && i == 0 ? WardenHealthShare() : 1f);
                    if (!boss)
                        healthScale *= _levers.NodeHealthScale;
                    // The gate boss's own weapon at the floor's scale, hardened as the rest (WardenRule.GateWeaponMultiplier, as
                    // EncounterController.SpawnWave; docs/63 section 17.3).
                    float bonus = atGate && i == 0
                        ? FloorScaling.DamageBonus(WardenRule.GateWeaponMultiplier(
                            FloorScaling.Tiered(_floor.ClimbDamage, _tierDamage) * scale, _levers.WardenWeaponScale), _floor.ModifierDamagePercent)
                        : damageBonus;
                    Foe foe = CreateFoe(definition,
                        FloorScaling.Health(definition.Health, healthScale, _floor.ModifierHealthPercent), bonus, false);
                    foe.Gold = FloorScaling.Gold(definition.Gold, _floor.ModifierGoldPercent, _tier);
                    foe.Experience = definition.Experience;
                    foe.Motion = _waveMotion;
                    foe.Slot = _waveMotion.Add(foe, _placements[i], definition.Speed, foe.Weapon.Range);
                    // docs/72: a moth flies (DescentSimulation.NewFloorEnemies.cs); nothing without its lever.
                    NewFloorSpawned(foe);
                    if (atGate)
                    {
                        _waveMotion.SetMarch(foe.Slot, GateMarchFactor, GateMarchRange);
                        foe.GateBoss = i == 0;
                        foe.Escort = i > 0;
                    }
                    foe.Elite = elite;
                    foe.EliteLeader = elite && i == 0;
                    if (foe.EliteLeader)
                        _elites.Add(foe);
                    _wave.Add(foe);
                }
                _eliteWave = elite;
                _waveAlive = count;
                _waveOrdinal++;
                _fight.Begin();
                _waveStartedAt = _seconds;
                EncounterStarted();
                if (atGate)
                    GateBossArrived();
            }

            // The floor's gate share (FloorOneGateShare on floor 1, a later floor's own through
            // WardenRule.GateHealthShareOn, LaterFloorLevers), or a lever's share, grown with the floor's clock where
            // FoundryLevers.WardenClockFrom asks for it.
            private float WardenHealthShare()
            {
                float share = _levers.WardenHealthShare;
                if (_levers.WardenClockFrom > 0f && _horde != null)
                    share *= ClockGrowth(_horde.Seconds) / ClockGrowth(_levers.WardenClockFrom);
                return share;
            }

            private static float ClockGrowth(float seconds) =>
                1f + HordeClock.HealthGrowth * Math.Min(seconds, HordeClock.TargetSeconds) / HordeClock.TargetSeconds;

            // EncounterController.CreateEnemy: the definition's weapon, hardened by the floor's damage.
            private Foe CreateFoe(Enemy definition, float health, float damageBonus, bool horde)
            {
                var foe = new Foe
                {
                    Definition = definition, Health = new HealthState(health), Horde = horde, Run = this,
                    Weapon = new WeaponRuntime(definition.Damage, definition.Interval, definition.Reach,
                        definition.InitialDelay),
                    Enrage = definition.EnrageAt > 0f ? new EnrageRule(definition.EnrageAt) : null,
                    SpawnFrame = _frame, SpawnedAt = _seconds
                };
                if (damageBonus != 0f)
                    foe.Weapon.AddModifier(UpgradeStat.Damage, new StatModifier(ModifierOperation.Percent, damageBonus));
                foe.Health.Died += () => FoeDied(foe);
                return foe;
            }

            // HeroMovementInput fills the bar on every wave (the bar is off under the current rules), and ChestSpawner places
            // a room's chest on its first wave.
            private void EncounterStarted()
            {
                _stamina.Fill();
                if (_chestRoom == _roomIndex && _chestFloor == _floor.FloorNumber)
                    return;
                _chestRoom = _roomIndex;
                _chestFloor = _floor.FloorNumber;
                _chestIndex++;
                // docs/65 B5: the open floor's boss room keeps its authored room's chest (ChestRoomOf; the room itself
                // everywhere else).
                ChestRule.SpotFor(ChestRoomOf(_roomIndex), Map, out _chestX, out _chestY);
                _chestReward = ChestRule.RewardFor(ChestRoomOf(_roomIndex), _chestIndex, _run.Seed);
                _chestPlaced = true;
                _chestOpen = false;
            }

            // BossRevealView: the encounter holds from this frame until the camera has turned back.
            private void GateBossArrived()
            {
                _revealHold = true;
                _revealStarted = true;
                _revealLeft = _revealFrames - 1;
                _result.LevelAtGate = _run.Level;
                // docs/65 B5's parity read: the picks earned by now, the bonus ones among them, the altars taken.
                _result.PicksAtGate = _run.Level + _run.BonusUpgrades;
                _result.BonusAtGate = _run.BonusUpgrades;
                _result.AltarsAtGate = _result.AltarsTaken;
                _result.WeaponsAtGate = _loadout.Count;
                _result.TomesAtGate = _upgrades.TomesHeld;
                _result.WardenHealth = _wave[0].Health.Maximum;
                _result.HeroHealthAtGate = _heroHealth.Current;
                _result.HeroMaximumAtGate = _heroHealth.Maximum;
                _result.DifficultyAtGate = _heroStats.Difficulty;
                _result.ClockAtGate = _horde != null ? _horde.Seconds : 0f;
                if (_trace != null)
                    Emit($"boss_start hp={N(_heroHealth.Current)} level={_run.Level} warden={N(_result.WardenHealth)}");
                // A research hook (FoundryLevers.LaterGateChestHeal); nothing at the default levers.
                GateArrival();
                if (_revealLeft <= 0)
                    _revealHold = false;
                // The skills' clocks as the reveal takes the fight (traced: skill 1's, and skills 2 and 3's in a run carrying
                // them).
                else
                    TraceSkillClocks("skills_held");
            }

            // The reveal's frames at a fixed 1/60 s: the coroutine's elapsed time, in float, past the turn and the hold and
            // then past the turn back. The first iteration runs in the frame the boss walks out.
            private static int RevealFrames()
            {
                float elapsed = 0f;
                float returnFrom = -1f;
                for (int frames = 1; frames < 100000; frames++)
                {
                    elapsed += Step;
                    if (returnFrom < 0f && elapsed >= RevealTurnSeconds + RevealHoldSeconds)
                        returnFrom = elapsed;
                    if (returnFrom >= 0f && elapsed - returnFrom >= RevealTurnSeconds)
                        return frames;
                }
                throw new InvalidOperationException("The reveal never ends.");
            }

            private void ReleaseWave()
            {
                for (int i = 0; i < _wave.Count; i++)
                    _wave[i].Released = true;
                _wave.Clear();
                _elites.Clear();
                _waveMotion = null;
                _waveAlive = 0;
            }

            private void EnterForge()
            {
                ReleaseWave();
                _nonCombat = true;
                _transitionWait = 0f;
                // The room's options in the asset's order, the same on floor 1 and floor 2: Forge_Mend, Forge_Temper.
                ForgeOption mend = _floor.FloorNumber >= 2 && _levers.LaterMendAmount > 0f
                    ? new ForgeOption("forge_mend", "Mend", "Restore {0:0}% health", ForgeEffect.Heal, Math.Min(1f, _levers.LaterMendAmount))
                    : Mend();
                // docs/65 B6: the open floor's Forge, after the swap, heals the phase's share (the scene's EnterForge alike).
                if (_openSwapped && _floor.FloorNumber == 1)
                    mend = OpenPhaseRule.ForgeOptionOnOpenFloor(mend, _openPhase.Levers.ForgeMendFraction);
                _forge.Open(new[] { mend, Temper() });
                if (_trace != null)
                    Emit($"forge_opened mend={N(mend.Amount)} hp={N(_heroHealth.Current)} max={N(_heroHealth.Maximum)}");
            }

            private void OpenGateExit()
            {
                ReleaseHorde();
                _gateExitOpen = true;
                // The gate's landing on the floor's sites (docs/66 M0, IFloorSites.GateExitSpot).
                Sites.GateExitSpot(out _exitX, out _exitY);
                _exitDwell = new ExitDwell();
                _lastHeroX = HeroX;
                _lastHeroY = HeroY;
            }

            private void TickGateExit()
            {
                float heroX = HeroX;
                float heroY = HeroY;
                bool moved = heroX != _lastHeroX || heroY != _lastHeroY;
                _lastHeroX = heroX;
                _lastHeroY = heroY;
                if (!_exitDwell.Step(Step, !moved && ExitRule.IsWithinReach(heroX, heroY, _exitX, _exitY, ExitRule.GateRadius)))
                    return;
                _gateExitOpen = false;
                // CombatSetup.OnFloorCleared: whatever still lies flies to the hero, and the floor is done - with docs/67's
                // lever, its experience at the lever's share (SweepDrops; CollectAll itself without it).
                _result.DropsSwept += SweepDrops();
                _cleared = true;
                if (_trace != null)
                    Emit($"room_complete room={_roomIndex + 1} active={N(_seconds - _roomStartedAt)} kills={_roomKills} hp={N(_heroHealth.Current)} (floor cleared, level {_run.Level})");
            }

            private void MovePack()
            {
                if (_waveMotion == null || _fight.IsCleared)
                    return;
                _waveMotion.Held = _pitHeld;
                // docs/62 P0a's Keeper walks its loop until it turns on the hero (never without the Outworks), and docs/65's
                // on the open map (never without the open floor).
                if (OpenPackGoal(out float keeperX, out float keeperY) || KeeperPackGoal(out keeperX, out keeperY))
                    _waveMotion.Step(Step, keeperX, keeperY);
                else
                    _waveMotion.Step(Step, PackGoalX, PackGoalY);
            }

            // EncounterController.TickHorde: the horde stands from the floor's first step to the boss's fall - never on the
            // way down to the next floor - and the forge freezes it, from the forge's offer until the floor moves on from it,
            // as IsInNonCombatRoom reads; the walk to the next hall's district after it runs (until 2026-11-11 it froze too).
            // A frozen horde holds its strikes too since 2026-12-05 (EnemyAttack, HordeRule.HoldsStrike).
            private void TickHorde()
            {
                bool wanted = !_progress.IsComplete && !_gateExitOpen && !_descending;
                if (!wanted)
                {
                    if (_horde != null)
                        ReleaseHorde();
                    return;
                }
                if (_horde == null)
                    BeginHorde();
                if (_choices.IsOpen || _nonCombat)
                    return;

                _hordeMotion.Held = _pitHeld;
                _hordeMotion.Step(Step, PackGoalX, PackGoalY);
                // docs/65 B5's leash on the open map (never without the open floor), and on docs/66 M2's new floors (never
                // without the lever).
                StepOpenLeash();
                StepFloorLeash();
                // docs/62 P0a's Outworks and docs/65's open phase: the state by the phase's clock (never without either).
                if (!OpenHordeState(out HordeState state) && !OutworksHordeState(out state))
                {
                    bool bossRoom = _floor.Kinds[_progress.RoomIndex] == RoomKind.Boss;
                    state = bossRoom && _bossEnraged ? HordeState.Horde : HordeRule.StateFor(HallsCleared(), bossRoom);
                }
                if (state != _horde.State)
                    _horde.SetState(state);
                _horde.Tick(Step, _hordeAlive, _waveAlive, _hordeSpawns);
                for (int i = 0; i < _hordeSpawns.Count; i++)
                    SpawnHordeFoe(_hordeSpawns[i]);
            }

            private int HallsCleared()
            {
                // docs/65 7.6: after the open map's stair, the halls the room stands behind on today's floor 1 (the scene's).
                if (OpenRoomsPlayed && _progress.RoomIndex >= 0 && _progress.RoomIndex < _floor.Kinds.Length)
                    return OpenHallsCleared(_progress.RoomIndex);
                int cleared = 0;
                for (int i = 0; i < _progress.RoomIndex && i < _floor.Kinds.Length; i++)
                    if (IsHallKind(_floor.Kinds[i]))
                        cleared++;
                return cleared;
            }

            private void BeginHorde()
            {
                _horde = new HordeDriver(_levers, _floor.HordeRoles.Length, _run.Seed + _floor.FloorNumber);
                _bossEnraged = false;
                _hordeMotion = new PackMotion(BodySpacing, PackLayout.HalfWidth * FormationSpacing, Map, HeroX, HeroY);
            }

            private void SpawnHordeFoe(HordeDirector.Spawn spawn)
            {
                if (!TryHordeSpot(spawn.Ordinal, out float x, out float y))
                {
                    _result.HordeSpawnsDropped++;
                    return;
                }
                int slot = -1;
                for (int i = 0; i < _hordeFoes.Count; i++)
                {
                    if (_hordeFoes[i].Defeated)
                    {
                        slot = i;
                        break;
                    }
                }
                if (slot < 0 && _hordeMotion.Count >= PackLayout.MaxPackSize)
                {
                    _result.HordeSpawnsDropped++;
                    return;
                }

                // docs/72: the role's body, or the Husher in the Grunt's place when he is due (nothing without his lever).
                Enemy definition = HordeBody(_floor.HordeRoles[spawn.Role]);
                float scale = _heroStats.Difficulty;
                // The horde's growth and clock as the director reads them (HordeHealthNow, HordeDamageNow, HordeClockNow:
                // the director's own at the default levers; FoundryLevers.LaterHordeClockCap, research only, caps them). A
                // docs/67 champion (FoundryLevers.Progression; never without it) multiplies them through the same body the
                // tier takes (FloorScaling.Tiered: its multiplier at 1 is the growth itself).
                bool champion = HordeChampion(spawn);
                float damageBonus = FloorScaling.DamageBonus(
                    FloorScaling.Tiered(_floor.ClimbDamage, _tierDamage) * scale * HordeRule.DamageShare *
                    FloorScaling.Tiered(HordeDamageNow, ChampionDamageNow(champion)),
                    _floor.ModifierDamagePercent);
                Foe foe = CreateFoe(definition,
                    FloorScaling.Health(definition.Health,
                        FloorScaling.Tiered(_floor.ClimbHealth, _tierHealth) * scale * _levers.HordeHealthShare *
                        FloorScaling.Tiered(HordeHealthNow, ChampionHealthNow(champion)),
                        _floor.ModifierHealthPercent),
                    damageBonus, true);
                // An overrun floor's horde pays nothing (HordeClock.PaysExperience; docs/67's lever pays always,
                // HordePaysNow); otherwise its share - in the open phase the phase's own body (OpenPhase.HordeExperienceNow:
                // its share, nothing once the pay has ended), the scene's - and a champion's times its own (ChampionPay).
                foe.Experience = ChampionPay(!HordePaysNow
                    ? 0
                    : InOpenPhase
                        ? _openPhase.HordeExperienceNow(definition.Experience)
                        : TunedHordeExperience.Experience(definition.Experience, HordeExperienceShareNow), champion);
                foe.Motion = _hordeMotion;
                var placement = new EntryPlacement(EntrySides.SideOf(spawn.Ordinal, 0), 0f, x, y);
                if (slot >= 0)
                {
                    _hordeFoes[slot].Released = true;
                    _hordeMotion.Replace(slot, foe, placement, definition.Speed, foe.Weapon.Range);
                    _hordeFoes[slot] = foe;
                }
                else
                {
                    slot = _hordeMotion.Add(foe, placement, definition.Speed, foe.Weapon.Range);
                    _hordeFoes.Add(foe);
                }
                foe.Slot = slot;
                NewFloorSpawned(foe);
                _hordeAlive++;
                _result.HordeSpawned++;
            }

            // EncounterController.TryHordeSpot: the first of the floor's spots on the floor a body clear of the horde;
            // the spots are the active map's (IFloorMap.HordeSpot).
            private bool TryHordeSpot(int ordinal, out float x, out float y)
            {
                // docs/65 B5: on the open map the phase's spawns (OpenSpawns.Fill), never without the open floor.
                if (InOpenPhase)
                    return OpenSpawnSpot(ordinal, false, out x, out y);
                float clearSquared = BodySpacing * BodySpacing;
                IFloorMap map = Ground;
                int attempts = map.HordeSpotAttempts;
                for (int attempt = 0; attempt < attempts; attempt++)
                {
                    if (!map.HordeSpot(ordinal, attempt, HeroX, HeroY, out x, out y))
                        continue;
                    // docs/66 M2: never a spot in the Observatory's ash (nothing without the lever).
                    if (NewFloorRefusesSpot(x, y))
                        continue;
                    bool clear = true;
                    for (int i = 0; clear && i < _hordeFoes.Count; i++)
                    {
                        Foe other = _hordeFoes[i];
                        clear = other.Defeated ||
                                ArenaFloor.FloorDistanceSquared(x, y, _hordeMotion.XOf(other.Slot), _hordeMotion.YOf(other.Slot)) >=
                                clearSquared;
                    }
                    if (clear)
                        return true;
                }
                x = y = 0f;
                return false;
            }

            private void ReleaseHorde()
            {
                for (int i = 0; i < _hordeFoes.Count; i++)
                    _hordeFoes[i].Released = true;
                _hordeFoes.Clear();
                _horde = null;
                _hordeMotion = null;
                _hordeAlive = 0;
            }

            // ---------------------------------------------------------------------------------------------------------
            // Deaths and damage
            // ---------------------------------------------------------------------------------------------------------

            // Health.ApplyDamage on an enemy: whatever lands is attributed, the first hit remembered, enrage read.
            public void FoeDamaged(Foe foe, DamageContext context)
            {
                // docs/52's Thornling under the ash cannot be struck (DescentSimulation.Gloam.cs).
                if (!foe.Health.IsAlive || foe.Burrowed)
                    return;
                // docs/62 P0a: a strike on the Keeper's pack turns it on the hero (nothing without the Outworks), and docs/65's
                // on the open map (nothing without the open floor).
                KeeperStruck(foe);
                OpenFoeStruck(foe);
                float before = foe.Health.Current;
                if (foe.FirstHitAt < 0f && context.Amount > 0f)
                    foe.FirstHitAt = _seconds;
                // FoundryLevers.WardenGuardShare: the Warden takes all of a blow only in the window after its own.
                if (foe.GateBoss && _levers.WardenGuardShare != 1f &&
                    (GateMarked || !GateHoldsWeaponFor(_levers.WardenGuardOpenSeconds)))
                    context = new DamageContext(context.Amount * _levers.WardenGuardShare, context.Source, context.IsCritical);
                DamageSource source = _source;
                // docs/82: a docs/69 hero's skills on a gate boss at its kit's share (the Beaconkeeper's 0.75; 1, untouched, for
                // the others), through the body the scene's AbilityController takes it through - but where a research lever
                // named this skill's own (KitSkillHit).
                if (foe.GateBoss && _kit != null && _kit.SkillsBossShare != 1f &&
                    (source == DamageSource.Ability || (source == DamageSource.Skill && !_kitSkillShareTaken)))
                    context = new DamageContext(BeaconkeeperRule.OnGateBoss(context.Amount, true, _kit.SkillsBossShare), context.Source,
                        context.IsCritical);
                FoundryWeaponWork striking = source == DamageSource.Weapon ? _striking : null;
                if (striking != null && striking.Id == DaggersId && foe.GateBoss && _levers.DaggersWardenDamage != 1f)
                    context = new DamageContext(ScaleOf(context.Amount, _levers.DaggersWardenDamage), context.Source, context.IsCritical);
                if (striking != null && striking.Id == DaggersId && (_levers.DaggersEliteLeaderOnly ? foe.EliteLeader : foe.Elite))
                {
                    float scale = context.IsCritical ? _levers.DaggersEliteDamage * _levers.DaggersEliteCritDamage : _levers.DaggersEliteDamage;
                    if (scale != 1f)
                        context = new DamageContext(ScaleOf(context.Amount, scale), context.Source, context.IsCritical);
                }
                if (striking != null && striking.Id == SwordId)
                {
                    float scale = SwordDamageScale(foe);
                    if (scale != 1f)
                        context = new DamageContext(ScaleOf(context.Amount, scale), context.Source, context.IsCritical);
                    if (_levers.SwordKnockbackUnits > 0f && !foe.GateBoss && foe.Definition.Speed > 0f)
                        foe.StaggeredUntil = Math.Max(foe.StaggeredUntil, _seconds + _levers.SwordKnockbackUnits / foe.Definition.Speed);
                }
                // The Daggers' design levers (research 2026-11-11): the execute on their own landings, and the mark's share on
                // every weapon's landing on a marked enemy - a wound's tick takes neither.
                if (striking != null && striking.Id == DaggersId && !_bleedTick && _levers.DaggersExecuteBelow > 0f &&
                    foe.Health.Current < foe.Health.Maximum * _levers.DaggersExecuteBelow)
                    context = new DamageContext(ScaleOf(context.Amount, _levers.DaggersExecuteDamage), context.Source, context.IsCritical);
                float markShare = striking != null && !_bleedTick && _levers.DaggersMarkShare > 0f && foe.MarkedUntil > _seconds
                    ? _levers.DaggersMarkShare
                    : 0f;
                if (markShare > 0f)
                    context = new DamageContext(ScaleOf(context.Amount, 1f + markShare), context.Source, context.IsCritical);
                // The Riftblade's Sever (research 2026-11-11): every weapon's landing on its marked enemy deals the mark's
                // share more, and the execute's x2 below its threshold (SeverRule.DamageOn); the extra is the ability's work.
                float severShare = 0f;
                if (striking != null && foe.SeveredUntil > _seconds)
                {
                    float severed = SeverRule.DamageOn(context.Amount, foe.Health.Current, foe.Health.Maximum);
                    severShare = severed > 0f ? (severed - context.Amount) / severed : 0f;
                    context = new DamageContext(severed, context.Source, context.IsCritical);
                }
                // docs/69's Signal Flare: its mark, read as Sever's - its share of what lands is the ability's work.
                else if (striking != null && _kit != null && foe.BeaconUntil > _seconds)
                    context = BeaconMarked(foe, context, out severShare);
                // The Mirror Sentry's guard (MirrorGuardRule, DescentSimulation.Vaults.cs), once it has been stepped.
                if (foe.Guard != null)
                    context = SentryGuard(foe, context, source);
                // docs/52's Cinder Bloom's bark (BloomRule, DescentSimulation.Gloam.cs), once its clock runs.
                if (foe.Bloom != null)
                    context = BloomBark(foe, context);
                // docs/52's stuck Thornling, read for the report (DescentSimulation.Gloam.cs).
                if (foe.Thorn != null && source == DamageSource.Weapon && foe.Thorn.IsStuck)
                    _result.ThornStuckLandings++;
                bool proc = striking != null && StrikeHasProcced();
                float struck = context.Amount;
                foe.Health.ApplyDamage(context);
                float dealt = before - foe.Health.Current;
                float bySever = severShare > 0f ? dealt * severShare : 0f;
                if (bySever > 0f && _kit != null)
                    _result.MarkDealt += bySever;
                if (striking != null && dealt > 0f)
                {
                    FoundryWeaponWork marker = markShare > 0f ? DaggersWork() : null;
                    float marked = marker != null ? dealt * markShare / (1f + markShare) : 0f;
                    Attribute(striking, foe, bySever > 0f ? dealt - marked - bySever : dealt - marked, proc);
                    if (marked > 0f)
                        Attribute(marker, foe, marked, proc, false);
                }
                if (striking != null && striking.Id == DaggersId && !_bleedTick && !proc)
                    DaggersLanded(foe, struck);
                switch (source)
                {
                    case DamageSource.Weapon:
                        if (bySever > 0f)
                        {
                            _result.DealtByWeapons += dealt - bySever;
                            _result.DealtByAbility += bySever;
                            if (foe.GateBoss)
                            {
                                _result.WardenFromWeapons += dealt - bySever;
                                _result.WardenFromAbility += bySever;
                            }
                            break;
                        }
                        _result.DealtByWeapons += dealt;
                        if (foe.GateBoss)
                            _result.WardenFromWeapons += dealt;
                        break;
                    case DamageSource.Bleed:
                        _result.DealtByBleed += dealt;
                        if (foe.GateBoss)
                            _result.WardenFromBleed += dealt;
                        if (dealt > 0f && _bleedSlot >= 0)
                        {
                            FoundryWeaponWork bleeder = WorkAt(_bleedSlot);
                            Attribute(bleeder, foe, dealt, false, false);
                            bleeder.DealtByBleed += dealt;
                            if (foe.GateBoss)
                                bleeder.BleedWarden += dealt;
                            if (foe.EliteLeader)
                                bleeder.BleedEliteLeader += dealt;
                        }
                        break;
                    case DamageSource.Burn:
                        _result.DealtByBurn += dealt;
                        if (foe.GateBoss)
                            _result.WardenFromBurn += dealt;
                        break;
                    case DamageSource.Ability:
                        _result.DealtByAbility += dealt;
                        if (foe.GateBoss)
                            _result.WardenFromAbility += dealt;
                        break;
                    case DamageSource.Skill:
                        SkillDealt(foe, dealt);
                        break;
                    default:
                        _result.DealtByPit += dealt;
                        if (foe.GateBoss)
                            _result.WardenFromPit += dealt;
                        break;
                }
                _result.BucketDamage[Bucket()] += dealt;
                if (foe.Enrage != null && foe.Enrage.Evaluate(foe.Health.Current, foe.Health.Maximum))
                    foe.Weapon.AddModifier(UpgradeStat.AttackSpeed, new StatModifier(ModifierOperation.Percent, 1f));
            }

            // weapon_effectiveness: a landing of the striking weapon's, on what it fell, and whether its evolution's proc
            // dealt it.
            // A landing is false for the Daggers' mark's share of another landing (research 2026-11-11), and a wound's tick
            // is no landing either: neither counts as one.
            private void Attribute(FoundryWeaponWork work, Foe foe, float dealt, bool proc, bool landing = true)
            {
                if (work.Id == DaggersId)
                    foe.DaggersLanded = true;
                // docs/69's passives' extra landings (KitLand) are the weapon's work but no landing of its own, as a wound's
                // tick is not.
                if (landing && !_bleedTick && !_kitTick)
                {
                    if (proc)
                    {
                        work.ProcLandings++;
                        work.DealtByProcs += dealt;
                    }
                    else
                    {
                        work.Landings++;
                    }
                }
                if (foe.GateBoss)
                    work.DealtWarden += dealt;
                else if (foe.Horde)
                    work.DealtHorde += dealt;
                else
                    work.DealtNode += dealt;
                if (foe.Elite)
                    work.DealtElite += dealt;
                if (foe.EliteLeader)
                    work.DealtEliteLeader += dealt;
                if (work.EvolvedAt >= 0f)
                    work.DealtAfterEvolving += dealt;
            }

            // The Daggers' work on this floor, null before they joined the loadout (research 2026-11-11).
            private FoundryWeaponWork DaggersWork()
            {
                for (int i = 0; i < _result.WeaponWork.Count; i++)
                    if (_result.WeaponWork[i].Id == DaggersId)
                        return _result.WeaponWork[i];
                return null;
            }

            // A landing of a Daggers strike, of what it struck for: the bleed's wound and the mark (FoundryLevers' Daggers
            // design levers, research 2026-11-11). Nothing at the shipped levers.
            private void DaggersLanded(Foe foe, float struck)
            {
                if (_throwing)
                    _thrownBlade = struck;
                if (!foe.IsAlive)
                    return;
                if (_levers.DaggersMarkShare > 0f)
                    foe.MarkedUntil = _seconds + _levers.DaggersMarkSeconds;
                if (_levers.DaggersBleedShare > 0f && _levers.DaggersBleedSeconds > 0f && struck > 0f &&
                    !(_levers.DaggersBleedSparesGateBoss && foe.GateBoss))
                {
                    if (foe.WoundRates == null)
                    {
                        foe.WoundRates = new List<float>(4);
                        foe.WoundEnds = new List<float>(4);
                    }
                    if (foe.WoundRates.Count == 0)
                        _bleeding.Add(foe);
                    foe.WoundRates.Add(struck * _levers.DaggersBleedShare / _levers.DaggersBleedSeconds);
                    foe.WoundEnds.Add(_seconds + _levers.DaggersBleedSeconds);
                }
            }

            // The Daggers' wounds (research 2026-11-11): each open wound deals its rate a frame, as the Daggers' damage; a
            // wound opened this frame first ticks next frame, and the wounds stop with the hero.
            private void TickBleeds()
            {
                FoundryWeaponWork daggers = DaggersWork();
                for (int i = _bleeding.Count - 1; i >= 0; i--)
                {
                    Foe foe = _bleeding[i];
                    float damage = 0f;
                    for (int w = foe.WoundRates.Count - 1; w >= 0; w--)
                    {
                        float left = foe.WoundEnds[w] - (_seconds - Step);
                        bool opened = foe.WoundEnds[w] - _levers.DaggersBleedSeconds < _seconds - Step * .5f;
                        if (opened && left > 0f)
                            damage += foe.WoundRates[w] * Math.Min(Step, left);
                        if (foe.WoundEnds[w] <= _seconds)
                        {
                            foe.WoundRates.RemoveAt(w);
                            foe.WoundEnds.RemoveAt(w);
                        }
                    }
                    if (foe.Released || !foe.IsAlive || !_heroHealth.IsAlive || daggers == null)
                    {
                        foe.WoundRates.Clear();
                        foe.WoundEnds.Clear();
                    }
                    else if (damage > 0f)
                    {
                        _source = DamageSource.Weapon;
                        _striking = daggers;
                        _strikingWeapon = null;
                        _bleedTick = true;
                        foe.ApplyDamage(new DamageContext(damage, _hero));
                        _bleedTick = false;
                        _striking = null;
                    }
                    if (foe.WoundRates.Count == 0)
                        _bleeding.RemoveAt(i);
                }
            }

            // A ready Daggers with no enemy within its reach (research 2026-11-11): a throw at the nearest enemy within the
            // throw's reach, else a lunge - the hero dashed at the lunge's enemy - each on its own clock; null for neither.
            private Foe DaggersReach()
            {
                if (_levers.DaggersThrowReach > 0f && _seconds >= _nextThrow)
                {
                    Foe thrown = _levers.DaggersThrowHeaviest || _levers.DaggersThrowSparesGateBoss
                        ? AcquireHeaviest(_levers.DaggersThrowReach, !_levers.DaggersThrowHeaviest, _levers.DaggersThrowSparesGateBoss)
                        : Acquire(_levers.DaggersThrowReach);
                    if (thrown != null)
                    {
                        _nextThrow = _seconds + _levers.DaggersThrowEvery;
                        _result.DaggersThrows++;
                        _throwing = true;
                        return thrown;
                    }
                }
                if (_levers.DaggersLungeReach > 0f && _seconds >= _nextLunge)
                {
                    Foe lunged = _levers.DaggersLungeHeaviest ? AcquireHeaviest(_levers.DaggersLungeReach) : Acquire(_levers.DaggersLungeReach);
                    if (lunged != null)
                    {
                        _nextLunge = _seconds + _levers.DaggersLungeCooldown;
                        _result.DaggersLunges++;
                        float dx = lunged.X - HeroX, dy = lunged.Y - HeroY;
                        float distance = (float)Math.Sqrt(dx * dx + dy * dy);
                        if (distance > _levers.DaggersLungeStop)
                            _heroMotion.Move(dx / distance, dy / distance,
                                (distance - _levers.DaggersLungeStop) / _heroMotion.Speed, Map);
                        return lunged;
                    }
                }
                return null;
            }

            // The throw's other blades (research 2026-11-11): one at each next-nearest living enemy within the throw's reach
            // of the hero, each dealing what the target's blade dealt, as landings of the Daggers' strike (no proc's).
            private void ThrowFan(Foe target)
            {
                CollectNear(target, HeroX, HeroY, _levers.DaggersThrowReach, _fan);
                WeaponRuntime striking = _strikingWeapon;
                _strikingWeapon = null;
                float blade = _thrownBlade;
                if (_levers.DaggersThrowSparesGateBoss)
                    _fan.RemoveAll(foe => ((Foe)foe).GateBoss);
                for (int i = 0; i < _fan.Count && i < _levers.DaggersThrowBlades - 1; i++)
                    if (_fan[i].IsAlive)
                        _fan[i].ApplyDamage(new DamageContext(blade, _hero));
                _strikingWeapon = striking;
            }

            // The living target of most maximum health within range, the nearest of those on a tie - or with nearest the
            // nearest, the earlier on a tie, as Acquire - leaving the gate boss out with sparesGateBoss (research 2026-11-11).
            private Foe AcquireHeaviest(float range, bool nearest = false, bool sparesGateBoss = false)
            {
                Foe heaviest = null;
                float rangeSquared = range * range, heaviestDistance = 0f;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe candidate = TargetAt(i);
                    if (!IsValid(candidate) || (sparesGateBoss && candidate.GateBoss))
                        continue;
                    float distanceSquared = ArenaFloor.FloorDistanceSquared(candidate.X, candidate.Y, HeroX, HeroY);
                    if (distanceSquared > rangeSquared)
                        continue;
                    if (nearest ? heaviest == null || distanceSquared < heaviestDistance
                            : heaviest == null || candidate.Health.Maximum > heaviest.Health.Maximum ||
                              (candidate.Health.Maximum == heaviest.Health.Maximum && distanceSquared < heaviestDistance))
                    {
                        heaviest = candidate;
                        heaviestDistance = distanceSquared;
                    }
                }
                return heaviest;
            }

            // Whether the weapon striking now has fired a pulse, a splinter or a kill burst since the strike began: each
            // counter rises before its damage lands, and all three come after the strike's own landings (WeaponRuntime).
            private bool StrikeHasProcced() =>
                _strikingWeapon != null && ProcsFired(_strikingWeapon) > _procsBeforeStrike;

            private static int ProcsFired(WeaponRuntime weapon) =>
                weapon.PulsesFired + weapon.SplintersFired + weapon.KillBurstsFired;

            // The work of the weapon in this loadout slot, from the frame it was first seen there.
            private FoundryWeaponWork WorkAt(int slot)
            {
                while (_result.WeaponWork.Count <= slot && _result.WeaponWork.Count < _loadout.Count)
                    _result.WeaponWork.Add(new FoundryWeaponWork
                    {
                        Id = _loadout.At(_result.WeaponWork.Count).WeaponId, HeldFrom = FloorTime
                    });
                return _result.WeaponWork[slot];
            }

            // Who landed the blow being applied now: the striking weapon, the burn, the ability or the pit.
            private string KillingBlow()
            {
                switch (_source)
                {
                    case DamageSource.Weapon:
                        return _striking?.Id;
                    case DamageSource.Burn:
                        return FoundryKill.KilledByBurn;
                    case DamageSource.Ability:
                        return FoundryKill.KilledByAbility;
                    case DamageSource.Bleed:
                        return FoundryKill.KilledByBleed;
                    case DamageSource.Skill:
                        return FoundryKill.KilledBySkill;
                    default:
                        return FoundryKill.KilledByPit;
                }
            }

            // EncounterController.OnEnemyDied / OnHordeEnemyDied, CombatSetup.OnEnemyDefeated's drop, then the enemy's
            // BurnStatus.OnDied - the order their Died handlers were subscribed in.
            private void FoeDied(Foe foe)
            {
                if (foe.Released || foe.Defeated)
                    return;
                foe.Defeated = true;
                // docs/69's new heroes' readings: a passive's kill, an enemy felled while flare-marked (nothing for any other).
                if (_kit != null)
                    KitFoeFell(foe);
                if (GlassCopyFell(foe))
                    return;
                // docs/64's Myrr's saplings and grown Thornlings (DescentSimulation.Myrr.cs): none without her.
                if (_garden != null && GardenFell(foe))
                    return;
                if (foe.EliteLeader)
                    EliteLeaderFell(foe);
                NewFloorFell(foe);
                // docs/52's research pollen clouds (DescentSimulation.Gloam.cs), off by default.
                if (_clouds != null)
                    WraithFell(foe);
                _result.Kills.Add(new FoundryKill(foe.Definition.Name, foe.Horde, _seconds - foe.SpawnedAt,
                    foe.FirstHitAt >= 0f ? _seconds - foe.FirstHitAt : 0f, KillingBlow(),
                    _source == DamageSource.Weapon && StrikeHasProcced(), FloorTime, foe.DaggersLanded));
                _result.BucketKills[Bucket()]++;
                _roomKills++;
                if (foe.Horde)
                {
                    _hordeAlive--;
                    _result.HordeKills++;
                    _horde?.Fell();
                    _rewards.TryDropKill(foe, foe.Experience, 0, foe.X, foe.Y, _drops);
                    // docs/65 B5: the open phase's experience by its source (never without the open floor).
                    OpenHordeFell(foe);
                }
                else if (OpenFoeDied(foe))
                {
                    // docs/65 B5's Keeper, Bell and challenge (DescentSimulation.OpenMap.cs); never without the open floor.
                }
                else if (OutworksFoeDied(foe))
                {
                    // docs/62 P0a's Keeper and Bell (DescentSimulation.Outworks.cs); never without the Outworks.
                }
                else if (_swarm != null)
                    SwarmFoeDied(foe);
                else
                {
                    _waveAlive--;
                    _result.WaveKills++;
                    if (foe.GateBoss)
                    {
                        _result.WardenSeconds = _seconds - _waveStartedAt;
                        _result.BossLeft = 0f;
                    }
                    if (_waveAlive == 0)
                        _fight.Clear();
                    _rewards.TryDropKill(foe, foe.Experience, foe.Gold, foe.X, foe.Y, _drops);
                    if (_waveAlive == 0)
                        WaveCleared(foe);
                    if (_waveAlive == 0 && _progress.IsFinalWave)
                        AdvanceFloor();
                }

                if (foe.Burn == null)
                    return;
                bool spreads = foe.Burn.Spreads;
                foe.Burn.Clear();
                if (!spreads)
                    return;
                CollectNear(foe, BurnRule.SpreadRadius, _spread);
                int count = Math.Min(BurnRule.SpreadTargets, _spread.Count);
                for (int i = 0; i < count; i++)
                    Ignite((Foe)_spread[i], BurnRule.SpreadStacks, true);
            }

            private void WaveCleared(Foe last)
            {
                float seconds = _seconds - _waveStartedAt;
                if (_trace != null)
                    Emit($"wave_clear room={_roomIndex + 1} wave={_waveIndex + 1} active={N(seconds)} hp={N(_heroHealth.Current)}");
                if (_roomIndex >= 0 && _floor.Kinds[_roomIndex] != RoomKind.Boss)
                    _result.WaveSeconds[_roomIndex] = Math.Max(0f, _result.WaveSeconds[_roomIndex]) + seconds;
                if (_gateBossWave)
                {
                    _result.BossSeconds = seconds;
                    _result.BossLeft = 0f;
                    _bossFellAt = _seconds;
                }
            }

            private float _bossFellAt = -1f;

            // BurnStatus.On and Ignite: a living enemy only; its first stack adds the status, which ticks from the next frame.
            private void Ignite(Foe foe, int stacks, bool spread)
            {
                if (foe == null || foe.Released || !foe.IsAlive)
                    return;
                if (foe.Burn == null)
                {
                    foe.Burn = new BurnState();
                    foe.BurnFresh = true;
                    _burning.Add(foe);
                }
                // Every burn here is the hero's, a spread's included: the gear's burn factor, as BurnStatus passes it on.
                foe.Burn.Apply(stacks, spread, _burnFactor);
            }

            // Health.ApplyDamage on the hero, and its Damaged event as the measurement and the death report read it.
            public void HeroDamaged(DamageContext context)
            {
                if (!_heroHealth.IsAlive || context.Amount == 0f)
                    return;
                // docs/62 P0a: a hero mid-arc over the pit is out of every blow's reach (the scene's guard on its Health).
                if (Airborne)
                {
                    _result.HitsTurnedAirborne++;
                    return;
                }
                // Phase Dash's guard (the Riftblade) is the hero's HealthState's own (HealthState.Guarded, set at the walk
                // step): a hit within its GuardSeconds from the dash's first step is turned away there - an enemy's strike,
                // the Warden's slam, the pit's spill - and counted (HeroTurned), so nothing lands below.
                float before = _heroHealth.Current;
                // docs/69's Bastion: what its armour keeps off the hit, read before it lands, goes to the halo's bank
                // (BastionRule.Prevented; 0 for every other hero).
                float prevented = _kit != null ? KitPrevented(context) : 0f;
                _heroHealth.ApplyDamage(context);
                if (prevented > 0f)
                    BankRetort(context, prevented);
                float taken = before - _heroHealth.Current;
                if (taken <= 0f)
                    return;
                if (_skills != null)
                    SkillsTookABlow(context);
                _lastHeroHit = _seconds;
                if (VaultsOn || _sentryFloor)
                    VaultsTaken(context, taken);
                EliteTaken(context, taken);
                NewFloorTaken(context, taken);
                if (_garden != null)
                    MyrrTaken(context, taken);
                if (context.Source is Foe foe)
                {
                    _lastAttacker = foe;
                    _lastHarm = (foe.Horde ? "horde " : foe.GateBoss ? string.Empty : foe.Escort ? "escort " : "wave ") +
                                foe.Definition.Name;
                    if (foe.Horde && GateBoss != null)
                        _result.FightTakenFromHorde += taken;
                    if (foe.Escort && GateBoss != null)
                        _result.FightTakenFromEscort += taken;
                    if (foe.Horde && _nonCombat)
                    {
                        _result.ForgeTakenFromHorde += taken;
                        _result.ForgeHordeStrikes++;
                    }
                    if (foe.Horde)
                        _result.TakenFromHorde += taken;
                    else if (foe.GateBoss && _harmIsSlam)
                        _result.TakenFromSlams += taken;
                    else if (foe.GateBoss)
                        _result.TakenFromWarden += taken;
                    else
                        _result.TakenFromWave += taken;
                    // docs/76 section 3.1: the gate boss's own blow and what it took, as the scene's telemetry reads it (boss_end's
                    // boss_harm; SimulationTelemetry), at full precision.
                    if (foe.GateBoss && !foe.Horde && _trace != null)
                        Emit($"boss_harm taken={taken.ToString("R", System.Globalization.CultureInfo.InvariantCulture)} slam={_harmIsSlam}");
                    if (_harmIsSlam)
                        _lastHarm = _nine != null ? NineDownbeatHarm : _lens != null ? AstronomerSpotHarm : WardenSlamHarm;
                    if (_newFloorHarm != null)
                        _lastHarm = _newFloorHarm;
                }
                else if (_hazardHarm != null)
                {
                    _result.TakenFromHazards += taken;
                    _lastHarm = _hazardHarm;
                }
                else
                {
                    _result.TakenFromPit += taken;
                    if (GateBoss != null)
                        _result.FightTakenFromPit += taken;
                    _lastHarm = "pit";
                }
                HarmPlace place = Place();
                // FoundryLevers.CountsHarmByPlace: the health lost by place and blow, for the research's tables alone.
                if (_result.TakenBy != null)
                {
                    string key = PlaceName(place, _roomIndex + 1) + "|" + _lastHarm;
                    _result.TakenBy.TryGetValue(key, out float sum);
                    _result.TakenBy[key] = sum + taken;
                }
                float share = _heroHealth.Current / Math.Max(1f, _heroHealth.Maximum);
                if (share < _result.LowestHealthShare)
                {
                    _result.LowestHealthShare = share;
                    _result.LowestRoom = _roomIndex + 1;
                    _result.LowestPlace = place;
                    _result.LowestHarm = _lastHarm;
                }
                if (!_heroHealth.IsAlive && _result.DeathRoom < 0)
                    RecordDeath();
            }

            private bool _harmIsSlam;

            // Where the hero is hurt, for FoundryResult.LowestPhase and TakenBy: the Warden's fight, a room's node fight, or
            // the walk between (a room's hall marked, or nothing standing but the horde).
            private HarmPlace Place() =>
                _gateBossWave && _waveAlive > 0 ? HarmPlace.Boss : _waveAlive > 0 ? HarmPlace.Room : HarmPlace.Between;

            private void RecordDeath()
            {
                _result.DeathRoom = _roomIndex + 1;
                _result.Killer = _lastHarm;
                if (_trace != null)
                    Emit($"run_end defeat room={_roomIndex + 1} killer={_lastHarm} level={_run.Level}");
                if (RecordOpenDeath())
                {
                    // docs/65 B5's open phase: "open" or "open bell" (never without the open floor).
                }
                else if (RecordOutworksDeath())
                {
                    // docs/62 P0a's phase: "outworks" or "bell" (never without the Outworks).
                }
                else if (_swarm != null)
                    RecordSwarmDeath();
                else if (_roomSiteOpen)
                    _result.DeathPhase = "walk";
                else if (_gateExitOpen)
                    _result.DeathPhase = "exit";
                else if (_descending)
                    _result.DeathPhase = "descent";
                else if (_nonCombat)
                    _result.DeathPhase = "forge";
                else if (_gateHeld)
                    _result.DeathPhase = GateWaitPhase;
                else if (_gateBossWave && _waveAlive > 0)
                    _result.DeathPhase = "boss";
                else if (_waveAlive > 0)
                    _result.DeathPhase = "wave " + (_waveIndex + 1);
                else
                    _result.DeathPhase = "between waves";
                // CombatSetup.OnHeroDied: the run ends, and with it every burn and every offer.
                _run.End(RunOutcome.Defeat);
            }

            // ---------------------------------------------------------------------------------------------------------
            // The hero's and the enemies' attacks, the burns
            // ---------------------------------------------------------------------------------------------------------

            // The hero's targets in the order Targeting holds them: the wave's, then the horde's living enemies.
            private int TargetCount => _wave.Count + _hordeFoes.Count;

            private Foe TargetAt(int index) => index < _wave.Count ? _wave[index] : _hordeFoes[index - _wave.Count];

            // docs/52's Thornling under the ash (DescentSimulation.Gloam.cs) is no target either: it cannot be struck.
            private static bool IsValid(Foe foe) => foe != null && !foe.Released && foe.IsAlive && !foe.Burrowed;

            // Targeting.Acquire for the hero: the nearest living target within range, the earlier on a tie.
            private Foe Acquire(float range)
            {
                Foe nearest = null;
                float nearestDistanceSquared = range * range;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe candidate = TargetAt(i);
                    if (!IsValid(candidate))
                        continue;
                    float distanceSquared = ArenaFloor.FloorDistanceSquared(candidate.X, candidate.Y, HeroX, HeroY);
                    if (nearest == null ? distanceSquared <= nearestDistanceSquared : distanceSquared < nearestDistanceSquared)
                    {
                        nearest = candidate;
                        nearestDistanceSquared = distanceSquared;
                    }
                }
                return nearest;
            }

            // Targeting.CollectNear: the other living targets within radius of the centre, nearest first, earlier on ties.
            private void CollectNear(Foe centre, float radius, List<IDamageable> results) =>
                CollectNear(centre, centre.X, centre.Y, radius, results);

            private void CollectNear(Foe centre, float originX, float originY, float radius, List<IDamageable> results)
            {
                results.Clear();
                _distances.Clear();
                float radiusSquared = radius * radius;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe candidate = TargetAt(i);
                    if (candidate == centre || !IsValid(candidate))
                        continue;
                    float distanceSquared = ArenaFloor.FloorDistanceSquared(candidate.X, candidate.Y, originX, originY);
                    if (distanceSquared > radiusSquared)
                        continue;
                    int insertAt = results.Count;
                    while (insertAt > 0 && _distances[insertAt - 1] > distanceSquared)
                        insertAt--;
                    results.Insert(insertAt, candidate);
                    _distances.Insert(insertAt, distanceSquared);
                }
            }

            // AttackController's kill-burst neighbourhood: the living targets near a fallen enemy, where it fell.
            IReadOnlyList<IDamageable> INeighbourhood.Near(IDamageable centre, float radius)
            {
                if (centre is Foe foe)
                    CollectNear(foe, radius, _burst);
                else
                    _burst.Clear();
                return _burst;
            }

            // AttackController.Update for the hero: every weapon in slot order, each ticking, acquiring its own target with
            // its own reach and gathering its circles; Ember Memory sets each struck enemy alight (CombatSetup.IgniteStruck).
            private void HeroAttacks()
            {
                if (!_heroHealth.IsAlive)
                    return;
                for (int slot = 0; slot < _loadout.Count; slot++)
                {
                    WeaponRuntime weapon = _loadout.At(slot).Runtime;
                    // docs/69's Overclock readies a new hero's weapons faster while it holds (KitWeaponStep).
                    weapon.Tick(_kit != null ? KitWeaponStep() : Step);
                    // docs/70's Ember Mines lay rather than strike: their slot steps its field, bursts what was stepped on
                    // and lays a mine when ready (MinesSlot; no other weapon lays mines).
                    if (weapon.Pattern.LaysMines)
                    {
                        MinesSlot(slot, weapon);
                        continue;
                    }
                    if (!weapon.IsReady)
                        continue;
                    // Its Range, or an aura's own circle (WeaponRuntime.TargetReach), as AttackController acquires - or, for
                    // docs/69's Beaconkeeper's Forge Bow, an elite or the gate boss within it first (Beacon, KitAcquire).
                    Foe target = _kit != null ? KitAcquire(slot, weapon.TargetReach) : Acquire(weapon.TargetReach);
                    // The Daggers' throw or lunge (research 2026-11-11), off at the shipped levers.
                    if (target == null && _levers.ReachesForDaggers && _loadout.At(slot).WeaponId == DaggersId)
                        target = DaggersReach();
                    if (target == null)
                        continue;
                    _nearby.Clear();
                    float splashRadius = weapon.SplashRadius;
                    if (_levers.SwordSweepRadius > 0f && WorkAt(slot).Id == SwordId)
                        SwordSweep(target, WorkAt(slot).EvolvedAt >= 0f);
                    else if (splashRadius > 0f && weapon.Pattern.StrikesRoundWielder)
                        // docs/63's Cinder Saw: an aura's circle round the hero, as AttackController gathers it.
                        CollectNear(null, HeroX, HeroY, splashRadius, _nearby);
                    else if (splashRadius > 0f && weapon.Pattern.StrikesAlongLine)
                        // docs/70's Searing Lance: the line from the hero through the target to its reach.
                        CollectAlongLine(target, weapon.TargetReach, splashRadius, _nearby);
                    else if (splashRadius > 0f)
                        CollectNear(target, splashRadius, _nearby);
                    _pulse.Clear();
                    if (weapon.PulseDamage > 0f)
                        CollectNear(null, HeroX, HeroY, weapon.PulseRadius, _pulse);
                    _crit.Clear();
                    if (weapon.CritSplash > 0f)
                        CollectNear(target, weapon.CritSplashRadius, _crit);
                    _source = DamageSource.Weapon;
                    _striking = WorkAt(slot);
                    _strikingWeapon = weapon;
                    _procsBeforeStrike = ProcsFired(weapon);
                    // The Riftblade's Quicksilver Stride, on the Daggers (or every weapon, the research's lever): the weapon
                    // carries the stride (WeaponRuntime.Momentum, the scene's CombatSetup hands it the same) and its strike
                    // crits primed unless its rhythm does - the rhythm, then the primed crit, then the roll. Off for every
                    // other hero, whose weapons carry none.
                    bool strides = _stride != null && StridesWith(_striking.Id);
                    if (_stride != null)
                        weapon.Momentum = strides ? _stride : null;
                    // Quicksilver Flurry's window (docs/46's skill 2): the stride primed for every strike of its weapon, in the
                    // strike itself (WeaponRuntime.TryAttack's MomentumState.PrimeForFlurry, the scene's one body).
                    bool flurry = strides && _stride.Flurrying;
                    // AttackController.GateBoss: the gate boss WardenSlamService handed the hero's attacker at its step
                    // (StepWarden's _slamBoss), on which each weapon lands its share (WardenRule: the Sword's 1.5). And
                    // AttackController.Elites: the elite room's Captain while its wave stands (EncounterController.Elites),
                    // on which each weapon lands its share (EliteRule: the Daggers' 2).
                    // docs/69's Voltwright's arcs leave from where the shell's target stood as it was struck.
                    float targetX = _kit != null ? target.X : 0f;
                    float targetY = _kit != null ? target.Y : 0f;
                    bool struck = weapon.TryAttack(target, _hero, _nearby, _pulse, _crit, weapon.KillBurst > 0f ? this : null,
                        _slamBoss, _elites);
                    // docs/69's new heroes' passives after a strike of the weapon they ride on: the Saw's retort flare, the
                    // Mortar's arcs, the Bow's kindling (nothing for any other hero).
                    if (_kit != null && struck)
                        KitStruck(slot, weapon, target, targetX, targetY);
                    // docs/70's Gravity Anvil pins what it struck (PinStruck; nothing for any other weapon).
                    if (struck && weapon.Pattern.HoldsACrowd)
                        PinStruck(slot, target);
                    // Quicksilver Stride's wound (CombatSetup.OpenWound, on StruckWith): a crit of the stride's weapon - its
                    // rhythm's, a rolled one or the primed one - opens a wound of its share of the landing on the strike's own
                    // target after its shares (WeaponRuntime.LastLanding); no splash, splinter, pulse or tick opens one.
                    if (strides && struck)
                    {
                        if (weapon.LastStrikePrimed)
                        {
                            if (flurry)
                                _result.FlurryCrits++;
                            _result.MomentumCrits++;
                            if (CritSplashRule.Splinters(true, weapon.CritSplash))
                                _result.PrimedSplinters++;
                        }
                        if (weapon.LastStrikeCritical)
                            OpenWound(target, slot, BleedRule.WoundOf(weapon.LastLanding, _rift.WoundShare));
                    }
                    if (struck)
                        _striking.Strikes++;
                    // The throw's fan (research 2026-11-11): its other blades, off at the shipped levers.
                    if (_throwing && struck && _levers.DaggersThrowBlades > 1)
                        ThrowFan(target);
                    _throwing = false;
                    _striking = null;
                    _strikingWeapon = null;
                    if (!struck)
                        continue;
                    _lastStrike = _seconds;
                    if (_result.FirstStrikeSeconds < 0f)
                        _result.FirstStrikeSeconds = FloorTime;
                    if (_heroDefinition.EmberMemory)
                        Ignite(target, 1, false);
                }
            }

            // FoundryLevers' Sword sweep (research): the enemies within the sweep's circle round the hero and within its arc
            // centred on the target, nearest the hero first; before the Sword evolves, under SwordSweepAtEvolution, the
            // shipped cleave's one neighbour within 2 units of the target instead (the sweep's share is then the cleave's).
            private void SwordSweep(Foe target, bool evolved)
            {
                if (_levers.SwordSweepAtEvolution && !evolved)
                {
                    CollectNear(target, ShippedCleaveRadius, _nearby);
                    if (_nearby.Count > 1)
                        _nearby.RemoveRange(1, _nearby.Count - 1);
                    return;
                }
                CollectNear(target, HeroX, HeroY, _levers.SwordSweepRadius, _nearby);
                if (_levers.SwordSweepArcDegrees >= 360f)
                    return;
                float half = _levers.SwordSweepArcDegrees * .5f;
                for (int i = _nearby.Count - 1; i >= 0; i--)
                    if (!WithinArc((Foe)_nearby[i], target, half))
                        _nearby.RemoveAt(i);
            }

            private const float ShippedCleaveRadius = 2f;

            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private bool WithinArc(Foe foe, Foe target, float halfDegrees)
            {
                float ax = target.X - HeroX, ay = target.Y - HeroY, bx = foe.X - HeroX, by = foe.Y - HeroY;
                float la = (float)Math.Sqrt(ax * ax + ay * ay), lb = (float)Math.Sqrt(bx * bx + by * by);
                if (la <= 0f || lb <= 0f)
                    return true;
                float cos = (ax * bx + ay * by) / (la * lb);
                return cos >= (float)Math.Cos(halfDegrees * Math.PI / 180.0);
            }

            // FoundryLevers' Sword damage by what it lands on (research); 1 at the shipped levers.
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private float SwordDamageScale(Foe foe) =>
                foe.GateBoss ? _levers.SwordWardenDamage : foe.Horde ? _levers.SwordHordeDamage : _levers.SwordNodeDamage;

            // Every enemy's AttackController: its weapon ticks, and strikes the hero once it stands in reach. An enemy
            // spawned this frame starts next frame, as a component instantiated in an Update does.
            private void EnemyAttacks()
            {
                for (int i = 0; i < _wave.Count && _heroHealth.IsAlive; i++)
                    EnemyAttack(_wave[i]);
                for (int i = 0; i < _hordeFoes.Count && _heroHealth.IsAlive; i++)
                    EnemyAttack(_hordeFoes[i]);
            }

            private void EnemyAttack(Foe foe)
            {
                if (foe.Released || !foe.IsAlive || foe.SpawnFrame == _frame || Harmless(foe))
                    return;
                // The forge holds the horde frozen (TickHorde) from its offer until the floor moves on from it, and its
                // strikes with it (HordeRule.HoldsStrike, as EncounterController's horde attackers read it): a frozen enemy's
                // weapon neither ticks nor strikes. FoundryLevers.FrozenHordeStrikes (research) puts the strikes back.
                if (HordeRule.HoldsStrike(foe.Horde, _nonCombat) && !_levers.FrozenHordeStrikes)
                    return;
                // WardenSlamService holds the gate boss's AttackController from the mark until the hammer is out of the
                // floor: its weapon neither ticks nor strikes meanwhile, the mark's own frame included (StepWarden runs
                // first).
                if (ReferenceEquals(foe, _slamBoss) && _levers.WardenRecoverySeconds >= 0f && GateBossHeld(foe))
                    return;
                // docs/52's open Cinder Bloom holds its maul (DescentSimulation.Gloam.cs).
                if (Rooted(foe))
                    return;
                // docs/72's Thrall at his bell, Stalker at his lens or leap, Husher at his pillar (nothing without them).
                if (NewFloorHolds(foe))
                    return;
                // docs/52's Thornling under the ash or stuck neither ticks nor strikes (DescentSimulation.Gloam.cs).
                if (foe.Thorn != null && !foe.Thorn.IsFree)
                    return;
                foe.Weapon.Tick(Step);
                if (!foe.Weapon.IsReady)
                    return;
                // FoundryLevers.SwordKnockbackUnits (research): knocked back, it cannot reach the hero yet.
                if (_seconds < foe.StaggeredUntil)
                    return;
                // docs/57's Shield Rush: dazed, it swings at nothing yet (no Slow at the default levers).
                if (foe.Slow != null && Dazed(foe))
                    return;
                float reach = foe.Weapon.Range;
                bool inReach = ArenaFloor.FloorDistanceSquared(HeroX, HeroY, foe.X, foe.Y) <= reach * reach;
                // docs/52's Cinder Bloom with a maul windup (research, FoundryLevers.BloomWindup): the swing lands its windup
                // after it began, on a hero still in reach.
                if (foe.Bloom != null && _levers.BloomWindup > 0f)
                {
                    if (!BloomSwings(foe, inReach))
                        return;
                }
                else if (!inReach)
                    return;
                _harmIsSlam = false;
                bool struck = foe.Weapon.TryAttack(_hero, foe);
                if (struck && _trace != null && ReferenceEquals(foe, _slamBoss))
                    Emit($"warden_strike hp={N(_heroHealth.Current)} damage={N(foe.Weapon.Damage)}");
                if (struck && ReferenceEquals(foe, _slamBoss) && _levers.RegentRodStreakShare > 0f && IsRegent(foe))
                    RegentRodStruck(foe);
                if (struck && _nine != null && ReferenceEquals(foe, _slamBoss))
                    NineBatonStruck(foe);
                if (struck && _lens != null && ReferenceEquals(foe, _slamBoss))
                    AstronomerSextantStruck(foe);
                if (struck)
                    NewFloorStruck(foe);
            }

            // BurnStatus.Update on every burning enemy, in the order the statuses were added; a status added this frame
            // first runs next frame. A burn is the hero's damage, and stops with the hero.
            private void TickBurns()
            {
                int count = _burning.Count;
                for (int i = 0; i < count; i++)
                {
                    Foe foe = _burning[i];
                    if (foe.BurnFresh || foe.Released || !foe.Burn.IsBurning || !foe.IsAlive)
                        continue;
                    if (!_heroHealth.IsAlive)
                    {
                        foe.Burn.Clear();
                        continue;
                    }
                    // BurnStatus: the reveal's hold (FightHold) holds the burn, which keeps its time left.
                    float damage = foe.Burn.Tick(Step, _revealHold);
                    if (damage <= 0f)
                        continue;
                    // docs/57's Flame Sigil: inside the glyph the burn deals x2 (no Slow at the default levers).
                    if (foe.Slow != null)
                        damage = Heated(foe, damage);
                    _source = DamageSource.Burn;
                    foe.ApplyDamage(new DamageContext(damage, _hero));
                }
                if (_burning.Count > 256)
                    _burning.RemoveAll(foe => foe.Released || !foe.IsAlive);
            }

            // ---------------------------------------------------------------------------------------------------------
            // The foundry's services
            // ---------------------------------------------------------------------------------------------------------

            // AltarService: staying on an unused altar long enough raises the difficulty and grants an offer.
            private void StepAltars()
            {
                // docs/65 B5: the court's altars are not on the open map while its phase runs (never without the open floor).
                if (_run.HasEnded || _choices.IsOpen || InOpenPhase)
                    return;
                int taken = _altars.Step(HeroX, HeroY, Step);
                if (taken < 0)
                    return;
                _result.AltarsTaken++;
                _heroStats.AddModifier(UpgradeStat.Difficulty, new StatModifier(ModifierOperation.Flat, AltarRule.DifficultyCost));
                if (_trace != null)
                    Emit($"altar_taken altar={taken} difficulty={N(_heroStats.Difficulty)} level={_run.Level} hp={N(_heroHealth.Current)}");
                _run.GrantBonusUpgrade();
            }

            // PitEruptionService: the clock runs while anything stands outside a swarm room, and the spill burns whatever is
            // on the rim. A stop inside the warning starts the warning over for when the fight comes back
            // (PitEruptionClock.Stop), unless a research lever keeps the clock before 2026-12-04
            // (FoundryLevers.PitWarningHeldThroughStop). The trace reads each stop and each return of the fight.
            private void StepPit()
            {
                bool wasRunning = _pitRunning;
                _pit.Tuning = PitEruptionRule.On(_floor.FloorNumber, _levers.PitFloorOne);
                // docs/65 B5: nor is the court's pit while the open phase runs (never without the open floor); docs/66 M0: nor
                // on a floor whose sites play another hazard or none (IFloorSites.Hazard; the court's is the pit's).
                _pitRunning = !_run.HasEnded && _waveAlive + _hordeAlive > 0 && _swarm == null && !InOpenPhase &&
                              Sites.Hazard == FloorHazard.PitEruption;
                if (!_pitRunning)
                {
                    if (wasRunning && _trace != null)
                        Emit($"pit_stop warning={N(_pit.WarningProgress)}");
                    if (!_levers.PitWarningHeldThroughStop)
                        _pit.Stop();
                    return;
                }
                if (!wasRunning && _trace != null)
                    Emit($"pit_resume warning={N(_pit.WarningProgress)} glowing={_pit.IsWarning}");
                if (_choices.IsOpen || _revealHold || !_pit.Step(Step))
                    return;
                _result.Eruptions++;
                bool heroBurnt = false;
                if (_heroHealth.IsAlive && PitEruptionRule.InBand(HeroX, HeroY))
                {
                    heroBurnt = true;
                    _result.EruptionsOnHero++;
                    _harmIsSlam = false;
                    _hero.ApplyDamage(new DamageContext(_pit.HeroBurn(_heroHealth.Maximum)));
                }
                Foe gate = GateBoss;
                int burnt = 0, killed = 0;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (!IsValid(foe) || !PitEruptionRule.InBand(foe.X, foe.Y))
                        continue;
                    float share = ReferenceEquals(foe, gate) ? PitEruptionRule.BossShare : PitEruptionRule.EnemyShare;
                    _source = DamageSource.Pit;
                    foe.ApplyDamage(new DamageContext(foe.Health.Maximum * share));
                    burnt++;
                    if (!foe.IsAlive)
                        killed++;
                }
                if (_trace != null)
                    Emit($"pit_eruption hero_burnt={heroBurnt} burnt={burnt} killed={killed} hp={N(_heroHealth.Current)}");
            }

            // EncounterController.GateBoss: the gate wave's boss while it stands.
            private Foe GateBoss => _gateBossWave && _wave.Count > 0 && !_wave[0].Defeated ? _wave[0] : null;

            // WardenSlamService: the mark where the hero stands, the hammer a telegraph later, the horde thickening below
            // half health. Stepped where the service's order (-40) runs it, after the encounter and before anything
            // attacks, so the gate boss's weapon is held from the frame its mark goes down (EnemyAttack).
            private void StepWarden()
            {
                Foe gate = GateBoss;
                if (gate != _slamBoss)
                {
                    _slamBoss = gate;
                    _slamEnraged = false;
                    _bossEnraged = false;
                    _slam.Reset();
                    RegentTune(gate);
                    // docs/64's Myrr keeps a beat of her own (DescentSimulation.Myrr.cs); nothing for any other gate boss.
                    MyrrTune(gate);
                    // docs/71's Nine keeps his count and conducts the bell (DescentSimulation.Nine.cs); nothing for any other.
                    NineTune(gate);
                    // docs/71's Astronomer keeps his spot on the clock and turns his lens (DescentSimulation.Astronomer.cs).
                    AstronomerTune(gate);
                }
                Foe boss = _slamBoss != null && _slamBoss.IsAlive ? _slamBoss : null;
                if (boss == null)
                    return;
                if (_run.HasEnded || _choices.IsOpen || _revealHold)
                    return;
                if (!_slamEnraged && WardenRule.IsEnraged(boss.Health.Current, boss.Health.Maximum))
                {
                    _slamEnraged = true;
                    _bossEnraged = true;
                    if (IsRegent(boss))
                        RegentPhaseTwo(boss);
                    if (IsMyrr(boss))
                        MyrrPhaseTwo(boss);
                    if (_nine != null)
                        NinePhaseTwo();
                    if (_lens != null)
                        AstronomerPhaseTwo();
                }
                if (_nine != null)
                {
                    NineStep(boss);
                    return;
                }
                if (_lens != null)
                {
                    AstronomerStep(boss);
                    return;
                }
                if (IsRegent(boss))
                    RegentFeet(boss);
                if (IsMyrr(boss))
                    MyrrCreep();
                switch (_slam.Advance(Step, _slamEnraged))
                {
                    case WardenSlamClock.Step.Marked:
                        _markX = HeroX;
                        _markY = HeroY;
                        WatchMark(boss);
                        if (IsRegent(boss))
                            RegentMarked(boss);
                        if (IsMyrr(boss))
                            MyrrMarked(boss);
                        if (_trace != null)
                            Emit($"slam_mark enraged={_slamEnraged} x={N(_markX)} y={N(_markY)} hp={N(_heroHealth.Current)}");
                        break;
                    case WardenSlamClock.Step.Slammed:
                        _result.Slams++;
                        WatchBlow();
                        float distanceSquared = ArenaFloor.FloorDistanceSquared(HeroX, HeroY, _markX, _markY);
                        bool regent = IsRegent(boss);
                        bool myrr = IsMyrr(boss);
                        bool hit = regent
                            ? RegentLanesHit()
                            : myrr
                                ? MyrrSnareHit()
                                : _heroHealth.IsAlive && distanceSquared <= WardenRule.SlamRadius * WardenRule.SlamRadius;
                        // The blow: the boss's rule's share at the floor's scale (WardenRule.BlowShare, as WardenSlamService
                        // takes it; docs/63 section 17), of the hero's maximum.
                        float blowShare = WardenRule.BlowShare(
                            regent ? RegentBlowShare() : myrr ? _levers.MyrrSnareShare : WardenRule.HeroShare, _levers.WardenBlowScale);
                        float blow = myrr ? MyrrRule.SnareDamage(_heroHealth.Maximum, blowShare) : _heroHealth.Maximum * blowShare;
                        if (hit)
                        {
                            _result.SlamHits++;
                            _harmIsSlam = true;
                            _hero.ApplyDamage(new DamageContext(blow, boss));
                            _harmIsSlam = false;
                        }
                        if (_trace != null)
                            Emit($"slam_blow hit={hit} enraged={_slamEnraged} hp={N(_heroHealth.Current)} share={N(blowShare)} " +
                                 $"blow={N(blow)} max={N(_heroHealth.Maximum)}");
                        if (_levers.WardenEchoTelegraph > 0f && _heroHealth.IsAlive &&
                            (_slamEnraged || !_levers.WardenEchoEnragedOnly))
                            Mark(HeroX, HeroY, WardenRule.SlamRadius, _levers.WardenEchoTelegraph, _levers.WardenEchoShare,
                                "Warden echo", boss.X, boss.Y);
                        break;
                }
            }

            // ---------------------------------------------------------------------------------------------------------
            // Research 2026-11-04: the structural candidates' hazards (FoundryLevers), simulation only
            // ---------------------------------------------------------------------------------------------------------

            private void Mark(float x, float y, float radius, float telegraph, float share, string harm, float sourceX,
                float sourceY)
            {
                _marks.Add(new HazardMark
                {
                    X = x, Y = y, Radius = radius, Onset = _seconds, LandsAt = _seconds + telegraph, Share = share,
                    Harm = harm, SourceX = sourceX, SourceY = sourceY
                });
                _result.HazardMarks++;
                if (_trace != null)
                    Emit($"hazard_mark {harm} x={N(x)} y={N(y)} hp={N(_heroHealth.Current)}");
            }

            // The hazards' clocks and their marks landing, stepped beside the Warden's slam: paused while a choice is open
            // or the reveal holds, gone with the fight that put them down (an echo with its Warden; slag and a stomp once
            // nothing stands, or the Warden walks out). The slag's clock runs while a wave or the horde stands outside the
            // Warden's fight - the halls, the elite rooms and the wait at the gate: a node wave alone lasts a few seconds.
            private void StepHazards()
            {
                if (_run.HasEnded || _choices.IsOpen || _revealHold)
                    return;
                bool warden = _slamBoss != null && _slamBoss.IsAlive;
                bool node = _waveAlive + _hordeAlive > 0 && !warden;
                for (int i = _marks.Count - 1; i >= 0; i--)
                {
                    HazardMark mark = _marks[i];
                    bool echo = mark.Harm == "Warden echo";
                    if (echo ? !warden : !node)
                    {
                        _marks.RemoveAt(i);
                        continue;
                    }
                    if (_seconds < mark.LandsAt)
                        continue;
                    _marks.RemoveAt(i);
                    bool hit = _heroHealth.IsAlive &&
                               ArenaFloor.FloorDistanceSquared(HeroX, HeroY, mark.X, mark.Y) <= mark.Radius * mark.Radius;
                    if (!hit)
                        continue;
                    _result.HazardHits++;
                    _hazardHarm = mark.Harm;
                    _harmIsSlam = false;
                    _hero.ApplyDamage(new DamageContext(_heroHealth.Maximum * mark.Share));
                    _hazardHarm = null;
                }
                if (!node || !_heroHealth.IsAlive)
                {
                    _slagClock = 0f;
                    return;
                }
                if (_levers.SlagEvery > 0f)
                {
                    _slagClock += Step;
                    if (_slagClock >= _levers.SlagEvery)
                    {
                        _slagClock = 0f;
                        Mark(HeroX, HeroY, _levers.SlagRadius, _levers.SlagTelegraph, _levers.SlagShare, "slag", HeroX, HeroY);
                    }
                }
                if (_levers.EliteStompEvery > 0f && _waveAlive > 0 && _roomIndex >= 0 &&
                    _floor.Kinds[_roomIndex] == RoomKind.Elite && _wave.Count > 0)
                {
                    Foe elite = _wave[0];
                    if (IsValid(elite))
                    {
                        // The first stomp comes a second after the elite walks in: a Captain often falls inside three.
                        if (float.IsNaN(elite.StompClock))
                            elite.StompClock = _levers.EliteStompEvery - 1f;
                        elite.StompClock += Step;
                        float reach = _levers.EliteStompReach;
                        if (elite.StompClock >= _levers.EliteStompEvery &&
                            ArenaFloor.FloorDistanceSquared(HeroX, HeroY, elite.X, elite.Y) <= reach * reach)
                        {
                            elite.StompClock = 0f;
                            Mark(elite.X, elite.Y, _levers.EliteStompRadius, _levers.EliteStompTelegraph,
                                _levers.EliteStompShare, "elite stomp", elite.X, elite.Y);
                        }
                    }
                }
            }

            // FoundryLevers.AmbushSurges: the surge's pack drawn in round a point AmbushDistance ahead of the hero's walk
            // (behind it, from the floor's far side, when it stands), each enemy at half its corner offset from the pack's
            // centre; an enemy whose spot is off the floor or too near the hero keeps its corner.
            private void Ambush(int count, float heroX, float heroY)
            {
                float dx = _steerX;
                float dy = _steerY;
                if (dx * dx + dy * dy < 1e-6f)
                {
                    dx = 0f;
                    dy = -1f;
                }
                Normalize(ref dx, ref dy);
                float cx = 0f, cy = 0f;
                for (int i = 0; i < count; i++)
                {
                    cx += _placements[i].X;
                    cy += _placements[i].Y;
                }
                cx /= Math.Max(1, count);
                cy /= Math.Max(1, count);
                float ax = heroX + dx * _levers.AmbushDistance;
                float ay = heroY + dy * _levers.AmbushDistance;
                float minimum = EntrySides.MinimumEntryDistance;
                for (int i = 0; i < count; i++)
                {
                    EntryPlacement p = _placements[i];
                    float x = ax + (p.X - cx) * .5f;
                    float y = ay + (p.Y - cy) * .5f;
                    if (!Ground.Contains(x, y, HeroMotion.EdgeMargin) ||
                        ArenaFloor.FloorDistanceSquared(x, y, heroX, heroY) < minimum * minimum)
                        continue;
                    _placements[i] = new EntryPlacement(p.Side, p.Lateral, x, y);
                }
            }

            // ChestSpawner.Update: the hero walks onto the closed chest.
            private void StepChest()
            {
                if (!_chestPlaced || _chestOpen || !_heroHealth.IsAlive || _run.HasEnded ||
                    !ChestRule.IsWithinReach(HeroX, HeroY, _chestX, _chestY))
                    return;
                _chestOpen = true;
                _result.ChestsOpened++;
                if (_trace != null)
                    Emit($"chest_opened reward={_chestReward.Kind} book={_chestReward.HoldsBook} hp={N(_heroHealth.Current)}");
                if (_chestReward.Kind == ChestRewardKind.Heal)
                    _heroHealth.Heal(_heroHealth.Maximum * _chestReward.HealFraction);
                else
                    _run.AddGold(FloorScaling.Gold(_chestReward.Gold, _floor.ModifierGoldPercent, _tier));
                if (_chestReward.HoldsBook)
                    _upgrades.TryGrantBook(_chestIndex, out _, out _);
            }

            // ---------------------------------------------------------------------------------------------------------
            // DevelopmentAutopilot
            // ---------------------------------------------------------------------------------------------------------

            private void Pilot()
            {
                _doing = PilotDoing.Still;
                if (_run.HasEnded || _choices.IsOpen)
                {
                    _steerX = 0f;
                    _steerY = 0f;
                    return;
                }
                // A realistic pilot looking away holds the stick where it was (PilotRealism).
                if (_realism != null && LooksAway())
                    return;
                if (_levers.GateCalls)
                    PilotCallsGate();
                if (_levers.Cohort.UsesTheAbility)
                    PilotAbility();
                // docs/57's skills 2 and 3 (null at the default levers): pressed by SkillFootwork's moments.
                if (_skills != null && _levers.Cohort.UsesTheAbility)
                    PilotSkills();
                float x = HeroX;
                float y = HeroY;
                if (PilotGoal(x, y, out float gx, out float gy, out float stop))
                    PilotSteer(x, y, gx, gy, stop);
                else
                {
                    _steerX = 0f;
                    _steerY = 0f;
                }
                // docs/65 B5: the open map's jump - the lip's shortcut, the ledge camper's hop, an escape - pressed now and
                // launched at the next walk step; mid-air the stick let go (nothing without the open floor).
                OpenPilotJump(x, y);
                // The Riftblade's dash pressed this frame (research 2026-11-11): the pilot holds the stick along its heading,
                // which the next walk step reads.
                if (_dashPressed)
                {
                    _steerX = _dashHeadingX;
                    _steerY = _dashHeadingY;
                }
            }

            // TryAbility: three enemies in reach - burning ones for a Vent - or any one beside the gate boss. The Riftblade's
            // active - Phase Dash, or Sever's research clock - has its own (PilotRift).
            private void PilotAbility()
            {
                // docs/69's new heroes press their skill 1 (and the research's skills 2 and 3) by their own rules (PilotKit).
                if (_kit != null)
                {
                    PilotKit();
                    return;
                }
                if (_ability == null || _ability.Kind == AbilityKind.Dash)
                {
                    PilotRift();
                    return;
                }
                // AbilityController.FightHold: no use while the boss's reveal holds the fight, as no weapon strikes.
                if (!_ability.IsReady || !_heroHealth.IsAlive || _revealHold)
                    return;
                CollectNear(null, HeroX, HeroY, _ability.Radius, _abilityTargets);
                int count = 0;
                for (int i = 0; i < _abilityTargets.Count; i++)
                {
                    var enemy = (Foe)_abilityTargets[i];
                    if (!enemy.IsAlive)
                        continue;
                    if (_ability.Kind == AbilityKind.Vent && (enemy.Burn == null || !enemy.Burn.IsBurning))
                        continue;
                    count++;
                }
                bool boss = _slamBoss != null && _slamBoss.IsAlive;
                if (count < PilotAbilityCrowd && !(boss && count > 0))
                    return;
                _result.AbilityUses++;
                if (_trace != null)
                    Emit($"ability_used room={_roomIndex + 1} room_active={N(_seconds - _roomStartedAt)} in_reach={count}");
                _source = DamageSource.Ability;
                if (_ability.Kind == AbilityKind.Vent)
                    Vent();
                else
                    _ability.TryUse(_hero, _abilityTargets);
            }

            // AbilityController.Vent: every burning enemy in reach spends its stacks at once, then each eruption lands on
            // it and on everything within the splash of it.
            private void Vent()
            {
                if (!_ability.TrySpend())
                    return;
                var vented = new List<Foe>();
                var stacks = new List<int>();
                for (int i = 0; i < _abilityTargets.Count; i++)
                {
                    var enemy = (Foe)_abilityTargets[i];
                    if (!enemy.IsAlive || enemy.Burn == null || !enemy.Burn.IsBurning)
                        continue;
                    vented.Add(enemy);
                    stacks.Add(enemy.Burn.Consume());
                }
                for (int i = 0; i < vented.Count; i++)
                {
                    Foe centre = vented[i];
                    float damage = BurnRule.VentDamage(stacks[i], _ability.Damage);
                    CollectNear(centre, BurnRule.VentSplashRadius, _ventSplash);
                    if (centre.IsAlive)
                        centre.ApplyDamage(new DamageContext(damage, _hero));
                    for (int j = 0; j < _ventSplash.Count; j++)
                    {
                        IDamageable near = _ventSplash[j];
                        if (near != null && near.IsAlive)
                            near.ApplyDamage(new DamageContext(damage, _hero));
                    }
                }
            }

            // DevelopmentAutopilot.Goal, its cohort's habits read in the same order (AutopilotCohort).
            private bool PilotGoal(float x, float y, out float gx, out float gy, out float stop)
            {
                AutopilotCohort cohort = _levers.Cohort;
                stop = PilotArrived;
                gx = x;
                gy = y;
                bool fighting = _waveAlive > 0;
                // docs/67's pilots: whether it stays off the marked hall this frame (nothing at the default levers).
                DecideLinger();
                // A fight, or a hall newly marked, gives the walk after it its whole drop budget.
                _detour.Track(fighting, _roomSiteOpen);
                // While the pit's band glows a cohort that keeps out of it steps into it only to leave the Warden's mark
                // (PilotSteer).
                bool glowing = _pitRunning && _pit.IsWarning;
                // A realistic pilot reads the glow a reaction after it began.
                if (glowing && _realism != null &&
                    !Perceived(_seconds - _pit.WarningProgress * _pit.Tuning.Warning, _realism.GlowReaction))
                    glowing = false;
                if (_realism != null && _realism.FoeReaction > 0f)
                    NoticeFoes(cohort, x, y);
                bool guarded = cohort.Guards(glowing);
                _bandGuard = guarded;
                // docs/66 M2: on the walk to the opened gate a new floor's rule still runs, and the pilot shelters from it
                // first (nothing without the lever; on the court nothing stands to make the pit run then).
                if (_gateExitOpen && NewFloorShelterGoal(cohort, x, y, out float ex, out float ey, out float estop))
                {
                    gx = ex;
                    gy = ey;
                    stop = estop;
                    _result.ShelterSeconds += Step;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                if (_gateExitOpen || LeavesSwarm)
                {
                    gx = _exitX;
                    gy = _exitY;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                // docs/62 P0a: leaving the Outworks, the stair before anything else (never without the Outworks); docs/65's
                // open phase the same (never without the open floor).
                if (OutworksLeaveGoal(x, y, out gx, out gy, out stop))
                    return true;
                if (OpenLeaveGoal(x, y, out gx, out gy, out stop))
                    return true;
                // docs/50's sidestep habit (research 2026-11-12): against the Glass Regent's lanes, the nearest spot clear of
                // them, read as the Warden's mark is read.
                if (cohort.EscapesMarks && _slamBoss != null && _slamBoss.IsAlive && GateMarked && SidestepsLanes(cohort) &&
                    (_realism == null ||
                     Perceived(_seconds - GateTelegraphProgress * GateTelegraph, _realism.MarkReaction)) &&
                    SidestepGoal(x, y, out gx, out gy))
                {
                    if (_realism != null && _realism.AimError > 0f)
                    {
                        if (_markAimFor != _result.Slams)
                        {
                            _markAimFor = _result.Slams;
                            _dice.Disc(_realism.AimError, out _markAimX, out _markAimY);
                        }
                        Aim(ref gx, ref gy, _markAimX, _markAimY);
                    }
                    stop = 0f;
                    _bandGuard = false;
                    _result.EscapeSeconds += Step;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                if (cohort.EscapesMarks && _slamBoss != null && _slamBoss.IsAlive && GateMarked && !SidestepsLanes(cohort) &&
                    (_realism == null ||
                     Perceived(_seconds - GateTelegraphProgress * GateTelegraph, _realism.MarkReaction)))
                {
                    float mx = x - _markX;
                    float my = y - _markY;
                    // docs/64's Myrr's snare is a ring of its own radius (DescentSimulation.Myrr.cs), as is docs/71's Nine's
                    // downbeat (DescentSimulation.Nine.cs).
                    float reach = MarkEscapeReach();
                    // The Riftblade's late escape (research 2026-11-11): with its dash ready it holds at the Daggers' reach
                    // of the Warden through the telegraph, and the dash leaves as the blow comes due (PilotDash).
                    if (_dash != null && _rift.HoldsForTheDash && mx * mx + my * my < reach * reach &&
                        HoldsAtTheWarden(cohort, x, y, glowing, out gx, out gy))
                    {
                        if (_realism != null && _realism.AimError > 0f)
                        {
                            if (_seconds >= _kiteAimUntil)
                            {
                                _kiteAimUntil = _seconds + _realism.KiteAimSeconds;
                                _dice.Disc(_realism.AimError, out _kiteAimX, out _kiteAimY);
                            }
                            Aim(ref gx, ref gy, _kiteAimX, _kiteAimY);
                        }
                        stop = FootworkRule.StepInStop;
                        _result.DashHoldSeconds += Step;
                        _doing = PilotDoing.Fight;
                        return true;
                    }
                    // docs/71's Astronomer: out of his sun spot to the dark beam's safe side (DescentSimulation.Astronomer.cs;
                    // false without him).
                    if (mx * mx + my * my < reach * reach &&
                        (AstronomerEscapesSpot(cohort, x, y, reach + .4f, out gx, out gy) ||
                         cohort.EscapeMark(Ground, x, y, _markX, _markY, reach + .4f, _slamBoss.X, _slamBoss.Y, glowing, out gx, out gy)))
                    {
                        if (_realism != null && _realism.AimError > 0f)
                        {
                            if (_markAimFor != _result.Slams)
                            {
                                _markAimFor = _result.Slams;
                                _dice.Disc(_realism.AimError, out _markAimX, out _markAimY);
                            }
                            Aim(ref gx, ref gy, _markAimX, _markAimY);
                        }
                        stop = 0f;
                        _bandGuard = false;
                        _result.EscapeSeconds += Step;
                        _doing = PilotDoing.Walk;
                        return true;
                    }
                }
                if (cohort.EscapesMarks && _marks.Count > 0 && EscapeHazard(cohort, x, y, glowing, out gx, out gy))
                {
                    stop = 0f;
                    _bandGuard = false;
                    _result.EscapeSeconds += Step;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                // docs/72: out of the Bell Thrall's ring (in or away) or the Lens Stalker's spot (nothing without them).
                if (NewFloorEnemyGoal(cohort, x, y, out float rx, out float ry, out float rstop))
                {
                    gx = rx;
                    gy = ry;
                    stop = rstop;
                    _bandGuard = false;
                    _result.EscapeSeconds += Step;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                // docs/66 M2: the new floor's shelter - from the Choir's bell, out of the Observatory's ash - where the court's
                // pilot shelters from the pit (nothing without the lever).
                if (NewFloorShelterGoal(cohort, x, y, out float nx, out float ny, out float nstop))
                {
                    gx = nx;
                    gy = ny;
                    stop = nstop;
                    _bandGuard = false;
                    _result.ShelterSeconds += Step;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                if (cohort.Shelters && glowing && PitEruptionRule.InBand(x, y))
                {
                    cohort.Shelter(x, y, PilotShelterDepth, out gx, out gy);
                    if (_realism != null && _realism.AimError > 0f)
                    {
                        if (_shelterAimFor != _result.Eruptions)
                        {
                            _shelterAimFor = _result.Eruptions;
                            _dice.Disc(_realism.AimError, out _shelterAimX, out _shelterAimY);
                        }
                        Aim(ref gx, ref gy, _shelterAimX, _shelterAimY);
                    }
                    _result.ShelterSeconds += Step;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                // The Riftblade's hold while its dash is ready (RiftbladeKit.HoldsWhileReady, research 2026-11-11, off as
                // proposed): at the Daggers' reach of the Warden between its marks too, the dash kept for the next blow - a
                // mark seen round the hero is the late escape's above.
                if (_dash != null && _rift.HoldsWhileReady && HoldsAtTheWarden(cohort, x, y, glowing, out gx, out gy))
                {
                    if (_realism != null && _realism.AimError > 0f)
                    {
                        if (_seconds >= _kiteAimUntil)
                        {
                            _kiteAimUntil = _seconds + _realism.KiteAimSeconds;
                            _dice.Disc(_realism.AimError, out _kiteAimX, out _kiteAimY);
                        }
                        Aim(ref gx, ref gy, _kiteAimX, _kiteAimY);
                    }
                    stop = FootworkRule.StepInStop;
                    _result.DashHoldSeconds += Step;
                    _doing = PilotDoing.Fight;
                    return true;
                }
                // DevelopmentAutopilot's step-in (AutopilotCohort.Habit.StepsIn, FootworkRule.StepIn): a single elite room's
                // Captain - or the gate boss, with StepsInOnTheGateBoss - held at the best weapon's reach, when that weapon is
                // short and the pilot safe.
                if (cohort.StepsIn && StepInGoal(x, y, glowing, out gx, out gy))
                {
                    if (_realism != null && _realism.AimError > 0f)
                    {
                        if (_seconds >= _kiteAimUntil)
                        {
                            _kiteAimUntil = _seconds + _realism.KiteAimSeconds;
                            _dice.Disc(_realism.AimError, out _kiteAimX, out _kiteAimY);
                        }
                        Aim(ref gx, ref gy, _kiteAimX, _kiteAimY);
                    }
                    stop = FootworkRule.StepInStop;
                    _result.StepInSeconds += Step;
                    _doing = PilotDoing.Fight;
                    return true;
                }
                // docs/50's Faceless Clerk (research 2026-11-12): a wave down to its Clerks is walked to.
                if (BackLinerGoal(x, y, out gx, out gy, out float backStop))
                {
                    stop = backStop;
                    _doing = PilotDoing.Fight;
                    return true;
                }
                // docs/69's Bastion holds its ground in the crowd while its health holds (KitHoldsGround; false for every other
                // hero).
                if (cohort.Kites && !KitHoldsGround() && Threat(cohort, x, y, out float tx, out float ty) &&
                    cohort.Kite(Ground, x, y, tx, ty, PilotKiteTurn, PilotKiteStride, glowing, out gx, out gy))
                {
                    if (_realism != null && _realism.AimError > 0f)
                    {
                        if (_seconds >= _kiteAimUntil)
                        {
                            _kiteAimUntil = _seconds + _realism.KiteAimSeconds;
                            _dice.Disc(_realism.AimError, out _kiteAimX, out _kiteAimY);
                        }
                        Aim(ref gx, ref gy, _kiteAimX, _kiteAimY);
                    }
                    stop = 0f;
                    _result.KiteSeconds += Step;
                    _doing = PilotDoing.Kite;
                    return true;
                }
                // docs/62 P0a: the Outworks' Keeper or nearest anvil after the kite (never without the Outworks); docs/65's
                // open phase, its cohort's objective (never without the open floor).
                if (OutworksObjectiveGoal(x, y, out gx, out gy, out stop))
                    return true;
                if (OpenObjectiveGoal(x, y, out gx, out gy, out stop))
                    return true;
                // A node fight is drawn to the pit's rim while the pit runs - never in the finale's swarm, where it does not
                // (DevelopmentAutopilot.Goal reads PitEruptionService.IsRunning) - but not while a guarded band glows: then
                // the hero waits out of it. StepPit set _pitRunning this frame, before the pilot, and nothing between them
                // spawns, so outside a swarm room a fight always finds it running.
                if (fighting)
                {
                    _doing = PilotDoing.Fight;
                    // docs/72: to the Lens Stalker, who stands off (nothing without him).
                    if (StalkerReachGoal(x, y, out gx, out gy, out float lensStop))
                    {
                        stop = lensStop;
                        return true;
                    }
                    // docs/57's glyph, held across while it lives (no glyph at the default levers).
                    if (_sigil != null && !guarded && SigilLure(cohort, x, y, out gx, out gy))
                        return true;
                    if (guarded || !cohort.Lures || !_pitRunning)
                        return false;
                    FootworkRule.RimSpot(x, y, PilotLureDepth, out gx, out gy);
                    _result.LureSeconds += Step;
                    return true;
                }
                // Between fights: the altars, then the marked hall, with the drops beside the way there (the slack, the
                // budget); with nowhere to go, every drop in sight. docs/67's pilots (DescentSimulation.Progression.cs; none
                // at the default levers): one that lingers or farms holds where it is instead of walking to the hall, and the
                // no-pickup pilot walks to no drop at all.
                bool altar = NearestAltar(x, y, out float wx, out float wy);
                bool hall = !altar && _roomSiteOpen && !PilotLingers();
                if (hall)
                {
                    wx = _siteX;
                    wy = _siteY;
                }
                if (!altar && !hall)
                {
                    if (PilotPicksUp && DropDetourRule.Nearest(_drops, x, y, PilotDropReach, out gx, out gy))
                    {
                        stop = DropRule.PickupRadius * .5f;
                        _doing = PilotDoing.Drop;
                        return true;
                    }
                }
                else if (PilotPicksUp && _detour.Choose(_drops, x, y, wx, wy, Step, out gx, out gy))
                {
                    stop = DropRule.PickupRadius * .5f;
                    _doing = PilotDoing.Drop;
                    return true;
                }
                gx = wx;
                gy = wy;
                if (altar)
                {
                    stop = .1f;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                if (hall)
                {
                    // The marked room's own radius (docs/66 M0, IFloorSites.RoomSiteRadius: the court's 1.6).
                    stop = _siteRadius * .5f;
                    _doing = PilotDoing.Walk;
                    return true;
                }
                return false;
            }

            // DevelopmentAutopilot.StepInGoal: the gate boss while it stands, for a cohort that steps in on it, else the elite
            // room's Captain while its wave stands (EncounterController.EliteLeader), against the loadout's best weapon on
            // it; marked while the Warden's mark - or a research hazard's - is down.
            private bool StepInGoal(float x, float y, bool glowing, out float gx, out float gy)
            {
                gx = x;
                gy = y;
                Foe target = _levers.Cohort.StepsInOnTheGateBoss ? GateBoss : null;
                bool boss = target != null;
                if (!boss && _eliteWave && _wave.Count > 0 && !_wave[0].Defeated)
                    target = _wave[0];
                if (target == null || !target.IsAlive)
                    return false;
                bool marked = (_slamBoss != null && _slamBoss.IsAlive && GateMarked) || _marks.Count > 0 || EliteMarks();
                bool stepped = FootworkRule.StepIn(Ground, x, y, target.X, target.Y, FootworkRule.BestSingleTargetReach(_loadout, boss, !boss),
                    marked, glowing, _heroHealth.Current, _heroHealth.Maximum, out gx, out gy);
                // The flank (FootworkRule.Flank): round the Mirror Sentry toward its rear.
                if (stepped && !boss && target.Guard != null)
                    Flank(target, x, y, ref gx, ref gy);
                return stepped;
            }

            private bool NearestAltar(float x, float y, out float gx, out float gy)
            {
                gx = x;
                gy = y;
                float best = float.PositiveInfinity;
                for (int i = 0; i < _altars.Count; i++)
                {
                    if (_altars.IsUsed(i))
                        continue;
                    float d = ArenaFloor.FloorDistanceSquared(x, y, _altars.XOf(i), _altars.YOf(i));
                    if (d >= best)
                        continue;
                    best = d;
                    gx = _altars.XOf(i);
                    gy = _altars.YOf(i);
                }
                return !float.IsPositiveInfinity(best);
            }

            // UnityEngine.Vector2.Normalize: divided by its magnitude, or zero below Vector2.kEpsilon.
            private static void Normalize(ref float x, ref float y)
            {
                float magnitude = (float)Math.Sqrt(x * x + y * y);
                if (magnitude > 1e-5f)
                {
                    x /= magnitude;
                    y /= magnitude;
                }
                else
                {
                    x = 0f;
                    y = 0f;
                }
            }

            // The push of every living enemy within its kite reach (the cohort's AutopilotCohort.ThreatReach: the kite
            // reach, or its own reach and a margin), as a unit direction away from them.
            private bool Threat(AutopilotCohort cohort, float x, float y, out float tx, out float ty)
            {
                tx = ty = 0f;
                Foe gate = GateBoss;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe enemy = TargetAt(i);
                    if (!IsValid(enemy) || Harmless(enemy))
                        continue;
                    float px = enemy.X;
                    float py = enemy.Y;
                    float d = ArenaFloor.FloorDistanceSquared(x, y, px, py);
                    float reach = cohort.ThreatReach(PilotKiteReach, enemy.Definition.Reach, ReferenceEquals(enemy, gate));
                    if (d >= reach * reach || d < 1e-6f)
                        continue;
                    if (_realism != null && !Perceived(float.IsNaN(enemy.NoticedAt) ? _seconds : enemy.NoticedAt,
                            _realism.FoeReaction))
                        continue;
                    tx += (x - px) / d;
                    ty += (y - py) / d;
                }
                float length = (float)Math.Sqrt(tx * tx + ty * ty);
                if (length < 1e-4f)
                    return false;
                tx /= length;
                ty /= length;
                return true;
            }

            // The pilot's pursuit (DevelopmentAutopilot.Route): the map's own, made anew when the map changes.
            private IPursuit Route(IFloorMap map)
            {
                if (!ReferenceEquals(map, _routeMap))
                {
                    _routeMap = map;
                    _route = map.NewPursuit();
                }
                return _route;
            }

            // Steer: stop within the stop distance; otherwise straight at the goal, round the work islands and the pit by
            // the map's pursuit (on the court the foundry's graph) when the straight line is blocked, at full strength.
            private void PilotSteer(float x, float y, float gx, float gy, float stop)
            {
                if (ArenaFloor.FloorDistanceSquared(x, y, gx, gy) <= stop * stop)
                {
                    _steerX = 0f;
                    _steerY = 0f;
                    return;
                }
                float tx = gx;
                float ty = gy;
                IFloorMap map = Ground;
                if (!map.Segment(x, y, gx, gy, .6f))
                    Route(map).Target(x, y, gx, gy, ref tx, ref ty);
                float steerX = tx - x;
                float steerY = ty - y;
                if (steerX * steerX + steerY * steerY < 1e-6f || (_bandGuard && FootworkRule.StepsIntoBand(x, y, tx, ty)))
                {
                    _steerX = 0f;
                    _steerY = 0f;
                    return;
                }
                Normalize(ref steerX, ref steerY);
                _steerX = steerX;
                _steerY = steerY;
            }

            // The autopilot answers every open choice: the forge's first option, and an offer by its card score. The frame
            // after, the hero stands, as the stick was released while the panel was open.
            private void AnswerChoices()
            {
                bool answered = false;
                for (int guard = 0; guard < 64 && _choices.IsOpen && !_run.HasEnded; guard++)
                {
                    int slot = ChoiceSlot();
                    _choices.TrySelect(_choices.Current, slot);
                    answered = true;
                }
                if (!answered)
                    return;
                _steerX = 0f;
                _steerY = 0f;
                // A realistic pilot reads the floor again after the panel closes, the stick let go.
                if (_realism != null && _realism.CardLapseSeconds > 0f)
                    _lapseUntil = Math.Max(_lapseUntil, _seconds + _realism.CardLapseSeconds);
            }

            // ---------------------------------------------------------------------------------------------------------
            // Research 2026-11-04: the realistic pilot (PilotRealism), simulation only
            // ---------------------------------------------------------------------------------------------------------

            // Whether a threat that appeared at onset has been seen long enough to be answered: a reaction after it, or
            // after the end of the lapse it appeared in.
            private bool Perceived(float onset, float reaction) =>
                _seconds - Math.Max(onset, _lapseUntil) >= reaction - 1e-4f;

            // A lapse due starts now; true while one lasts (a card's included), the stick held.
            private bool LooksAway()
            {
                if (_realism.Lapses && _seconds >= _nextLapseAt)
                {
                    _lapseUntil = Math.Max(_lapseUntil, _seconds + _realism.LapseSeconds);
                    _nextLapseAt = _lapseUntil + _dice.Wait(_realism.LapsesPerMinute);
                    _result.Lapses++;
                }
                return _seconds < _lapseUntil;
            }

            // Each enemy within the cohort's kite reach is noticed when it comes in - or when the pilot looks back - and
            // forgotten once it has stayed out of it FoeMemory seconds.
            private void NoticeFoes(AutopilotCohort cohort, float x, float y)
            {
                Foe gate = GateBoss;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe enemy = TargetAt(i);
                    if (!IsValid(enemy))
                        continue;
                    float reach = cohort.ThreatReach(PilotKiteReach, enemy.Definition.Reach, ReferenceEquals(enemy, gate));
                    bool within = ArenaFloor.FloorDistanceSquared(x, y, enemy.X, enemy.Y) < reach * reach;
                    if (within)
                    {
                        if (float.IsNaN(enemy.NoticedAt))
                            enemy.NoticedAt = _seconds;
                        enemy.LostAt = float.NaN;
                    }
                    else if (!float.IsNaN(enemy.NoticedAt))
                    {
                        if (float.IsNaN(enemy.LostAt))
                            enemy.LostAt = _seconds;
                        else if (_seconds - enemy.LostAt > _realism.FoeMemory)
                            enemy.NoticedAt = float.NaN;
                    }
                }
            }

            // The misplaced step: the goal moved by the drawn offset, where the hero can still stand there.
            private void Aim(ref float gx, ref float gy, float ox, float oy)
            {
                if (!Ground.Contains(gx + ox, gy + oy, HeroMotion.EdgeMargin))
                    return;
                gx += ox;
                gy += oy;
            }

            // Out of the hazard mark the hero stands in (within its radius and .6) that lands first, once seen: as the
            // Warden's mark, away from where it came from (FootworkRule.EscapeMark; the slag's own centre gives the
            // nearest way out).
            private bool EscapeHazard(AutopilotCohort cohort, float x, float y, bool glowing, out float gx, out float gy)
            {
                gx = x;
                gy = y;
                HazardMark next = null;
                for (int i = 0; i < _marks.Count; i++)
                {
                    HazardMark mark = _marks[i];
                    float reach = mark.Radius + .6f;
                    if (ArenaFloor.FloorDistanceSquared(x, y, mark.X, mark.Y) >= reach * reach)
                        continue;
                    if (_realism != null && !Perceived(mark.Onset, _realism.MarkReaction))
                        continue;
                    if (next == null || mark.LandsAt < next.LandsAt)
                        next = mark;
                }
                if (next == null)
                    return false;
                if (!cohort.EscapeMark(Ground, x, y, next.X, next.Y, next.Radius + 1f, next.SourceX, next.SourceY, glowing, out gx,
                        out gy))
                    return false;
                if (_realism != null && _realism.AimError > 0f)
                {
                    if (!next.Aimed)
                    {
                        next.Aimed = true;
                        _dice.Disc(_realism.AimError, out next.AimX, out next.AimY);
                    }
                    Aim(ref gx, ref gy, next.AimX, next.AimY);
                }
                return true;
            }

            private void OnOfferChanged()
            {
                UpgradeOffer offer = _upgrades.CurrentOffer;
                if (offer == null)
                    return;
                _result.Offers++;
                for (int i = 0; i < offer.Choices.Count; i++)
                    _result.OfferedByCategory[(int)offer.Choices[i].Category]++;
                if (_trace != null)
                {
                    var ids = new List<string>();
                    var rarities = new List<string>();
                    for (int i = 0; i < offer.Choices.Count; i++)
                    {
                        ids.Add(offer.Choices[i].Id);
                        rarities.Add(offer.RarityAt(i).ToString());
                    }
                    Emit($"upgrade_offered {string.Join(",", ids)} level={_run.Level} {string.Join(",", rarities)}");
                }
            }

            private int ChoiceSlot()
            {
                UpgradeOffer offer = _upgrades.CurrentOffer;
                if (_choices.Current.Kind != ChoiceKind.Upgrade || offer == null)
                    return 0;
                // DevelopmentAutopilot.ChoiceSlot: the cohort's pick (AutopilotCohort.Pick, the CardPicker order or the
                // first card), health first when the hero is under half.
                FoundryPick logged = null;
                if (_result.PickLog != null || _levers.Picker != null)
                    logged = new FoundryPick
                    {
                        Seconds = FloorTime, Level = _run.Level, Room = _roomIndex + 1, AtWarden = GateBoss != null,
                        Health = _heroHealth.Current, Maximum = _heroHealth.Maximum, Armor = _heroStats.Armor,
                        WeaponsHeld = _upgrades.Loadout.Count, TomesHeld = _upgrades.TomesHeld, Offer = offer
                    };
                int best = _levers.Picker != null && _levers.Cohort.Has(AutopilotCohort.Habit.ScoresCards)
                    ? _levers.Picker(logged, _upgrades)
                    : _levers.Cohort.Pick(offer, _heroHealth.Current < _heroHealth.Maximum * .5f, _upgrades);
                if (_levers.DeclinesWeapon != null && Declined(offer.Choices[best]) && offer.Choices.Count > 1)
                    best = PickPastDeclined(offer);
                if (_result.PickLog != null)
                {
                    logged.Taken = best;
                    _result.PickLog.Add(logged);
                }
                UpgradeOption pick = offer.Choices[best];
                if (_trace != null)
                    Emit($"upgrade_selected {pick.Id} level={_run.Level} hp={N(_heroHealth.Current)}/{N(_heroHealth.Maximum)}");
                _result.Picks.Add(pick.Id);
                _result.PicksByCategory[(int)pick.Category]++;
                return best;
            }

            // FoundryLevers.DeclinesWeapon: the card that would hand the hero the weapon it passes over.
            private bool Declined(UpgradeOption card) =>
                card.Category == OfferCategory.NewWeapon && card.Id == _levers.DeclinesWeapon;

            // AutopilotCohort.Pick over the offer's other cards: the best scored, the first of equals; the first card without
            // ScoresCards.
            private int PickPastDeclined(UpgradeOffer offer)
            {
                bool low = _heroHealth.Current < _heroHealth.Maximum * .5f;
                int best = -1, bestScore = int.MinValue;
                for (int i = 0; i < offer.Choices.Count; i++)
                {
                    UpgradeOption card = offer.Choices[i];
                    if (Declined(card))
                        continue;
                    int score = _levers.Cohort.Has(AutopilotCohort.Habit.ScoresCards)
                        ? _levers.Cohort.CardScore(card, offer.RarityAt(i), low, _upgrades.Loadout.Count, _upgrades.TomesHeld,
                            AutopilotCohort.LeadsToEvolution(card, _upgrades))
                        : 0;
                    if (score <= bestScore)
                        continue;
                    best = i;
                    bestScore = score;
                }
                return best;
            }

            // ---------------------------------------------------------------------------------------------------------
            // The measurement
            // ---------------------------------------------------------------------------------------------------------

            private int Bucket() => Math.Min(_result.BucketDamage.Length - 1, (int)(FloorTime / FoundryBucketSeconds));

            // HordePacingMeasurement's per-frame reading, after the frame.
            private void Sample()
            {
                int alive = _waveAlive + _hordeAlive;
                if (alive > 0)
                    _fighting += Step;
                bool engaged = _seconds - _lastHeroHit <= EngagedSeconds || _seconds - _lastStrike <= EngagedSeconds;
                if (engaged)
                    _engaged += Step;
                if (_result.Engagement != null)
                    CountEngagement(alive);
                if (_waitFrame)
                {
                    _waitFrame = false;
                    if (engaged)
                        _result.WaitEngaged += Step;
                    if (_doing == PilotDoing.Kite)
                        _result.WaitKite += Step;
                    else if (_doing == PilotDoing.Drop)
                        _result.WaitDrop += Step;
                    else if (_doing == PilotDoing.Fight)
                        _result.WaitFight += Step;
                    else if (_doing == PilotDoing.Walk)
                        _result.WaitWalk += Step;
                    else
                        _result.WaitStill += Step;
                }
                if (_eliteWave && _waveAlive > 0 && _heroHealth.IsAlive)
                {
                    _result.EliteFought += Step;
                    MeasureElite();
                }
                Foe warden = GateBoss;
                // What is left of the Warden as the frame ends: its clock is stepped before the frame's blows land on it.
                if (warden != null)
                    _result.BossLeft = warden.Health.Current / warden.Health.Maximum;
                if (warden != null && !_revealHold && _heroHealth.IsAlive)
                {
                    _result.WardenFought += Step;
                    float reach = 0f;
                    for (int i = 0; i < _loadout.Count; i++)
                        reach = Math.Max(reach, _loadout.At(i).Runtime.Range);
                    if (ArenaFloor.FloorDistanceSquared(warden.X, warden.Y, HeroX, HeroY) <= reach * reach)
                        _result.WardenInReach += Step;
                }
                // weapon_effectiveness: a weapon picked up this frame is held from now, and an evolution taken this frame
                // counts from now.
                if (_loadout.Count > 0)
                    WorkAt(_loadout.Count - 1);
                for (int i = 0; i < _result.WeaponWork.Count; i++)
                {
                    FoundryWeaponWork work = _result.WeaponWork[i];
                    if (work.EvolvedAt < 0f && _upgrades.HasEvolved(work.Id))
                        work.EvolvedAt = FloorTime;
                }
                _hordeAliveSum += _hordeAlive;
                _hordeTargetSum += _horde != null ? _horde.TargetNow : 0;
                _hordeFrames++;
                if (_hordeAlive > _result.HordeMaxAlive)
                    _result.HordeMaxAlive = _hordeAlive;
                if (_horde != null)
                    _result.Clock = Math.Max(_result.Clock, _horde.Seconds);
                int bucket = Bucket();
                _result.BucketAlive[bucket] += alive * Step;
                _result.BucketLevel[bucket] = _run.Level;
                _result.Buckets = bucket + 1;
                // Every frame's state, for laying a trace beside the Editor's horde_sample lines by their clock.
                if (_trace != null)
                    Emit($"frame clock={(_horde != null ? N(_horde.Seconds) : "-")} horde={_hordeAlive} target={(_horde != null ? _horde.TargetNow : 0)} " +
                         $"wave={_waveAlive} hp={N(_heroHealth.Current)} x={N(HeroX)} y={N(HeroY)} drops={_drops.Count} xp={_run.Experience}");
            }

            // FoundryEngagement (research only): this frame's phase, and each reading of engaged on it.
            private void CountEngagement(int alive)
            {
                FoundryEngagement e = _result.Engagement;
                int phase = _gateExitOpen ? FoundryEngagement.Exit
                    : _gateBossWave && (_waveAlive > 0 || _revealHold) ? FoundryEngagement.Warden
                    : _waitFrame ? FoundryEngagement.Wait
                    : _roomSiteOpen ? FoundryEngagement.Walk
                    : _waveAlive > 0 ? FoundryEngagement.Node
                    : FoundryEngagement.Between;
                e.Seconds[phase] += Step;
                bool hit = _seconds - _lastHeroHit <= EngagedSeconds;
                float first = _loadout.Primary.Range;
                float longest = 0f;
                for (int i = 0; i < _loadout.Count; i++)
                    longest = Math.Max(longest, _loadout.At(i).Runtime.Range);
                e.FirstReach = first;
                e.LongestReach = longest;
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (IsValid(foe))
                        nearest = Math.Min(nearest, ArenaFloor.FloorDistanceSquared(foe.X, foe.Y, HeroX, HeroY));
                }
                nearest = (float)Math.Sqrt(nearest);
                bool before = hit || nearest <= first + EngagedMargin;
                bool[] rules =
                {
                    before,
                    hit || nearest <= longest + EngagedMargin,
                    hit || nearest <= _heroDefinition.Weapon.Range + EngagedMargin,
                    hit || nearest <= longest,
                    hit || _seconds - _lastStrike <= EngagedSeconds,
                    alive > 0,
                    nearest <= first + EngagedMargin,
                    hit
                };
                for (int r = 0; r < rules.Length; r++)
                    if (rules[r])
                        e.Engaged[r, phase] += Step;
                if (before)
                    return;
                if (alive == 0)
                {
                    e.Outside[0] += Step;
                    return;
                }
                for (int d = 0; d < FoundryEngagement.Distances.Length; d++)
                    if (nearest <= FoundryEngagement.Distances[d])
                    {
                        e.Outside[d + 1] += Step;
                        return;
                    }
            }

            private FoundryResult Finish()
            {
                if (_roomIndex >= 0 && _result.RoomSeconds[_roomIndex] < 0f)
                    _result.RoomSeconds[_roomIndex] = _seconds - _roomStartedAt;
                // A floor that ended on the way to a hall walked for as long as the hall stood marked.
                if (_roomSiteOpen && _result.WalkSeconds[_siteStep.RoomIndex] < 0f)
                    _result.WalkSeconds[_siteStep.RoomIndex] = _siteWait;
                _result.Outcome = _cleared ? FoundryOutcome.Cleared
                    : !_heroHealth.IsAlive ? FoundryOutcome.Died : FoundryOutcome.Timeout;
                float floorTime = FloorTime;
                _result.FloorSeconds = floorTime;
                if (_bossFellAt >= 0f && _cleared)
                    _result.ExitSeconds = _seconds - _bossFellAt;
                _result.Level = _run.Level;
                // docs/65 B5's parity read: the run's gold as the floor ends (a cleared floor's: what its checkpoint extracts).
                _result.GoldAtEnd = _run.Gold;
                // docs/65 7.6's parity read at floor 2's entry: the picks as the floor ends (a read; nothing played changes).
                _result.PicksAtEnd = _run.Level + _run.BonusUpgrades;
                _result.HeroHealth = _heroHealth.Current;
                _result.HeroMaximum = _heroHealth.Maximum;
                _result.Uptime = floorTime > 0f ? _fighting / floorTime : 0f;
                _result.Engaged = floorTime > 0f ? _engaged / floorTime : 0f;
                _result.HordeMeanAlive = _hordeFrames > 0 ? (float)(_hordeAliveSum / _hordeFrames) : 0f;
                _result.HordeMeanTarget = _hordeFrames > 0 ? (float)(_hordeTargetSum / _hordeFrames) : 0f;
                _result.Evolutions = _upgrades.EvolutionsTaken;
                _result.Difficulty = _heroStats.Difficulty;
                var weapons = new List<string>();
                for (int i = 0; i < _loadout.Count; i++)
                    weapons.Add(_loadout.At(i).WeaponId.Replace("weapon_", string.Empty) + " " + _loadout.At(i).Level);
                _result.Weapons = string.Join(", ", weapons);
                var tomes = new List<string>();
                foreach (UpgradeOption tome in _upgrades.Tomes)
                    if (_upgrades.TomeLevel(tome.Id) > 0)
                        tomes.Add(tome.Id.Replace("tome_", string.Empty) + " " + _upgrades.TomeLevel(tome.Id));
                _result.Tomes = string.Join(", ", tomes);
                // docs/67's accounting (DescentSimulation.Progression.cs); nothing without its lever, pilot or count.
                NoteProgressionFinish();
                EndWait();
                if (_result.Outcome == FoundryOutcome.Died && _result.DeathRoom < 0)
                    _result.DeathRoom = _roomIndex + 1;
                return _result;
            }

            private static float[] Filled(int length, float value)
            {
                var array = new float[length];
                for (int i = 0; i < length; i++)
                    array[i] = value;
                return array;
            }
        }
    }
}
