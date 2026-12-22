using Cryptforge.Content;
using Cryptforge.Progression;
using Cryptforge.Progression.Trials;
using Cryptforge.Save;
using UnityEngine;

namespace Cryptforge.Core
{
    // The trial of the day's part of the scene (docs/89, development/daily.txt; nothing here without it). A trial is a run like
    // any other on the first map, but for what it is begun with: the day's seed, a hero and a weapon lent for the run, the
    // twist's lines on the stats (TrialTwist) and, for one kind, the second map's modifier on the first. Everything a run
    // gives it gives too - gold, loot, cleared floors, unlocks, achievements: its foes and floors are the real ones.
    public sealed partial class CombatSetup
    {
        // The stamps and today's trial; null without the switch, or where a newer build's stamps stand (TrialStore.IsReadOnly).
        public TrialService Trials { get; private set; }
        // The trial this run is, from its first moment to its last whatever the clock says; null for a run of the player's own.
        public DailyTrial Trial { get; private set; }

        private void StartTrials(DailyTrial requested)
        {
            if (!DevelopmentStart.Daily())
                return;
            Trials = TrialService.Attach(this, _profileStore);
            if (Trials == null || requested == null)
                return;
            if (CanLend(requested.Kind))
                Trial = requested;
            else
                Debug.LogWarning($"[Trial] {requested.Kind.Id} lends what this scene has not: a run of the player's own starts.", this);
        }

        // The day's trial tapped on the map choice (MapChoiceView.Trial): the scene loads again with it, as for a deeper map.
        // Once only, and only while the choice is open. The trial is the one shown, even where midnight has passed since.
        public bool StartTrial(DailyTrial trial)
        {
            if (trial == null || Trials == null || !IsChoosingMap || _restarting || !CanLend(trial.Kind))
                return false;
            IsChoosingMap = false;
            RunStartRequest.SetTrial(trial);
            RestartRun();
            return true;
        }

        private bool CanLend(TrialKind kind)
        {
            HeroDefinition hero = LentHero(kind.HeroId);
            return hero != null && hero.Id == kind.HeroId && (kind.WeaponId == null || LentWeapon(kind) != null);
        }

        private HeroDefinition LentHero(string heroId) => ChooseHero(heroId, true);

        private WeaponDefinition LentWeapon(DailyTrial trial) => trial == null ? null : LentWeapon(trial.Kind);

        private WeaponDefinition LentWeapon(TrialKind kind)
        {
            if (kind.WeaponId == null)
                return null;
            foreach (WeaponDefinition weapon in AllWeapons())
            {
                if (weapon != null && weapon.Id == kind.WeaponId)
                    return weapon;
            }
            return null;
        }

        // Before the encounter enters its first floor.
        private void CurseTheFirstFloor()
        {
            if (Trial == null || !Trial.Kind.CursesFirstFloor)
                return;
            _encounters.FirstFloorModifier = _encounters.FindModifier(TrialCatalogue.CursedGold);
            if (_encounters.FirstFloorModifier == null)
                Debug.LogError($"[Trial] no floor carries {TrialCatalogue.CursedGold}: {Trial.Kind.Id} plays without it.", this);
        }

        // ---- A climb kept at a gate (docs/75). ----

        private ClimbStateData.TrialData CaptureTrial()
        {
            if (Trial == null)
                return new ClimbStateData.TrialData();
            TrialProgress progress = Trials.Progress;
            return new ClimbStateData.TrialData
            {
                held = true,
                day = Trial.Day,
                kindId = Trial.Kind.Id,
                goal = (int)Trial.Objective.Goal,
                target = Trial.Objective.Target,
                value = progress.Value,
                met = progress.IsMet
            };
        }

        // Sets the trial a checkpoint's climb is, or says why it cannot go on; null and no trial for a run of the player's own.
        private string ResumeTrial(ClimbStateData.TrialData data, RunCheckpoint checkpoint)
        {
            if (data == null || !data.held)
                return null;
            if (Trials == null)
                return "it is a trial of the day, which is switched off";
            TrialKind kind = TrialCatalogue.Find(data.kindId);
            if (kind == null || kind.HeroId != checkpoint.HeroId || !System.Enum.IsDefined(typeof(TrialGoal), data.goal) || data.target < 1 || !CanLend(kind))
                return $"its trial '{data.kindId}' is not this build's";
            Trial = new DailyTrial(data.day, kind, new TrialObjective((TrialGoal)data.goal, data.target), checkpoint.Seed);
            return null;
        }
    }
}
