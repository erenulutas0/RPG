using System;
using System.Collections.Generic;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Economy
{
    // docs/75 section 10: what each gate of the climb secured, set back before the run's gold, so it is not deposited again. The
    // bank of a resumed run is made with resumedClimb (docs/75 section 8). Its last gate is the checkpoint's (the satchel's
    // floor cleared last), banked before the checkpoint was written: the run's end knows from it which floor its unbanked
    // part is (docs/75 section 14). The satchel is restored first (RunLoot.RestoreClimb).
    //
    // docs/75 section 15: the profile read back may be older than the checkpoint - its last save failed (a full phone), or its
    // file was damaged and the backup is a save behind. The checkpoint then knows more: each gate's own deposit and each
    // item's loot moment. What the profile's climb ledger does not hold is banked as the climb is restored, once, so a good
    // checkpoint never loses what a gate had made safe.
    public sealed partial class RunBank
    {
        internal void CaptureClimb(ClimbStateData state)
        {
            state.gates = new ClimbStateData.GateData[_gates.Count];
            for (int i = 0; i < _gates.Count; i++)
            {
                GateDeposit gate = _gates[i];
                state.gates[i] = new ClimbStateData.GateData
                {
                    floor = gate.Floor, banked = gate.Banked, gold = gate.Gold,
                    materials = (int[])gate.Materials.Clone(), boosters = (int[])gate.Boosters.Clone()
                };
            }
            var melted = new List<int>();
            for (int i = 0; _loot != null && i < _loot.Items.Count; i++)
                if (ItemDeposits.Melted.Contains(_loot.Items[i]))
                    melted.Add(i);
            state.lootItemsMelted = melted.ToArray();
        }

        internal void RestoreClimb(ClimbStateData state)
        {
            if (Deposited > 0 || _gates.Count > 0)
                throw new InvalidOperationException("A bank is restored before anything is deposited.");
            if (state.lootLastFloorCleared < 0)
                throw new ArgumentException("a floor cleared below 0", nameof(state));
            foreach (int melted in state.lootItemsMelted)
                if (melted < 0 || melted >= state.lootItems.Length)
                    throw new ArgumentException("a melted item the climb never dropped", nameof(state));
            if (state.lootItems.Length != (_loot?.Items.Count ?? 0))
                throw new InvalidOperationException("The satchel is restored before the bank.");
            int last = -1;
            foreach (ClimbStateData.GateData data in state.gates)
            {
                if (data.floor <= last || data.floor > state.lootLastFloorCleared)
                    throw new ArgumentException($"gate {data.floor} is out of the climb's order", nameof(state));
                last = data.floor;
                var gate = new GateDeposit
                {
                    Floor = data.floor, Banked = data.banked, Gold = ClimbBits.Count(data.gold),
                    Materials = Counts(data.materials, GearCurrency.MaterialCount), Boosters = Counts(data.boosters, GearCurrency.BoosterCount)
                };
                _gates.Add(gate);
                Deposited += gate.Gold;
                for (int i = 0; i < gate.Materials.Length; i++)
                    _materialsDeposited[i] += gate.Materials[i];
                for (int i = 0; i < gate.Boosters.Length; i++)
                    _boostersDeposited[i] += gate.Boosters[i];
            }
            _gateFloor = state.lootLastFloorCleared;
            _gateBanks = false;
            RestoreItems(state);
            RestoreGates();
        }

        // The items the climb dropped, listed as the profile took them; those past its ledger's moments are banked now, in one
        // save with the ledger's.
        private void RestoreItems(ClimbStateData state)
        {
            var missed = new List<ItemDrop>();
            for (int i = 0; i < state.lootItems.Length; i++)
            {
                ItemDrop item = _loot.Items[i];
                if (_profile.Gear.TryBankLootMoment(_run.Seed, state.lootItems[i].moment))
                    missed.Add(item);
                else if (Array.IndexOf(state.lootItemsMelted, i) >= 0)
                    ListMelted(item);
                else
                    ListStored(item);
            }
            if (missed.Count > 0)
                List(_profile.DepositLoot(null, null, missed));
        }

        // The gates the profile took; those past its ledger's are banked now, in one save with the ledger's.
        private void RestoreGates()
        {
            int gold = 0;
            var materials = new int[GearCurrency.MaterialCount];
            var boosters = new int[GearCurrency.BoosterCount];
            foreach (GateDeposit gate in _gates)
            {
                bool missed = gate.Floor > 0 && _profile.Gear.TryBankGate(_run.Seed, gate.Floor);
                if (missed)
                {
                    gate.Banked = true;
                    gold += gate.Gold;
                    for (int i = 0; i < materials.Length; i++)
                        materials[i] += gate.Materials[i];
                    for (int i = 0; i < boosters.Length; i++)
                        boosters[i] += gate.Boosters[i];
                }
                else if (gate.Banked)
                    CountBanked(gate.Gold, gate.Materials, gate.Boosters);
            }
            BankSecured(gold, materials, boosters);
        }

        private static int[] Counts(int[] from, int kinds)
        {
            if (from == null || from.Length != kinds)
                throw new ArgumentException("one count a kind", nameof(from));
            var counts = new int[kinds];
            for (int i = 0; i < kinds; i++)
                counts[i] = ClimbBits.Count(from[i]);
            return counts;
        }
    }
}
