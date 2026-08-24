using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's (and optionally one dependent's) enrollment in a <see cref="BenefitPlan"/> (spec §61).
/// No approval chain here -- unlike <see cref="InsuranceEnrollment"/>, the spec's §61 field list never
/// calls out "Approval" for generic benefits (only §62 does, for insurance specifically), so enrollment
/// takes effect immediately, matching that honest reading of the spec's own scoping.
/// </summary>
public sealed class BenefitEnrollment : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid BenefitPlanId { get; private set; }

    public Guid? DependentId { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public decimal? EmployerCostOverride { get; private set; }

    public decimal? EmployeeCostOverride { get; private set; }

    public BenefitEnrollmentStatus Status { get; private set; }

    public string? TerminationReason { get; private set; }

    private BenefitEnrollment()
    {
    }

    public static BenefitEnrollment Create(
        Guid employeeId, Guid benefitPlanId, Guid? dependentId, DateOnly effectiveFrom, decimal? employerCostOverride, decimal? employeeCostOverride)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (benefitPlanId == Guid.Empty)
            throw new ArgumentException("Benefit plan is required.", nameof(benefitPlanId));

        return new BenefitEnrollment
        {
            EmployeeId = employeeId,
            BenefitPlanId = benefitPlanId,
            DependentId = dependentId,
            EffectiveFrom = effectiveFrom,
            EmployerCostOverride = employerCostOverride,
            EmployeeCostOverride = employeeCostOverride,
            Status = BenefitEnrollmentStatus.Active
        };
    }

    public void Terminate(DateOnly effectiveTo, string? reason)
    {
        if (Status != BenefitEnrollmentStatus.Active)
            throw new InvalidOperationException("Only an active enrollment can be terminated.");

        if (effectiveTo < EffectiveFrom)
            throw new ArgumentException("Termination date cannot be before the enrollment's effective date.", nameof(effectiveTo));

        Status = BenefitEnrollmentStatus.Terminated;
        EffectiveTo = effectiveTo;
        TerminationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void Cancel(string? reason)
    {
        if (Status != BenefitEnrollmentStatus.Active)
            throw new InvalidOperationException("Only an active enrollment can be cancelled.");

        Status = BenefitEnrollmentStatus.Cancelled;
        TerminationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
