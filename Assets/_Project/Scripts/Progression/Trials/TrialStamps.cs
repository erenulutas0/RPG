using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Trials
{
    // One day's stamp: the day and the kind met on it.
    public readonly struct TrialStamp
    {
        public int Day { get; }
        public string KindId { get; }

        public TrialStamp(int day, string kindId)
        {
            Day = day;
            KindId = kindId ?? string.Empty;
        }
    }

    // What the trials pay (docs/89): a day's goal once, and a milestone as the stamps reach its count.
    public static class TrialReward
    {
        // About an eighth of a careful run's 513 gold (docs/79).
        public const int Daily = 60;

        public readonly struct Milestone
        {
            public int Stamps { get; }
            public int Gold { get; }

            public Milestone(int stamps, int gold)
            {
                Stamps = stamps;
                Gold = gold;
            }
        }

        private static readonly Milestone[] Steps =
        {
            new Milestone(3, 100), new Milestone(7, 150), new Milestone(15, 250), new Milestone(30, 400),
            new Milestone(60, 500), new Milestone(100, 500)
        };

        public static IReadOnlyList<Milestone> Milestones => Steps;

        // What the milestone at exactly this many stamps pays; 0 at any other count.
        public static int AtCount(int stamps)
        {
            for (int i = 0; i < Steps.Length; i++)
                if (Steps[i].Stamps == stamps)
                    return Steps[i].Gold;
            return 0;
        }

        // How many milestones a count has reached: the page's metal (TrialStampsView).
        public static int Reached(int stamps)
        {
            int reached = 0;
            while (reached < Steps.Length && Steps[reached].Stamps <= stamps)
                reached++;
            return reached;
        }
    }

    // docs/89: the stamps earned, one a day, only ever growing, and the gold a stamp still owes the profile.
    //
    // The clock is never judged. A stamp is a fact about its date: a date that has one pays nothing again, however the clock
    // came back to it, and any other date is open, however far off the clock once stood - so neither a wrong clock put right
    // nor a flight across time zones shuts an honest player out.
    //
    // The stamp and the profile's gold are two files. The stamp is written first with what it owes (Owed) and the profile's
    // revision on the disk then; the profile is paid; the debt is struck out. A launch that finds a debt asks whether a
    // later profile landed (Settle): if one did, the gold is in it.
    public sealed class TrialStamps
    {
        private readonly List<TrialStamp> _stamps = new List<TrialStamp>();
        private readonly HashSet<int> _days = new HashSet<int>();

        // In the order they were earned.
        public IReadOnlyList<TrialStamp> All => _stamps;
        public int Count => _stamps.Count;
        public int Owed { get; private set; }
        public int OwedAtRevision { get; private set; }

        public bool Has(int day) => _days.Contains(day);

        // The day's goal met. The gold it owes now, its milestone's with it; 0 where the day has its stamp already.
        public int Stamp(DailyTrial trial, int profileRevision)
        {
            if (trial == null)
                throw new ArgumentNullException(nameof(trial));
            if (!_days.Add(trial.Day))
                return 0;
            _stamps.Add(new TrialStamp(trial.Day, trial.Kind.Id));
            int gold = TrialReward.Daily + TrialReward.AtCount(_stamps.Count);
            Owed += gold;
            OwedAtRevision = profileRevision;
            return gold;
        }

        // The debt is paid and the profile holding it was written.
        public void Paid()
        {
            Owed = 0;
            OwedAtRevision = 0;
        }

        // What a launch still has to pay for a debt found in the file: all of it where the profile on the disk is no newer
        // than the one the stamp was earned on, nothing where a later one landed (the debt is struck out here then).
        public int Settle(int profileRevision)
        {
            if (Owed > 0 && profileRevision > OwedAtRevision)
                Paid();
            return Owed;
        }

        // From a file: days twice in it count once, a debt below 0 is none.
        public static TrialStamps From(IEnumerable<TrialStamp> stamps, int owed, int owedAtRevision)
        {
            var made = new TrialStamps();
            if (stamps != null)
            {
                foreach (TrialStamp stamp in stamps)
                {
                    if (made._days.Add(stamp.Day))
                        made._stamps.Add(stamp);
                }
            }
            made.Owed = Math.Max(0, owed);
            made.OwedAtRevision = made.Owed > 0 ? owedAtRevision : 0;
            return made;
        }
    }
}
