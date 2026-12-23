using System;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Analytics;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Economy;
using Cryptforge.Localisation;
using Cryptforge.Monetisation;
using Cryptforge.Progression;
using Cryptforge.Progression.Trials;
using Cryptforge.UI;
using Cryptforge.Save;
using Cryptforge.Sound;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cryptforge.Core
{
    // Scene composition and run lifecycle: which services exist, and what ends or continues the run.
    // Combat and presentation own their own updates/events.
    public sealed partial class CombatSetup : MonoBehaviour
    {
        [SerializeField] private HeroDefinition _heroDefinition;
        // Every playable hero, the default first; the profile's choice picks one (docs/45, the Cinder Arcanist).
        [SerializeField] private HeroDefinition[] _heroes;
        [SerializeField] private EconomyConfig _economy;
        [SerializeField] private UpgradeDefinition[] _upgrades;
        [SerializeField] private RelicDefinition[] _relics;
        // The hero weapons a run's cards can hand over, in card order; every hero's starting weapon must be one of them.
        // Since 2026-11-23 the Relic Forge sells none: every hero starts with its own weapon (docs/63).
        [SerializeField] private WeaponDefinition[] _weapons;
        // docs/63's shared weapons (the Magma Mortar, the Forge Bow, and phase 2's Cinder Saw, section 13): every foundry
        // run's cards draw from the roster since the switch (docs/63 section 15) - _weapons then these, every hero's own
        // weapon kept to that hero (WeaponRoster). development/weapon-roster.txt "off" (the Editor and a development build
        // only) gives a run today's open catalogue again, _weapons' alone, for comparisons.
        [SerializeField] private WeaponDefinition[] _rosterWeapons;
        // docs/70's three new shared weapons, in the pool's order: the Gravity Anvil, Ember Mines, the Searing Lance. In the
        // roster's pool after _rosterWeapons where SharedWeaponPool.Joins says so - in every build since docs/95 decision 24,
        // until development/shared-weapons.txt says "off" (DevelopmentStart.SharedWeapons) - and in no catalogue otherwise.
        [SerializeField] private WeaponDefinition[] _sharedWeapons;
        [SerializeField] private PrototypeTextDefinition _text;
        [SerializeField] private Health _hero;
        [SerializeField] private AttackController _attack;
        [SerializeField] private AbilityController _ability;
        [SerializeField] private RelicBehaviour _relicBehaviour;
        [SerializeField] private EncounterController _encounters;
        [SerializeField] private Sprite _groundRewardSprite;
        [SerializeField] private Sprite _groundExperienceSprite;
        // Gold alone (an overrun kill pays no experience): the pile's own two coins; empty, the pixel coin.
        [SerializeField] private Sprite _groundGoldSprite;
        // The run's growth on the hero painted (RunFeedbackView); empty, it draws its lines.
        [SerializeField] private RunFeedbackArtSet _runFeedbackArt;
        // The same painted rings and sparks for the result screen's near goals (RunResultView.Goals.cs); null without them.
        internal RunFeedbackArtSet RunFeedbackArt => _runFeedbackArt != null && _runFeedbackArt.IsValid ? _runFeedbackArt : null;
        private RewardService _rewards;
        // Burn's own neighbourhood (TargetingNeighbourhood): never the AttackController's, whose list a burst walks.
        private INeighbourhood _burnNeighbourhood;
        private ProfileStore _profileStore;
        private bool _timeFrozen;
        private bool _restarting;
        private RunTelemetryBridge _telemetry;
        // The achievements earned as this run is played (development/achievements.txt); null without the switch.
        public AchievementService Achievements { get; private set; }
        // A deeper start's level-ups are open: the first wave waits for the last of them (OnChoicesChanged).
        private bool _firstWaveAfterChoices;
        // What Ember Memory's burns tick at: the gear's burn-damage factor (GearStats.BurnFactor), 1 without one.
        private float _burnFactor = 1f;
        // This run's id when telemetry gave it none (a run ended before it began recording): one fresh GUID a run.
        private string _fallbackRunId;
        // The climb's checkpoint (docs/75 section 9), null without development/resume.txt.
        private ClimbCheckpoints _climb;
        // docs/75 section 11: the checkpoint this load resumes and its state (null on a fresh run), whether a restore failed
        // (the scene then loads again for a fresh run), and the scene's chests.
        private RunCheckpoint _resumeCheckpoint;
        private ClimbStateData _resume;
        private bool _resumeFailed;
        private ChestSpawner _chests;

        // docs/75 section 11 (development/resume.txt): this run goes on from a climb's checkpoint, at its floor, with the
        // hero, tier, seed and state the gate left. Never without the switch.
        public bool IsResumedClimb { get; private set; }

        // The floor this run began on: 1, or the deeper map chosen before this load (MapChoiceView, DescentStart).
        public int StartFloor { get; private set; } = 1;
        // The difficulty tier this run is played on (docs/54 section 21): the one chosen with the map before this load, or
        // the profile's choice - always an open tier. Forged is the Descent as it shipped.
        public DifficultyTier Tier { get; private set; }
        // The map choice is open: the first wave and the run's telemetry wait for a map (StartOnMap).
        public bool IsChoosingMap { get; private set; }
        // The new player's guidance and its record beside the profile (development/first-run.txt); null without the switch.
        public FirstRunStore FirstRun { get; private set; }
        // The language this scene's words were made in (docs/60): the level-up cards, the weapons' and the tomes' among
        // them, were named as it loaded (a relic's words are read as they are shown, RelicOption). The map choice's toggle
        // may change it before the run starts; StartOnMap then loads the scene again, so the whole run speaks the language
        // chosen.
        public Language SceneLanguage { get; private set; }
        public bool LanguageChangedSinceLoad => Loc.Language != SceneLanguage;

        // The hero this run plays: the profile's choice when it may be played, otherwise the default.
        public HeroDefinition Hero { get; private set; }
        // Every playable hero, the default first, for the select screen: the scene's own, then each development hero whose
        // switch is on, in DevelopmentStart.DevelopmentHeroResourcePaths' order - the Riftblade behind development/nix.txt
        // (docs/46), then docs/69's Bastion, Voltwright and Beaconkeeper behind bastion.txt, voltwright.txt and
        // beaconkeeper.txt - each definition loaded from Resources only then. Read once a scene load; without the switches the
        // roster is the scene's two heroes as shipped.
        public IReadOnlyList<HeroDefinition> Heroes => Roster();
        private HeroDefinition[] _roster;

        private HeroDefinition[] Roster()
        {
            if (_roster != null)
                return _roster;
            HeroDefinition[] shipped = _heroes != null && _heroes.Length > 0 ? _heroes : new[] { _heroDefinition };
            List<HeroDefinition> roster = null;
            string[] paths = DevelopmentStart.DevelopmentHeroResourcePaths;
            for (int i = 0; i < paths.Length; i++)
            {
                if (!DevelopmentStart.DevelopmentHeroOn(i))
                    continue;
                HeroDefinition hero = Resources.Load<HeroDefinition>(paths[i]);
                if (hero == null || Array.IndexOf(shipped, hero) >= 0 || (roster != null && roster.Contains(hero)))
                    continue;
                roster ??= new List<HeroDefinition>(shipped);
                roster.Add(hero);
            }
            return _roster = roster != null ? roster.ToArray() : shipped;
        }

        // docs/46's Quicksilver Stride, this run's stride toward the Daggers' next primed crit: a run of a hero with the
        // passive (the Riftblade), null for every other; and the bleed's marks on such a run.
        public MomentumState Momentum { get; private set; }
        public BleedMarksView BleedMarks { get; private set; }
        // docs/46's Mirror Riposte (the Riftblade's skill 3, where the run carries it; docs/46 section 9): its runtime, and the
        // hits it has turned this run (each opening a wound on its striker); null and 0 on every other run.
        public AbilityRuntime Riposte { get; private set; }
        public int RiposteTurned { get; private set; }
        // docs/69's new heroes (behind development/bastion.txt, voltwright.txt and beaconkeeper.txt): this run's kit - the
        // Bastion's Retort, the Voltwright's Conductive and Overclock, the Beaconkeeper's Beacon and Signal Flare's mark
        // (HeroKits) - and its look (HeroKitView); null on every other run.
        public HeroKit Kit { get; private set; }
        public HeroKitView KitView { get; private set; }

        // The wave the hero is fighting, for the few systems that follow the fight itself rather than the run.
        public EncounterController Encounters => _encounters;
        // What this run has grown about the hero itself; the weapon's own stats live on Weapon.
        public HeroStats HeroStats { get; private set; }
        public RunState Run { get; private set; }
        public WeaponRuntime Weapon { get; private set; }
        // The hero's active ability this run, from the hero definition.
        public AbilityRuntime Ability { get; private set; }
        public UpgradeService Upgrades { get; private set; }
        // docs/67's progression lever behind development/progression.txt (ProgressionLever.Proposed); null without it.
        public ProgressionLever Progression { get; private set; }
        // The Descent's rewards lying on the floor (docs/27, S6d), for whatever shows them.
        public GroundDrops Drops { get; private set; }
        // The foundry's altars (inactive elsewhere).
        public AltarService Altars { get; private set; }
        // The foundry pit's eruptions (inactive elsewhere).
        public PitEruptionService Pit { get; private set; }
        // docs/66 M1's floor rules on a new floor (development/new-floor.txt): the Choir of Gears' bell and the Ashen
        // Observatory's ash tide, each active only on its floor; null on every other run.
        public BellService Bell { get; private set; }
        public AshTideService AshTide { get; private set; }
        // The foundry gate boss's slams (WardenRule).
        public WardenSlamService Warden { get; private set; }
        // The run's sounds (docs/85); null without development/sound.txt, or where nothing can play them.
        public SoundStage Sound { get; private set; }
        // The Mirror Sentries' guards (MirrorGuardRule): their turn, their budget and the reflection they pay the hero.
        public MirrorGuardService Mirrors { get; private set; }
        // The Gloam Gardens' own enemies (docs/52): the Cinder Bloom's cycle, its rooting and its held maul.
        public GloamService Gloam { get; private set; }
        // docs/72: floors 4 and 5's own enemies' acts; null on a run that plays neither.
        public NewFloorEnemyService FloorEnemies { get; private set; }
        public ForgeService Forge { get; private set; }
        public CheckpointService Checkpoint { get; private set; }
        public RunChoices Choices { get; private set; }
        public RunPause Pause { get; private set; }
        public PlayerProfile Profile { get; private set; }
        // The profile's depth record as this run began (PlayerProfile.DeepestFloorCleared at the load): the result screen
        // reads which of the hero skills this run's clears opened (HeroSkillUnlock.OpensBetween, docs/57 section 14).
        public int DeepestFloorClearedAtStart { get; private set; }
        public RelicShop Relics { get; private set; }
        // The weapon the hero carries this run: its own starting weapon (docs/63: every hero is bound to its own since
        // 2026-11-22, and the forge's weapon rack is gone since 2026-11-23), or development/start-weapon.txt's.
        public WeaponDefinition HeroWeapon { get; private set; }
        public RunBank Bank { get; private set; }
        // The run's floor materials, boosters and items (docs/54 phase 3): dropped by bosses, elites, floor clears and the
        // walk-out, banked by Bank like gold except items, which are always kept.
        public RunLoot Loot { get; private set; }
        // The Anvil over the profile (docs/54): basma, efsun, melt, inheritance and equipping, between runs.
        public Anvil Anvil { get; private set; }
        // What this run wears (docs/54 phase 5), read from the profile as the run began; empty (IsEmpty) for a profile
        // without gear.
        public GearLoadout Gear { get; private set; } = GearLoadout.None;
        // Null when no relic is equipped.
        public RelicRuntime Relic { get; private set; }
        // The enemy whose hit last damaged the hero; after a defeat, the killer named on the result screen.
        public EnemyDefinition LastAttacker { get; private set; }
        // The foundry pit's spill burnt the hero after any enemy's hit (PitEruptionService.IsBurningHero): after a defeat
        // the pit is the cause, not the enemy whose hit landed before it - its blow has no attacker, and LastAttacker
        // named that enemy (the run flow's review, 2026-11-11). An enemy's next hit clears it.
        public bool LastHurtByPit { get; private set; }
        // docs/66 M1: a new floor's rule hurt the hero after any enemy's hit - the bell's toll or the ash's drain, whose blows
        // have no attacker either - its killer id (BellService.KillerId or NineKillerId, AshTideService.KillerId or
        // CalledKillerId, WardenSlamService.BeamKillerId); null otherwise, and always on every other run. An enemy's next hit
        // clears it.
        public string LastHurtByHazard { get; private set; }
        // The killer telemetry writes into run_end's cause (killed_by:<id>): the pit's id, a floor rule's, the last
        // attacker's, or none.
        public string KillerTelemetryId => LastHurtByPit ? PitEruptionService.KillerId
            : LastHurtByHazard != null ? LastHurtByHazard : LastAttacker != null ? LastAttacker.Id : null;
        // The run's result is on disk (docs/58 3.1, save before any video): the profile was written once more as the run
        // ended, after the bank's deposit, and that write returned without an exception. False until then, false when it
        // failed (the result screen then offers no video), and false again from RestartRun. Neither the bank's own save,
        // which swallows a failure, nor a run that banked nothing (no save at all) can stand for it.
        public bool ResultSaved { get; private set; }
        // The run's id for the result screen's offer (docs/58 7.4): telemetry's (RunTelemetry.RunId, kept after run_end), or
        // one fresh GUID for this run when telemetry has none.
        public string RunId
        {
            get
            {
                string recorded = _telemetry != null ? _telemetry.RunId : null;
                if (!string.IsNullOrEmpty(recorded))
                    return recorded;
                return _fallbackRunId ??= Guid.NewGuid().ToString("N");
            }
        }

        private void Awake()
        {
            SceneLanguage = Loc.Language;
            if (_heroDefinition == null || _economy == null || _text == null || _hero == null || _attack == null ||
                _ability == null || _relicBehaviour == null || _encounters == null || _heroDefinition.StartingWeapon == null ||
                _heroDefinition.Ability == null ||
                !AllPresent(_upgrades) || !AllPresent(_relics) || !AllPresent(_weapons) ||
                (_rosterWeapons != null && _rosterWeapons.Length > 0 && !AllPresent(_rosterWeapons)) ||
                (_sharedWeapons != null && _sharedWeapons.Length > 0 && !AllPresent(_sharedWeapons)) ||
                Array.IndexOf(_weapons, _heroDefinition.StartingWeapon) < 0)
            {
                Debug.LogError("CombatSetup is missing required scene or definition references.", this);
                enabled = false;
                return;
            }

            // The weapons are checked here too (their combat data, ids and texts), though the forge sells none of them now -
            // the roster's with the rest, so a broken one is reported at startup whether or not the lever is on.
            if (!ForgeCatalog.TryCreate(_relics, AllWeapons(), out RelicOption[] relics, out WeaponOption[] _, out string catalogError))
            {
                Debug.LogError($"CombatSetup cannot build the Relic Forge catalog. {catalogError}", this);
                enabled = false;
                return;
            }

            Application.targetFrameRate = 60;
            // The profile is read from disk on every scene load, so a restart needs no persistent service object - unless a
            // save of this session did not land (a full phone, or a newer build's file: read only): then the profile it
            // could not write comes over the reload instead of the older file (UnsavedProfile, ProfileStore.LoadSession).
            _profileStore = new ProfileStore(ProfileLocation.Resolve());
            Profile = _profileStore.LoadSession();
            DeepestFloorClearedAtStart = Profile.DeepestFloorCleared;
            if (DevelopmentStart.FirstRun())
                FirstRun = new FirstRunStore(ProfileLocation.Resolve(), _profileStore.IsFirstLaunch, DevelopmentStart.FirstRunReplay());
            ReportLoadProblems();
            TellProfileState();
            Relics = new RelicShop(Profile, relics);
            // The map, hero and tier chosen before this load (MapChoiceView), if any: taken here, before the hero is chosen.
            int wanted = RunStartRequest.Take(out string requestedHero, out DifficultyTier? requestedTier, out DailyTrial requestedTrial);
            // docs/89 (development/daily.txt): the stamps, and the trial this run is, if one was chosen. Nothing without the switch.
            StartTrials(requestedTrial);
            // docs/75 sections 9 and 11 (development/resume.txt): the climb's checkpoint is read before anything is built. One
            // this build and profile can resume names the hero, the tier, the seed and the floor, and the map choice is
            // skipped; a map the player chose is a new run and drops it, as does every other fresh run, and a checkpoint that
            // cannot be resumed is dropped with one warning saying why. Nothing at all without the switch.
            HeroDefinition resumedHero = null;
            DifficultyTier resumedTier = DifficultyTier.Forged;
            if (DevelopmentStart.Resume())
            {
                _climb = new ClimbCheckpoints(ProfileLocation.Resolve());
                if (wanted <= 0)
                    IsResumedClimb = LoadClimb(out resumedHero, out resumedTier);
                if (!IsResumedClimb)
                    _climb.Clear();
            }
            if (IsResumedClimb)
            {
                Hero = resumedHero;
                Tier = resumedTier;
                // The run began before the kill: its depth record then, and its id for the result screen's offer.
                DeepestFloorClearedAtStart = _resume.deepestFloorClearedAtStart;
                if (!string.IsNullOrEmpty(_resume.runId))
                    _fallbackRunId = _resume.runId;
            }
            else
            {
                Hero = Trial != null ? LentHero(Trial.Kind.HeroId) : ChooseHero(requestedHero);
                Tier = Trial != null ? DifficultyTier.Forged : requestedTier.HasValue && Profile.Tiers.IsOpen(requestedTier.Value) ? requestedTier.Value : Profile.Tiers.Selected;
            }
            // Every hero starts with its own weapon (the Vanguard its Sword since 2026-11-22, Ilya its Staff); in the Editor
            // and a development build development/start-weapon.txt may start it with another (DevelopmentStart.StartWeaponId).
            // A weapon the retired forge rack sold and the profile still records (PlayerProfile.OwnedWeaponIds) is not read.
            HeroWeapon = LentWeapon(Trial) ?? DevelopmentStartWeapon() ?? Hero.StartingWeapon;

            _hero.Initialize(Hero.MaximumHealth);
            // On the foundry a run builds Megabonk's way (docs/42, PR 7): the forge's weapon is the first of up to three,
            // every weapon of the catalogue can come as a card whatever the forge owns (the owner, 2026-10-26), and the
            // economy's tomes level every weapon at once. The hall arena keeps the legacy cards, so the scene tests that
            // pin the scene to the Descent simulation still measure the same engine.
            var arena = FindFirstObjectByType<ArenaView>();
            bool categories = arena != null && arena.IsFoundryRegion && _economy.TomeCount > 0;
            Weapon = categories ? HeroWeapon.CreateCategoryRuntime() : HeroWeapon.CreateRuntime();
            _attack.Initialize(Weapon);
            // Ember Memory (docs/45): every hit of every weapon the hero carries sets the struck enemy alight.
            if (Hero.Passive == HeroPassive.EmberMemory)
            {
                _burnNeighbourhood = new TargetingNeighbourhood(_hero.GetComponent<Targeting>());
                _attack.StruckWith += IgniteStruck;
            }
            Ability = Hero.Ability.CreateRuntime();
            _ability.Initialize(Ability);
            // A development file may choose the seed; otherwise a fresh one. Either way it is recorded on run_start. A resumed
            // climb plays on its own (docs/75 section 11).
            int seed = IsResumedClimb ? _resumeCheckpoint.Seed : Trial != null ? Trial.Seed : DevelopmentStart.TryRunSeed(out int chosen) ? chosen : RunSeeds.Fresh();
            Run = new RunState(_economy.ExperiencePerLevel, _economy.AtRiskGoldLoss, _economy.ExperienceGrowth, seed);
            _rewards = new RewardService(Run);
            Loot = new RunLoot(Run, ItemTemplates(), !Profile.Gear.FirstArmourGiven, _economy.AtRiskGoldLoss, Tier);
            // Created before any view subscribes to Run.Ended, so banked gold and loot reach the profile before results show.
            // A resumed climb's bank keeps the profile's climb ledger (docs/75 section 8): its gates and moments banked once.
            Bank = new RunBank(Run, Profile, Loot, resumedClimb: IsResumedClimb);
            // Right after the bank's deposit and before any view: the result is written once more, and ResultSaved says
            // whether that write landed (docs/58 3.1: no video before the run is saved).
            Run.Ended += SaveResult;
            // docs/75 sections 9 and 16 (development/resume.txt): then the climb's checkpoint is dropped. Not before: a kill
            // between the two would lose the end's deposit and the climb both. A kill after the save leaves a checkpoint the
            // profile's climb ledger refuses (ProfileGear.EndClimb, in the deposit's save). Nothing without the switch.
            if (_climb != null)
                Run.Ended += DropEndedClimb;
            Anvil = new Anvil(Profile);
            Profile.Changed += SaveProfile;
            // A stamp's gold that a kill kept from the profile (docs/89).
            Trials?.SettleDebt();
            // Nothing burns on behind the result screen (review, 2026-10-27).
            Run.Ended += BurnStatus.ExtinguishAll;
            // ...and the result screen lets the phone's screen sleep again (KeepScreenOn).
            Run.Ended += LetScreenSleep;
            RelicOption equipped = Relics.Equipped;
            if (equipped != null)
            {
                Relic = new RelicRuntime(equipped);
                _relicBehaviour.Initialize(Relic);
            }

            var options = new UpgradeOption[_upgrades.Length];
            for (int i = 0; i < _upgrades.Length; i++)
                options[i] = _upgrades[i].CreateOption();
            // The run's stat sheet, bound to the three things that read it. HeroMovementInput builds the walk and the
            // bar in its own Awake, which runs before this one, so both exist to bind now.
            var movement = _hero.GetComponent<HeroMovementInput>();
            // docs/69's Bastion walks at its share of every hero's pace (HeroDefinition.WalkFactor through BastionRule.Walk,
            // the simulation's one body) and wears its plate on the armour pool from the start (BaseArmor); every other hero
            // walks the pace and starts bare.
            float pace = movement != null ? movement.Motion.Speed : 2.5f;
            HeroStats = new HeroStats(Hero.MaximumHealth,
                Hero.WalkFactor != 1f ? BastionRule.Walk(pace, Hero.WalkFactor) : pace,
                movement != null ? movement.Stamina.Bar : HeroStamina.DefaultBar, Hero.BaseArmor);
            HeroStats.Changed += ApplyHeroStats;
            // The density probe measures the phone with N enemies standing (development/horde-probe.txt); a hero that
            // falls in the first seconds would leave it measuring the result screen, so the probe's hero cannot fall.
            if (DevelopmentStart.HordeProbe() > 0)
                HeroStats.AddModifier(UpgradeStat.MaxHealth, new StatModifier(ModifierOperation.Flat, 1000000f));
            ApplyHeroStats();
            Weapon.Seed = Run.Seed;
            WeaponLoadout loadout = null;
            WeaponCard[] weaponCards = null;
            UpgradeOption[] tomes = null;
            if (categories)
            {
                loadout = new WeaponLoadout(Run.Seed);
                loadout.TryAdd(HeroWeapon.Id, Weapon);
                // docs/63's roster, or the open catalogue behind development/weapon-roster.txt "off" (RunCatalogue).
                WeaponDefinition[] catalogue = RunCatalogue();
                weaponCards = new WeaponCard[catalogue.Length];
                for (int i = 0; i < catalogue.Length; i++)
                    weaponCards[i] = catalogue[i].CreateCard();
                tomes = new UpgradeOption[_economy.TomeCount];
                for (int i = 0; i < tomes.Length; i++)
                    tomes[i] = _economy.TomeAt(i).CreateOption();
            }
            // docs/63 section 13's crowd-weapon guarantee goes with the roster (on by default, as the simulation's
            // FoundryLevers.CrowdWeaponGuarantee): while the hero holds no crowd weapon and a slot is free, its new-weapon cards
            // are crowd weapons (UpgradeService, the simulation's body).
            // docs/67's progression lever (development/progression.txt, a foundry run only; null without it, and always in a
            // release build): the overlevel here, the danger curve and the horde's pay on the encounters, the sweep's share
            // at the floor's end (OnFloorCleared) - the simulation's FoundryLevers.Progression.
            Progression = categories && DevelopmentStart.Progression() ? ProgressionLever.Proposed() : null;
            Upgrades = new UpgradeService(Run, Weapon, options,
                categories ? _economy.CategoryChoiceCount : _economy.UpgradeChoiceCount, HeroStats,
                movement != null ? movement.Stamina.Enabled : HeroStamina.CurrentRulesEnabled, loadout, weaponCards, tomes,
                categories && DevelopmentStart.WeaponRoster(), Progression != null ? Progression.OverlevelShare : 0f);
            // A weapon taken from an offer joins the hero's attack after the ones it already carries.
            Upgrades.WeaponAcquired += (card, runtime) =>
            {
                using (PerformanceMarkers.PickAddWeapon.Auto())
                    _attack.AddWeapon(runtime);
            };
            Forge = new ForgeService(Run, _hero);
            Checkpoint = new CheckpointService(Run);
            Choices = new RunChoices(Upgrades, Forge, Checkpoint);
            Pause = new RunPause(Run);
            Pause.Changed += ApplyPause;
            Choices.Changed += OnChoicesChanged;
            Drops = new GroundDrops(Run);
            // The gear the profile wears for this run's weapon (docs/54 section 20): that weapon's own basma and lines (per
            // weapon id) and the equipped armour, amulet and ring, through the one body the Descent simulation calls at the
            // same moment - the weapon's stats onto every weapon the hero holds or will hold, the hero's onto its sheet,
            // and the rules onto the shares, the heals, the ability and the drops. A profile without gear touches nothing,
            // and the run is today's. Its burn line is read where Ember Memory lights a burn (IgniteStruck).
            Gear = new GearLoadout(Profile.Gear.EquippedPieces(HeroWeapon.Id));
            GearStats.Apply(Gear, HeroStats, loadout, Weapon, _hero.State, Ability, Drops);
            // docs/89: the trial's lines on the run, through the one body the simulation calls at the same moment.
            TrialTwist.Apply(Trial?.Kind, HeroStats, loadout, Weapon);
            _burnFactor = GearStats.BurnFactor(Gear);
            StartSkills(movement);
            // docs/46's Riftblade (development/nix.txt): its stride, its Daggers' bleed and Phase Dash's walk and guard.
            StartQuicksilverStride(movement);
            // docs/69's new heroes (development/bastion.txt, voltwright.txt, beaconkeeper.txt): the kit on the hero's attacker,
            // its health and its weapons, and skill 1's reach.
            StartHeroKit();
            // docs/70's three shared weapons (development/shared-weapons.txt): the Anvil's pin, the Lance's line and the mines'
            // ground on the hero's attacker, and their greybox look. Nothing without the switch.
            StartSharedWeapons();
            // docs/75 section 11: a resumed climb's state set back (section 10's order), with every listener that must hear it
            // wired - the stat sheet's binding, the weapons joining the attack, the Riftblade's reach, the kits - and before
            // any view below reads the run.
            if (IsResumedClimb)
                RestoreClimbStep(() => RestoreClimbState(movement));
            // docs/57 5.2: the first run that carries a newly forged skill names it and says when to tap it, once per skill
            // and profile. Presentation only; nothing at all for a run with no such skill.
            gameObject.AddComponent<SkillToastView>().Initialize(this, _ability);
            // The map this run starts on (MapChoiceView): the one chosen before this load, if any - the scene reloads to
            // start deeper - or, with none chosen, the choice itself, which holds the first wave and the run's telemetry
            // until the player taps a map.
            // A resumed climb began where its checkpoint says, and goes on at the checkpoint's floor without the choice.
            StartFloor = IsResumedClimb ? _resume.startFloor : _encounters.ResolveStartFloor(wanted);
            // A new player's very first launch has one map and one hero open, so it starts there at once (FirstRunRecord).
            IsChoosingMap = wanted <= 0 && !IsResumedClimb && DevelopmentStart.OffersMapChoice() &&
                            (FirstRun == null || !FirstRun.Record.SkipsMapChoice);
            // Nothing runs while the map is chosen, so nothing can be paused (BeginRun lets go), and the phone's screen
            // keeps its own timeout.
            Pause.SetAwaitingStart(IsChoosingMap);
            if (IsChoosingMap)
                LetScreenSleep();
            // docs/75 section 15: a resumed climb that asks first stands restored and frozen under the resume offer.
            HoldForTheResumeOffer();
            RunTelemetryBridge telemetry = AttachTelemetry(equipped);
            _telemetry = telemetry;
            telemetry.WatchDrops(Drops);
            // docs/76 section 3.2 (development/achievements.txt): before this root's own reactions, as telemetry, so a kill or
            // a cleared floor counts before the run can end on it. Null, and nothing counted, without the switch.
            if (DevelopmentStart.Achievements())
                Achievements = AchievementService.Attach(this, _hero, _attack, _ability);
            Trials?.Begin(_hero, _ability, _resume?.trial);
            if (FirstRun != null)
            {
                telemetry.WatchFirstRun(FirstRun.Record);
                gameObject.AddComponent<FirstRunGuideView>().Initialize(this, _ability, movement);
            }
            gameObject.AddComponent<ExitSealView>().Initialize(this, _text);
            gameObject.AddComponent<BossRevealView>().Initialize(this, movement);
            gameObject.AddComponent<GroundDropView>().Initialize(Drops, Run, _hero.transform, _groundRewardSprite, _encounters, _groundExperienceSprite,
                _groundGoldSprite);
            Altars = gameObject.AddComponent<AltarService>();
            // After telemetry, so the choice is logged before Extract ends the run or Descend moves on.
            Checkpoint.Chosen += OnCheckpointChosen;
            _hero.Damaged += OnHeroDamaged;
            _hero.Died += OnHeroDied;

            // Subscribe before the first spawn so every defeated enemy reaches the reward service.
            _encounters.EnemyDefeated += OnEnemyDefeated;
            _encounters.EnemyRemoved += OnEnemyRemoved;
            _encounters.FloorCleared += OnFloorCleared;
            // docs/67: the danger curve and the horde's pay past the clock, before the first horde begins (null: today's).
            _encounters.Progression = Progression;
            CurseTheFirstFloor();
            if (!IsChoosingMap && !IsOfferingResume)
                BeginRun();
            // A resumed climb never catches up (its level-ups are in the restored state) and plays no arrival: it enters the
            // checkpoint's floor as a deeper start does, its first encounter held until the floor's state is set back.
            bool catchUp = !IsResumedClimb && StartFloor > 1;
            // The gate's arrival is the court's: a run on the open map (docs/65 B4a) begins at its entry.
            bool arrival = !catchUp && !IsResumedClimb && DevelopmentStart.GateArrival() && _encounters.OpenMapKeyFor(StartFloor) == null &&
                           _encounters.NewFloorKeyFor(StartFloor) == null;
            _encounters.Initialize(Choices, Forge, () => HeroStats.Difficulty, Upgrades, Drops,
                arrival || IsChoosingMap || catchUp || IsResumedClimb, Run.Seed, IsResumedClimb ? _resumeCheckpoint.Floor : StartFloor,
                Tier);
            if (arrival) gameObject.AddComponent<GateArrivalView>().Initialize(this, movement);
            // docs/62 P0a (development/outworks.txt): an Outworks run's pads walk the hero, no blow lands mid-arc, each anvil
            // captured grants a level-up's offer as an altar does, and the phase is drawn. Nothing without the switch. An
            // open-map run has a Leap too (docs/65 B4b's layout pad) and is wired below, once, by its own block.
            if (_encounters.Leap != null && !_encounters.PlaysOpenMap)
            {
                if (movement != null)
                {
                    movement.Leap = _encounters.Leap;
                    // docs/62 section 13: the double-tap jump, the phase's alone - no guard rides on it (a blow or a spill lands
                    // where the shadow stands, the owner's 5B), and a Shield Rush cannot start mid-air.
                    movement.Jump = _encounters.Jump;
                    _ability.HeroAirborne = () => movement.IsJumpAirborne;
                }
                _hero.Guard = new AirborneGuard(_encounters.Leap);
                // Logged before the grant, whose offer follows it in the run's log (as an altar's is).
                telemetry.WatchOutworks(_encounters);
                telemetry.WatchJump(_encounters.Jump, () => _encounters.FloorClockSeconds);
                _encounters.AnvilCaptured += OnAnvilCaptured;
                gameObject.AddComponent<OutworksView>().Initialize(this, _hero.transform);
                // development/jump-button.txt: the jump's button beside the skills, while the phase runs.
                if (movement != null && DevelopmentStart.JumpButton())
                    JumpButtonView.Create(this, movement);
            }
            // docs/65 B4a (development/open-map.txt): a run on the open map - the encounter has shown it and stood the hero
            // at its entry, so the walk is put there too; the jump lands by the map and is the hero's walk's, logged as the
            // probe's; the button as the probe's file asks; and the jump's flight and dust drawn. B4b: the layout's pad is the
            // walk's too, no blow landing mid-arc (P0a's guard); each moment of the phase logged, each anvil captured a
            // level-up's offer as P0a's; the objectives, the stair, the Keeper and the edge marks drawn; and the stair's swap
            // puts the walk and the camera at the court's origin.
            if (_encounters.PlaysOpenMap)
            {
                if (movement != null)
                {
                    movement.PlaceAt(_encounters.HeroFloorX, _encounters.HeroFloorY);
                    movement.Jump = _encounters.Jump;
                    movement.Leap = _encounters.Leap;
                    _ability.HeroAirborne = () => movement.IsJumpAirborne;
                }
                if (_encounters.Leap != null)
                    _hero.Guard = new AirborneGuard(_encounters.Leap);
                // Logged before the grant, whose offer follows it in the run's log (as P0a's).
                telemetry.WatchOpenMap(_encounters);
                telemetry.WatchJump(_encounters.Jump, () => _encounters.FloorClockSeconds);
                _encounters.AnvilCaptured += OnAnvilCaptured;
                _encounters.OpenMapSwapped += OnOpenMapSwapped;
                gameObject.AddComponent<OpenMapRunView>().Initialize(this, _hero.transform);
                gameObject.AddComponent<OpenMapObjectivesView>().Initialize(this, _hero.transform);
                if (movement != null && DevelopmentStart.JumpButton())
                    JumpButtonView.Create(this, movement);
            }
            // docs/66 M1 (development/new-floor.txt): a run whose floor 1 plays a new floor's map - the encounter has shown it
            // and stood the hero at its entry, so the walk and the camera are put there too, and again at the court's entry when
            // the floor is left. No jump: the new floors play none. docs/71 M3 (development/floors-4-5.txt): a run with the new
            // floors placed - a deeper start on floor 4 or 5 begins on its map, and each descent onto or off one puts the walk
            // and the camera at the map's entry or the court's.
            if (_encounters.HasNewFloors)
            {
                if (_encounters.IsOnNewFloor)
                {
                    if (movement != null)
                        movement.PlaceAt(_encounters.HeroFloorX, _encounters.HeroFloorY);
                    SnapCamera();
                }
                _encounters.NewFloorLeft += OnFloorMapChanged;
                _encounters.NewFloorEntered += OnFloorMapChanged;
            }
            // docs/65 B4a: the jump's ready cue under the hero's feet, wherever the run jumps (the probe's court, the open map).
            if (_encounters.Jump != null && movement != null)
                gameObject.AddComponent<JumpReadyView>().Initialize(this, movement);
            // After the encounter knows its floor.
            Altars.Initialize(this, _hero.transform);
            gameObject.AddComponent<AltarView>().Initialize(Altars, _text, _hero.transform);
            Pit = gameObject.AddComponent<PitEruptionService>();
            Pit.Initialize(this, _hero);
            gameObject.AddComponent<PitEruptionView>().Initialize(Pit);
            // docs/66 M1: a new floor's rule - the bell on the Choir, the ash tide on the Observatory - each running only while
            // the floor in play's sites name it (as the pit's does on the court's), drawn, and logged as each toll and tide
            // ends; docs/71 M3: on a run with the new floors placed too, each bound as its floor's map comes into play. Nothing
            // on any other run.
            if (_encounters.HasNewFloors)
            {
                Bell = gameObject.AddComponent<BellService>();
                Bell.Initialize(this, _hero);
                gameObject.AddComponent<BellView>().Initialize(Bell, _hero.transform);
                AshTide = gameObject.AddComponent<AshTideService>();
                AshTide.Initialize(this, _hero);
                gameObject.AddComponent<AshTideView>().Initialize(AshTide);
                telemetry.WatchFloorRules(Bell, AshTide);
                FloorEnemies = gameObject.AddComponent<NewFloorEnemyService>();
                FloorEnemies.Initialize(this, _hero);
                gameObject.AddComponent<NewFloorEnemyView>().Initialize(FloorEnemies);
            }
            Warden = gameObject.AddComponent<WardenSlamService>();
            Warden.Initialize(this, _hero, _attack);
            // docs/76 section 3.1: the gate boss's own blows on the hero and its slams landed, for boss_end.
            telemetry.WatchBossHarm(Warden, _hero);
            // docs/71 15.8: the fights and floor rules still running close their accounts as the run ends, before run_end.
            Run.Ending += CloseRunningAccounts;
            // docs/71 N2: Choirmaster Nine, the placed Choir's gate boss, conducts its bell: his count drawn over him and his
            // tolls logged (nine_toll). Only on a run with the new floors' rules.
            if (Bell != null)
            {
                gameObject.AddComponent<NineView>().Initialize(Warden);
                telemetry.WatchNine(Bell, Warden);
            }
            // docs/71 A2: the Starved Astronomer, the placed Observatory's gate boss: his lens drawn and his fight logged
            // (lens_pass, called_tide, astronomer_fight). Only on a run with the new floors' rules.
            if (AshTide != null)
            {
                gameObject.AddComponent<LensSweepView>().Initialize(Warden);
                telemetry.WatchAstronomer(Warden, AshTide);
            }
            // docs/69's unlock feats, counted only while a hero on the roster asks one (HeroUnlockFeat).
            WatchUnlockFeats();
            // docs/46's Riftblade: its bleeds, the hits its dash turned and its hold at the gate boss's feet.
            if (Momentum != null)
                telemetry.WatchRiftblade(Warden, _hero, DaggersReach);
            Mirrors = gameObject.AddComponent<MirrorGuardService>();
            Mirrors.Initialize(this, _hero);
            Gloam = gameObject.AddComponent<GloamService>();
            Gloam.Initialize(this, _hero);
            // The foundry's elites as they stand, for every strike of the hero's (EliteRule: the Daggers' share on them).
            _attack.Elites = _encounters.Elites;
            // The hero strikes nothing while the boss's reveal holds the fight, as no enemy strikes it.
            _attack.FightHold = _encounters.FightHold;
            // Nor does its ability fire: the button stands greyed and a use is refused (AbilityController.FightHold).
            _ability.FightHold = _encounters.FightHold;
            // Myrr's roots, as the stick reads them: a planted hero cannot Rush, and a dash in flight stops
            // (AbilityController.HeroPlanted).
            _ability.HeroPlanted = () => Warden != null && Warden.IsHeroPlanted;
            gameObject.AddComponent<WardenSlamView>().Initialize(Warden);
            // The gate boss's body tells its blows, its phase two and its fall (docs/43 section 1): after the mark's view,
            // so the mark's windup is raised before the body's tell reads it. Presentation only.
            gameObject.AddComponent<BossFeelView>().Initialize(Warden);
            // ...and speaks its lines (docs/44 section 1.8, docs/64 stage 1): a short plate over it as it walks out, with the
            // first mark of each phase and as it falls, never over the mark. Presentation only.
            gameObject.AddComponent<BossBarkView>().Initialize(this, Warden);
            gameObject.AddComponent<MirrorGlintView>().Initialize(Mirrors, _encounters, _hero);
            gameObject.AddComponent<RunFeedbackView>().Initialize(Run, Upgrades, _hero, _runFeedbackArt);
            // The game-feel pass on the hero (docs/43 section 1, 2026-11-22): presentation only - it reads the attacker, the
            // hero's health, the run's level and the weapons picked up, and writes nothing to any of them.
            _hero.gameObject.AddComponent<HeroFeelView>().Initialize(_attack, _hero, Run, Upgrades);
            telemetry.WatchFoundry(Altars, Pit, () => HeroStats.Difficulty);
            if (Achievements != null)
                Achievements.WatchFoundry(Altars, Pit, Warden);
            Trials?.WatchPit(Pit);
            // docs/85 (development/sound.txt): the sounds, over the events every view above listens to. Presentation only.
            if (DevelopmentStart.Sound())
                Sound = SoundStage.Create(this, _attack, _hero, _ability);
            if (movement != null && DevelopmentStart.Autopilot())
                gameObject.AddComponent<DevelopmentAutopilot>().Initialize(this, movement, _hero.transform);
            if (IsChoosingMap)
                gameObject.AddComponent<MapChoiceView>().Initialize(this, movement);
            // docs/75 section 15: over it, why a kept climb was not resumed. Nothing without a refused checkpoint.
            if (IsChoosingMap)
                OpenResumeOffer();
            // Last, with every view and service wired: a resumed climb's floor set back and its first wave let in
            // (FinishResume); a deeper start's level-ups open the level-up panel one after another, and the first wave waits
            // until the last is chosen (OnChoicesChanged).
            if (IsResumedClimb)
                FinishResume(movement);
            else if (catchUp)
            {
                gameObject.AddComponent<CatchUpAutoPickView>().Initialize(this);
                CatchUpToStartFloor();
            }
        }

        // A deeper start's level-ups are still queued before its first wave: the level-up panel offers Auto-pick
        // (CatchUpAutoPickView). Never during a run's own level-ups.
        public bool IsCatchingUp => _firstWaveAfterChoices && Choices.IsOpen && Choices.Current.Kind == ChoiceKind.Upgrade &&
            Upgrades.CurrentOffer != null;

        // Takes every queued catch-up level-up as the careful autopilot takes its cards (AutopilotCohort.Careful.Pick, the
        // build's scoring; the first card on a legacy offer), from the run's own seeded offers, so the same seed and hero
        // pick the same build. Each through Choices like a tap, so telemetry logs it as a pick. Returns the cards' names in
        // the order taken; the last pick closes the panel and the first wave comes in (OnChoicesChanged).
        public List<string> AutoPickCatchUp()
        {
            var taken = new List<string>();
            for (int guard = 0; IsCatchingUp && guard < 1000; guard++)
            {
                UpgradeOffer offer = Upgrades.CurrentOffer;
                bool low = _hero.Current < _hero.Maximum * .5f;
                int slot = Upgrades.IsCategoryMode ? AutopilotCohort.Careful.Pick(offer, low, Upgrades) : 0;
                string name = offer.Choices[slot].DisplayName;
                if (!Choices.TrySelect(Choices.Current, slot))
                    break;
                taken.Add(name);
            }
            return taken;
        }

        // The run begins on a deeper map (DescentStart): the hero raised to the level it typically has arriving there,
        // every level-up of it left to choose before the first wave.
        private void CatchUpToStartFloor()
        {
            DescentStart.CatchUp(Run, StartFloor, _encounters.PlacesNewFloors);
            if (Choices.IsOpen)
                _firstWaveAfterChoices = true;
            else if (!Run.HasEnded)
                _encounters.BeginFirstEncounter();
        }

        // The map the player tapped on the map choice (MapChoiceView), with the hero and the difficulty tier chosen beside
        // it: floor 1 with the scene's own hero and tier begins here and now, as every run began before the choice existed;
        // a deeper floor, another playable hero or another open tier reloads the scene with the choice (RunStartRequest),
        // and that load begins with that hero on that floor and tier (Awake) without the choice; so does a language other
        // than the one the scene loaded in (the map choice's toggle), so the run's words are all that language's. Once only,
        // and only while the choice is open. tier null keeps the scene's.
        public void StartOnMap(int floorNumber, HeroDefinition hero = null, DifficultyTier? tier = null)
        {
            bool deeper = floorNumber > DescentStart.FirstFloor && DescentStart.IsStart(floorNumber, PlacesNewFloors);
            DifficultyTier chosen = tier ?? Tier;
            // A tier not yet opened, or a deeper map not yet reached on the chosen tier (MapUnlock), starts nothing; the
            // choice stays open.
            if (!IsChoosingMap || _restarting || !IsTierOpen(chosen) || (deeper && !IsMapOpen(floorNumber, chosen)))
                return;
            IsChoosingMap = false;
            bool otherHero = hero != null && hero != Hero && IsHeroPlayable(hero);
            bool otherTier = chosen != Tier;
            if (deeper || otherHero || otherTier || LanguageChangedSinceLoad)
            {
                RunStartRequest.Set(deeper ? floorNumber : DescentStart.FirstFloor, otherHero ? hero.Id : null, chosen);
                RestartRun();
                return;
            }
            BeginRun();
            if (!Run.HasEnded)
                _encounters.BeginFirstEncounter();
        }

        // The run begins: it may be paused from now on, the phone's screen stays on until it ends (KeepScreenOn), its
        // telemetry's run_start, and the result screen's video asked for ahead of need (docs/58 7.4).
        private void BeginRun()
        {
            Pause.SetAwaitingStart(false);
            if (!Run.HasEnded)
                KeepScreenOn();
            // docs/75 sections 11 and 12: a resumed climb writes no second run_start. Its recorder goes on under the run's id
            // (the checkpoint's: RunId reads it until the recorder holds one) with run_resume at the checkpoint's floor; a
            // restore that failed logs nothing, since the scene loads again for a fresh run (FinishResume). Section 13: the
            // gate's counters set back first, so run_end counts the whole climb; counters no run can hold fail the resume as
            // any other section does.
            if (IsResumedClimb)
                RestoreClimbStep(() => _telemetry.Resume(RunId, _resumeCheckpoint.Floor, _resume.telemetry));
            else
            {
                _telemetry.Begin();
                FirstRun?.BeginRun();
            }
            // A resume that failed just above is no run: the scene loads again.
            if (Achievements != null && !_resumeFailed)
                Achievements.Begin(RunId, IsResumedClimb ? _resumeCheckpoint.Floor : 0);
            MonetisationRuntime.BeginRun();
        }

        // The phone's own screen timeout (15-30 s) dimmed and locked the screen mid-run while the player read a card or
        // stood still auto-firing. A live run - from BeginRun to its end - keeps the screen on; the map choice, the result
        // screen and the scene going away hand it back to the phone's setting. One run holds it at a time: the scene a
        // restart loads may begin its run before the old scene's OnDestroy, which then lets go of nothing.
        private static CombatSetup _screenKeptOnBy;

        // Whether a live run keeps the phone's screen on (SleepTimeout.NeverSleep), for tests.
        internal static bool KeepsScreenOn => _screenKeptOnBy != null;

        private void KeepScreenOn()
        {
            _screenKeptOnBy = this;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        private void LetScreenSleep()
        {
            if (_screenKeptOnBy != null && _screenKeptOnBy != this)
                return;
            _screenKeptOnBy = null;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        // The run's local event log. Attached before this root subscribes to a checkpoint choice, a kill or a floor clear,
        // so telemetry records each before the reaction to it (the run ending, gold paid). It only reads the run.
        private RunTelemetryBridge AttachTelemetry(RelicOption equippedRelic)
        {
            var context = new RunTelemetryContext
            {
                Session = TelemetryRuntime.SessionFor(TelemetryLocation.Resolve()),
                Run = Run,
                Pause = Pause,
                Choices = Choices,
                Upgrades = Upgrades,
                Forge = Forge,
                Checkpoint = Checkpoint,
                Relics = Relics,
                Loot = Loot,
                Bank = Bank,
                Anvil = Anvil,
                HeroId = Hero.Id,
                WeaponId = HeroWeapon.Id,
                RelicId = equippedRelic != null ? equippedRelic.Id : null,
                AbilityId = Hero.Ability.Id,
                // The skills the run carries in slots 2 and 3 (StartSkills ran first): run_start names them (docs/57 5.3).
                SkillTwoId = _ability.SkillAt(2) != null ? Hero.SkillAt(2).Id : null,
                SkillThreeId = _ability.SkillAt(3) != null ? Hero.SkillAt(3).Id : null,
                ForgeGold = Profile.Gold,
                DeepestFloorCleared = Profile.DeepestFloorCleared,
                Seed = Run.Seed,
                StartFloor = StartFloor,
                // docs/65 B4a: the open map's layout a run plays (development/open-map.txt), null on the court.
                OpenMap = _encounters.OpenMapKeyFor(StartFloor),
                // docs/66 M1: the new floor a run's floor 1 plays (development/new-floor.txt), null otherwise.
                NewFloor = _encounters.NewFloorKeyFor(StartFloor),
                // docs/71 M3: with the new floors placed (development/floors-4-5.txt), run_start says so and run_end names the
                // floor the run ended on; null on every other run, whose lines keep their keys.
                FloorId = _encounters.PlacesNewFloors ? () => _encounters.Floor != null ? _encounters.Floor.Id : null
                    : (Func<string>)null,
                Gear = Gear,
                Tier = Tier,
                // docs/89: the trial of the day this run is, null for a run of the player's own.
                TrialId = Trial?.Kind.Id,
                KillerId = () => KillerTelemetryId,
                HeroHealth = () => _hero.Current,
                HeroMaximumHealth = () => _hero.Maximum,
                Pulses = () => RunTelemetry.PulsesFired(Upgrades.Loadout, Weapon),
                // docs/46's Riftblade (development/nix.txt): run_end's Riftblade keys, for its passive's hero alone.
                MomentumCrits = Momentum != null ? () => Momentum.Spent : (Func<int>)null,
                // docs/69's new heroes: run_end's keys for the kit's hero alone (HeroKitKeys), then docs/70's shared weapons'
                // with development/shared-weapons.txt (SharedWeaponKeys); null on every other run.
                HeroKitKeys = Kit != null || Shared != null ? RunEndKitKeys : (Action<TelemetryFields>)null
            };
            return RunTelemetryBridge.Attach(gameObject, context, _encounters, _ability);
        }

        // A reload rebuilds every runtime object from definitions and the saved profile, so nothing else carries over.
        public void RestartRun()
        {
            if (_restarting)
                return;

            _restarting = true;
            ResultSaved = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(gameObject.scene.buildIndex);
        }

        private static bool AllPresent(UnityEngine.Object[] references)
        {
            if (references == null || references.Length == 0)
                return false;
            for (int i = 0; i < references.Length; i++)
            {
                if (references[i] == null)
                    return false;
            }
            return true;
        }

        private void ReportLoadProblems()
        {
            if (_profileStore.LastLoadWasUnsaved)
                Debug.LogWarning($"Profile: the profile this session could not save came over the reload; {_profileStore.Directory} " +
                    "still holds the one it could not replace.", this);
            if (_profileStore.LastLoadStatus != ProfileLoadStatus.Recovered && _profileStore.LastLoadStatus != ProfileLoadStatus.Reset &&
                _profileStore.LastLoadStatus != ProfileLoadStatus.NewerVersion)
                return;

            Debug.LogWarning($"Profile {_profileStore.LastLoadStatus} from {_profileStore.Directory}: " +
                string.Join("; ", _profileStore.LastLoadProblems), this);
        }

        // The player hears of the save's state (ProfileNoticeView): a newer build's profile on disk once a launch (this
        // session saves nothing); a profile that came over the reload unsaved is written again at once - room may have been
        // made since - and a write that fails again says so.
        private void TellProfileState()
        {
            if (_profileStore.IsReadOnly)
                ProfileNoticeView.TellNewerVersion(this, _profileStore.Directory);
            else if (_profileStore.LastLoadWasUnsaved)
                TrySaveProfile();
        }

        // Whether this run carries the hero's skill slot (docs/57 phase 4): skill 1 always; skills 2 and 3 once the Forge has
        // forged them for this hero (PlayerProfile.HasForgedSkill, after the first clears of floors 2 and 3), or where a
        // development file asks (DevelopmentStart.SkillSlots: "2" or "3", the Editor's measurement with the skills on and a
        // device session's; never in a release build).
        public bool CarriesSkill(int slot)
        {
            if (slot == 1)
                return true;
            if (Hero == null || !HeroSkillUnlock.IsForgeable(slot) || Hero.SkillAt(slot) == null)
                return false;
            return DevelopmentStart.SkillSlots() >= slot || Profile.HasForgedSkill(Hero.Id, slot);
        }

        // The hero the next run plays, as the forge's hero chooser has chosen it (the Forge's skills tab shows its skills).
        public HeroDefinition NextRunHero => ChooseHero();

        // A locked hero's unlock hint as the forge's chooser, the map choice and the arena show it: "Clear The Foundry" for
        // Ilya under the weapon roster, every foundry run since the switch (docs/63 sections 6 and 15: the clear alone unlocks
        // her there, UnlockHeroesForTheFoundry); the hero's own hint, "Clear The Foundry with the Staff", where the roster is
        // off (development/weapon-roster.txt "off", the legacy hall).
        public string UnlockHint(HeroDefinition hero) => HeroText.UnlockHint(hero, DevelopmentStart.WeaponRoster());

        // docs/57's skills 2 and 3, where the run carries them (CarriesSkill: forged at the Forge, or a development file).
        // Their cooldowns take the gear's line as the first's did (GearStats.Apply), and what they reach is handed over: the
        // guard's armour onto the hero's sheet, the first weapon the Rush's damage scales by, the stick and the dash, the
        // gate boss, the burns the glyph and the ward's strikers catch - as the simulation's run wires them.
        private void StartSkills(HeroMovementInput movement)
        {
            AbilityRuntime second = CarriesSkill(2) ? Hero.SkillAt(2).CreateRuntime() : null;
            AbilityRuntime third = CarriesSkill(3) ? Hero.SkillAt(3).CreateRuntime() : null;
            if (second == null && third == null)
                return;
            float cooldown = GearStats.Factor(Gear, GearStat.AbilityCooldown);
            if (cooldown != 1f)
            {
                second?.ShortenCooldown(cooldown);
                third?.ShortenCooldown(cooldown);
            }
            _ability.InitializeSkills(second, third);
            _ability.GuardArmor = armour => HeroStats.SetGuardArmor(armour);
            _ability.FirstWeapon = () => Weapon;
            _ability.IsGateBoss = enemy => enemy != null && ReferenceEquals(_encounters.GateBoss, enemy);
            // docs/69's throws (the Bastion's Halo Cast, the Beaconkeeper's Piercing Volley) aim at the heaviest elite or gate
            // boss; Groundbreak's bank is the Bastion's kit's (StartHeroKit hands it over).
            _ability.IsHeavy = enemy => _encounters.IsHeavy(enemy);
            if (movement != null)
            {
                _ability.Heading = () => movement.Steer;
                movement.Dash = _ability.Dash;
            }
            _burnNeighbourhood ??= new TargetingNeighbourhood(_hero.GetComponent<Targeting>());
            _ability.Ignite = (enemy, stacks) =>
                BurnStatus.On(enemy)?.Ignite(stacks, false, _hero, _burnNeighbourhood, _encounters.FightHold, _burnFactor);
            _hero.State.WardAbsorbed += (context, absorbed) =>
            {
                if (context.Source is Health striker && striker.IsAlive)
                    _ability.Ignite(striker, SkillRule.WardStacks);
            };
            // Said only when the development file forces the skills; a forged skill is the game working as it should.
            if (DevelopmentStart.SkillSlots() > 1)
                Debug.Log($"[Skills] the run carries skill 1{(second != null ? ", 2" : string.Empty)}{(third != null ? ", 3" : string.Empty)}" +
                    " (development/skills.txt)");
        }

        private void ApplyHeroStats()
        {
            using (PerformanceMarkers.PickHeroStats.Auto())
            {
                HeroMovementInput movement = _hero.GetComponent<HeroMovementInput>();
                HeroStatsBinding.Apply(HeroStats, _hero.State, movement != null ? movement.Motion : null,
                    movement != null ? movement.Stamina : null);
            }
        }

        private void SaveProfile() => TrySaveProfile();

        // The run ended: the profile is written once more, after the bank's deposit, and only a write that landed marks
        // the result saved.
        private void SaveResult() => ResultSaved = TrySaveProfile();

        // The end is on disk: nothing of the climb is left to go on with. While it is not - the save failed - the checkpoint
        // stays: a kill now loses the end, and the climb goes on from its last gate.
        private void DropEndedClimb()
        {
            if (ResultSaved)
                _climb.Clear();
        }

        // A failed write keeps the in-memory profile and the next change tries again; UnsavedProfile carries it over a scene
        // reload until a write lands (the store holds it), and the player is told (once a scene). While a newer build's
        // profile stands the store writes nothing (read only): false too, since the result is not on disk.
        private bool TrySaveProfile()
        {
            try
            {
                _profileStore.Save(Profile);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"Saving the profile to {_profileStore.Directory} failed: {exception}", this);
                ProfileNoticeView.TellSaveFailed(this);
                return false;
            }
            return !_profileStore.IsReadOnly;
        }

        // A kill in the Descent drops its reward where the enemy fell; the finale pays it at once, as it was measured and
        // as the owner chose to keep it (docs/27, S6d).
        private void OnEnemyDefeated(Health enemy)
        {
            // The run's loot (docs/54): a gate boss's or an elite leader's drop, straight into the satchel - never on the
            // ground, so nothing the fight or the autopilot walks to changes.
            if (_encounters.IsGateBossOfWave(enemy))
                Loot.BossFelled(_encounters.FloorNumber);
            else if (_encounters.IsEliteLeaderOfWave(enemy))
                Loot.EliteFelled(_encounters.FloorNumber);
            // The enemy's own reward as the encounter spawned it: a horde enemy pays a share of its experience and no gold.
            int experience = _encounters.ExperienceRewardOf(enemy);
            int gold = _encounters.GoldRewardOf(enemy);
            if (_encounters.IsInSwarmRoom)
            {
                _rewards.TryAwardKill(enemy, experience, gold);
                return;
            }
            if (!_encounters.TryFloorPositionOf(enemy, out float x, out float y))
            {
                // Every enemy the Descent kills stands in its pack; one that does not is a bug, and paying it at once
                // keeps the run whole while the error says so.
                Debug.LogError($"{enemy.name} fell outside its pack; its reward was paid instead of dropped.", this);
                _rewards.TryAwardKill(enemy, experience, gold);
                return;
            }
            _rewards.TryDropKill(enemy, experience, gold, x, y, Drops);
        }

        // docs/62 P0a: a Tithe Anvil captured is a level-up's offer of cards, as an altar's is, without the altar's danger
        // (docs/65 B4b's anvils on the open map too, and a hall challenge paying a card: anvil -1).
        private void OnAnvilCaptured(int anvil) => Run.GrantBonusUpgrade();

        // docs/65 B4b: the open map's stair was held and the court is the floor again, the hero at its origin: the walk is
        // put there on the court's ground and the camera on the hero at once, before the forge opens. docs/65 B6: leaving by
        // the key before the Bell, the stair's top-up (BossSwap.TopUpExperience) is the run's, after the open map's drops were
        // swept to the hero (EncounterController.SwapToBoss) - the simulation's order.
        private void OnOpenMapSwapped(BossSwap swap)
        {
            Run.AddExperience(swap.TopUpExperience);
            // docs/70's mines lie on the map they were laid on.
            _attack.ClearMines();
            HeroMovementInput movement = _hero.GetComponent<HeroMovementInput>();
            if (movement != null)
                movement.PlaceAt(swap.ArriveX, swap.ArriveY);
            SnapCamera();
        }

        // docs/66 M1: the new floor's map was left for the court (the descent from its floor 1), the hero at the court's
        // entry: the walk is put there on the court's ground and the camera on the hero at once. docs/71 M3: the same as a
        // placed floor's map comes into play by a descent, the hero at its entry.
        private void OnFloorMapChanged(float x, float y)
        {
            _attack.ClearMines();
            HeroMovementInput movement = _hero.GetComponent<HeroMovementInput>();
            if (movement != null)
                movement.PlaceAt(x, y);
            SnapCamera();
        }

        private static void SnapCamera()
        {
            Camera camera = Camera.main;
            ArenaCameraFollow follow = camera != null ? camera.GetComponent<ArenaCameraFollow>() : null;
            if (follow != null)
                follow.SnapToTarget();
        }

        // The encounter let go of the body and of its death: the kill paid, if it was one, cannot be reported again.
        private void OnEnemyRemoved(Health enemy) => _rewards.Forget(enemy);

        // Damaged fires before Died, so the killer is known when the defeat ends the run.
        private void OnHeroDamaged(DamageContext context)
        {
            if (Pit != null && Pit.IsBurningHero)
            {
                LastHurtByPit = true;
                return;
            }
            // docs/66 M1: the bell's toll or the ash's drain (never on any other run); docs/71 A2: the Astronomer's called ash
            // and his beam, whose blows have no attacker either (never off his fight); docs/71 15.8: Nine's toll as his own.
            string hazard = Bell != null && Bell.IsTollingHero ? Bell.TollIsNine ? BellService.NineKillerId : BellService.KillerId
                : AshTide != null && AshTide.IsDrainingHero
                    ? AshTide.IsCalledDrain ? AshTideService.CalledKillerId : AshTideService.KillerId
                : Warden != null && Warden.IsBeamingHero ? WardenSlamService.BeamKillerId : null;
            if (hazard != null)
            {
                LastHurtByHazard = hazard;
                LastHurtByPit = false;
                return;
            }
            EnemyDefinition attacker = _encounters.DefinitionOf(context.Source);
            if (attacker != null)
            {
                LastAttacker = attacker;
                LastHurtByPit = false;
                LastHurtByHazard = null;
            }
        }

        private void OnHeroDied() => Run.End(RunOutcome.Defeat);

        // docs/71 15.8 (the review's fix 1): the run is ending (RunState.Ending, raised before Ended and so before the
        // telemetry's run_end). The Astronomer's fight closes (its open pass, the called tide, the fight's account), then the
        // bell's running wave (bell_toll, or nine_toll for his), then the ash's open tide (ash_tide) - each, until now, closed
        // the frame after the run had ended, when the telemetry had already stopped listening. Nothing of play changes: each
        // closes only what it would have closed a frame later, and on a run without the new floors only the gate boss's
        // service is here, closing nothing (its branch keys on the Astronomer's fight).
        private void CloseRunningAccounts()
        {
            if (Warden != null)
                Warden.CloseOnRunEnding();
            if (Bell != null)
                Bell.CloseOnRunEnding();
            if (AshTide != null)
                AshTide.CloseOnRunEnding();
        }

        // The hero the run plays (docs/45): the one chosen on the map choice for this load, then development/hero.txt, then
        // the profile's choice, each only when it may be played; otherwise the default. A choice the roster no longer has
        // falls back to the default - the Riftblade's, without development/nix.txt.
        private HeroDefinition ChooseHero(string requested = null) => ChooseHero(requested, false);

        // lent: a trial's hero (docs/89), the player's own or not.
        private HeroDefinition ChooseHero(string requested, bool lent)
        {
            string wanted = requested;
            if (string.IsNullOrEmpty(wanted))
                wanted = DevelopmentStart.HeroId();
            if (string.IsNullOrEmpty(wanted))
                wanted = Profile.SelectedHeroId;
            HeroDefinition[] roster = Roster();
            if (!string.IsNullOrEmpty(wanted))
            {
                // A hero's own weapon is one the scene holds: _weapons' (the Sword, the Staff, the Daggers) or, for docs/69's
                // new heroes, the roster's shared weapons they own (the Cinder Saw, the Magma Mortar, the Forge Bow).
                WeaponDefinition[] weapons = AllWeapons();
                for (int i = 0; i < roster.Length; i++)
                {
                    HeroDefinition hero = roster[i];
                    if (hero != null && hero.Id == wanted && (lent || IsHeroPlayable(hero)) && hero.Ability != null &&
                        hero.StartingWeapon != null && Array.IndexOf(weapons, hero.StartingWeapon) >= 0)
                        return hero;
                }
            }
            return _heroDefinition;
        }

        // The catalogue's weapon development/start-weapon.txt names - the roster's shared weapons included, so a scene test
        // can start a run with one; null without the file, outside the Editor and a development build, or for an id the
        // catalogue lacks.
        private WeaponDefinition DevelopmentStartWeapon()
        {
            string id = DevelopmentStart.StartWeaponId();
            if (id == null)
                return null;
            WeaponDefinition[] all = AllWeapons();
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].Id == id)
                    return all[i];
            return null;
        }

        // Every hero weapon the scene holds: _weapons, then the roster's shared weapons not already among them - and docs/70's
        // three after them where they join the pool (SharedWeaponsJoined).
        private WeaponDefinition[] AllWeapons()
        {
            WeaponDefinition[] shipped = ShippedWeapons();
            return SharedWeaponsJoined ? SharedWeaponPool.Pool(shipped, _sharedWeapons, true) : shipped;
        }

        private WeaponDefinition[] ShippedWeapons()
        {
            if (_rosterWeapons == null || _rosterWeapons.Length == 0)
                return _weapons;
            var all = new List<WeaponDefinition>(_weapons);
            for (int i = 0; i < _rosterWeapons.Length; i++)
                if (!all.Contains(_rosterWeapons[i]))
                    all.Add(_rosterWeapons[i]);
            return all.ToArray();
        }

        // Whether docs/70's three join this scene's pool: SharedWeaponPool.Joins - the simulation's FoundryLevers.SharedWeapons
        // body - over development/shared-weapons.txt (Always while it is on, Never without it: DevelopmentStart.SharedWeaponsWhen)
        // and the roster's heroes. Read once a scene load, as the roster is; false where the scene holds none of them.
        internal bool SharedWeaponsJoined
        {
            get
            {
                if (_sharedWeaponsJoined.HasValue)
                    return _sharedWeaponsJoined.Value;
                bool joins = false;
                if (_sharedWeapons != null && _sharedWeapons.Length > 0)
                {
                    HeroDefinition[] roster = Roster();
                    var ids = new string[roster.Length];
                    for (int i = 0; i < ids.Length; i++)
                        ids[i] = roster[i] != null ? roster[i].Id : null;
                    joins = SharedWeaponPool.Joins(DevelopmentStart.SharedWeaponsWhen(), ids);
                }
                _sharedWeaponsJoined = joins;
                return joins;
            }
        }

        private bool? _sharedWeaponsJoined;

        // The weapons this run's cards draw from (docs/63): every hero weapon (AllWeapons) filtered by WeaponRoster - this
        // run's own weapon, then every weapon no hero of the roster starts with - the body the simulation's RosterCatalogue
        // calls, over the same order; _weapons, the open catalogue, where development/weapon-roster.txt says "off".
        internal WeaponDefinition[] RunCatalogue()
        {
            if (!DevelopmentStart.WeaponRoster())
                return _weapons;
            WeaponDefinition[] all = AllWeapons();
            var ids = new string[all.Length];
            for (int i = 0; i < all.Length; i++)
                ids[i] = all[i].Id;
            List<int> kept = WeaponRoster.Catalogue(HeroWeapon.Id, ids, RosterSignatures());
            var catalogue = new WeaponDefinition[kept.Count];
            for (int i = 0; i < catalogue.Length; i++)
                catalogue[i] = all[kept[i]];
            return catalogue;
        }

        // The roster heroes' own weapons: the starting weapon of every hero the scene can play (Heroes), each once
        // (WeaponRoster.Signatures, the simulation's body too). With development/nix.txt the Riftblade is the third hero, so
        // its Daggers are a signature and leave the Vanguard's and Ilya's cards (docs/63 section 3.3); without it they are
        // shared.
        internal string[] RosterSignatures()
        {
            IReadOnlyList<HeroDefinition> heroes = Heroes;
            var starting = new string[heroes.Count];
            for (int i = 0; i < starting.Length; i++)
            {
                WeaponDefinition own = heroes[i] != null ? heroes[i].StartingWeapon : null;
                starting[i] = own != null ? own.Id : null;
            }
            return WeaponRoster.Signatures(starting);
        }

        // The weapon a hero would carry from this start (the map choice's hero cards, the forge's hero weapon, the Anvil's
        // weapon slot): this run's own for the scene's hero, its own starting weapon for another - every hero carries its
        // own (docs/63), whatever the profile recorded from the retired rack.
        public WeaponDefinition WeaponFor(HeroDefinition hero)
        {
            if (hero == null)
                return null;
            return hero == Hero ? HeroWeapon : hero.StartingWeapon;
        }

        // The weapon the next run's hero (NextRunHero, as the forge's hero chooser has chosen it) will carry: what the
        // forge shows and the Anvil's weapon slot works on between runs.
        public WeaponDefinition NextWeapon => WeaponFor(NextRunHero);

        // The Descent's items (EconomyConfig, docs/54 section 3.2) as the run's loot reads them.
        private ItemTemplate[] ItemTemplates()
        {
            var items = new List<ItemTemplate>(_economy.ItemCount);
            for (int i = 0; i < _economy.ItemCount; i++)
            {
                ItemDefinition item = _economy.ItemAt(i);
                if (item != null)
                    items.Add(item.CreateTemplate());
            }
            return items.ToArray();
        }

        // A piece's name for the Anvil's screens (docs/54 phase 4): a weapon's from the forge's rack, an item's from the
        // economy's list; the id itself for anything this build no longer has.
        public string ItemDisplayName(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return string.Empty;
            // Every hero's own weapon: the scene's three and the roster's (the Saw, the Mortar, the Bow).
            WeaponDefinition[] weapons = _weapons != null ? ShippedWeapons() : Array.Empty<WeaponDefinition>();
            for (int i = 0; i < weapons.Length; i++)
                if (weapons[i] != null && weapons[i].Id == itemId)
                    return weapons[i].DisplayName;
            for (int i = 0; _economy != null && i < _economy.ItemCount; i++)
            {
                ItemDefinition item = _economy.ItemAt(i);
                if (item != null && item.Id == itemId)
                    return item.DisplayName;
            }
            return itemId;
        }

        // A dropped item's own painted icon (ItemDefinition.Icon) for the Anvil's screens; null for a weapon, for an id
        // this build no longer has and for an item without one (AnvilView then shows its slot's card icon).
        public Sprite ItemIcon(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
                return null;
            for (int i = 0; _economy != null && i < _economy.ItemCount; i++)
            {
                ItemDefinition item = _economy.ItemAt(i);
                if (item != null && item.Id == itemId)
                    return item.Icon;
            }
            return null;
        }

        // The game's text, for views built in code.
        internal PrototypeTextDefinition Text => _text;

        // Open from the start, unlocked by play, or any hero on a development build so the owner can try one early.
        public bool IsHeroPlayable(HeroDefinition hero) => HeroUnlock.IsPlayable(hero != null && hero.UnlockedFromStart,
            hero != null && Profile.HasUnlockedHero(hero.Id), DevelopmentStart.AllHeroesOpen());

        // Whether the map choice may start a run on this floor on this run's tier: the Foundry always, a deeper map once a
        // run on the tier has cleared the floor above it (MapUnlock, docs/53; each tier its own record, docs/54 section 21).
        // Unlike a hero, a development build gets no exception here: the development files (start-floor.txt) start deeper
        // without the panel.
        public bool IsMapOpen(int floorNumber) => IsMapOpen(floorNumber, Tier);

        public bool IsMapOpen(int floorNumber, DifficultyTier tier) => Profile.Tiers.IsMapOpen(floorNumber, tier, PlacesNewFloors);

        // docs/71 M3 (development/floors-4-5.txt): whether this run climbs the six stages, so the map choice offers the Choir
        // of Gears (floor 4) and the Ashen Observatory (floor 5) as starts once reached (EncounterController.PlacesNewFloors).
        public bool PlacesNewFloors => _encounters != null && _encounters.PlacesNewFloors;

        // Whether a run may be played on this tier: Forged always, another once the Descent is completed on the tier below
        // it. No development exception, as for the maps.
        public bool IsTierOpen(DifficultyTier tier) => Profile.Tiers.IsOpen(tier);

        // The gear power a hero would wear into a run from this start (GearLoadout.Power, hundredths of a percent): the
        // weapon it would carry (WeaponFor) with its own basma and lines, and the equipped armour, amulet and ring.
        public int GearPowerFor(HeroDefinition hero)
        {
            WeaponDefinition weapon = WeaponFor(hero);
            return weapon != null ? new GearLoadout(Profile.Gear.EquippedPieces(weapon.Id)).Power : 0;
        }

        // The Foundry cleared: every hero unlocked by carrying a weapon through it unlocks when this run carried it - or,
        // when this run's cards could never have handed it over (HeroUnlock.UnlocksOnFoundryClear: under the weapon roster
        // another hero's own weapon is never offered, docs/63), on the clear itself.
        internal void UnlockHeroesForTheFoundry() => UnlockHeroesForFloor(1);

        // A floor cleared: every hero of the roster unlocked by carrying a weapon through that floor (HeroDefinition.
        // UnlockFloor: Ilya The Foundry's, the Riftblade the Quicksilver Vaults', docs/46) unlocks as above.
        internal void UnlockHeroesForFloor(int floorNumber)
        {
            HeroDefinition[] roster = Roster();
            for (int i = 0; i < roster.Length; i++)
            {
                HeroDefinition hero = roster[i];
                if (hero == null || hero.UnlockedFromStart || hero.UnlockFloor != floorNumber || Profile.HasUnlockedHero(hero.Id))
                    continue;
                // docs/69's new heroes: the floor's clear with the run's feat done, no weapon asked (HeroUnlock.FeatDone).
                if (hero.UnlockFeat != HeroUnlockFeat.None)
                {
                    if (Feats.Done(hero.UnlockFeat))
                        Profile.UnlockHero(hero.Id);
                    continue;
                }
                if (hero.UnlockWeapon == null)
                    continue;
                string weaponId = hero.UnlockWeapon.Id;
                bool carried = HeroWeapon == hero.UnlockWeapon ||
                    (Upgrades.Loadout != null && Upgrades.Loadout.IndexOf(weaponId) >= 0);
                if (HeroUnlock.UnlocksOnFoundryClear(carried, CardsCanOffer(weaponId)))
                    Profile.UnlockHero(hero.Id);
            }
        }

        // Whether this run's cards could hand the hero this weapon: in category mode, whether the run's catalogue holds it;
        // in the legacy engine (the hall arena), which hands over no weapon, true, so a weapon there must be carried.
        private bool CardsCanOffer(string weaponId)
        {
            IReadOnlyList<WeaponCard> cards = Upgrades.WeaponCards;
            if (cards == null)
                return true;
            for (int i = 0; i < cards.Count; i++)
                if (cards[i].Id == weaponId)
                    return true;
            return false;
        }

        // Ember Memory: one direct Burn stack on the enemy each hit lands on; its fall then passes the burn on.
        private void IgniteStruck(Health target, WeaponRuntime weapon) =>
            BurnStatus.On(target)?.Ignite(1, false, _hero, _burnNeighbourhood, _encounters.FightHold, _burnFactor);

        // docs/46's Riftblade (behind development/nix.txt): Quicksilver Stride rides its Daggers - the starting weapon, slot
        // 0, or a pair a card hands over - which take the primed crit in their strike (WeaponRuntime.Momentum); the walk
        // feeds it at the walk step (HeroMovementInput.Momentum, the dash's travel included); every crit of the Daggers opens
        // a wound on what it struck (OpenWound, on StruckWith); and Phase Dash's body walks the hero and guards its health
        // (HeroMovementInput.Dash); the Daggers it carries reach 2.2 (RiftbladeReachRule). Nothing at all for a hero without
        // the passive, as Ember Memory is Ilya's alone.
        private void StartQuicksilverStride(HeroMovementInput movement)
        {
            if (Hero.Passive != HeroPassive.QuicksilverStride)
                return;
            Momentum = new MomentumState();
            // Its Daggers reach further in its hands (RiftbladeReachRule, docs/70 section 15).
            if (HeroWeapon.Id == EliteRule.DaggersId)
            {
                Weapon.Momentum = Momentum;
                RiftbladeReachRule.Extend(Weapon);
            }
            Upgrades.WeaponAcquired += (card, runtime) =>
            {
                if (card.Id == EliteRule.DaggersId)
                {
                    runtime.Momentum = Momentum;
                    RiftbladeReachRule.Extend(runtime);
                }
            };
            _attack.StruckWith += OpenWound;
            Run.Ended += BleedStatus.StanchAll;
            // The bleed's mark over each bleeding enemy (docs/46 P5), where the scene's skill set holds it painted.
            SkillEffectArtSet skillArt = FindFirstObjectByType<CombatEffectsView>()?.SkillArt;
            if (skillArt != null && skillArt.HasBleed)
            {
                BleedMarks = gameObject.AddComponent<BleedMarksView>();
                BleedMarks.Initialize(SharedSpriteMaterial.For(FindFirstObjectByType<ArenaView>()), skillArt);
            }
            if (movement != null)
            {
                movement.Momentum = Momentum;
                if (_ability.Dash != null)
                {
                    _ability.Heading = () => movement.Steer;
                    movement.Dash = _ability.Dash;
                }
            }
            // docs/46's skills 2 and 3 (built 2026-12-09; StartSkills made them where the run carries them - forged, or
            // development/skills.txt): Quicksilver Flurry's seconds on the stride, which primes every strike of the Daggers
            // inside them (MomentumState.PrimeForFlurry); Mirror Riposte's on the walk step's guard (HeroMovementInput.Riposte)
            // and on every hit it turns, whose striker takes a wound of its share (RiposteStruck). The simulation wires the
            // same at its run's start (DescentSimulation.HeroSkills.cs, BuildSkills).
            Momentum.Flurry = _ability.SkillOf(AbilityKind.QuicksilverFlurry);
            Riposte = _ability.SkillOf(AbilityKind.MirrorRiposte);
            if (Riposte != null)
            {
                if (movement != null)
                    movement.Riposte = Riposte;
                _hero.State.Turned += RiposteStruck;
            }
        }

        // Mirror Riposte turned a hit away (HealthState.Turned, its window holding and the dash's guard not): its striker - an
        // enemy, never the pit - takes a wound of the skill's share of the hit as it came (BleedRule.WoundOf), the hero's bleed.
        private void RiposteStruck(DamageContext hit)
        {
            if (!RiftbladeSkillRule.TurnedByRiposte(Riposte, _ability.Dash != null && _ability.Dash.Guarded))
                return;
            RiposteTurned++;
            if (hit.Source is Health striker)
                BleedStatus.On(striker)?.Wound(BleedRule.WoundOf(hit.Amount, Riposte.Amount), _hero, _encounters.FightHold);
        }

        // docs/69's new heroes (behind development/bastion.txt, voltwright.txt and beaconkeeper.txt; docs/69 "Built in the
        // scene"): the kit of the hero's passive on the hero's attacker (AttackController.Kit) - the passive rides on the
        // hero's own weapon, the starting one or a runtime of it a card hands over (HeroKit.Signature) - and what each kit
        // reaches: the Bastion's armour kept off (Health.ArmourKept) and Molten Guard's armour on the sheet (a Guard in skill
        // 1's slot); the Voltwright's Overclock (skill 1's runtime); the Beaconkeeper's aim at the elites and the gate boss
        // (EncounterController.IsHeavy), its mark on every weapon it carries (WeaponRuntime.Mark) and Signal Flare's (skill
        // 1's reach and mark). Its look is HeroKitView. Nothing at all for a hero without one of the three passives,
        // as Quicksilver Stride is the Riftblade's alone.
        private void StartHeroKit()
        {
            var targeting = _hero.GetComponent<Targeting>();
            switch (Hero.Passive)
            {
                case HeroPassive.Retort:
                {
                    var bastion = new BastionKit(_hero, targeting);
                    _hero.ArmourKept = bastion.Kept;
                    // docs/69's Groundbreak (skill 2, where the run carries it) cashes the halo's bank.
                    _ability.RetortCash = bastion.Retort.Cash;
                    Kit = bastion;
                    break;
                }
                case HeroPassive.Conductive:
                {
                    var voltwright = new VoltwrightKit(_hero, targeting) { Overclock = Ability.Kind == AbilityKind.Overclock ? Ability : null };
                    // docs/69's Barrage (skill 2, where the run carries it) fires the hero's own Mortar as the run has it (the
                    // kit's signature: the starting weapon or a runtime of it a card handed over), else the first weapon.
                    _ability.Mortar = () => voltwright.Signature;
                    Kit = voltwright;
                    break;
                }
                case HeroPassive.Beacon:
                {
                    var beacon = new BeaconkeeperKit(_hero, targeting) { IsHeavy = enemy => _encounters.IsHeavy(enemy) };
                    _ability.Mark = beacon.Mark;
                    Weapon.Mark = beacon;
                    Upgrades.WeaponAcquired += (card, runtime) => runtime.Mark = beacon;
                    Kit = beacon;
                    break;
                }
                default:
                    return;
            }
            HeroKit kit = Kit;
            kit.IsGateBoss = enemy => enemy != null && ReferenceEquals(_encounters.GateBoss, enemy);
            string own = Hero.StartingWeapon.Id;
            if (HeroWeapon.Id == own)
                kit.TakeUp(Weapon);
            Upgrades.WeaponAcquired += (card, runtime) =>
            {
                if (card.Id == own && kit.Signature == null)
                    kit.TakeUp(runtime);
            };
            _attack.Kit = kit;
            // Skill 1's reach: Molten Guard's armour onto the sheet, Signal Flare's damage scaled by the first weapon and its
            // share on a gate boss - as StartSkills hands skills 2 and 3 theirs, which a run without them never reaches.
            _ability.IsGateBoss ??= enemy => enemy != null && ReferenceEquals(_encounters.GateBoss, enemy);
            if (Ability.Kind == AbilityKind.Guard)
                _ability.GuardArmor = armour => HeroStats.SetGuardArmor(armour);
            if (_ability.FirstWeapon == null)
                _ability.FirstWeapon = () => Weapon;
            KitView = gameObject.AddComponent<HeroKitView>();
            KitView.Initialize(this, _hero, _ability, SharedSpriteMaterial.For(FindFirstObjectByType<ArenaView>()),
                FindFirstObjectByType<CombatEffectsView>()?.SkillArt);
        }

        // docs/70's three shared weapons (behind development/shared-weapons.txt; docs/70 "Built in the scene"): where they join
        // this scene's pool (SharedWeaponsJoined), the hero's attacker takes SharedWeaponsKit - the Anvil's pin by the weapon's
        // id (the loadout's), the gate boss and an elite room's enemies for its shares (EncounterController.GateBoss, IsHeavy:
        // the simulation's Foe.GateBoss and Foe.Elite), the fight's hold for the daze, the floor of the moment for a mine's
        // spot (ArenaView.Geometry) - and SharedWeaponsView draws them. Nothing at all without the switch: the attacker's
        // Shared stays null, and a Lance or Mines weapon can reach no attacker since no catalogue holds one.
        private void StartSharedWeapons()
        {
            if (!SharedWeaponsJoined)
                return;
            var arena = FindFirstObjectByType<ArenaView>();
            Shared = new SharedWeaponsKit
            {
                IdOf = WeaponIdOf,
                IsGateBoss = enemy => enemy != null && ReferenceEquals(_encounters.GateBoss, enemy),
                IsElite = enemy => enemy != null && !ReferenceEquals(_encounters.GateBoss, enemy) && _encounters.IsHeavy(enemy),
                FightHold = _encounters.FightHold,
                OnGround = arena != null ? (x, y) => arena.Geometry.IsOnPlatform(x, y) : (Func<float, float, bool>)null
            };
            _attack.Shared = Shared;
            SharedView = gameObject.AddComponent<SharedWeaponsView>();
            SharedView.Initialize(this, _hero, _attack, SharedSpriteMaterial.For(arena),
                FindFirstObjectByType<CombatEffectsView>()?.SkillArt);
        }

        // docs/70's shared weapons' kit and look, with development/shared-weapons.txt; null on every other run.
        public SharedWeaponsKit Shared { get; private set; }
        public SharedWeaponsView SharedView { get; private set; }

        // The id of the hero's weapon behind a runtime: the loadout's slot holding it on the foundry, the run's own weapon in the
        // legacy engine; null for any other. At most three slots to look at, and no allocation (CombatEffectsView's way).
        internal string WeaponIdOf(WeaponRuntime weapon)
        {
            if (weapon == null)
                return null;
            WeaponLoadout loadout = Upgrades != null ? Upgrades.Loadout : null;
            if (loadout != null)
            {
                for (int i = 0; i < loadout.Count; i++)
                    if (ReferenceEquals(loadout.At(i).Runtime, weapon))
                        return loadout.At(i).WeaponId;
                return null;
            }
            return ReferenceEquals(weapon, Weapon) && HeroWeapon != null ? HeroWeapon.Id : null;
        }

        // run_end's last keys: docs/69's kit's hero's (HeroKitKeys), then docs/70's shared weapons' (SharedWeaponKeys).
        private void RunEndKitKeys(TelemetryFields end)
        {
            HeroKitKeys(end);
            SharedWeaponKeys(end);
        }

        // run_end's keys for docs/70's shared weapons, with development/shared-weapons.txt alone (written last): the enemies the
        // Anvil pinned and its pins' seconds, the enemies the Lance's line reached past its target, and the mines laid, burst
        // and the enemies their bursts reached - read on the phone against the simulation's FoundryResult. The weapons' ids are
        // in run_end's weapon lists already.
        private void SharedWeaponKeys(TelemetryFields end)
        {
            if (Shared == null)
                return;
            end.Add("anvil_dazed", Shared.AnvilDazed)
                .Add("anvil_daze_sec", (double)Shared.AnvilDazeSeconds)
                .Add("lance_pierced", Shared.LancePierced)
                .Add("mines_laid", Shared.MinesLaid)
                .Add("mines_burst", Shared.MinesBurst)
                .Add("mine_caught", Shared.MineCaught);
        }

        // run_end's keys for docs/69's kit's hero (written last, as the Riftblade's): what each kit did over the run - the
        // signals docs/44's achievements and the unlocks need, read on the phone against the simulation's FoundryResult.
        private void HeroKitKeys(TelemetryFields end)
        {
            switch (Kit)
            {
                case BastionKit bastion:
                    end.Add("armor_prevented", (double)bastion.ArmourPrevented)
                        .Add("retort_flares", bastion.Flares)
                        .Add("retort_dealt", (double)bastion.RetortDealt);
                    break;
                case VoltwrightKit voltwright:
                    end.Add("arc_jumps", voltwright.ArcJumps)
                        .Add("arc_dealt", (double)voltwright.ArcDealt)
                        .Add("overclock_sec", (double)voltwright.OverclockSeconds);
                    // docs/69's Barrage and Coil Anchor (docs/69 section 14), on a run that carries them.
                    if (_ability.SkillOf(AbilityKind.Barrage) != null)
                        end.Add("barrage_shells", _ability.BarrageShells)
                            .Add("barrage_hits", _ability.BarrageHits)
                            .Add("barrage_dealt", (double)_ability.BarrageDealt);
                    if (_ability.SkillOf(AbilityKind.CoilAnchor) != null)
                        end.Add("anchor_dealt", (double)_ability.AnchorDealt);
                    break;
                case BeaconkeeperKit beacon:
                    end.Add("kindled_shots", beacon.KindledShots)
                        .Add("kindle_dealt", (double)beacon.KindleDealt)
                        .Add("flare_marks", beacon.Marks)
                        .Add("flare_dealt", (double)_ability.FlareDealt)
                        .Add("mark_dealt", (double)beacon.MarkDealt)
                        .Add("marked_kills", beacon.MarkedKills);
                    break;
            }
            if (Kit != null)
                end.Add("passive_kills", Kit.PassiveKills);
        }

        // docs/69's unlock feats over this run (UnlockFeats, read as a floor is cleared): the Warden's slams that came
        // down on the hero on The Foundry, the strikes whose own landings felled three or more (AttackController.
        // LastStrikeFelled), and that floor's own elite leaders felled within HeroUnlock.SwiftEliteSeconds of their wave walking in. Each
        // is counted only while a hero on the roster asks for it and is still locked - behind its development switch - so
        // every other run listens to nothing new.
        // A resumed climb's are the whole climb's (docs/75 section 16).
        internal UnlockFeats Feats { get; } = new UnlockFeats();
        private Health _eliteWatched;
        private float _eliteSince;

        private void WatchUnlockFeats()
        {
            HeroDefinition[] roster = Roster();
            bool slams = false, strikes = false;
            int elitesOn = 0;
            for (int i = 0; i < roster.Length; i++)
            {
                HeroDefinition hero = roster[i];
                if (hero == null || hero.UnlockedFromStart || Profile.HasUnlockedHero(hero.Id))
                    continue;
                slams |= hero.UnlockFeat == HeroUnlockFeat.WardenSlamTaken;
                strikes |= hero.UnlockFeat == HeroUnlockFeat.ThreeKillStrikes;
                if (hero.UnlockFeat == HeroUnlockFeat.SwiftElites)
                    elitesOn = hero.UnlockFloor;
            }
            if (slams && Warden != null)
                Warden.Slammed += hit =>
                {
                    if (hit && _encounters.FloorNumber == 1)
                        Feats.TookSlam();
                };
            if (strikes)
            {
                _attack.CountsFelled = true;
                _attack.StruckWith += (target, weapon) => Feats.Struck(_attack.LastStrikeFelled);
            }
            if (elitesOn > 0)
            {
                _encounters.EncounterStarted += () =>
                {
                    _eliteWatched = _encounters.FloorNumber == elitesOn ? _encounters.EliteLeader : null;
                    _eliteSince = Time.time;
                };
                _encounters.EnemyDefeated += enemy =>
                {
                    if (_eliteWatched == null || !ReferenceEquals(enemy, _eliteWatched))
                        return;
                    Feats.FelledElite(Time.time - _eliteSince);
                    _eliteWatched = null;
                };
            }
        }

        // The reach of the Daggers the stride rides (the starting weapon, or a pair a card handed over); 0 without them.
        internal float DaggersReach()
        {
            if (Weapon != null && Weapon.Momentum != null)
                return Weapon.Range;
            WeaponLoadout loadout = Upgrades != null ? Upgrades.Loadout : null;
            int slot = loadout != null ? loadout.IndexOf(EliteRule.DaggersId) : -1;
            return slot >= 0 ? loadout.At(slot).Runtime.Range : 0f;
        }

        // Quicksilver Stride's Bleed: a crit of the weapon that carries the stride - the rhythm's, a rolled one or the primed
        // one - opens a wound of BleedRule.WoundShare of its landing on the strike's own target, after its shares
        // (WeaponRuntime.LastLanding); the bleed's ticks are the hero's damage and hold with the fight.
        private void OpenWound(Health target, WeaponRuntime weapon)
        {
            if (weapon.Momentum == null || !weapon.LastStrikeCritical)
                return;
            BleedStatus.On(target)?.Wound(BleedRule.WoundOf(weapon.LastLanding, BleedRule.WoundShare), _hero, _encounters.FightHold);
        }

        // For tests: the neighbourhood a burn's fall asks.
        internal INeighbourhood BurnNeighbourhood => _burnNeighbourhood;

        // The final floor ends the Descent; every earlier floor offers Extract or Descend.
        private void OnFloorCleared()
        {
            // Whatever still lies on the floor flies to the hero before anything else happens, so the floor's gold is
            // whole when the checkpoint shows it and its level-ups are offered before the checkpoint opens. Under docs/67's lever
            // its experience at the lever's share (GroundDrops.CollectAll; the simulation's SweepDrops), the gate's magnet taken
            // away first, so the next floor's walk opens at the hero's own reach.
            if (Progression != null)
            {
                Drops.SetMagnet(0f);
                Drops.CollectAll(Progression.SweepExperienceShare);
            }
            else
                Drops.CollectAll();
            Profile.RecordFloorCleared(_encounters.FloorNumber, Tier, PlacesNewFloors);
            Loot.FloorCleared(_encounters.FloorNumber);
            UnlockHeroesForFloor(_encounters.FloorNumber);
            if (!_encounters.HasNextFloor)
            {
                Loot.WalkedOut(_encounters.FloorNumber);
                // The Descent walked out of on this tier - its finale (floor 4, or floor 6 with the new floors placed,
                // DescentStart.CompletesClimb), not a development or proof floor that ends a run alone: the tier above it
                // opens (ProfileTiers).
                if (DescentStart.CompletesClimb(_encounters.FloorNumber, PlacesNewFloors))
                    Profile.RecordDescentCompleted(Tier, PlacesNewFloors);
                Run.End(RunOutcome.Victory);
                return;
            }

            FloorDefinition next = _encounters.NextFloor;
            string modifier = next.Modifier != null ? next.Modifier.Description : _text.NoFloorModifier;
            Checkpoint.Open(CheckpointOptions(_text.ExtractName, _text.ExtractDescriptionFormat, _text.DescendName,
                _text.DescendDescriptionFormat, Run.Gold, next.DisplayName, modifier));
        }

        // Extract and Descend with the run's gold and the next floor in their text. Their numbers are written in the
        // language the game speaks (Loc.Numbers, docs/60), never the phone's: a Turkish phone wrote "0,45" in English
        // (CultureTextTests).
        public static CheckpointOption[] CheckpointOptions(string extractName, string extractFormat, string descendName,
            string descendFormat, int gold, string nextFloorName, string modifier) =>
            new[]
            {
                new CheckpointOption(CheckpointKind.Extract, extractName,
                    string.Format(Loc.Numbers, extractFormat, gold)),
                new CheckpointOption(CheckpointKind.Descend, descendName,
                    string.Format(Loc.Numbers, descendFormat, gold, nextFloorName, modifier))
            };

        private void OnCheckpointChosen(CheckpointKind kind)
        {
            if (kind == CheckpointKind.Extract)
            {
                Run.End(RunOutcome.Extracted);
                return;
            }

            // The gate's gold and loot secured and banked as one deposit, one save with the climb ledger's gate (docs/75
            // section 14).
            Bank.SecureGate();
            // Before the floor changes: the glyph goes out with the floor it was drawn on (the review of 2026-12-04: it
            // burned on into the next floor at the old floor's spot, where the simulation put it out).
            _ability.LeaveFloor();
            // docs/70's Ember Mines go out with their floor too (the simulation's SharedWeaponsLeaveFloor; none without them).
            _attack.ClearMines();
            _encounters.DescendToNextFloor();
            // After the gate's deposits and the floor's change, so the checkpoint names the floor below and its earlier
            // floors' rooms and halls; a kill between the deposits and this write replays the floor above, and the profile's
            // climb ledger keeps its gate from banking twice (docs/75 section 8).
            WriteClimbCheckpoint();
        }

        // For tests: the climb's checkpoint, null without development/resume.txt.
        internal ClimbCheckpoints Climb => _climb;

        // docs/75 sections 9 and 11: the gate's checkpoint (development/resume.txt only), every section of the run's state
        // filled by its owner's CaptureClimb. A failed capture or write leaves the last gate's (docs/75 section 16).
        private void WriteClimbCheckpoint()
        {
            if (_climb == null)
                return;
            ClimbStateData state;
            try
            {
                state = CaptureClimbState();
            }
            catch (InvalidOperationException exception)
            {
                Debug.LogWarning($"[Climb] the checkpoint for floor {_encounters.FloorNumber} was not written: {exception.Message}", this);
                return;
            }
            var checkpoint = new RunCheckpoint
            {
                GameVersion = Application.version,
                Seed = Run.Seed,
                HeroId = Hero.Id,
                TierId = DifficultyTiers.Id(Tier),
                Floor = _encounters.FloorNumber,
                State = ClimbCheckpoints.StateBytes(state)
            };
            if (!_climb.Write(checkpoint))
                Debug.LogWarning($"[Climb] the checkpoint for floor {checkpoint.Floor} was not written: {_climb.LastProblem}", this);
        }

        // The run's state at the gate, after the deposits and the floor's change: each class's own section (docs/75 section
        // 10's table), the encounter's climb above the floor, and the scene's own part (the chests, the chain of floors).
        private ClimbStateData CaptureClimbState()
        {
            var state = new ClimbStateData
            {
                startFloor = _encounters.StartFloorNumber,
                roomsOnEarlierFloors = _encounters.RoomsClearedOnEarlierFloors,
                hallsOnEarlierFloors = _encounters.HallsOnEarlierFloors,
                outworksChannelOpen = FoundryMap.OutworksChannelOpen,
                placesNewFloors = PlacesNewFloors,
                deepestFloorClearedAtStart = DeepestFloorClearedAtStart,
                runId = RunId
            };
            ClimbResumeRule.CaptureProfile(Profile, _profileStore.RevisionInHand, state);
            Run.CaptureClimb(state);
            Loot.CaptureClimb(state);
            Bank.CaptureClimb(state);
            Upgrades.CaptureClimb(state);
            state.heroStats = HeroStats.CaptureClimb();
            state.healthState = _hero.State.CaptureClimb();
            HeroMovementInput movement = _hero.GetComponent<HeroMovementInput>();
            if (movement != null)
            {
                if (movement.Stamina != null)
                    state.staminaState = movement.Stamina.CaptureClimb();
                state.motion = movement.Motion.CaptureClimb();
            }
            state.abilities = new ClimbStateData.AbilityData[AbilityController.SlotCount];
            for (int slot = 1; slot <= AbilityController.SlotCount; slot++)
            {
                AbilityRuntime skill = _ability.SkillAt(slot);
                state.abilities[slot - 1] = skill != null ? skill.CaptureClimb() : new ClimbStateData.AbilityData();
            }
            if (Relic != null)
                state.relic = Relic.CaptureClimb();
            if (Momentum != null)
                state.momentum = Momentum.CaptureClimb();
            state.dashes = new[] { _ability.Dash != null ? _ability.Dash.CaptureClimb() : new ClimbStateData.DashData() };
            if (Kit is BastionKit bastion)
                state.retort = bastion.Retort.CaptureClimb();
            if (Kit is BeaconkeeperKit beacon)
                state.kindles = new[] { beacon.Kindle.CaptureClimb() };
            if (Pit != null && Pit.Clock != null)
                state.pitSecondsBits = Pit.Clock.CaptureClimb();
            state.drops = Drops.CaptureClimb();
            state.encounter = _encounters.CaptureProgress();
            if (_attack.Mines != null)
                state.mines = _attack.Mines.CaptureClimb();
            ChestSpawner chests = Chests();
            if (chests != null)
                state.chest = chests.CaptureClimb();
            // docs/75 section 13: the run's telemetry counters, so a resumed run's run_end counts the whole climb.
            if (_telemetry != null)
                state.telemetry = _telemetry.CaptureClimb();
            // docs/75 section 16: the unlocks' feats, and the kits', the skills' and the shared weapons' counts for run_end.
            state.feats = Feats.CaptureClimb();
            state.trial = CaptureTrial();
            Kit?.CaptureClimb(state.counters);
            _ability.CaptureClimb(state.counters);
            Shared?.CaptureClimb(state.counters);
            state.counters.riposteTurned = RiposteTurned;
            return state;
        }

        // docs/75 section 11: the checkpoint this load resumes, read and checked against this build and profile before
        // anything is built. False and silent where there is none; false with one warning naming why for any other that
        // cannot be resumed (the caller drops it).
        private bool LoadClimb(out HeroDefinition hero, out DifficultyTier tier)
        {
            CheckpointRead read = _climb.Load(out RunCheckpoint checkpoint);
            hero = null;
            tier = DifficultyTier.Forged;
            if (read == CheckpointRead.None)
                return false;
            string problem = ResumeProblem(read, checkpoint, out ClimbStateData state, out hero, out tier);
            NoteClimbFound(read, checkpoint, state, problem == null);
            if (problem != null)
            {
                Trial = null;
                Debug.LogWarning($"[Climb] the checkpoint was not resumed ({problem}): a fresh run starts.", this);
                return false;
            }
            _resumeCheckpoint = checkpoint;
            _resume = state;
            return true;
        }

        // Why this checkpoint cannot be resumed here, or null: the read itself, the state's layout, the tier and the hero by
        // id, the profile's climb ledger (docs/75 section 8: another climb's ledger would bank the resumed floors' loot again),
        // the chain of floors, the floor and the halls above it (as the simulation checks them), and the starting weapon.
        // What only the restore can check (a card, a skill or a relic the build or the profile no longer has) fails there.
        private string ResumeProblem(CheckpointRead read, RunCheckpoint checkpoint, out ClimbStateData state, out HeroDefinition hero,
            out DifficultyTier tier)
        {
            state = null;
            hero = null;
            tier = DifficultyTier.Forged;
            if (read != CheckpointRead.Resumed)
                return read.ToString();
            state = ClimbCheckpoints.StateOf(checkpoint.State);
            if (state == null)
                return "its state is not a climb's";
            if (state.version != ClimbStateData.CurrentVersion)
                return $"its state is version {state.version}, this build reads {ClimbStateData.CurrentVersion}";
            if (!DifficultyTiers.TryParse(checkpoint.TierId, out tier))
                return $"tier '{checkpoint.TierId}' is not known";
            // docs/75 sections 14 and 16: another climb's checkpoint, or one whose deletion failed as its run ended.
            string ledger = ClimbResumeRule.LedgerProblem(Profile.Gear, _profileStore.RevisionInHand, checkpoint.Seed, state);
            if (ledger != null)
                return ledger;
            // The Outworks' channel is shut at every gate (its phase opens and shuts it); a checkpoint saying otherwise is
            // not of this build's gates, and the static has no owner on a resume to shut it (docs/75 section 14).
            if (state.outworksChannelOpen)
                return "the Outworks' channel was open at its gate";
            if (state.placesNewFloors != _encounters.PlacesNewFloors)
                return "the chain of floors changed (development/floors-4-5.txt)";
            if (checkpoint.Floor < 2 || _encounters.ResolveStartFloor(checkpoint.Floor) != checkpoint.Floor)
                return $"floor {checkpoint.Floor} is not on this run's chain";
            if (state.startFloor < 1 || state.startFloor >= checkpoint.Floor)
                return $"the climb began on floor {state.startFloor}";
            int halls = _encounters.HallsBefore(checkpoint.Floor);
            if (halls != state.hallsOnEarlierFloors)
                return $"floor {checkpoint.Floor} opens after {halls} halls, the checkpoint {state.hallsOnEarlierFloors}";
            // Before the hero and the tier are looked at: an older profile may lack the very unlocks the climb began with
            // (docs/80 i3). Saved with the bank's deposits, or the next change.
            ClimbResumeRule.RestoreProfile(Profile, state, checkpoint.Floor, tier);
            if (!Profile.Tiers.IsOpen(tier))
                return $"tier '{checkpoint.TierId}' is not open";
            // docs/89: a trial's climb goes on as the trial it began as, with what it lent.
            string trialProblem = ResumeTrial(state.trial, checkpoint);
            if (trialProblem != null)
                return trialProblem;
            hero = Trial != null ? LentHero(checkpoint.HeroId) : ChooseHero(checkpoint.HeroId);
            if (hero == null || hero.Id != checkpoint.HeroId)
                return $"hero '{checkpoint.HeroId}' is not playable";
            WeaponDefinition weapon = LentWeapon(Trial) ?? DevelopmentStartWeapon() ?? hero.StartingWeapon;
            ClimbStateData.WeaponData[] slots = state.loadout.slots;
            if (slots.Length == 0)
                return "it holds no weapon";
            if (!string.IsNullOrEmpty(slots[0].weaponId) && slots[0].weaponId != weapon.Id)
                return $"its first weapon is {slots[0].weaponId}, this run's {weapon.Id}";
            return null;
        }

        // One part of the resume; a restore that throws (the checkpoint holds what this build or profile cannot take back)
        // drops the checkpoint with one warning, and the scene loads again for a fresh run (FinishResume).
        private void RestoreClimbStep(Action step)
        {
            if (_resumeFailed)
                return;
            try
            {
                step();
            }
            catch (Exception exception)
            {
                // Whatever it was: half a run restored is never played, and the same checkpoint is not tried again this
                // session even if its file cannot be deleted (docs/75 section 16).
                _resumeFailed = true;
                _climb.Refuse(_resumeCheckpoint);
                Debug.LogWarning($"[Climb] the checkpoint for floor {_resumeCheckpoint.Floor} could not be restored " +
                    $"({exception.GetType().Name}: {exception.Message}): a fresh run starts.", this);
            }
        }

        // docs/75 section 10's order, the run's part (Awake, before any view): the satchel and the bank's gates before
        // anything drops or is secured; the run's numbers (silent); the stat sheet, whose binding sets the maximum health, the
        // walk and the bar; the cards and the weapons, each weapon picked up announced (WeaponAcquired) to the attack, the
        // Riftblade's reach and the kits; then what the binding cannot set - the health held, the bar - and the clocks and
        // counters. The gear is the profile's, read as the run began (docs/75 section 7's question is open); the restore
        // sets the shares, the cooldowns and the reaches as the gear left them at the gate.
        private void RestoreClimbState(HeroMovementInput movement)
        {
            ClimbStateData state = _resume;
            // Before the bank's deposits, whose saves go on from it.
            _profileStore.RaiseRevision(state.profileRevision);
            Loot.RestoreClimb(state);
            Bank.RestoreClimb(state);
            Run.RestoreClimb(state);
            HeroStats.RestoreClimb(state.heroStats);
            Upgrades.RestoreClimb(state);
            _hero.State.RestoreClimb(state.healthState);
            if (movement != null && movement.Stamina != null)
                movement.Stamina.RestoreClimb(state.staminaState);
            for (int slot = 1; slot <= AbilityController.SlotCount; slot++)
            {
                AbilityRuntime skill = _ability.SkillAt(slot);
                ClimbStateData.AbilityData data = slot <= state.abilities.Length ? state.abilities[slot - 1] : new ClimbStateData.AbilityData();
                ExpectHeld(skill != null, data.held, $"skill {slot}");
                skill?.RestoreClimb(data);
            }
            ExpectHeld(Relic != null, state.relic.held, "a relic");
            Relic?.RestoreClimb(state.relic);
            ExpectHeld(Momentum != null, state.momentum.held, "Quicksilver Stride");
            Momentum?.RestoreClimb(state.momentum);
            ClimbStateData.DashData dash = state.dashes.Length > 0 ? state.dashes[0] : new ClimbStateData.DashData();
            ExpectHeld(_ability.Dash != null, dash.held, "a dash");
            _ability.Dash?.RestoreClimb(dash);
            var bastion = Kit as BastionKit;
            ExpectHeld(bastion != null, state.retort.held, "the Bastion's Retort");
            bastion?.Retort.RestoreClimb(state.retort);
            var beacon = Kit as BeaconkeeperKit;
            ClimbStateData.KindleData kindle = state.kindles.Length > 0 ? state.kindles[0] : new ClimbStateData.KindleData();
            ExpectHeld(beacon != null, kindle.held, "the Beaconkeeper's kindling");
            beacon?.Kindle.RestoreClimb(kindle);
            Drops.RestoreClimb(state.drops);
            // The field as the first lay makes it, with the climb's count, before the resumed floor's first lay.
            if (state.mines.held)
                _attack.RestoreMines(state.mines);
            Feats.RestoreClimb(state.feats);
            Kit?.RestoreClimb(state.counters);
            _ability.RestoreClimb(state.counters);
            Shared?.RestoreClimb(state.counters);
            RiposteTurned = ClimbBits.Count(state.counters.riposteTurned);
        }

        // The floor's part, after the encounter has entered the checkpoint's floor and every service is made: the climb
        // above it (the floor it began on, the rooms behind it, the encounters' count and clock, the halls checked), the hero
        // where it stood at the gate (before the first wave forms round it), the pit's clock and the chests. The Outworks'
        // channel (a static, docs/75 section 4) is shut at every gate and stays as the load left it: ResumeProblem refuses a
        // checkpoint that says it was open (docs/75 section 14).
        private void FinishResume(HeroMovementInput movement)
        {
            RestoreClimbStep(() =>
            {
                ClimbStateData state = _resume;
                _encounters.RestoreClimb(state.startFloor, state.roomsOnEarlierFloors, state.hallsOnEarlierFloors, state.encounter);
                if (movement != null)
                {
                    movement.RestoreClimb(state.motion);
                    SnapCamera();
                }
                if (Pit != null && Pit.Clock != null)
                    Pit.Clock.RestoreClimb(state.pitSecondsBits);
                Chests()?.RestoreClimb(state.chest);
            });
            // docs/75 section 15: the player is asked first; Resume goes on from here (AnswerResumeOffer).
            if (IsOfferingResume)
                OpenResumeOffer();
            else
                GoOnWithTheClimb();
        }

        // The restored climb's first wave comes in, or waits for an offer the gate left open; a restore that failed loads the
        // scene again for a fresh run.
        private void GoOnWithTheClimb()
        {
            if (_resumeFailed)
            {
                RestartRun();
                return;
            }
            Debug.Log($"[Climb] the climb goes on at floor {_encounters.FloorNumber} (seed {Run.Seed}, level {Run.Level}).", this);
            if (Choices.IsOpen)
                _firstWaveAfterChoices = true;
            else if (!Run.HasEnded)
                _encounters.BeginFirstEncounter();
        }

        private static void ExpectHeld(bool runHolds, bool checkpointHolds, string what)
        {
            if (runHolds != checkpointHolds)
                throw new InvalidOperationException(checkpointHolds
                    ? $"The checkpoint holds {what}; this run has none."
                    : $"This run has {what}; the checkpoint holds none.");
        }

        // This scene's chests (a reload may briefly hold the last scene's too); null where the scene has none.
        private ChestSpawner Chests()
        {
            if (_chests != null)
                return _chests;
            ChestSpawner[] all = FindObjectsByType<ChestSpawner>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
                if (all[i].gameObject.scene == gameObject.scene)
                    return _chests = all[i];
            return null;
        }

        private void OnChoicesChanged()
        {
            using (PerformanceMarkers.PickPause.Auto())
                Pause.SetChoiceOpen(Choices.IsOpen);
            // A deeper start's last level-up chosen: its first wave comes in (CatchUpToStartFloor).
            if (_firstWaveAfterChoices && !Choices.IsOpen)
            {
                _firstWaveAfterChoices = false;
                if (!Run.HasEnded)
                    _encounters.BeginFirstEncounter();
            }
        }

        // Leaving the app (a call, the home button) pauses the run so it waits for the player on return.
        private void OnApplicationPause(bool paused)
        {
            if (paused && Pause != null)
                Pause.TryPause();
        }

        // On a phone, so does losing focus without leaving: the notification shade, the power or volume dialog, an
        // assistant overlay or split screen send OnApplicationFocus(false) and no pause, so the run went on at full speed
        // with the stick's touch cancelled and the hero standing in the horde. Neither resumes on return: the player taps
        // Resume. Only on a mobile platform (FocusLossPauses): the Editor and the batch tests lose focus for other reasons.
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && FocusLossPauses && Pause != null)
                Pause.TryPause();
        }

        // For tests: whether losing focus pauses the run, in place of the platform's answer; null asks the platform.
        // A test that sets it restores null.
        internal static bool? FocusLossPausesOverride;

        private static bool FocusLossPauses => FocusLossPausesOverride ?? Application.isMobilePlatform;

        // Scaled time freezes combat cadence while the run is frozen; uGUI input runs on unscaled time.
        private void ApplyPause()
        {
            bool frozen = Pause.IsFrozen;
            if (frozen == _timeFrozen)
                return;

            _timeFrozen = frozen;
            Time.timeScale = frozen ? 0f : 1f;
            if (!frozen)
                _thawedAt = Time.unscaledTime;
        }

        // docs/80 f1: the tap that closes a screen over the run (the pause's Resume, a level-up's card) is often the first of
        // two, and the HUD's skill and jump buttons sit under Resume's right part and the lowest card. For this long after the
        // run thaws their presses are dropped, so a double tap does not spend a skill or jump.
        public const float ThawHoldSeconds = .3f;
        private float _thawedAt = float.NegativeInfinity;
        public bool HoldsHudAfterThaw => Time.unscaledTime - _thawedAt < ThawHoldSeconds;

        private void OnDestroy()
        {
            if (_hero != null)
            {
                _hero.Damaged -= OnHeroDamaged;
                _hero.Died -= OnHeroDied;
            }
            if (_encounters != null)
            {
                _encounters.EnemyDefeated -= OnEnemyDefeated;
                _encounters.EnemyRemoved -= OnEnemyRemoved;
                _encounters.FloorCleared -= OnFloorCleared;
            }
            if (Checkpoint != null)
                Checkpoint.Chosen -= OnCheckpointChosen;
            if (Choices != null)
                Choices.Changed -= OnChoicesChanged;
            if (Pause != null)
                Pause.Changed -= ApplyPause;
            if (Profile != null)
                Profile.Changed -= SaveProfile;
            if (_timeFrozen)
                Time.timeScale = 1f;
            LetScreenSleep();
        }
    }
}
