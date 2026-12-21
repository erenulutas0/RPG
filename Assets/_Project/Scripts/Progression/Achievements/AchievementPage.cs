using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Achievements
{
    // How a row of the achievements page stands, in the order the page lists them.
    public enum AchievementRowState
    {
        // Earned and not looked at before this opening.
        New = 0,
        InProgress = 1,
        Locked = 2,
        // Hidden and not earned: neither name nor condition is told.
        Hidden = 3,
        Earned = 4
    }

    public sealed class AchievementRow
    {
        public string Id;
        public string HeroId;
        public AchievementTier Tier;
        public AchievementRowState State;
        // The best run's count and what it takes; a Threshold of 0 is a row without a bar.
        public long Value;
        public long Threshold;
        // The run that earned it (0: not known), and whether that is the last one played.
        public long Run;
        public bool ThisRun;

        public bool IsEarned => State == AchievementRowState.New || State == AchievementRowState.Earned;
        public bool HasBar => Threshold > 0;
        public float Fill => Threshold > 0 ? Math.Min(1f, Math.Max(0f, Value / (float)Threshold)) : 0f;
    }

    // One filter of the page: a hero, or the achievements of any hero (HeroId null).
    public readonly struct AchievementChip
    {
        public readonly string HeroId;
        public readonly int Earned;
        public readonly int Total;

        public AchievementChip(string heroId, int earned, int total)
        {
            HeroId = heroId;
            Earned = earned;
            Total = total;
        }
    }

    // The achievements page over the engine, one opening of it (ArtDirection 2026-12-17 achievements-ui): only the heroes
    // the player can play and only what the scene can grant (AchievementLive), so the totals are what can be earned. A row
    // shown as new is marked seen as its list is first shown and stays new until the page is opened again.
    public sealed class AchievementPage
    {
        // A bar under this is not worth its line: "1 / 2" says less than the condition above it.
        public const int LeastBar = 3;

        private readonly AchievementEngine _engine;
        private readonly List<AchievementDefinition> _definitions;
        private readonly List<AchievementChip> _chips = new List<AchievementChip>();
        private readonly Dictionary<string, List<AchievementRow>> _shown = new Dictionary<string, List<AchievementRow>>(StringComparer.Ordinal);

        public IReadOnlyList<AchievementChip> Chips => _chips;
        public int Earned { get; }
        public int Total => _definitions.Count;
        // Earned in the last run played.
        public int ThisRun { get; }

        // heroIds: the heroes the player can play, in the roster's order.
        public AchievementPage(AchievementEngine engine, IReadOnlyList<string> heroIds)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            var heroes = new List<string>(heroIds ?? Array.Empty<string>());
            _definitions = AchievementLive.For(heroes);
            foreach (string hero in heroes)
                AddChip(hero);
            AddChip(null);
            foreach (AchievementDefinition d in _definitions)
            {
                if (!engine.IsGranted(d.Id))
                    continue;
                Earned++;
                if (IsThisRun(d.Id))
                    ThisRun++;
            }
        }

        // How many earned ones wait to be looked at (the plate's dot).
        public static int Unseen(AchievementEngine engine, IReadOnlyList<string> heroIds)
        {
            int unseen = 0;
            foreach (AchievementDefinition d in AchievementLive.For(new List<string>(heroIds ?? Array.Empty<string>())))
                unseen += engine.IsNew(d.Id) ? 1 : 0;
            return unseen;
        }

        // The filter an opening starts on: the hero in the forge, or the first one with something new when that hero has
        // nothing new to show.
        public int StartChip(string heroId)
        {
            int start = _chips.FindIndex(c => c.HeroId == heroId);
            if (start < 0)
                start = 0;
            if (HasNew(_chips[start].HeroId))
                return start;
            for (int i = 0; i < _chips.Count; i++)
            {
                if (HasNew(_chips[i].HeroId))
                    return i;
            }
            return start;
        }

        public bool HasNew(string heroId) => _definitions.Exists(d => d.HeroId == heroId && _engine.IsNew(d.Id));

        // The rows of one filter: new, in progress (the closest first), locked, hidden, earned (the latest first).
        public IReadOnlyList<AchievementRow> Rows(string heroId)
        {
            string key = heroId ?? string.Empty;
            if (_shown.TryGetValue(key, out List<AchievementRow> rows))
                return rows;
            rows = new List<AchievementRow>();
            foreach (AchievementDefinition d in _definitions)
            {
                if (d.HeroId == heroId)
                    rows.Add(Row(d));
            }
            var order = new Dictionary<AchievementRow, int>();
            for (int i = 0; i < rows.Count; i++)
                order.Add(rows[i], i);
            rows.Sort((a, b) => Compare(a, b, order));
            foreach (AchievementRow row in rows)
            {
                if (row.State == AchievementRowState.New)
                    _engine.MarkSeen(row.Id);
            }
            _shown.Add(key, rows);
            return rows;
        }

        private static int Compare(AchievementRow a, AchievementRow b, Dictionary<AchievementRow, int> order)
        {
            int by = a.State.CompareTo(b.State);
            if (by == 0 && a.State == AchievementRowState.InProgress)
                by = b.Fill.CompareTo(a.Fill);
            if (by == 0 && a.IsEarned)
                by = b.Run.CompareTo(a.Run);
            return by != 0 ? by : order[a].CompareTo(order[b]);
        }

        private AchievementRow Row(AchievementDefinition d)
        {
            var row = new AchievementRow { Id = d.Id, HeroId = d.HeroId, Tier = d.Tier };
            if (_engine.IsGranted(d.Id))
            {
                row.State = _engine.IsNew(d.Id) ? AchievementRowState.New : AchievementRowState.Earned;
                row.Run = _engine.GrantedInRun(d.Id);
                row.ThisRun = IsThisRun(d.Id);
                return row;
            }
            if (d.Hidden)
            {
                row.State = AchievementRowState.Hidden;
                return row;
            }
            row.State = AchievementRowState.Locked;
            if (_engine.TryProgress(d.Id, out long best, out long threshold) && threshold >= LeastBar && best > 0)
            {
                row.State = AchievementRowState.InProgress;
                // The count can be reached with another condition unmet; the bar never says more than what it takes.
                row.Value = Math.Min(best, threshold);
                row.Threshold = threshold;
            }
            return row;
        }

        private bool IsThisRun(string id) => _engine.RunNumber > 0 && _engine.GrantedInRun(id) == _engine.RunNumber;

        private void AddChip(string heroId)
        {
            int total = 0, earned = 0;
            foreach (AchievementDefinition d in _definitions)
            {
                if (d.HeroId != heroId)
                    continue;
                total++;
                earned += _engine.IsGranted(d.Id) ? 1 : 0;
            }
            // A hero docs/44 wrote no achievements for (the Beaconkeeper) has no filter.
            if (total > 0)
                _chips.Add(new AchievementChip(heroId, earned, total));
        }
    }
}
