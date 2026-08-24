using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One <see cref="PayrollComponent"/>'s contribution to a <see cref="Payslip"/>. Create-only, no
/// Update -- <see cref="ComponentCodeSnapshot"/>/<see cref="ComponentNameSnapshot"/> are copied at
/// calculation time rather than a live FK join to the (mutable) catalog, so a later edit to the
/// <see cref="PayrollComponent"/> catalog can never retroactively reword or reclassify an already-locked
/// line. While the parent <see cref="Payslip"/> is still <see cref="PayslipStatus.Calculated"/>, a
/// recalculation replaces the whole line set outright (soft-delete the old rows, create fresh ones) -- that
/// churn is legitimate pre-final drafting, not the locked "business record" spec §128 protects; once the
/// payslip is <see cref="PayslipStatus.Locked"/>, its lines become physically unreachable from any command.</summary>
public sealed class PayslipLine : AuditableEntity
{
    public Guid PayslipId { get; private set; }

    /// <summary>Null only for the one synthetic "Basic Salary" line every payslip gets, sourced from the
    /// employee's contract rather than the HR-editable <see cref="PayrollComponent"/> catalog -- there is
    /// no catalog row to reference.</summary>
    public Guid? PayrollComponentId { get; private set; }

    public string ComponentCodeSnapshot { get; private set; } = null!;

    public string ComponentNameSnapshot { get; private set; } = null!;

    public PayrollComponentType ComponentType { get; private set; }

    public decimal Amount { get; private set; }

    private PayslipLine()
    {
    }

    public static PayslipLine Create(
        Guid payslipId, Guid? payrollComponentId, string componentCodeSnapshot, string componentNameSnapshot, PayrollComponentType componentType, decimal amount)
    {
        if (payslipId == Guid.Empty)
            throw new ArgumentException("Payslip is required.", nameof(payslipId));

        return new PayslipLine
        {
            PayslipId = payslipId,
            PayrollComponentId = payrollComponentId,
            ComponentCodeSnapshot = componentCodeSnapshot,
            ComponentNameSnapshot = componentNameSnapshot,
            ComponentType = componentType,
            Amount = amount
        };
    }
}
