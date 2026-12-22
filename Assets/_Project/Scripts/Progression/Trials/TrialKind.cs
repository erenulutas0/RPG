using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Trials
{
    // docs/89, the trial of the day: what one asks of its run. Each is read from moments the game already tells
    // (TrialProgress) and each can be met on the first map.
    public enum TrialGoal
    {
        // The Foundry's rooms walked, its gate boss felled and its gate passed.
        ClearFoundry = 0,
        // The same with this share of the hero's health or more left, in percent.
        ClearHealthy = 1,
        FellFoes = 2,
        // Felled inside the hero's first skill.
        SkillFoes = 3,
        // Taken by the Foundry pit's spills.
        PitFoes = 4,
        // The elite rooms' leaders.
        FellCaptains = 5,
        // The run's gold in hand, whatever became of it after.
        GatherGold = 6,
        ReachLevel = 7,
        OpenChests = 8
    }

    // One goal with its number.
    public readonly struct TrialObjective : IEquatable<TrialObjective>
    {
        public TrialGoal Goal { get; }
        public int Target { get; }

        public TrialObjective(TrialGoal goal, int target)
        {
            if (target < 1)
                throw new ArgumentOutOfRangeException(nameof(target));
            Goal = goal;
            Target = target;
        }

        public bool Equals(TrialObjective other) => Goal == other.Goal && Target == other.Target;
        public override bool Equals(object other) => other is TrialObjective objective && Equals(objective);
        public override int GetHashCode() => (int)Goal * 397 ^ Target;
    }

    // One line of a trial's twist: a modifier on a stat the run already has (HeroStats' or a weapon's), so no trial needs a
    // combat rule of its own.
    public readonly struct TrialLine
    {
        public UpgradeStat Stat { get; }
        public StatModifier Modifier { get; }

        public TrialLine(UpgradeStat stat, ModifierOperation operation, float amount)
        {
            Stat = stat;
            Modifier = new StatModifier(operation, amount);
        }
    }

    // A kind of trial: who plays it and with what, how the run is bent, and the goals it takes in turn. The hero and the
    // weapon are lent for the run, owned or not. Data only; TrialCatalogue holds them all.
    public sealed class TrialKind
    {
        public string Id { get; }
        public string HeroId { get; }
        // The weapon the hero starts with in place of its own; null for its own.
        public string WeaponId { get; }
        public IReadOnlyList<TrialLine> Lines { get; }
        // The second map's own modifier (Cursed Gold) stands on the first map too.
        public bool CursesFirstFloor { get; }
        public IReadOnlyList<TrialObjective> Objectives { get; }

        internal TrialKind(string id, string heroId, string weaponId, bool cursesFirstFloor, TrialLine[] lines,
            params TrialObjective[] objectives)
        {
            Id = id;
            HeroId = heroId;
            WeaponId = weaponId;
            CursesFirstFloor = cursesFirstFloor;
            Lines = lines ?? new TrialLine[0];
            Objectives = objectives;
        }
    }
}
