using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One candidate's run through the recruitment pipeline for a specific requisition (spec §13). Named
/// <c>JobApplication</c> (not <c>Application</c>) to avoid colliding with the hosting/ASP.NET notion of
/// "application" elsewhere in the codebase.
/// </summary>
public sealed class JobApplication : AuditableEntity
{
    public string ApplicationNumber { get; private set; } = null!;

    public Guid CandidateId { get; private set; }

    public Guid RequisitionId { get; private set; }

    public ApplicationStage Stage { get; private set; }

    public DateTimeOffset AppliedAt { get; private set; }

    public DateTimeOffset StageEnteredAt { get; private set; }

    public DateTimeOffset? RejectedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public Guid? HiredEmployeeId { get; private set; }

    public bool IsActive { get; private set; }

    private JobApplication()
    {
    }

    public static JobApplication Create(string applicationNumber, Guid candidateId, Guid requisitionId, DateTimeOffset appliedAt)
    {
        if (string.IsNullOrWhiteSpace(applicationNumber))
            throw new ArgumentException("Application number is required.", nameof(applicationNumber));

        if (candidateId == Guid.Empty)
            throw new ArgumentException("Candidate is required.", nameof(candidateId));

        if (requisitionId == Guid.Empty)
            throw new ArgumentException("Requisition is required.", nameof(requisitionId));

        return new JobApplication
        {
            ApplicationNumber = applicationNumber.Trim().ToUpperInvariant(),
            CandidateId = candidateId,
            RequisitionId = requisitionId,
            Stage = ApplicationStage.Applied,
            AppliedAt = appliedAt,
            StageEnteredAt = appliedAt,
            IsActive = true
        };
    }

    public void MoveToStage(ApplicationStage stage, DateTimeOffset changedAt)
    {
        if (!IsActive)
            throw new InvalidOperationException("This application has already reached a terminal stage.");

        if (stage is ApplicationStage.Rejected or ApplicationStage.Hired)
            throw new InvalidOperationException("Use Reject or MarkHired to move into a terminal stage.");

        Stage = stage;
        StageEnteredAt = changedAt;
    }

    public void Reject(string? reason, DateTimeOffset rejectedAt)
    {
        if (!IsActive)
            throw new InvalidOperationException("This application has already reached a terminal stage.");

        Stage = ApplicationStage.Rejected;
        StageEnteredAt = rejectedAt;
        RejectedAt = rejectedAt;
        RejectionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        IsActive = false;
    }

    public void MarkHired(Guid employeeId, DateTimeOffset hiredAt)
    {
        if (!IsActive)
            throw new InvalidOperationException("This application has already reached a terminal stage.");

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        Stage = ApplicationStage.Hired;
        StageEnteredAt = hiredAt;
        HiredEmployeeId = employeeId;
        IsActive = false;
    }
}
