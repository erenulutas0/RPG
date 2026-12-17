using Cryptforge.Core;

namespace Cryptforge.Economy
{
    // docs/75 section 10: the bank's ledger at the gate, set back through RestoreLedger before the run's gold, so what the
    // gates secured is not deposited again. The bank of a resumed run is made with resumedClimb (docs/75 section 8).
    public sealed partial class RunBank
    {
        internal void CaptureClimb(ClimbStateData state)
        {
            state.bankDeposited = Deposited;
            state.materialsDeposited = (int[])_materialsDeposited.Clone();
            state.boostersDeposited = (int[])_boostersDeposited.Clone();
        }

        internal void RestoreClimb(ClimbStateData state) =>
            RestoreLedger(state.bankDeposited, state.materialsDeposited, state.boostersDeposited);
    }
}
