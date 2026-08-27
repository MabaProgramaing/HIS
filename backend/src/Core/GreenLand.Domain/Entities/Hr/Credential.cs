using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One professional credential held by an employee (spec §21-22) -- license, registration, degree,
/// board certification, life-support certification, etc. Renewal creates a new version (mirroring
/// <see cref="EmploymentContract"/>'s pattern) rather than editing an already-verified row in place, so
/// a prior verification is never silently altered. Supporting documents are uploaded through the
/// existing <see cref="EmployeeDocument"/> table via its RelatedEntityType/RelatedEntityId link rather
/// than a second attachment mechanism.
/// </summary>
public sealed class Credential : AuditableEntity
{
    public Guid EmployeeId { get; private set; }

    public CredentialCategory Category { get; private set; }

    public string CredentialNumber { get; private set; } = null!;

    public string IssuingAuthority { get; private set; } = null!;

    public string? IssuingCountry { get; private set; }

    public DateOnly? IssueDate { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public CredentialVerificationStatus Status { get; private set; }

    public string? VerifiedBy { get; private set; }

    public DateTimeOffset? VerificationDate { get; private set; }

    public string? VerificationMethod { get; private set; }

    public string? VerificationSource { get; private set; }

    public bool IsPrimarySourceVerified { get; private set; }

    public string? Notes { get; private set; }

    public string? Restrictions { get; private set; }

    public int Version { get; private set; }

    public Guid? SupersedesCredentialId { get; private set; }

    public bool IsCurrentVersion { get; private set; }

    private Credential()
    {
    }

    public static Credential Create(
        Guid employeeId,
        CredentialCategory category,
        string credentialNumber,
        string issuingAuthority,
        string? issuingCountry,
        DateOnly? issueDate,
        DateOnly? expiryDate,
        string? notes,
        string? restrictions,
        int version = 1,
        Guid? supersedesCredentialId = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        if (string.IsNullOrWhiteSpace(credentialNumber))
            throw new ArgumentException("Credential number is required.", nameof(credentialNumber));

        if (string.IsNullOrWhiteSpace(issuingAuthority))
            throw new ArgumentException("Issuing authority is required.", nameof(issuingAuthority));

        if (expiryDate is not null && issueDate is not null && expiryDate < issueDate)
            throw new ArgumentException("Expiry date cannot be before the issue date.", nameof(expiryDate));

        return new Credential
        {
            EmployeeId = employeeId,
            Category = category,
            CredentialNumber = credentialNumber.Trim(),
            IssuingAuthority = issuingAuthority.Trim(),
            IssuingCountry = string.IsNullOrWhiteSpace(issuingCountry) ? null : issuingCountry.Trim(),
            IssueDate = issueDate,
            ExpiryDate = expiryDate,
            Status = CredentialVerificationStatus.Draft,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            Restrictions = string.IsNullOrWhiteSpace(restrictions) ? null : restrictions.Trim(),
            Version = version,
            SupersedesCredentialId = supersedesCredentialId,
            IsCurrentVersion = true
        };
    }

    public void UpdateDraftTerms(
        CredentialCategory category, string credentialNumber, string issuingAuthority, string? issuingCountry,
        DateOnly? issueDate, DateOnly? expiryDate, string? notes, string? restrictions)
    {
        if (Status != CredentialVerificationStatus.Draft)
            throw new InvalidOperationException("Only a draft credential's terms can be edited directly.");

        if (string.IsNullOrWhiteSpace(credentialNumber))
            throw new ArgumentException("Credential number is required.", nameof(credentialNumber));

        if (string.IsNullOrWhiteSpace(issuingAuthority))
            throw new ArgumentException("Issuing authority is required.", nameof(issuingAuthority));

        if (expiryDate is not null && issueDate is not null && expiryDate < issueDate)
            throw new ArgumentException("Expiry date cannot be before the issue date.", nameof(expiryDate));

        Category = category;
        CredentialNumber = credentialNumber.Trim();
        IssuingAuthority = issuingAuthority.Trim();
        IssuingCountry = string.IsNullOrWhiteSpace(issuingCountry) ? null : issuingCountry.Trim();
        IssueDate = issueDate;
        ExpiryDate = expiryDate;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        Restrictions = string.IsNullOrWhiteSpace(restrictions) ? null : restrictions.Trim();
    }

    public void SubmitForVerification()
    {
        if (Status != CredentialVerificationStatus.Draft)
            throw new InvalidOperationException("Only a draft credential can be submitted for verification.");

        Status = CredentialVerificationStatus.PendingVerification;
    }

    public void MarkVerified(string verifiedBy, DateTimeOffset verificationDate, string? method, string? source, bool isPrimarySourceVerified)
    {
        if (Status != CredentialVerificationStatus.PendingVerification)
            throw new InvalidOperationException("Only a credential pending verification can be verified.");

        if (string.IsNullOrWhiteSpace(verifiedBy))
            throw new ArgumentException("Verified-by is required.", nameof(verifiedBy));

        Status = CredentialVerificationStatus.Verified;
        VerifiedBy = verifiedBy.Trim();
        VerificationDate = verificationDate;
        VerificationMethod = string.IsNullOrWhiteSpace(method) ? null : method.Trim();
        VerificationSource = string.IsNullOrWhiteSpace(source) ? null : source.Trim();
        IsPrimarySourceVerified = isPrimarySourceVerified;
    }

    public void MarkRejected()
    {
        if (Status != CredentialVerificationStatus.PendingVerification)
            throw new InvalidOperationException("Only a credential pending verification can be rejected.");

        Status = CredentialVerificationStatus.Rejected;
    }

    public void Suspend()
    {
        if (Status != CredentialVerificationStatus.Verified)
            throw new InvalidOperationException("Only a verified credential can be suspended.");

        Status = CredentialVerificationStatus.Suspended;
    }

    public void Reinstate()
    {
        if (Status != CredentialVerificationStatus.Suspended)
            throw new InvalidOperationException("Only a suspended credential can be reinstated.");

        Status = CredentialVerificationStatus.Verified;
    }

    public void Revoke()
    {
        if (Status is CredentialVerificationStatus.Revoked)
            throw new InvalidOperationException("This credential is already revoked.");

        Status = CredentialVerificationStatus.Revoked;
    }

    public void MarkExpired()
    {
        if (Status is not (CredentialVerificationStatus.Verified or CredentialVerificationStatus.Expiring))
            throw new InvalidOperationException("Only a verified or expiring credential can be marked expired.");

        Status = CredentialVerificationStatus.Expired;

        AddDomainEvent(new CredentialExpiredDomainEvent(Id, EmployeeId, ExpiryDate));
    }

    public void MarkSuperseded() => IsCurrentVersion = false;
}
