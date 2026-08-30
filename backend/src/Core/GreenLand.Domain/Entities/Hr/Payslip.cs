using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One employee's result for one <see cref="PayrollRun"/> (spec §56) -- the write-once record
/// spec §128 is really about. <see cref="BaseSalarySnapshot"/> is copied from the employee's active
/// <see cref="EmploymentContract"/> at calculation time, never a live join, the same reasoning
/// <see cref="OnboardingInstance"/> already applies to its snapshotted tasks: a later contract revision
/// must never retroactively change an already-calculated payslip. There is deliberately no
/// <c>Update</c> method at any status -- correcting a number is either <see cref="Recalculate"/> (while
/// still <see cref="PayslipStatus.Calculated"/> and the parent run is pre-Locked, a fresh overwrite since
/// nothing is final yet) or, once <see cref="Lock"/>ed, <see cref="Void"/>/<see cref="Reverse"/> --
/// spec §128's named business actions, never an in-place edit.</summary>
public sealed class Payslip : AuditableEntity
{
    public Guid PayrollRunId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid PositionId { get; private set; }

    public decimal BaseSalarySnapshot { get; private set; }

    /// <summary>The 3-letter ISO 4217 currency every amount on this payslip is denominated in (spec §17/§48.1) --
    /// snapshotted at calculation time from the employee's <see cref="EmploymentContract.Currency"/> (falling back
    /// to the <see cref="Facility"/>'s default) exactly like <see cref="BaseSalarySnapshot"/>, so a later change to
    /// either source never retroactively relabels an already-calculated payslip. Nullable when neither source had
    /// one set.</summary>
    public string? Currency { get; private set; }

    public decimal GrossEarnings { get; private set; }

    public decimal TotalDeductions { get; private set; }

    public decimal TotalEmployerContributions { get; private set; }

    public decimal NetPay { get; private set; }

    public decimal YtdGrossEarnings { get; private set; }

    public decimal YtdTotalDeductions { get; private set; }

    public decimal YtdNetPay { get; private set; }

    public PayslipStatus Status { get; private set; }

    public string? VoidReason { get; private set; }

    public string? ReverseReason { get; private set; }

    private Payslip()
    {
    }

    public static Payslip Create(Guid payrollRunId, Guid employeeId, Guid positionId, decimal baseSalarySnapshot, string? currency = null)
    {
        if (payrollRunId == Guid.Empty)
            throw new ArgumentException("Payroll run is required.", nameof(payrollRunId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (baseSalarySnapshot < 0)
            throw new ArgumentException("Base salary cannot be negative.", nameof(baseSalarySnapshot));

        return new Payslip
        {
            PayrollRunId = payrollRunId,
            EmployeeId = employeeId,
            PositionId = positionId,
            BaseSalarySnapshot = baseSalarySnapshot,
            Currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant(),
            Status = PayslipStatus.Calculated
        };
    }

    /// <summary>Overwrites the totals from a fresh sum of this payslip's <see cref="PayslipLine"/> rows --
    /// the caller (the calculation runner) owns replacing the line rows themselves; this only ever runs
    /// while still <see cref="PayslipStatus.Calculated"/>.</summary>
    public void Recalculate(decimal grossEarnings, decimal totalDeductions, decimal totalEmployerContributions)
    {
        if (Status != PayslipStatus.Calculated)
            throw new InvalidOperationException("Only a calculated (not yet locked) payslip can be recalculated.");

        GrossEarnings = grossEarnings;
        TotalDeductions = totalDeductions;
        TotalEmployerContributions = totalEmployerContributions;
        NetPay = grossEarnings - totalDeductions;
    }

    public void Lock(decimal ytdGrossEarnings, decimal ytdTotalDeductions, decimal ytdNetPay)
    {
        if (Status != PayslipStatus.Calculated)
            throw new InvalidOperationException("Only a calculated payslip can be locked.");

        Status = PayslipStatus.Locked;
        YtdGrossEarnings = ytdGrossEarnings;
        YtdTotalDeductions = ytdTotalDeductions;
        YtdNetPay = ytdNetPay;
    }

    public void Void(string reason)
    {
        if (Status is not (PayslipStatus.Calculated or PayslipStatus.Locked))
            throw new InvalidOperationException("Only a calculated or locked payslip can be voided.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A void reason is required.", nameof(reason));

        Status = PayslipStatus.Voided;
        VoidReason = reason.Trim();
    }

    public void Reverse(string reason)
    {
        if (Status != PayslipStatus.Locked)
            throw new InvalidOperationException("Only a locked payslip can be reversed.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reversal reason is required.", nameof(reason));

        Status = PayslipStatus.Reversed;
        ReverseReason = reason.Trim();
    }
}
