using System;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the slots at the gate - each weapon's id, level and runtime - the tomes' global record (replayed
    // onto a weapon picked up after the resume) and the gear's share factor, set back as they stood. The weapons themselves
    // are put back first, by id, from the build's own cards (UpgradeService.RestoreClimb); this sets what they carry.
    public sealed partial class WeaponLoadout
    {
        internal ClimbStateData.LoadoutData CaptureClimb()
        {
            var data = new ClimbStateData.LoadoutData
            {
                slots = new ClimbStateData.WeaponData[_slots.Count],
                globalStats = new int[_globalStats.Count],
                globalOperations = new int[_globalStats.Count],
                globalAmountBits = new int[_globalStats.Count],
                targetShareFactorBits = ClimbBits.Of(TargetShareFactor)
            };
            for (int i = 0; i < _slots.Count; i++)
            {
                var slot = new ClimbStateData.WeaponData { weaponId = _slots[i].WeaponId, level = _slots[i].Level };
                _slots[i].Runtime.CaptureClimb(slot);
                data.slots[i] = slot;
            }
            for (int i = 0; i < _globalStats.Count; i++)
            {
                data.globalStats[i] = (int)_globalStats[i];
                data.globalOperations[i] = (int)_globalModifiers[i].Operation;
                data.globalAmountBits[i] = ClimbBits.Of(_globalModifiers[i].Amount);
            }
            return data;
        }

        // The loadout must hold the checkpoint's weapons, in its order, already.
        internal void RestoreClimb(ClimbStateData.LoadoutData data)
        {
            if (data.slots.Length != _slots.Count)
                throw new InvalidOperationException($"The checkpoint holds {data.slots.Length} weapons, the loadout {_slots.Count}.");
            if (data.globalOperations.Length != data.globalStats.Length || data.globalAmountBits.Length != data.globalStats.Length)
                throw new ArgumentException("one operation and amount a global grant", nameof(data));
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i].WeaponId != data.slots[i].weaponId)
                    throw new InvalidOperationException($"Slot {i} holds {_slots[i].WeaponId}, the checkpoint {data.slots[i].weaponId}.");
                if (data.slots[i].level < 1 || data.slots[i].level > MaxOverlevel)
                    throw new ArgumentOutOfRangeException(nameof(data));
                _slots[i].Level = data.slots[i].level;
                _slots[i].Runtime.RestoreClimb(data.slots[i]);
            }
            _globalStats.Clear();
            _globalModifiers.Clear();
            for (int i = 0; i < data.globalStats.Length; i++)
            {
                _globalStats.Add((UpgradeStat)data.globalStats[i]);
                _globalModifiers.Add(new StatModifier((ModifierOperation)data.globalOperations[i], ClimbBits.Float(data.globalAmountBits[i])));
            }
            float factor = ClimbBits.Float(data.targetShareFactorBits);
            if (float.IsNaN(factor) || float.IsInfinity(factor) || factor <= 0f)
                throw new ArgumentOutOfRangeException(nameof(data));
            TargetShareFactor = factor;
        }
    }
}
