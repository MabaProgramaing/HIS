using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's enrollment in an <see cref="InsurancePlan"/> (spec §62) -- kept as its own module,
/// deliberately separate from generic <see cref="BenefitEnrollment"/>, per the spec's own section split
/// (§61 vs §62). Carries the richer tracked fields §62 explicitly calls for that generic Benefits doesn't
/// need: provider/policy linkage, a card number, and a real single-stage HR <see cref="Approve"/> step
/// before the enrollment takes effect. Covered dependents are tracked as child
/// <see cref="InsuranceEnrollmentDependent"/> rows (an enrollment can cover several, e.g. a Family plan),
/// rather than a single nullable dependent link like <see cref="BenefitEnrollment"/> -- the field list here
/// literally says "Employee, Dependents" (plural).
/// </summary>
public sealed class InsuranceEnrollment : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public Guid InsurancePlanId { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public decimal EmployeeContribution { get; private set; }

    public decimal EmployerContribution { get; private set; }

    public string? CardNumber { get; private set; }

    public InsuranceEnrollmentStatus Status { get; private set; }

    public string? ApprovedBy { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public string? TerminationReason { get; private set; }

    private InsuranceEnrollment()
    {
    }

    public static InsuranceEnrollment Create(
        Guid employeeId, Guid insurancePlanId, DateOnly startDate, decimal employeeContribution, decimal employerContribution)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (insurancePlanId == Guid.Empty)
            throw new ArgumentException("Insurance plan is required.", nameof(insurancePlanId));

        if (employeeContribution < 0 || employerContribution < 0)
            throw new ArgumentException("Contribution amounts cannot be negative.", nameof(employeeContribution));

        return new InsuranceEnrollment
        {
            EmployeeId = employeeId,
            InsurancePlanId = insurancePlanId,
            StartDate = startDate,
            EmployeeContribution = employeeContribution,
            EmployerContribution = employerContribution,
            Status = InsuranceEnrollmentStatus.PendingApproval
        };
    }

    public void Approve(string approvedBy, DateTimeOffset approvedAt, string? cardNumber)
    {
        if (Status != InsuranceEnrollmentStatus.PendingApproval)
            throw new InvalidOperationException("Only a pending enrollment can be approved.");

        if (string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Approved-by is required.", nameof(approvedBy));

        Status = InsuranceEnrollmentStatus.Approved;
        ApprovedBy = approvedBy.Trim();
        ApprovedAt = approvedAt;
        CardNumber = string.IsNullOrWhiteSpace(cardNumber) ? null : cardNumber.Trim();
    }

    /// <summary>The physical/digital insurance card often arrives after approval -- callable once the
    /// enrollment is Approved, independent of <see cref="Approve"/> itself.</summary>
    public void SetCardNumber(string cardNumber)
    {
        if (Status != InsuranceEnrollmentStatus.Approved)
            throw new InvalidOperationException("Only an approved enrollment can record a card number.");

        if (string.IsNullOrWhiteSpace(cardNumber))
            throw new ArgumentException("Card number is required.", nameof(cardNumber));

        CardNumber = cardNumber.Trim();
    }

    public void Reject(string reason)
    {
        if (Status != InsuranceEnrollmentStatus.PendingApproval)
            throw new InvalidOperationException("Only a pending enrollment can be rejected.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A rejection reason is required.", nameof(reason));

        Status = InsuranceEnrollmentStatus.Rejected;
        RejectionReason = reason.Trim();
    }

    public void Terminate(DateOnly endDate, string? reason)
    {
        if (Status != InsuranceEnrollmentStatus.Approved)
            throw new InvalidOperationException("Only an approved enrollment can be terminated.");

        if (endDate < StartDate)
            throw new ArgumentException("End date cannot be before the start date.", nameof(endDate));

        Status = InsuranceEnrollmentStatus.Terminated;
        EndDate = endDate;
        TerminationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
