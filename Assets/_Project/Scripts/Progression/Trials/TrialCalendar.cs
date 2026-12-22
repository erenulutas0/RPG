using System;
using Cryptforge.Core;

namespace Cryptforge.Progression.Trials
{
    // One day's trial: what a run is begun with and keeps to its end, whatever the clock says meanwhile.
    public sealed class DailyTrial
    {
        // Days since TrialCalendar.Epoch by the phone's own calendar.
        public int Day { get; }
        public TrialKind Kind { get; }
        public TrialObjective Objective { get; }
        // The run's seed: the same offers, chests and horde for everybody that day, and again on every try.
        public int Seed { get; }

        public DailyTrial(int day, TrialKind kind, TrialObjective objective, int seed)
        {
            Day = day;
            Kind = kind ?? throw new ArgumentNullException(nameof(kind));
            Objective = objective;
            Seed = seed;
        }
    }

    // docs/89: which trial a date has. The local calendar date alone decides, with this build's Version: no server, no
    // account, no state. The kinds go round in shuffled blocks, each once a block and never on two days running, and each
    // kind's goals take turns from block to block. Integers only (RunRandom), so every phone draws the same day.
    public static class TrialCalendar
    {
        // Raised when a date must get another trial than an older build gave it (TrialCatalogue's order or numbers changed).
        public const int Version = 1;
        public static readonly DateTime Epoch = new DateTime(2026, 1, 1);

        // The day a moment of the phone's clock falls on; the hour does not matter.
        public static int DayOf(DateTime local) => (local.Date - Epoch).Days;

        // Its date again; false for a day no calendar holds (a damaged file's).
        public static bool TryDate(int day, out DateTime date)
        {
            date = Epoch;
            if (day < (DateTime.MinValue - Epoch).Days || day > (DateTime.MaxValue.Date - Epoch).Days)
                return false;
            date = Epoch.AddDays(day);
            return true;
        }

        public static DailyTrial For(int day)
        {
            int count = TrialCatalogue.All.Count;
            int block = FloorDivide(day, count);
            int index = Order(block)[day - block * count];
            TrialKind kind = TrialCatalogue.All[index];
            // Neighbouring kinds start their turns apart, so a block holds both sorts of goal.
            int goals = kind.Objectives.Count;
            TrialObjective objective = kind.Objectives[(((block + index) % goals) + goals) % goals];
            return new DailyTrial(day, kind, objective, SeedOf(day));
        }

        public static int SeedOf(int day) => RunSeeds.Parse(FormattableString.Invariant($"trial-{Version}-{day}"));

        // A block's order of the kinds. The first two change places where the first would repeat the day before it; that
        // never moves a block's last day, so no block needs to know more than its neighbour's own shuffle.
        private static int[] Order(int block)
        {
            int[] order = Shuffled(block);
            if (order.Length > 2 && order[0] == Shuffled(block - 1)[order.Length - 1])
                (order[0], order[1]) = (order[1], order[0]);
            return order;
        }

        private static int[] Shuffled(int block)
        {
            RunRandom random = RunRandom.Stream(RunSeeds.Parse(FormattableString.Invariant($"trial-block-{Version}-{block}")), 1, 0);
            var order = new int[TrialCatalogue.All.Count];
            for (int i = 0; i < order.Length; i++)
                order[i] = i;
            for (int i = order.Length - 1; i > 0; i--)
            {
                int other = random.NextBelow(i + 1);
                (order[i], order[other]) = (order[other], order[i]);
            }
            return order;
        }

        private static int FloorDivide(int value, int by) => value >= 0 ? value / by : -((-(value + 1)) / by) - 1;
    }
}
