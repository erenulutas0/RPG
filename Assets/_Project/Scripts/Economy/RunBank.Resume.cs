using System;
using Cryptforge.Core;

namespace Cryptforge.Economy
{
    // docs/75 section 10: the bank's ledger at the gate, set back through RestoreLedger before the run's gold, so what the
    // gates secured is not deposited again. The bank of a resumed run is made with resumedClimb (docs/75 section 8). Its last
    // gate is the checkpoint's (the satchel's floor cleared last), banked before the checkpoint was written: the run's end
    // knows from it which floor its unbanked part is (docs/75 section 14).
    public sealed partial class RunBank
    {
        internal void CaptureClimb(ClimbStateData state)
        {
            state.bankDeposited = Deposited;
            state.materialsDeposited = (int[])_materialsDeposited.Clone();
            state.boostersDeposited = (int[])_boostersDeposited.Clone();
        }

        internal void RestoreClimb(ClimbStateData state)
        {
            if (state.lootLastFloorCleared < 0)
                throw new ArgumentException("a floor cleared below 0", nameof(state));
            RestoreLedger(state.bankDeposited, state.materialsDeposited, state.boostersDeposited);
            _gateFloor = state.lootLastFloorCleared;
            _gateBanks = false;
        }
    }
}
