using System;

namespace Cryptforge.Core
{
    // Temporary per-run progression. Nothing here is persisted; a new Play session starts at zero.
    public sealed partial class RunState
    {
        private readonly int _experiencePerLevel;
        private readonly int _experienceGrowth;
        private readonly float _atRiskGoldLoss;

        public int Experience { get; private set; }
        public int Level { get; private set; }
        // The run's seed: every drawn offer is a function of it, the offer's index and the eligible pool (RunRandom).
        public int Seed { get; }
        public int BonusUpgrades { get; private set; }
        public int UpgradesApplied { get; private set; }
        public int PendingUpgrades => Level + BonusUpgrades - UpgradesApplied;
        public int ExperienceForCurrentLevel => ThresholdFor(Level);
        public int ExperienceForNextLevel => ThresholdFor(Level + 1);
        public RunOutcome Outcome { get; private set; }
        public bool HasEnded => Outcome != RunOutcome.None;

        // Gold earned since the last floor checkpoint is unsecured; a defeat loses a fraction of it.
        public int Gold { get; private set; }
        public int SecuredGold { get; private set; }
        public int UnsecuredGold => Gold - SecuredGold;
        public int GoldBanked { get; private set; }
        public int GoldLost { get; private set; }

        public event Action ExperienceChanged;
        public event Action LevelChanged;
        public event Action PendingUpgradesChanged;
        public event Action GoldChanged;
        public event Action Ended;
        // Raised once as the run ends, before its outcome is set and so before Ended (docs/71 15.8): whoever keeps an account
        // of something still running - a gate boss's fight, a floor rule's toll or tide - closes it here, so the run's
        // telemetry (which closes on Ended) hears it before run_end. HasEnded still reads false inside it; an End called
        // from inside it is ignored.
        public event Action Ending;
        private bool _ending;

        // The first level costs experiencePerLevel and each later level costs experienceGrowth more than the one before,
        // so packs of small kills keep level-ups spread over the Descent. A growth of zero keeps thresholds linear.
        public RunState(int experiencePerLevel, float atRiskGoldLoss = 0.5f, int experienceGrowth = 0, int seed = 0)
        {
            if (experiencePerLevel < 1)
                throw new ArgumentOutOfRangeException(nameof(experiencePerLevel));
            if (float.IsNaN(atRiskGoldLoss) || atRiskGoldLoss < 0f || atRiskGoldLoss > 1f)
                throw new ArgumentOutOfRangeException(nameof(atRiskGoldLoss));
            if (experienceGrowth < 0)
                throw new ArgumentOutOfRangeException(nameof(experienceGrowth));

            _experiencePerLevel = experiencePerLevel;
            _experienceGrowth = experienceGrowth;
            _atRiskGoldLoss = atRiskGoldLoss;
            Seed = seed;
        }

        // Total experience for level n: n × perLevel + growth × n(n − 1) / 2.
        private int ThresholdFor(int level) => level * _experiencePerLevel + _experienceGrowth * level * (level - 1) / 2;

        // The total experience at which the run reaches the given level (0 for level 0 or less).
        public int ExperienceToReach(int level) => level <= 0 ? 0 : ThresholdFor(level);

        public void AddGold(int amount)
        {
            if (amount < 0)
                throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount == 0 || HasEnded)
                return;

            Gold += amount;
            GoldChanged?.Invoke();
        }

        // Called when the player descends past a checkpoint: everything earned so far becomes safe.
        public void SecureGold()
        {
            if (HasEnded || UnsecuredGold == 0)
                return;

            SecuredGold = Gold;
            GoldChanged?.Invoke();
        }

        public void AddExperience(int amount)
        {
            if (amount < 0)
                throw new ArgumentOutOfRangeException(nameof(amount));
            // An ended run is final: late rewards cannot reopen progression behind the result screen.
            if (amount == 0 || HasEnded)
                return;

            Experience += amount;
            int level = Level;
            while (Experience >= ThresholdFor(level + 1))
                level++;
            bool levelled = level != Level;
            // Level is updated before callbacks so listeners always read a consistent threshold.
            Level = level;
            ExperienceChanged?.Invoke();
            if (!levelled)
                return;

            LevelChanged?.Invoke();
            PendingUpgradesChanged?.Invoke();
        }

        // An upgrade choice earned outside levelling, such as the forge's Temper.
        public void GrantBonusUpgrade()
        {
            if (HasEnded)
                return;

            BonusUpgrades++;
            PendingUpgradesChanged?.Invoke();
        }

        public void RecordUpgradeApplied()
        {
            if (PendingUpgrades <= 0)
                throw new InvalidOperationException("No pending upgrade to apply.");

            UpgradesApplied++;
        }

        public void End(RunOutcome outcome)
        {
            if (outcome == RunOutcome.None)
                throw new ArgumentOutOfRangeException(nameof(outcome));
            if (HasEnded || _ending)
                return;

            _ending = true;
            Ending?.Invoke();
            _ending = false;
            // Rounded down so a defeat never loses more than the configured fraction.
            GoldLost = outcome == RunOutcome.Defeat ? (int)Math.Floor(UnsecuredGold * (double)_atRiskGoldLoss) : 0;
            GoldBanked = Gold - GoldLost;
            Outcome = outcome;
            Ended?.Invoke();
        }
    }
}
