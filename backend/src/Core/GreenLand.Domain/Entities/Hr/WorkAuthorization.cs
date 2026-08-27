using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One legal work authorization (visa, work permit, or residency permit) held by an international
/// employee (spec §190) -- distinct from <see cref="PreEmploymentCheck"/>'s one-time
/// <see cref="PreEmploymentCheckType.VisaWorkPermit"/> pre-hire gate, this tracks the document itself
/// for its whole working life: expiration, renewal, and revocation. Renewal mirrors
/// <see cref="Credential"/>'s version/supersede pattern -- the prior row is never edited in place, a new
/// row lands as the current version, and the prior row's own status becomes <see cref="WorkAuthorizationStatus.Renewed"/>
/// so its history stays an honest record. Supporting documents attach through the existing
/// <see cref="EmployeeDocument"/> table via its RelatedEntityType/RelatedEntityId link.
/// </summary>
public sealed class WorkAuthorization : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public WorkAuthorizationType AuthorizationType { get; private set; }

    public string DocumentNumber { get; private set; } = null!;

    public string IssuingAuthority { get; private set; } = null!;

    public string? SponsorName { get; private set; }

    public DateOnly? IssueDate { get; private set; }

    public DateOnly? ExpirationDate { get; private set; }

    public WorkAuthorizationStatus Status { get; private set; }

    public string? Notes { get; private set; }

    public int Version { get; private set; }

    public Guid? SupersedesWorkAuthorizationId { get; private set; }

    public bool IsCurrentVersion { get; private set; }

    private WorkAuthorization()
    {
    }

    public static WorkAuthorization Create(
        Guid employeeId,
        WorkAuthorizationType authorizationType,
        string documentNumber,
        string issuingAuthority,
        string? sponsorName,
        DateOnly? issueDate,
        DateOnly? expirationDate,
        string? notes,
        int version = 1,
        Guid? supersedesWorkAuthorizationId = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(documentNumber))
            throw new ArgumentException("Document number is required.", nameof(documentNumber));

        if (string.IsNullOrWhiteSpace(issuingAuthority))
            throw new ArgumentException("Issuing authority is required.", nameof(issuingAuthority));

        if (expirationDate is not null && issueDate is not null && expirationDate < issueDate)
            throw new ArgumentException("Expiration date cannot be before the issue date.", nameof(expirationDate));

        return new WorkAuthorization
        {
            EmployeeId = employeeId,
            AuthorizationType = authorizationType,
            DocumentNumber = documentNumber.Trim(),
            IssuingAuthority = issuingAuthority.Trim(),
            SponsorName = string.IsNullOrWhiteSpace(sponsorName) ? null : sponsorName.Trim(),
            IssueDate = issueDate,
            ExpirationDate = expirationDate,
            Status = WorkAuthorizationStatus.Active,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Version = version,
            SupersedesWorkAuthorizationId = supersedesWorkAuthorizationId,
            IsCurrentVersion = true
        };
    }

    /// <summary>Marks this version superseded by a renewal -- called on the prior row by the same
    /// transaction that creates the renewed row (see RenewWorkAuthorizationCommandHandler).</summary>
    public void MarkRenewed()
    {
        if (!IsCurrentVersion)
            throw new InvalidOperationException("Only the current version of a work authorization can be renewed.");

        if (Status is not (WorkAuthorizationStatus.Active or WorkAuthorizationStatus.Expired))
            throw new InvalidOperationException("Only an active or expired work authorization can be renewed.");

        Status = WorkAuthorizationStatus.Renewed;
        IsCurrentVersion = false;
    }

    public void Revoke()
    {
        if (Status is WorkAuthorizationStatus.Revoked)
            throw new InvalidOperationException("This work authorization is already revoked.");

        Status = WorkAuthorizationStatus.Revoked;
    }

    public void MarkExpired()
    {
        if (Status is not WorkAuthorizationStatus.Active)
            throw new InvalidOperationException("Only an active work authorization can be marked expired.");

        Status = WorkAuthorizationStatus.Expired;
    }
}
