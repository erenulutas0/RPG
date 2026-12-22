using System;

namespace Cryptforge.Progression.Trials
{
    // docs/89: how far a run is with its trial's goal. Told the run's moments by the scene (TrialService); it changes nothing.
    // Once met it stays met, whatever the run does after - it falls, or spends the gold.
    public sealed class TrialProgress
    {
        // The map every goal is read on; what a deeper floor adds to a count counts too.
        private const int Foundry = 1;

        public TrialObjective Objective { get; }
        // What the goal counts so far, never above its target; a cleared-map goal counts nothing until it is met.
        public int Value { get; private set; }
        public bool IsMet { get; private set; }
        // Whether the goal has a count worth showing beside it.
        public bool Counts => Objective.Goal != TrialGoal.ClearFoundry && Objective.Goal != TrialGoal.ClearHealthy && Objective.Target > 1;

        // Value or IsMet changed.
        public event Action Changed;
        // Once, as the goal is met; never for a progress set back already met.
        public event Action Met;

        public TrialProgress(TrialObjective objective)
        {
            Objective = objective;
        }

        public void FoeFelled(bool bySkill, bool captain)
        {
            switch (Objective.Goal)
            {
                case TrialGoal.FellFoes:
                    Add(1);
                    break;
                case TrialGoal.SkillFoes:
                    Add(bySkill ? 1 : 0);
                    break;
                case TrialGoal.FellCaptains:
                    Add(captain ? 1 : 0);
                    break;
            }
        }

        public void PitTook(int foes)
        {
            if (Objective.Goal == TrialGoal.PitFoes)
                Add(foes);
        }

        public void ChestOpened()
        {
            if (Objective.Goal == TrialGoal.OpenChests)
                Add(1);
        }

        public void GoldIs(int gold)
        {
            if (Objective.Goal == TrialGoal.GatherGold)
                Reach(gold);
        }

        public void LevelIs(int level)
        {
            if (Objective.Goal == TrialGoal.ReachLevel)
                Reach(level);
        }

        // A floor cleared with this much health left of its maximum.
        public void FloorCleared(int floorNumber, float health, float maximum)
        {
            if (floorNumber != Foundry)
                return;
            if (Objective.Goal == TrialGoal.ClearFoundry || (Objective.Goal == TrialGoal.ClearHealthy && health * 100f >= maximum * Objective.Target))
                Reach(Objective.Target);
        }

        // A climb gone on with after a kill (docs/75): its count and whether it was met, as the gate kept them.
        public void Restore(int value, bool met)
        {
            if (value < 0 || value > Objective.Target || met != (value == Objective.Target))
                throw new ArgumentOutOfRangeException(nameof(value), "a trial's progress that is no run's");
            Value = value;
            IsMet = met;
        }

        private void Add(int count)
        {
            if (count > 0)
                Reach(Value + Math.Min(count, Objective.Target));
        }

        private void Reach(int value)
        {
            value = Math.Min(value, Objective.Target);
            if (IsMet || value <= Value)
                return;
            Value = value;
            IsMet = value == Objective.Target;
            Changed?.Invoke();
            if (IsMet)
                Met?.Invoke();
        }
    }
}
