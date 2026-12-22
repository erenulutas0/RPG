using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Progression;
using Cryptforge.Progression.Achievements;
using Cryptforge.Save;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // The achievements of one scene (docs/76 section 3.2, behind development/achievements.txt): the profile's engine read
    // from its own file (AchievementStore), a run's moments handed to it as they happen (AchievementRunFeed), and what it
    // grants queued for the notice (AchievementToastView) and listed for the result screen's card and the page. It changes
    // nothing in the run: it only listens. The composition root adds it, with the switch alone, before its own reactions
    // subscribe, so a kill or a cleared floor is counted before the run can end on it (as RunTelemetryBridge).
    //
    // The file is written where the run pauses anyway - a floor's end, the gate, the run's end, the app leaving, a page
    // looked at - and never in a fight: a write is flushed to the disk. A run killed in between loses that floor's grants,
    // which are earned again as the floor is played again.
    [AddComponentMenu("")]
    public sealed class AchievementService : MonoBehaviour
    {
        private const float CrowdReachSquared = AchievementCrowdWatch.Reach * AchievementCrowdWatch.Reach;

        private readonly AchievementCrowdWatch _crowd = new AchievementCrowdWatch();
        private readonly AchievementPitDodge _pitDodge = new AchievementPitDodge();
        private readonly AchievementSlamDodge _slamDodge = new AchievementSlamDodge();
        private readonly AchievementKeptPoints _kept = new AchievementKeptPoints();
        // A name for each body's present life (bodies are pooled), given as it is first lit and dropped as it falls.
        private readonly Dictionary<Health, string> _names = new Dictionary<Health, string>();
        private readonly List<string> _earned = new List<string>();

        private CombatSetup _setup;
        private Health _hero;
        private AttackController _attack;
        private AbilityController _ability;
        private EncounterController _encounters;
        private ChestSpawner _chests;
        private AltarService _altars;
        private PitEruptionService _pit;
        private WardenSlamService _warden;
        private AchievementStore _store;
        private AchievementRunFeed _feed;
        private double _seconds;
        private long _toldSecond;
        private float _crowdWait;
        private int _casts;
        private int _bodies;
        private int _falls;
        private Health _fallen;
        private string _fall;
        private string _guardId;
        private string _guardCast;
        private AbilityRuntime _guard;
        private bool _unsaved;
        private bool _ended;

        public AchievementEngine Engine { get; private set; }
        public AchievementToastQueue Toasts { get; } = new AchievementToastQueue();
        // What this run has earned, in the order it was earned; a resumed climb's earlier part first, in the save's order.
        public IReadOnlyList<string> Earned => _earned;
        // Something was earned, or the page was looked at: a card or a plate that shows a count writes it again.
        public event Action Changed;

        internal static AchievementService Attach(CombatSetup setup, Health hero, AttackController attack, AbilityController ability)
        {
            AchievementService service = setup.gameObject.AddComponent<AchievementService>();
            service.Bind(setup, hero, attack, ability);
            setup.gameObject.AddComponent<AchievementToastView>().Initialize(setup, service, ability);
            return service;
        }

        private void Bind(CombatSetup setup, Health hero, AttackController attack, AbilityController ability)
        {
            _setup = setup;
            _hero = hero;
            _attack = attack;
            _ability = ability;
            _encounters = setup.Encounters;
            _store = new AchievementStore(ProfileLocation.Resolve());
            AchievementSave saved = _store.Load();
            foreach (string problem in _store.Problems)
                Debug.LogWarning("[Achievements] " + problem, this);
            Engine = new AchievementEngine(AchievementLive.All(), saved);

            _encounters.EnemyDefeated += OnEnemyDefeated;
            _encounters.EnemyRemoved += OnEnemyRemoved;
            _encounters.EncounterStarted += Sync;
            _encounters.FloorCleared += OnFloorCleared;
            _encounters.SwarmLeft += OnSwarmLeft;
            _ability.Used += OnAbilityUsed;
            _ability.SkillUsed += OnSkillUsed;
            _hero.Damaged += OnHeroHurt;
            BurnStatus.Lit += OnLit;
            BurnStatus.Spread += OnSpread;
            _setup.Run.Ended += OnRunEnded;
            _setup.Checkpoint.Chosen += OnCheckpointChosen;
            _setup.Forge.Selected += OnForgeSelected;
            _setup.Upgrades.Selected += OnUpgradeSelected;
            if (_setup.Relic != null)
                _setup.Relic.Triggered += OnRelicTriggered;
            _chests = ChestsOf(gameObject.scene);
            if (_chests != null)
                _chests.Opened += OnChestOpened;
        }

        // This scene's spawner only: while a restart loads, the last scene's may still stand.
        internal static ChestSpawner ChestsOf(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (ChestSpawner spawner in FindObjectsByType<ChestSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (spawner.gameObject.scene == scene)
                    return spawner;
            }
            return null;
        }

        // The foundry's services, as the composition root makes them.
        internal void WatchFoundry(AltarService altars, PitEruptionService pit, WardenSlamService warden)
        {
            _altars = altars;
            _pit = pit;
            _warden = warden;
            if (altars != null)
                altars.Taken += OnAltarTaken;
            if (pit != null)
                pit.Erupted += OnErupted;
            if (warden != null)
            {
                warden.Marked += _slamDodge.Marked;
                warden.Slammed += OnSlammed;
                warden.SlamTurned += OnSlamTurned;
            }
        }

        // The run begins, under the telemetry's run id. resumedAt: the floor of a climb gone on with after a kill (docs/75),
        // whose run counters are the ones the gate above it kept; 0 for a new run.
        internal void Begin(string runId, int resumedAt = 0)
        {
            if (_feed != null)
                return;
            bool resumed = resumedAt > 0;
            string hero = _setup.Hero.Id;
            if (resumed)
            {
                Engine.ResumeRun(runId, resumedAt, out bool _);
                foreach (string id in Engine.Granted)
                {
                    if (Engine.GrantedInRun(id) == Engine.RunNumber)
                        _earned.Add(id);
                }
            }
            _feed = new AchievementRunFeed(runId, hero, _setup.Relic != null, OnEvent);
            if (!resumed)
                _feed.Started(0);
            // What the armour keeps off is worked out at every blow, so it is asked for only where it counts.
            if (Engine.Wants(AchievementEvents.DamageMitigated, hero))
                _hero.ArmourKept += OnArmourKept;
            Sync();
        }

        // The heroes of the roster the player can take, in its order: whose achievements the page shows.
        public List<string> PlayableHeroIds()
        {
            var ids = new List<string>();
            IReadOnlyList<HeroDefinition> heroes = _setup.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                if (heroes[i] != null && _setup.IsHeroPlayable(heroes[i]))
                    ids.Add(heroes[i].Id);
            }
            return ids;
        }

        public AchievementPage OpenPage() => new AchievementPage(Engine, PlayableHeroIds());

        public int Unseen => AchievementPage.Unseen(Engine, PlayableHeroIds());

        // The page showed a list: what it marked seen is kept.
        public void PageShown()
        {
            _unsaved = true;
            Save();
            Changed?.Invoke();
        }

        // The Anvil's page was opened, after the run (AnvilView).
        public void AnvilOpened()
        {
            if (_feed == null)
                return;
            _feed.OpenedAnvil(Milliseconds);
            Save();
        }

        private long Milliseconds => (long)(_seconds * 1000d);

        private void OnEvent(AchievementEvent e)
        {
            List<string> granted = Engine.Feed(e);
            if (granted.Count == 0)
                return;
            _unsaved = true;
            for (int i = 0; i < granted.Count; i++)
            {
                _earned.Add(granted[i]);
                if (!_ended)
                    Toasts.Add(granted[i]);
            }
            Changed?.Invoke();
        }

        // The floor in play, told before anything that happens on it. True while a run is counted.
        private bool Live()
        {
            if (_feed == null || _ended)
                return false;
            Sync();
            return true;
        }

        private void Sync()
        {
            if (_feed == null || _ended || _encounters.Floor == null || _encounters.FloorNumber == _feed.Floor)
                return;
            _feed.EnteredFloor(_encounters.FloorNumber, _encounters.Floor.Id, Milliseconds);
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f || !Live() || _setup.Run.HasEnded)
                return;
            _seconds += delta;
            string hero = _feed.HeroId;
            long second = (long)_seconds;
            if (second > _toldSecond)
            {
                _toldSecond = second;
                if (Engine.Wants(AchievementEvents.Survived, hero))
                    _feed.Survived(second, Milliseconds);
            }
            _crowdWait += delta;
            if (_crowdWait >= AchievementCrowdWatch.Period)
            {
                if (Engine.Wants(AchievementCatalogue.Crowded, hero))
                {
                    long held = _crowd.Step(_crowdWait, _encounters.IsRevealHeld ? 0 : FoesNear());
                    if (held > 0)
                        _feed.Crowded(held, Milliseconds);
                }
                _crowdWait = 0f;
            }
            Vector3 at = _hero.transform.position;
            float x = at.x, y = ArenaFloor.FloorY(at.y);
            if (_pit != null && _pit.Clock != null)
                _pitDodge.Step(_pit.IsRunning && _pit.Clock.IsWarning, PitEruptionRule.InBand(x, y));
            if (_warden != null && _warden.IsMarked)
                _slamDodge.Step(delta, ArenaFloor.FloorDistanceSquared(x, y, _warden.MarkX, _warden.MarkY) <= WardenRule.SlamRadius * WardenRule.SlamRadius);
        }

        private int FoesNear()
        {
            Vector3 at = _hero.transform.position;
            float x = at.x, y = ArenaFloor.FloorY(at.y);
            int near = 0;
            for (int i = 0; i < _encounters.EnemyCount; i++)
            {
                Health enemy = _encounters.EnemyAt(i);
                if (enemy == null || !enemy.IsAlive || !enemy.isActiveAndEnabled)
                    continue;
                Vector3 its = enemy.transform.position;
                if (ArenaFloor.FloorDistanceSquared(x, y, its.x, ArenaFloor.FloorY(its.y)) <= CrowdReachSquared)
                    near++;
            }
            return near;
        }

        private void OnEnemyDefeated(Health enemy)
        {
            if (!Live())
                return;
            EnemyDefinition definition = _encounters.DefinitionOf(enemy);
            string id = definition != null ? definition.Id : null;
            AchievementFacts facts = AchievementFacts.None;
            string cast = null;
            // What felled it: the burn tick or the strike it fell inside. A skill's kills come before the skill is told
            // (Used), so they belong to the cast after the last one counted.
            if (ReferenceEquals(BurnStatus.Ticking, enemy))
                facts |= AchievementFacts.ByBurn;
            else if (_ability.Casting != null)
            {
                cast = CastName(_casts + 1);
                if (_ability.Casting.Kind == AbilityKind.Vent)
                    facts |= AchievementFacts.ByVent;
            }
            else if (_attack.Striking != null && _setup.WeaponIdOf(_attack.Striking) == WardenRule.SwordId)
                facts |= AchievementFacts.BySword;
            if (_encounters.IsEliteLeaderOfWave(enemy))
                facts |= AchievementFacts.Elite;
            if (_ability.Sigil != null && _ability.Sigil.IsLive)
                facts |= AchievementFacts.DuringSigil;
            if (enemy.TryGetComponent(out BleedStatus bleed) && bleed.IsBleeding)
                facts |= AchievementFacts.Bleeding;
            if (IsHolding(AbilityKind.Overclock))
                facts |= AchievementFacts.DuringOverclock;
            _feed.Killed(id, facts, cast, Milliseconds);
            if (_encounters.IsGateBossOfWave(enemy))
                _feed.FelledBoss(id, facts | AchievementFacts.HarmRead, Milliseconds);
            Forget(enemy);
        }

        private void OnEnemyRemoved(Health enemy) => Forget(enemy);

        private void Forget(Health enemy)
        {
            _names.Remove(enemy);
            _fallen = null;
        }

        private bool IsHolding(AbilityKind kind) => _ability.Ability != null && _ability.Ability.Kind == kind && _ability.Ability.IsActive;

        private void OnAbilityUsed() => Cast(1, _ability.Ability);

        private void OnSkillUsed(int slot, AbilityRuntime skill) => Cast(slot, skill);

        private void Cast(int slot, AbilityRuntime skill)
        {
            _casts++;
            if (!Live())
                return;
            AbilityDefinition definition = _setup.Hero.SkillAt(slot);
            string id = definition != null ? definition.Id : null;
            _feed.Cast(id, Milliseconds);
            // The Burst strikes every foe it reaches, and the Vent reaches only burning ones.
            if ((skill.Kind == AbilityKind.Burst || skill.Kind == AbilityKind.Vent) && Engine.Wants(AchievementEvents.EnemyHit, _feed.HeroId))
                _feed.Struck(id, _ability.LastReached, skill.Kind == AbilityKind.Vent ? AchievementFacts.Burning : AchievementFacts.None,
                    CastName(_casts), Milliseconds);
            if (skill.Kind != AbilityKind.Guard)
                return;
            _guard = skill;
            _guardId = id;
            _guardCast = CastName(_casts);
        }

        private static string CastName(int cast) => "cast" + cast.ToString(CultureInfo.InvariantCulture);

        private void OnArmourKept(float amount)
        {
            if (!Live())
                return;
            bool guarded = _guard != null && _guard.IsActive;
            string cast = guarded ? _guardCast : null;
            long points = _kept.Add(cast, amount);
            if (points > 0)
                _feed.Mitigated(guarded ? _guardId : null, cast, points, Milliseconds);
        }

        private void OnHeroHurt(DamageContext hit)
        {
            Health gate = _encounters.GateBoss;
            if (gate != null && ReferenceEquals(hit.Source, gate) && Live())
                _feed.HurtByBoss(Milliseconds);
        }

        private void OnLit(Health enemy)
        {
            if (Live() && Engine.Wants(AchievementEvents.StatusApplied, _feed.HeroId))
                _feed.Lit(NameOf(enemy), Milliseconds);
        }

        // One fall passes its fire to up to four at once; the next fall is another group, even of the same pooled body.
        private void OnSpread(Health from, Health to)
        {
            if (!Live() || !Engine.Wants(AchievementEvents.StatusApplied, _feed.HeroId))
                return;
            if (!ReferenceEquals(from, _fallen))
            {
                _fallen = from;
                _fall = "fall" + (++_falls).ToString(CultureInfo.InvariantCulture);
            }
            _feed.Caught(NameOf(to), _fall, Milliseconds);
        }

        private string NameOf(Health enemy)
        {
            if (!_names.TryGetValue(enemy, out string name))
                _names.Add(enemy, name = "foe" + (++_bodies).ToString(CultureInfo.InvariantCulture));
            return name;
        }

        private void OnAltarTaken(int altar)
        {
            if (Live())
                _feed.TookAltar(Milliseconds);
        }

        private void OnChestOpened(ChestReward reward, Vector3 at)
        {
            if (Live())
                _feed.OpenedChest(Milliseconds);
        }

        private void OnForgeSelected(ForgeOption option, int slot)
        {
            if (Live())
                _feed.UsedForge(Milliseconds);
        }

        private void OnUpgradeSelected(UpgradeOption option, int slot)
        {
            if (option == null || !Live())
                return;
            _feed.Picked(option.Id, _setup.Upgrades.StacksOf(option), Milliseconds);
            if (option.IsEvolution)
                _feed.Evolved(Milliseconds);
        }

        private void OnRelicTriggered()
        {
            if (Live())
                _feed.RelicTriggered(_setup.Relic.Relic.Id, Milliseconds);
        }

        private void OnErupted()
        {
            bool dodged = _pitDodge.Spill(_pit.LastHeroBurnt);
            if (!Live())
                return;
            _feed.Erupted(_pit.LastEnemiesKilled, _pit.LastHeroBurnt, Milliseconds);
            if (dodged && _hero.IsAlive)
                _feed.DodgedPit(Milliseconds);
        }

        private string GateBossId => _encounters.GateBossDefinition != null ? _encounters.GateBossDefinition.Id : null;

        private void OnSlammed(bool hit)
        {
            string boss = GateBossId;
            if (boss == null || !Live())
                return;
            if (hit)
                _feed.Slammed(boss, IsHolding(AbilityKind.Guard) ? AchievementFacts.DuringMoltenGuard : AchievementFacts.None, Milliseconds);
            else
                _feed.DodgedSlam(boss, _slamDodge.Missed(), Milliseconds);
        }

        private void OnSlamTurned()
        {
            string boss = GateBossId;
            if (boss != null && Live())
                _feed.TurnedSlam(boss, Milliseconds);
        }

        private void OnSwarmLeft()
        {
            if (Live())
                _feed.WalkedOut(_encounters.SwarmSeconds, Milliseconds);
        }

        private void OnFloorCleared()
        {
            if (!Live())
                return;
            _feed.Survived(_seconds, Milliseconds);
            _feed.ClearedFloor(Milliseconds);
            _unsaved = true;
            Save();
        }

        // The gate a killed climb is resumed from (docs/75): its counters are kept as they stand.
        private void OnCheckpointChosen(CheckpointKind kind)
        {
            if (kind != CheckpointKind.Descend || _feed == null || _ended)
                return;
            Engine.KeepRun(_feed.Floor + 1);
            _unsaved = true;
            Save();
        }

        private void OnRunEnded()
        {
            if (!Live())
                return;
            RunOutcome outcome = _setup.Run.Outcome;
            _feed.Survived(_seconds, Milliseconds);
            if (outcome == RunOutcome.Extracted)
                _feed.Extracted(_hero.Current < _hero.Maximum * .25f, Milliseconds);
            _feed.Ended(outcome == RunOutcome.Defeat, Milliseconds);
            _ended = true;
            Toasts.Clear();
            _unsaved = true;
            Save();
        }

        // A failed write keeps what was earned in memory, over a scene reload too (AchievementStore), and the next one tries
        // again. Nothing is asked of the player: the profile's own notice says the phone is full.
        private void Save()
        {
            if (!_unsaved)
                return;
            AchievementSave save = Engine.Save();
            if (save == null)
                return;
            try
            {
                _store.Save(save);
                _unsaved = false;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Achievements] {AchievementStore.FileName} was not written: {exception.Message}", this);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                Save();
        }

        private void OnDestroy()
        {
            BurnStatus.Lit -= OnLit;
            BurnStatus.Spread -= OnSpread;
            if (_encounters != null)
            {
                _encounters.EnemyDefeated -= OnEnemyDefeated;
                _encounters.EnemyRemoved -= OnEnemyRemoved;
                _encounters.EncounterStarted -= Sync;
                _encounters.FloorCleared -= OnFloorCleared;
                _encounters.SwarmLeft -= OnSwarmLeft;
            }
            if (_ability != null)
            {
                _ability.Used -= OnAbilityUsed;
                _ability.SkillUsed -= OnSkillUsed;
            }
            if (_hero != null)
            {
                _hero.Damaged -= OnHeroHurt;
                _hero.ArmourKept -= OnArmourKept;
            }
            if (_chests != null)
                _chests.Opened -= OnChestOpened;
            if (_altars != null)
                _altars.Taken -= OnAltarTaken;
            if (_pit != null)
                _pit.Erupted -= OnErupted;
            if (_warden != null)
            {
                _warden.Marked -= _slamDodge.Marked;
                _warden.Slammed -= OnSlammed;
                _warden.SlamTurned -= OnSlamTurned;
            }
        }
    }
}
