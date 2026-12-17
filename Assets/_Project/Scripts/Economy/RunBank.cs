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
        private readonly List<ItemDrop> _oneItem = new List<ItemDrop>(1);
        // The gate last banked (or marked banked) and whether it banked: decided once a gate, at its first deposit, from the
        // profile's ledger. A resumed bank starts at its checkpoint's gate (RestoreClimb). What the run has not banked
        // belongs to the floor past it.
        private int _gateFloor;
        private bool _gateBanks;
        // Inside SecureGate: the run's and the satchel's events are the gate's one deposit, made after both.
        private bool _securingGate;

        public int Deposited { get; private set; }
        // What the profile did with the run's items: the ones a full bag melted, for the result screen.
        public LootDeposit ItemDeposits { get; } = new LootDeposit();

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

        // A resume (docs/75 section 6): what the checkpoint's bank had deposited, before the run's state is restored, so the
        // gold and loot it secured are not deposited again.
        public void RestoreLedger(int deposited, int[] materialsDeposited, int[] boostersDeposited)
        {
            if (deposited < 0)
                throw new ArgumentOutOfRangeException(nameof(deposited));
            Deposited = deposited;
            Copy(materialsDeposited, _materialsDeposited, nameof(materialsDeposited));
            Copy(boostersDeposited, _boostersDeposited, nameof(boostersDeposited));
        }

        private static void Copy(int[] from, int[] to, string name)
        {
            if (from == null || from.Length != to.Length)
                throw new ArgumentException("one count a kind", name);
            for (int i = 0; i < to.Length; i++)
            {
                if (from[i] < 0)
                    throw new ArgumentOutOfRangeException(name);
                to[i] = from[i];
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
            if (banks)
                _profile.DepositSecured(gold, materials, boosters);
        }

        private void OnGoldChanged()
        {
            if (_run.HasEnded || _securingGate)
                return;
            // A gate's securing: a gate banked before (a floor replayed after a kill) is marked deposited, not deposited.
            if (_run.SecuredGold > Deposited && !GateBanks())
            {
                Deposited = _run.SecuredGold;
                return;
            }
            DepositUpTo(_run.SecuredGold);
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
            _profile.DepositSecured(gold, materials, boosters);
        }

        private void DepositUpTo(int total)
        {
            int amount = total - Deposited;
            if (amount <= 0)
                return;

            Deposited = total;
            _profile.Deposit(amount);
        }

        private void OnItemDropped(ItemDrop item, int moment)
        {
            if (!_profile.Gear.TryBankLootMoment(_run.Seed, moment))
                return;
            _oneItem.Clear();
            _oneItem.Add(item);
            LootDeposit deposit = _profile.DepositLoot(null, null, _oneItem);
            ItemDeposits.Stored.AddRange(deposit.Stored);
            ItemDeposits.Melted.AddRange(deposit.Melted);
            ItemDeposits.MeltGold += deposit.MeltGold;
            ItemDeposits.MeltEmber += deposit.MeltEmber;
        }

        // The secured loot not yet in the profile, as one change; with bank false only marked deposited (a gate banked before).
        private void DepositSecuredLoot(bool bank)
        {
            if (TakeSecuredLoot(out int[] materials, out int[] boosters) && bank)
                _profile.DepositLoot(materials, boosters, null);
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
