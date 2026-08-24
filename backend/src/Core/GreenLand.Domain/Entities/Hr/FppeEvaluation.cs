using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Focused Professional Practice Evaluation -- a time-boxed, case-counted review triggered by a specific reason (spec §28), e.g. a new privilege grant or a performance concern.</summary>
public sealed class FppeEvaluation : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public FppeReason Reason { get; private set; }

    public Guid? RelatedPrivilegeRequestId { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public Guid ReviewerId { get; private set; }

    public int? RequiredCases { get; private set; }

    public int CasesReviewed { get; private set; }

    public string? Results { get; private set; }

    public string? Conditions { get; private set; }

    public FppeStatus Status { get; private set; }

    public FppeFinalDecision FinalDecision { get; private set; }

    private FppeEvaluation()
    {
    }

    public static FppeEvaluation Create(
        Guid employeeId, FppeReason reason, Guid? relatedPrivilegeRequestId, DateOnly periodStart, DateOnly periodEnd, Guid reviewerId, int? requiredCases)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (reviewerId == Guid.Empty)
            throw new ArgumentException("Reviewer is required.", nameof(reviewerId));

        if (periodEnd < periodStart)
            throw new ArgumentException("Period end cannot be before the period start.", nameof(periodEnd));

        return new FppeEvaluation
        {
            EmployeeId = employeeId,
            Reason = reason,
            RelatedPrivilegeRequestId = relatedPrivilegeRequestId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            ReviewerId = reviewerId,
            RequiredCases = requiredCases,
            CasesReviewed = 0,
            Status = FppeStatus.InProgress,
            FinalDecision = FppeFinalDecision.Pending
        };
    }

    public void RecordProgress(int casesReviewed, string? results, string? conditions)
    {
        if (Status != FppeStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress evaluation can record progress.");

        if (casesReviewed < CasesReviewed)
            throw new ArgumentException("Cases reviewed cannot decrease.", nameof(casesReviewed));

        CasesReviewed = casesReviewed;
        Results = string.IsNullOrWhiteSpace(results) ? null : results.Trim();
        Conditions = string.IsNullOrWhiteSpace(conditions) ? null : conditions.Trim();
    }

    public void Complete(FppeFinalDecision finalDecision, DateOnly? actualPeriodEnd)
    {
        if (Status != FppeStatus.InProgress)
            throw new InvalidOperationException("Only an in-progress evaluation can be completed.");

        if (finalDecision == FppeFinalDecision.Pending)
            throw new ArgumentException("A completed evaluation must have a real final decision.", nameof(finalDecision));

        Status = FppeStatus.Completed;
        FinalDecision = finalDecision;

        if (actualPeriodEnd is not null)
            PeriodEnd = actualPeriodEnd.Value;
    }
}
