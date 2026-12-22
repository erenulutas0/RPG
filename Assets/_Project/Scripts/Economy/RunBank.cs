using System;
using System.Collections.Generic;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Economy
{
    // Moves run gold into the profile: gold secured at a checkpoint right away, and the rest of the banked gold when
    // the run ends. Depositing at the checkpoint keeps a descent's secured gold even if the app closes mid-floor.
    // With a run's loot (docs/54 phase 3) it banks that the same way - materials and boosters secured at a checkpoint
    // right away, the rest as the run ends after a death's share is taken (RunLoot.Settle) - except items, which are
    // always kept (the lead, 2026-11-16) and go to the profile the moment they drop.
    // A climb resumed from its gate (docs/75) replays a floor: the profile's climb ledger (ProfileGear.ClimbSeed) banks each
    // loot moment once and each gate once, so neither the replayed floor's items nor a gate banked before a kill bank twice.
    // The scene's gate is SecureGate: its gold and loot in one deposit, one save with the ledger's gate; the run's end is one
    // deposit too, and banks nothing of a floor whose gate the profile banked before a kill (docs/75 section 14).
    public sealed partial class RunBank
    {
        private readonly RunState _run;
        private readonly PlayerProfile _profile;
        private readonly RunLoot _loot;
        private readonly int[] _materialsDeposited = new int[GearCurrency.MaterialCount];
        private readonly int[] _boostersDeposited = new int[GearCurrency.BoosterCount];
        private readonly int[] _materialsBanked = new int[GearCurrency.MaterialCount];
        private readonly int[] _boostersBanked = new int[GearCurrency.BoosterCount];
        private readonly List<ItemDrop> _oneItem = new List<ItemDrop>(1);
        // The gate last banked (or marked banked) and whether it banked: decided once a gate, at its first deposit, from the
        // profile's ledger. A resumed bank starts at its checkpoint's gate (RestoreClimb). What the run has not banked
        // belongs to the floor past it.
        private int _gateFloor;
        private bool _gateBanks;
        // What each gate of the climb secured, in order, and whether the profile took it: the checkpoint carries them
        // (docs/75 section 16).
        private readonly List<GateDeposit> _gates = new List<GateDeposit>();
        // Inside SecureGate: the run's and the satchel's events are the gate's one deposit, made after both.
        private bool _securingGate;

        private sealed class GateDeposit
        {
            public int Floor;
            public bool Banked;
            public int Gold;
            public int[] Materials = new int[GearCurrency.MaterialCount];
            public int[] Boosters = new int[GearCurrency.BoosterCount];
        }

        public int Deposited { get; private set; }
        // What the profile did with the run's items: the ones a full bag melted, for the result screen. A resumed climb's are
        // the whole climb's, the killed part's included (docs/75 section 16).
        public LootDeposit ItemDeposits { get; } = new LootDeposit();
        // What the profile really took from this climb, for telemetry's run_bank lines: Deposited and the counts by kind less
        // what was only marked - a gate banked before a kill, whose deposit was the killed part's floor, not this one's.
        public int GoldBanked { get; private set; }
        public int MaterialBanked(MaterialKind kind) => _materialsBanked[(int)kind];
        public int BoosterBanked(BoosterKind kind) => _boostersBanked[(int)kind];

        public int MaterialDeposited(MaterialKind kind) => _materialsDeposited[(int)kind];
        public int BoosterDeposited(BoosterKind kind) => _boostersDeposited[(int)kind];

        // resumedClimb: the run goes on from a checkpoint, and the profile's ledger stands; otherwise a fresh climb starts it.
        public RunBank(RunState run, PlayerProfile profile, RunLoot loot = null, bool resumedClimb = false)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _loot = loot;
            if (!resumedClimb)
                _profile.Gear.BeginClimb(run.Seed);
            _run.GoldChanged += OnGoldChanged;
            _run.Ended += OnRunEnded;
            if (_loot != null)
            {
                _loot.ItemDropped += OnItemDropped;
                _loot.Secured += OnSecured;
            }
        }

        // The checkpoint's Descend (docs/75 section 14): the run's gold and the satchel secured, and the gate banked as one
        // deposit - its gold, materials and boosters in one profile change, the ledger's gate moved just before - so one save
        // carries the gate whole: a kill cannot leave its gold and gate banked and its loot not. The amounts are those the
        // two events bank alone (Run.SecureGold, then RunLoot.Secure).
        public void SecureGate()
        {
            if (_run.HasEnded)
                return;
            _securingGate = true;
            try
            {
                _run.SecureGold();
                _loot?.Secure();
            }
            finally
            {
                _securingGate = false;
            }
            bool banks = GateBanks();
            int gold = Math.Max(0, _run.SecuredGold - Deposited);
            Deposited += gold;
            int[] materials = null, boosters = null;
            if (_loot != null)
                TakeSecuredLoot(out materials, out boosters);
            Record(gold, materials, boosters, banks);
            if (banks)
                BankSecured(gold, materials, boosters);
        }

        private void BankSecured(int gold, int[] materials, int[] boosters)
        {
            CountBanked(gold, materials, boosters);
            _profile.DepositSecured(gold, materials, boosters);
        }

        private void CountBanked(int gold, int[] materials, int[] boosters)
        {
            GoldBanked += gold;
            for (int i = 0; materials != null && i < materials.Length; i++)
                _materialsBanked[i] += materials[i];
            for (int i = 0; boosters != null && i < boosters.Length; i++)
                _boostersBanked[i] += boosters[i];
        }

        // What the gate in hand secured, onto its record (its gold and its loot may come apart: OnGoldChanged, OnSecured).
        private void Record(int gold, int[] materials, int[] boosters, bool banked)
        {
            GateDeposit gate = _gates.Count > 0 ? _gates[_gates.Count - 1] : null;
            if (gate == null || gate.Floor != _gateFloor)
                _gates.Add(gate = new GateDeposit { Floor = _gateFloor, Banked = banked });
            gate.Gold += gold;
            for (int i = 0; materials != null && i < materials.Length; i++)
                gate.Materials[i] += materials[i];
            for (int i = 0; boosters != null && i < boosters.Length; i++)
                gate.Boosters[i] += boosters[i];
        }

        private void OnGoldChanged()
        {
            if (_run.HasEnded || _securingGate)
                return;
            int amount = _run.SecuredGold - Deposited;
            if (amount <= 0)
                return;
            // A gate's securing: a gate banked before (a floor replayed after a kill) is marked deposited, not deposited.
            bool banks = GateBanks();
            Deposited += amount;
            Record(amount, null, null, banks);
            if (banks)
                BankSecured(amount, null, null);
        }

        private void OnSecured()
        {
            if (!_securingGate)
                DepositSecuredLoot(GateBanks());
        }

        // The gate on the floor whose clear the loot rolled last. Without loot or a floor cleared there is no gate to know,
        // and it banks as before the ledger.
        private bool GateBanks()
        {
            int floor = _loot?.LastFloorCleared ?? 0;
            if (floor < 1)
                return true;
            if (floor != _gateFloor)
            {
                _gateFloor = floor;
                _gateBanks = _profile.Gear.TryBankGate(_run.Seed, floor);
            }
            return _gateBanks;
        }

        // Banked gold is never below secured gold, because a defeat only loses part of the unsecured gold. The run's end is
        // one deposit - the banked gold, the secured loot not yet in the profile and the share of the rest the end keeps -
        // with the climb marked ended in the ledger just before (docs/75 section 14), so its save carries both and no
        // checkpoint the run left behind is resumed. What the run has not secured is the floor past its last gate: if the
        // profile banked a later gate of this climb (before a kill that left an earlier gate's checkpoint, the floor then
        // replayed), that gate holds it already, and an Extract there or a death on the way banks none of it again.
        private void OnRunEnded()
        {
            bool bankedBefore = _profile.Gear.GateBankedPast(_run.Seed, _gateFloor);
            _profile.Gear.EndClimb(_run.Seed);
            int gold = Math.Max(0, (bankedBefore ? _run.SecuredGold : _run.GoldBanked) - Deposited);
            Deposited = Math.Max(Deposited + gold, _run.GoldBanked);
            int[] materials = null, boosters = null;
            if (_loot != null)
            {
                TakeSecuredLoot(out materials, out boosters);
                LootSettlement settlement = _loot.Settle(_run.Outcome);
                for (int i = 0; !bankedBefore && i < materials.Length; i++)
                    materials[i] += settlement.MaterialsKept[i];
                for (int i = 0; !bankedBefore && i < boosters.Length; i++)
                    boosters[i] += settlement.BoostersKept[i];
            }
            BankSecured(gold, materials, boosters);
        }

        private void OnItemDropped(ItemDrop item, int moment)
        {
            if (!_profile.Gear.TryBankLootMoment(_run.Seed, moment))
            {
                // A floor played again (docs/75): the killed part's profile has this item already, in the bag or melted. Kills in
                // another order may show another item than was banked then: with room in the bag, which only fills while a climb
                // goes on, it was not melted either, and no gold is told for it (docs/80 i6).
                if (!ListStored(item) && _profile.Gear.IsBagFull)
                    ListMelted(item);
                return;
            }
            _oneItem.Clear();
            _oneItem.Add(item);
            List(_profile.DepositLoot(null, null, _oneItem));
        }

        private void List(LootDeposit deposit)
        {
            ItemDeposits.Stored.AddRange(deposit.Stored);
            ItemDeposits.Melted.AddRange(deposit.Melted);
            ItemDeposits.MeltGold += deposit.MeltGold;
            ItemDeposits.MeltEmber += deposit.MeltEmber;
        }

        // An item an earlier part of the climb put in the bag, listed as its piece; false where the bag holds none like it
        // that is not listed yet. Nothing changes a piece while a climb goes on (the Anvil works between runs), so it is
        // there as it dropped.
        private bool ListStored(ItemDrop item)
        {
            IReadOnlyList<ItemInstance> bag = _profile.Gear.Bag;
            for (int i = bag.Count - 1; i >= 0; i--)
            {
                if (!IsPieceOf(bag[i], item) || ItemDeposits.Stored.Contains(bag[i]))
                    continue;
                ItemDeposits.Stored.Add(bag[i]);
                return true;
            }
            return false;
        }

        private static bool IsPieceOf(ItemInstance piece, ItemDrop item)
        {
            if (piece.ItemId != item.ItemId || piece.Slot != item.Slot || piece.Rarity != item.Rarity || piece.Level != 0 ||
                piece.Lines.Count != item.Lines.Count)
                return false;
            for (int i = 0; i < piece.Lines.Count; i++)
                if (piece.Lines[i].Stat != item.Lines[i].Stat || piece.Lines[i].Tier != item.Lines[i].Tier)
                    return false;
            return true;
        }

        // An item an earlier part of the climb found no place for, with what melting it gave then (PlayerProfile.DepositLoot).
        private void ListMelted(ItemDrop item)
        {
            ItemDeposits.Melted.Add(item);
            ItemDeposits.MeltGold += AnvilTable.MeltGold(item.Rarity);
            ItemDeposits.MeltEmber += AnvilTable.MeltEmber(item.Rarity);
        }

        // The secured loot not yet in the profile, as one change; with bank false only marked deposited (a gate banked before).
        private void DepositSecuredLoot(bool bank)
        {
            if (!TakeSecuredLoot(out int[] materials, out int[] boosters))
                return;
            Record(0, materials, boosters, bank);
            if (bank)
                BankSecured(0, materials, boosters);
        }

        // The secured loot not yet in the profile, by kind, marked deposited; whether there is any.
        private bool TakeSecuredLoot(out int[] materials, out int[] boosters)
        {
            materials = new int[GearCurrency.MaterialCount];
            boosters = new int[GearCurrency.BoosterCount];
            bool any = false;
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = _loot.SecuredMaterial((MaterialKind)i) - _materialsDeposited[i];
                _materialsDeposited[i] += materials[i];
                any |= materials[i] > 0;
            }
            for (int i = 0; i < boosters.Length; i++)
            {
                boosters[i] = _loot.SecuredBooster((BoosterKind)i) - _boostersDeposited[i];
                _boostersDeposited[i] += boosters[i];
                any |= boosters[i] > 0;
            }
            return any;
        }
    }
}
