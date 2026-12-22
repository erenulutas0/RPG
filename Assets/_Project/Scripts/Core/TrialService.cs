using System;
using Cryptforge.Combat;
using Cryptforge.Progression.Trials;
using Cryptforge.Save;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // The trial of the day in one scene (docs/89, behind development/daily.txt): the stamps read from their file (TrialStore),
    // today's trial for the map choice, and in a trial's run its goal followed from the moments the run already tells. As the
    // goal is met the day is stamped and paid at once, so nothing that happens to the run after can lose it. It only
    // listens: the run's own part is TrialTwist's.
    [AddComponentMenu("")]
    public sealed class TrialService : MonoBehaviour
    {
        // The phone's clock, or a test's (null: the phone's). Static as ProfileLocation.DirectoryOverride is: it must stand
        // before a scene loads.
        public static Func<DateTime> Clock;

        private CombatSetup _setup;
        private ProfileStore _profiles;
        private TrialStore _store;
        private Health _hero;
        private AbilityController _ability;
        private PitEruptionService _pit;
        private ChestSpawner _chests;
        private bool _watching;

        public TrialStamps Stamps { get; private set; }
        // How far this run is with its trial's goal; null for a run of the player's own.
        public TrialProgress Progress { get; private set; }
        // The gold this run's stamp paid, its milestone's with it; 0 until then, and where the day had its stamp already.
        public int Earned { get; private set; }

        // Today by the phone's calendar, asked anew each time: a map choice left open over midnight shows the new day.
        public DailyTrial Today => TrialCalendar.For(TrialCalendar.DayOf(Clock != null ? Clock() : DateTime.Now));

        // Null, and nothing offered, where a newer build's stamps stand: which days they hold is not known.
        internal static TrialService Attach(CombatSetup setup, ProfileStore profiles)
        {
            var store = new TrialStore(ProfileLocation.Resolve());
            TrialStamps stamps = store.Load();
            foreach (string problem in store.Problems)
                Debug.LogWarning("[Trial] " + problem, setup);
            if (store.IsReadOnly)
                return null;
            TrialService service = setup.gameObject.AddComponent<TrialService>();
            service._setup = setup;
            service._profiles = profiles;
            service._store = store;
            service.Stamps = stamps;
            return service;
        }

        // A launch that finds a stamp's gold still owed: the app was killed between the stamp's file and the profile's. While
        // the profile in hand is one this session could not save, the gold is in it already and the debt waits for the disk.
        internal void SettleDebt()
        {
            if (Stamps.Owed == 0 || _profiles.IsReadOnly || UnsavedProfile.IsHeldFor(_profiles.Directory))
                return;
            int owed = Stamps.Settle(_profiles.Revision);
            if (owed > 0)
                Pay(owed);
            else
                Save();
        }

        // The run's trial followed, before the root's own reactions, so what ends the run is counted first. resumed: a kept
        // climb's part of it.
        internal void Begin(Health hero, AbilityController ability, ClimbStateData.TrialData resumed)
        {
            if (_setup.Trial == null)
                return;
            _hero = hero;
            _ability = ability;
            Progress = new TrialProgress(_setup.Trial.Objective);
            if (resumed != null && resumed.held)
                Progress.Restore(Mathf.Clamp(resumed.value, 0, Progress.Objective.Target), resumed.value >= Progress.Objective.Target);
            Progress.Met += OnMet;
            _setup.Encounters.EnemyDefeated += OnEnemyDefeated;
            _setup.Encounters.FloorCleared += OnFloorCleared;
            _setup.Run.GoldChanged += OnGold;
            _setup.Run.LevelChanged += OnLevel;
            _chests = AchievementService.ChestsOf(gameObject.scene);
            if (_chests != null)
                _chests.Opened += OnChest;
            _watching = true;
            gameObject.AddComponent<TrialHudView>().Initialize(_setup, this);
        }

        internal void WatchPit(PitEruptionService pit)
        {
            if (Progress == null || pit == null)
                return;
            _pit = pit;
            pit.Erupted += OnErupted;
        }

        private bool Live => !_setup.Run.HasEnded;

        private void OnEnemyDefeated(Health enemy)
        {
            // A skill's kills fall inside its cast (AbilityController.Casting), as the achievements read them - but a burn's
            // tick is the burn's.
            if (Live)
                Progress.FoeFelled(_ability.Casting != null && !ReferenceEquals(BurnStatus.Ticking, enemy),
                    _setup.Encounters.IsEliteLeaderOfWave(enemy));
        }

        private void OnErupted()
        {
            if (Live)
                Progress.PitTook(_pit.LastEnemiesKilled);
        }

        private void OnChest(ChestReward reward, Vector3 at)
        {
            if (Live)
                Progress.ChestOpened();
        }

        private void OnGold()
        {
            if (Live)
                Progress.GoldIs(_setup.Run.Gold);
        }

        private void OnLevel()
        {
            if (Live)
                Progress.LevelIs(_setup.Run.Level);
        }

        private void OnFloorCleared()
        {
            if (Live)
                Progress.FloorCleared(_setup.Encounters.FloorNumber, _hero.Current, _hero.Maximum);
        }

        // The stamp first, with what it owes, then the gold (TrialStamps says why in this order).
        private void OnMet()
        {
            int gold = Stamps.Stamp(_setup.Trial, _profiles.Revision);
            if (gold == 0)
                return;
            Earned = gold;
            Save();
            Pay(Stamps.Owed);
        }

        // Into the profile, whose change is saved at once (CombatSetup.SaveProfile). The debt is struck out only once that save
        // is on the disk; until then it stands in the file, and a later launch settles it.
        private void Pay(int gold)
        {
            _setup.Profile.Deposit(gold);
            if (_profiles.IsReadOnly || UnsavedProfile.IsHeldFor(_profiles.Directory))
                return;
            Stamps.Paid();
            Save();
        }

        private void Save()
        {
            if (!_store.Save(Stamps) && _store.Problems.Count > 0)
                Debug.LogWarning("[Trial] " + _store.Problems[_store.Problems.Count - 1], this);
        }

        private void OnDestroy()
        {
            if (!_watching)
                return;
            _setup.Encounters.EnemyDefeated -= OnEnemyDefeated;
            _setup.Encounters.FloorCleared -= OnFloorCleared;
            _setup.Run.GoldChanged -= OnGold;
            _setup.Run.LevelChanged -= OnLevel;
            if (_chests != null)
                _chests.Opened -= OnChest;
            if (_pit != null)
                _pit.Erupted -= OnErupted;
        }
    }
}
