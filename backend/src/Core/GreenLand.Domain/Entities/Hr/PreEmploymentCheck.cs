using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One mandatory pre-employment requirement tracked against a <see cref="JobApplication"/> (spec §17). A standard set is seeded together when checks are initiated for an application; each is then resolved independently.</summary>
public sealed class PreEmploymentCheck : AuditableEntity
{
    public Guid ApplicationId { get; private set; }

    public PreEmploymentCheckType CheckType { get; private set; }

    public PreEmploymentCheckStatus Status { get; private set; }

    public Guid? VerifiedByEmployeeId { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    public string? Notes { get; private set; }

    private PreEmploymentCheck()
    {
    }

    public static PreEmploymentCheck Create(Guid applicationId, PreEmploymentCheckType checkType)
    {
        if (applicationId == Guid.Empty)
            throw new ArgumentException("Application is required.", nameof(applicationId));

        return new PreEmploymentCheck
        {
            ApplicationId = applicationId,
            CheckType = checkType,
            Status = PreEmploymentCheckStatus.NotStarted
        };
    }

    public void RecordResult(PreEmploymentCheckStatus status, Guid? verifiedByEmployeeId, DateTimeOffset verifiedAt, string? notes)
    {
        if (status == PreEmploymentCheckStatus.NotStarted)
            throw new ArgumentException("A check cannot be reset back to Not Started.", nameof(status));

        Status = status;
        VerifiedByEmployeeId = verifiedByEmployeeId;
        VerifiedAt = verifiedAt;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    /// <summary>Whether this check blocks hiring -- everything except an explicit waiver/N-A must have passed.</summary>
    public bool IsClearedForHire => Status is PreEmploymentCheckStatus.Passed or PreEmploymentCheckStatus.Waived or PreEmploymentCheckStatus.NotApplicable;
}
