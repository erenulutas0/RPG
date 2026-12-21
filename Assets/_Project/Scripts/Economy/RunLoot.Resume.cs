using System;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Economy
{
    // docs/75 section 10: the satchel at the gate - the loot stream's index, what the gates secured, the first boss's armour
    // still owed, the floor whose clear was rolled last (the gate the bank's ledger knows) and the items dropped so far, for
    // the result screen (each is in the profile already, RunBank) - set back before anything drops. Nothing is unsecured at
    // a gate: the Descend secured it.
    public sealed partial class RunLoot
    {
        internal void CaptureClimb(ClimbStateData state)
        {
            if (HasUnsecured())
                throw new InvalidOperationException("Loot is unsecured: a checkpoint is written after the gate's Secure.");
            state.lootMoments = _moments;
            state.securedMaterials = (int[])_securedMaterials.Clone();
            state.securedBoosters = (int[])_securedBoosters.Clone();
            state.lootGiftOwed = _giftOwed;
            state.lootLastFloorCleared = LastFloorCleared;
            state.lootItems = new ClimbStateData.ItemData[_itemDrops.Count];
            for (int i = 0; i < _itemDrops.Count; i++)
            {
                ItemDrop item = _itemDrops[i];
                var data = new ClimbStateData.ItemData
                {
                    moment = _itemMoments[i], itemId = item.ItemId, displayName = item.DisplayName, slot = (int)item.Slot, rarity = (int)item.Rarity,
                    lineStats = new int[item.Lines.Count], lineTiers = new int[item.Lines.Count], floor = item.Floor,
                    source = (int)item.Source
                };
                for (int l = 0; l < item.Lines.Count; l++)
                {
                    data.lineStats[l] = (int)item.Lines[l].Stat;
                    data.lineTiers[l] = item.Lines[l].Tier;
                }
                state.lootItems[i] = data;
            }
        }

        internal void RestoreClimb(ClimbStateData state)
        {
            if (HasUnsecured() || _moments != 0 || _itemDrops.Count > 0)
                throw new InvalidOperationException("A satchel is restored before anything drops.");
            if (state.securedMaterials.Length != _securedMaterials.Length || state.securedBoosters.Length != _securedBoosters.Length ||
                state.lootLastFloorCleared < 0)
                throw new ArgumentException("one count a kind", nameof(state));
            RestoreMoments(state.lootMoments);
            for (int i = 0; i < _securedMaterials.Length; i++)
                _securedMaterials[i] = NotNegative(state.securedMaterials[i]);
            for (int i = 0; i < _securedBoosters.Length; i++)
                _securedBoosters[i] = NotNegative(state.securedBoosters[i]);
            _giftOwed = state.lootGiftOwed;
            LastFloorCleared = state.lootLastFloorCleared;
            int last = -1;
            foreach (ClimbStateData.ItemData data in state.lootItems)
            {
                if (data.lineTiers.Length != data.lineStats.Length)
                    throw new ArgumentException("one tier a line", nameof(state));
                if (data.moment <= last || data.moment >= state.lootMoments)
                    throw new ArgumentException($"an item of loot moment {data.moment} is out of the climb's order", nameof(state));
                last = data.moment;
                _itemMoments.Add(data.moment);
                var lines = new EfsunLine[data.lineStats.Length];
                for (int l = 0; l < lines.Length; l++)
                    lines[l] = new EfsunLine((GearStat)data.lineStats[l], data.lineTiers[l]);
                _itemDrops.Add(new ItemDrop(data.itemId, data.displayName, (GearSlot)data.slot, (UpgradeRarity)data.rarity, lines,
                    data.floor, (LootSource)data.source));
            }
        }

        private bool HasUnsecured()
        {
            for (int i = 0; i < _unsecuredMaterials.Length; i++)
                if (_unsecuredMaterials[i] > 0)
                    return true;
            return _unsecuredBoosters.Count > 0;
        }

        private static int NotNegative(int count) => count >= 0 ? count : throw new ArgumentOutOfRangeException(nameof(count));
    }
}
