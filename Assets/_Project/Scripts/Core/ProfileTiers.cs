using System;
using Cryptforge.Progression;

namespace Cryptforge.Core
{
    // The profile's difficulty tiers (docs/54 sections 8 and 21): each tier's record - the deepest floor a run on it has
    // cleared, and whether a run on it has walked out of the Descent - and the tier chosen for the next run. A tier opens
    // once the Descent is completed on the tier below (Forged is always open); a deeper map start on a tier opens once a
    // run on that tier has reached it (MapUnlock with the tier's own record). PlayerProfile raises Changed once per change;
    // Restore repairs a damaged save instead of rejecting it, as ProfileGear does.
    public sealed class ProfileTiers
    {
        private readonly int[] _deepest = new int[DifficultyTiers.Count];
        private readonly bool[] _completed = new bool[DifficultyTiers.Count];
        // docs/71 13.7: the placed chain's own record (development/floors-4-5.txt: the Choir of Gears floor 4, the Ashen
        // Observatory floor 5, the finale floor 6), in its own numbering. The shipped record above never holds the new
        // floors (DescentStart.ShippedRecordOf), so its floor 4 is always the finale; this one never feeds a shipped reader.
        private readonly int[] _placedDeepest = new int[DifficultyTiers.Count];

        // The tier the next run is played on; always an open one.
        public DifficultyTier Selected { get; private set; }

        public int DeepestFloorCleared(DifficultyTier tier) => _deepest[Index(tier)];

        // The deepest floor cleared on the tier in the chain's numbering: as shipped the record above; with the new floors
        // placed the placed record, or the shipped record's floors 1-3 (the same floors on both chains) when deeper - never
        // the shipped finale, which is no clear of the Choir of Gears.
        public int DeepestFloorCleared(DifficultyTier tier, bool floorsPlaced)
        {
            int i = Index(tier);
            if (!floorsPlaced)
                return _deepest[i];
            return Math.Max(_placedDeepest[i], Math.Min(_deepest[i], DescentStart.DeepestStart));
        }

        public bool HasCompleted(DifficultyTier tier) => _completed[Index(tier)];

        // Forged always; another tier once the Descent is completed on the one below it.
        public bool IsOpen(DifficultyTier tier) =>
            !DifficultyTiers.TryBelow(tier, out DifficultyTier below) || HasCompleted(below);

        // Whether a map may start a run on this tier: the tier open, and the floor reached on it (MapUnlock).
        public bool IsMapOpen(int floorNumber, DifficultyTier tier) => IsMapOpen(floorNumber, tier, false);

        // The same with the new floors placed (docs/71 M3's switch: floors 4 and 5 are starts) or not.
        public bool IsMapOpen(int floorNumber, DifficultyTier tier, bool floorsPlaced) =>
            IsOpen(tier) && MapUnlock.IsOpen(floorNumber, DeepestFloorCleared(tier, floorsPlaced), floorsPlaced);

        // The tiers completed in order, counted: 0 none, 1 Forged, 2 Tempered, ... (version 4's highestTierCompleted).
        public int CompletedInOrder
        {
            get
            {
                int count = 0;
                while (count < DifficultyTiers.Count && _completed[count])
                    count++;
                return count;
            }
        }

        // ---- Changes: PlayerProfile calls these and raises Changed when one returns true. ----

        internal bool RecordFloorCleared(DifficultyTier tier, int floorNumber) => RecordFloorCleared(tier, floorNumber, false);

        // A floor cleared on the chain: the shipped record takes the floor's shipped equivalent (DescentStart.
        // ShippedRecordOf), the placed record the floor itself with the new floors placed.
        internal bool RecordFloorCleared(DifficultyTier tier, int floorNumber, bool floorsPlaced)
        {
            int i = Index(tier);
            bool changed = false;
            int shipped = DescentStart.ShippedRecordOf(floorNumber, floorsPlaced);
            if (shipped > _deepest[i])
            {
                _deepest[i] = shipped;
                changed = true;
            }
            if (floorsPlaced && floorNumber > _placedDeepest[i])
            {
                _placedDeepest[i] = floorNumber;
                changed = true;
            }
            return changed;
        }

        internal bool RecordCompleted(DifficultyTier tier) => RecordCompleted(tier, false);

        // The climb walked out of on the chain: the tier completed, the shipped record at its finale and, with the new floors
        // placed, the placed record at its own.
        internal bool RecordCompleted(DifficultyTier tier, bool floorsPlaced)
        {
            int i = Index(tier);
            bool changed = !_completed[i] || _deepest[i] < DescentStart.FinaleFloor ||
                           (floorsPlaced && _placedDeepest[i] < DescentStart.PlacedFinaleFloor);
            _completed[i] = true;
            _deepest[i] = Math.Max(_deepest[i], DescentStart.FinaleFloor);
            if (floorsPlaced)
                _placedDeepest[i] = Math.Max(_placedDeepest[i], DescentStart.PlacedFinaleFloor);
            return changed;
        }

        internal bool Select(DifficultyTier tier)
        {
            if (!IsOpen(tier) || tier == Selected)
                return false;
            Selected = tier;
            return true;
        }

        // Every run before the tiers was a Forged run: the profile's own depth record (PlayerProfile.DeepestFloorCleared)
        // is Forged's at the least, and a record through the finale completed it. Both records are the shipped chain's
        // (a clear on the placed chain writes its shipped equivalent, DescentStart.ShippedRecordOf), so their floor 4 is the
        // finale; the placed record's own finale (floor 6) is read through the same body.
        internal void Reconcile(int deepestFloorCleared)
        {
            if (deepestFloorCleared > _deepest[0])
                _deepest[0] = deepestFloorCleared;
            if (DescentStart.CompletesClimb(_deepest[0], false) || DescentStart.CompletesClimb(_placedDeepest[0], true))
                _completed[0] = true;
        }

        private static int Index(DifficultyTier tier)
        {
            if (!DifficultyTiers.IsDefined((int)tier))
                throw new ArgumentOutOfRangeException(nameof(tier));
            return (int)tier;
        }

        // ---- The save. ----

        public TierSnapshot Snapshot()
        {
            var snapshot = new TierSnapshot
            {
                Records = new TierRecord[DifficultyTiers.Count],
                SelectedTier = (int)Selected,
                CompletedInOrder = CompletedInOrder
            };
            for (int i = 0; i < DifficultyTiers.Count; i++)
                snapshot.Records[i] = new TierRecord
                {
                    Tier = DifficultyTiers.Id((DifficultyTier)i), DeepestFloorCleared = _deepest[i], Completed = _completed[i],
                    PlacedDeepestFloorCleared = _placedDeepest[i]
                };
            return snapshot;
        }

        // Rebuilds the tiers from a save, repairing what is damaged: unknown or empty tier ids dropped, a repeated tier's
        // later records dropped (the first wins), negative depths zeroed (the placed chain's too), a completed tier raised to
        // the shipped finale (the placed record stays as recorded: a shipped walk-out cleared no new floor); a tier that
        // is not open (the one below it not completed) keeps no record, so a damaged save never opens what was not earned;
        // a chosen tier that is unknown or not open falls back to Forged. profileDeepest is the profile's own depth record
        // (PlayerProfile.DeepestFloorCleared), Forged's at the least (Reconcile). Never throws.
        public static ProfileTiers Restore(TierSnapshot snapshot, int profileDeepest = 0)
        {
            var tiers = new ProfileTiers();
            if (snapshot == null)
            {
                tiers.Reconcile(profileDeepest);
                return tiers;
            }
            var seen = new bool[DifficultyTiers.Count];
            if (snapshot.Records != null)
            {
                foreach (TierRecord record in snapshot.Records)
                {
                    if (record == null || !DifficultyTiers.TryParse(record.Tier, out DifficultyTier tier) || seen[(int)tier])
                        continue;
                    seen[(int)tier] = true;
                    tiers._deepest[(int)tier] = Math.Max(0, record.DeepestFloorCleared);
                    tiers._completed[(int)tier] = record.Completed;
                    tiers._placedDeepest[(int)tier] = Math.Max(0, record.PlacedDeepestFloorCleared);
                }
            }
            tiers.Reconcile(profileDeepest);
            for (int i = 0; i < DifficultyTiers.Count; i++)
            {
                if (!tiers.IsOpen((DifficultyTier)i))
                {
                    tiers._deepest[i] = 0;
                    tiers._completed[i] = false;
                    tiers._placedDeepest[i] = 0;
                }
                else if (tiers._completed[i])
                {
                    tiers._deepest[i] = Math.Max(tiers._deepest[i], DescentStart.FinaleFloor);
                }
            }
            if (DifficultyTiers.IsDefined(snapshot.SelectedTier) && tiers.IsOpen((DifficultyTier)snapshot.SelectedTier))
                tiers.Selected = (DifficultyTier)snapshot.SelectedTier;
            return tiers;
        }
    }

    // The tiers as plain values, as the save holds them and before ProfileTiers.Restore has repaired them. Nothing here is
    // trusted.
    public sealed class TierSnapshot
    {
        public TierRecord[] Records = new TierRecord[0];
        public int SelectedTier;
        // Written for a reader's eye (ProfileSaveData.highestTierCompleted); Restore reads the records alone.
        public int CompletedInOrder;
    }

    // One tier's record: its id (DifficultyTiers.Id), the deepest floor cleared on it and whether its Descent was completed;
    // and the deepest floor cleared on it with the new floors placed (docs/71 13.7, 0 on every shipped profile).
    public sealed class TierRecord
    {
        public string Tier;
        public int DeepestFloorCleared;
        public bool Completed;
        public int PlacedDeepestFloorCleared;
    }
}
