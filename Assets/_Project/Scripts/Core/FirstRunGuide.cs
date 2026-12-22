using System;

namespace Cryptforge.Core
{
    // One frame of the run, as the guidance reads it.
    public struct FirstRunMoment
    {
        // The run's own scaled seconds since the last moment.
        public float Delta;
        // Something else has the player's eyes: the map choice, any choice, the pause, the boss's reveal, a forged skill's
        // toast, an achievement's notice.
        public bool Blocked;
        public bool Ended;
        // Floor units the player has walked by the stick this run.
        public float Walked;
        public bool StaminaOn;
        public float StaminaFraction;
        public bool SkillReady;
        public bool EnemyInReach;
        public int SkillUses;
    }

    // Which one hint a new player sees now (the first-ten-minutes review of 2026-12-17), decided without Unity so a scripted
    // run can hold it:
    //   - how to walk, in the run's first second, until the player has walked a little;
    //   - what the stamina bar is, the first time it runs low (never while stamina is off, as it is today);
    //   - what skill 1 is for, the first time it stands ready with an enemy in its reach, once the run has begun to breathe.
    // One at a time, a pause between two; hidden with its clock held while anything else has the screen; each once a profile;
    // none that the player has already shown to know, and none at all for a returning player (FirstRunRecord).
    public sealed class FirstRunGuide
    {
        public const float MoveFrom = .8f;
        public const float SkillFrom = 5f;
        public const float GapSeconds = 1.5f;
        // A hint learned under the reader's eyes still stands this long, so it never flashes past.
        public const float LeastSeconds = 1.2f;
        public const float MoveSeconds = 10f;
        public const float StaminaSeconds = 6f;
        public const float SkillSeconds = 6f;
        // How far a player who has understood the stick has walked: under a second of the foundry's pace.
        public const float WalkLearned = 2f;
        public const float StaminaLow = .25f;
        public const float StaminaRested = .75f;

        private readonly FirstRunRecord _record;
        private readonly string _skill;
        private float _live;
        private float _wait;

        // The hint whose turn it is (a FirstRunRecord key), and whether it is on the screen in this moment.
        public string Current { get; private set; }
        public bool IsVisible { get; private set; }
        // The current hint's seconds on the screen, and the most it gets.
        public float Elapsed { get; private set; }
        public float Lasts { get; private set; }
        // Whether the guidance has the floor: a hint's turn, or the first one's still to come. An achievement's notice waits.
        public bool Speaks => Current != null || _record.IsOwed(FirstRunRecord.Move);

        public FirstRunGuide(FirstRunRecord record, string abilityId)
        {
            _record = record ?? throw new ArgumentNullException(nameof(record));
            _skill = string.IsNullOrEmpty(abilityId) ? null : FirstRunRecord.SkillKey(abilityId);
        }

        public void Step(in FirstRunMoment now)
        {
            if (!_record.NewPlayer)
                return;
            if (now.Ended)
            {
                Clear();
                return;
            }
            Learn(now);
            IsVisible = !now.Blocked && Current != null;
            if (now.Blocked)
                return;

            _live += now.Delta;
            if (Current != null)
            {
                Elapsed += now.Delta;
                if (Elapsed >= Lasts || (_record.IsLearned(Current) && Elapsed >= LeastSeconds))
                {
                    Clear();
                    _wait = GapSeconds;
                }
                return;
            }
            if (_wait > 0f)
            {
                _wait -= now.Delta;
                return;
            }
            Begin(now);
        }

        private void Learn(in FirstRunMoment now)
        {
            if (now.Walked >= WalkLearned)
                _record.MarkLearned(FirstRunRecord.Move);
            if (_skill != null && now.SkillUses > 0)
                _record.MarkLearned(_skill);
            // Resting is what the stamina hint teaches, so it counts only once the hint has asked for it.
            if (now.StaminaOn && now.StaminaFraction >= StaminaRested && _record.IsShown(FirstRunRecord.Stamina))
                _record.MarkLearned(FirstRunRecord.Stamina);
        }

        private void Begin(in FirstRunMoment now)
        {
            // Walking comes first: nothing else is said until that hint has been given or is not needed.
            if (_record.IsOwed(FirstRunRecord.Move))
            {
                if (_live >= MoveFrom)
                    Show(FirstRunRecord.Move, MoveSeconds);
                return;
            }
            // The bar runs low for a moment; skill 1 stands ready for long.
            if (now.StaminaOn && now.StaminaFraction <= StaminaLow && _record.IsOwed(FirstRunRecord.Stamina))
                Show(FirstRunRecord.Stamina, StaminaSeconds);
            else if (_skill != null && _live >= SkillFrom && now.SkillReady && now.EnemyInReach && _record.IsOwed(_skill))
                Show(_skill, SkillSeconds);
        }

        private void Show(string key, float seconds)
        {
            Current = key;
            Lasts = seconds;
            Elapsed = 0f;
            IsVisible = true;
            _record.MarkShown(key);
        }

        private void Clear()
        {
            Current = null;
            IsVisible = false;
            Elapsed = 0f;
            Lasts = 0f;
        }
    }
}
