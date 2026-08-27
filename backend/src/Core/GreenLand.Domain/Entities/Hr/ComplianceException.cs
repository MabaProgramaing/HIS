using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A documented, time-boxed waiver of a compliance requirement (spec §209) -- e.g. a credential renewal
/// grace period or a staffing-ratio exception -- with the real approval, risk, and compensating-control
/// trail an audit needs. Lean CRUD by design: <see cref="Create"/> and <see cref="Revoke"/> are the only
/// ways its terms ever change; there is no Update, so a mistake is corrected by revoking and recreating
/// rather than silently editing already-approved terms. <see cref="Status"/> is a guard-then-fail lifecycle:
/// Active from <see cref="Create"/>, then either <see cref="Revoke"/> (an explicit early end) or
/// <see cref="MarkExpired"/> (the automatic path once <see cref="ExpirationDate"/> passes, run by
/// <c>ComplianceExceptionExpiryJob</c>) -- never both.
/// </summary>
public sealed class ComplianceException : AuditableEntity
{
    public string Requirement { get; private set; } = null!;

    public string Reason { get; private set; } = null!;

    public Guid ApproverEmployeeId { get; private set; }

    public string? RiskDescription { get; private set; }

    public string? CompensatingControl { get; private set; }

    public DateOnly StartDate { get; private set; }

    public DateOnly ExpirationDate { get; private set; }

    public ComplianceExceptionStatus Status { get; private set; }

    public string? RevocationReason { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    private ComplianceException()
    {
    }

    public static ComplianceException Create(
        string requirement, string reason, Guid approverEmployeeId, string? riskDescription, string? compensatingControl,
        DateOnly startDate, DateOnly expirationDate)
    {
        if (string.IsNullOrWhiteSpace(requirement))
            throw new ArgumentException("Requirement is required.", nameof(requirement));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        if (approverEmployeeId == Guid.Empty)
            throw new ArgumentException("Approver is required.", nameof(approverEmployeeId));

        if (expirationDate < startDate)
            throw new ArgumentException("Expiration date cannot be before the start date.", nameof(expirationDate));

        return new ComplianceException
        {
            Requirement = requirement.Trim(),
            Reason = reason.Trim(),
            ApproverEmployeeId = approverEmployeeId,
            RiskDescription = string.IsNullOrWhiteSpace(riskDescription) ? null : riskDescription.Trim(),
            CompensatingControl = string.IsNullOrWhiteSpace(compensatingControl) ? null : compensatingControl.Trim(),
            StartDate = startDate,
            ExpirationDate = expirationDate,
            Status = ComplianceExceptionStatus.Active
        };
    }

    public void Revoke(string reason, DateTimeOffset revokedAt)
    {
        if (Status != ComplianceExceptionStatus.Active)
            throw new InvalidOperationException("Only an active compliance exception can be revoked.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A revocation reason is required.", nameof(reason));

        Status = ComplianceExceptionStatus.Revoked;
        RevocationReason = reason.Trim();
        RevokedAt = revokedAt;
    }

    public void MarkExpired()
    {
        if (Status != ComplianceExceptionStatus.Active)
            throw new InvalidOperationException("Only an active compliance exception can be marked expired.");

        Status = ComplianceExceptionStatus.Expired;
    }
}
