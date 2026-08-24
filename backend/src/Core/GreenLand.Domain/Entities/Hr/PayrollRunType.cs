namespace GreenLand.Domain.Entities.Hr;

/// <summary>Spec §55's payroll run types -- Reversal/Recalculation/Simulation/Parallel Testing are actions
/// on an existing run (see <see cref="PayrollRun.Reverse"/>), not run types, so they are not listed here.</summary>
public enum PayrollRunType
{
    Regular = 1,
    OffCycle = 2,
    Retroactive = 3,
    BackPay = 4,
    SalaryAdjustment = 5,
    BonusRun = 6,
    FinalSettlement = 7
}
