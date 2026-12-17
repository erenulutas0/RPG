using System;
using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Core;

namespace Cryptforge.Progression
{
    // docs/75 section 10: the cards at the gate, restored rather than replayed. Each card's stacks and each tome's level are
    // kept by id and set back into the build's own options (an identity-keyed dictionary is never copied, docs/75 section 3's
    // first trap); the evolutions taken by weapon id; the offers' stream index and the counters as they stood. The weapons
    // picked up are put back first, by id, from the build's own cards, each announced (WeaponAcquired) so whoever shows or
    // drives a weapon wires it afresh; then the loadout sets what they carry (WeaponLoadout.RestoreClimb).
    public sealed partial class UpgradeService
    {
        // The cards' part (state.upgrades) and the weapons' (state.loadout: the loadout's, or the legacy engine's one weapon).
        internal void CaptureClimb(ClimbStateData state)
        {
            var data = new ClimbStateData.UpgradesData
            {
                stackIds = new string[_pool.Length],
                stacks = new int[_pool.Length],
                offersCreated = _offersCreated,
                offerOpen = CurrentOffer != null,
                tomeIds = new string[_tomes != null ? _tomes.Length : 0],
                tomeLevels = new int[_tomes != null ? _tomes.Length : 0],
                evolved = new List<string>(_evolved).ToArray(),
                booksGranted = BooksGranted,
                evolutionsTaken = EvolutionsTaken,
                overlevelsTaken = OverlevelsTaken,
                held = _held,
                sitting = _sitting,
                crowdOnly = _crowdOnly
            };
            for (int i = 0; i < _pool.Length; i++)
            {
                data.stackIds[i] = _pool[i].Id;
                data.stacks[i] = _stacks[_pool[i]];
            }
            for (int i = 0; i < data.tomeIds.Length; i++)
            {
                data.tomeIds[i] = _tomes[i].Id;
                data.tomeLevels[i] = _tomeLevels[i];
            }
            state.upgrades = data;
            if (_loadout != null)
            {
                state.loadout = _loadout.CaptureClimb();
            }
            else
            {
                var weapon = new ClimbStateData.WeaponData { level = 1 };
                _weapon.CaptureClimb(weapon);
                state.loadout = new ClimbStateData.LoadoutData { slots = new[] { weapon } };
            }
        }

        // Into a service built as the run's start builds it (its pool, catalogue and tomes the build's own), before any
        // offer of the resumed floor. An offer open at the gate is drawn again at its index from the restored state.
        internal void RestoreClimb(ClimbStateData state)
        {
            if (_run.HasEnded)
                throw new InvalidOperationException("An ended run is not resumed.");
            ClimbStateData.UpgradesData data = state.upgrades;
            if (data.stacks.Length != data.stackIds.Length || data.tomeLevels.Length != data.tomeIds.Length || data.offersCreated < 0)
                throw new ArgumentException("one count an id", nameof(state));

            RestoreWeapons(state.loadout);

            foreach (UpgradeOption option in _pool)
                _stacks[option] = 0;
            for (int i = 0; i < data.stackIds.Length; i++)
            {
                UpgradeOption option = PoolOption(data.stackIds[i]);
                if (data.stacks[i] < 0)
                    throw new ArgumentOutOfRangeException(nameof(state));
                _stacks[option] = data.stacks[i];
            }
            if (data.tomeIds.Length > 0 && _tomes == null)
                throw new InvalidOperationException("The checkpoint holds tomes; the legacy engine has none.");
            if (_tomeLevels != null)
                Array.Clear(_tomeLevels, 0, _tomeLevels.Length);
            for (int i = 0; i < data.tomeIds.Length; i++)
            {
                int tome = TomeIndex(data.tomeIds[i]);
                if (data.tomeLevels[i] < 0)
                    throw new ArgumentOutOfRangeException(nameof(state));
                _tomeLevels[tome] = data.tomeLevels[i];
            }
            _evolved.Clear();
            foreach (string id in data.evolved)
                _evolved.Add(id);
            BooksGranted = data.booksGranted;
            EvolutionsTaken = data.evolutionsTaken;
            OverlevelsTaken = data.overlevelsTaken;
            _held = data.held;
            _sitting = data.sitting;
            _crowdOnly = data.crowdOnly;

            CurrentOffer = null;
            _offersCreated = data.offerOpen ? data.offersCreated - 1 : data.offersCreated;
            if (!data.offerOpen)
                return;
            CurrentOffer = CreateOffer();
            if (CurrentOffer == null || _offersCreated != data.offersCreated)
                throw new InvalidOperationException("The checkpoint's open offer could not be drawn again.");
            OfferChanged?.Invoke();
        }

        // The checkpoint's weapons into the loadout, in slot order: those it holds already (the starting weapon) are checked,
        // the others made from their cards and announced; then the loadout sets their levels and state.
        private void RestoreWeapons(ClimbStateData.LoadoutData loadout)
        {
            if (_loadout == null)
            {
                if (loadout.slots.Length != 1)
                    throw new InvalidOperationException("The legacy engine holds one weapon.");
                _weapon.RestoreClimb(loadout.slots[0]);
                return;
            }
            for (int i = 0; i < loadout.slots.Length; i++)
            {
                string id = loadout.slots[i].weaponId;
                if (i < _loadout.Count)
                {
                    if (_loadout.At(i).WeaponId != id)
                        throw new InvalidOperationException($"Slot {i} holds {_loadout.At(i).WeaponId}, the checkpoint {id}.");
                    continue;
                }
                WeaponCard card = Card(id);
                WeaponRuntime runtime = card.CreateRuntime();
                if (!_loadout.TryAdd(card.Id, runtime))
                    throw new InvalidOperationException($"Weapon {id} has no slot to take.");
                WeaponAcquired?.Invoke(card, runtime);
            }
            _loadout.RestoreClimb(loadout);
        }

        private UpgradeOption PoolOption(string id)
        {
            for (int i = 0; i < _pool.Length; i++)
                if (_pool[i].Id == id)
                    return _pool[i];
            throw new InvalidOperationException($"No card {id} in this build's pool.");
        }

        private int TomeIndex(string id)
        {
            for (int i = 0; i < _tomes.Length; i++)
                if (_tomes[i].Id == id)
                    return i;
            throw new InvalidOperationException($"No tome {id} in this build's catalogue.");
        }

        private WeaponCard Card(string id)
        {
            for (int i = 0; i < _weaponCards.Length; i++)
                if (_weaponCards[i].Id == id)
                    return _weaponCards[i];
            throw new InvalidOperationException($"No weapon {id} in this build's catalogue.");
        }
    }
}
