using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A job offer extended for a <see cref="JobApplication"/> (spec §16). Revisions create a new version
/// (mirroring <see cref="EmploymentContract"/>'s Renewal/Amendment pattern) rather than editing terms
/// after the offer has been sent. "Electronic acceptance/signature" is candidate-confirmed metadata
/// (<see cref="CandidateSignedAt"/>) -- the same honest substitute used for contract signatures until a
/// real e-signature provider is chosen.
/// </summary>
public sealed class Offer : AuditableEntity
{
    public string OfferNumber { get; private set; } = null!;

    public Guid ApplicationId { get; private set; }

    public int Version { get; private set; }

    public Guid? SupersedesOfferId { get; private set; }

    public Guid PositionId { get; private set; }

    public ContractType ContractType { get; private set; }

    public decimal Salary { get; private set; }

    public decimal? AllowancesTotal { get; private set; }

    public string? BenefitsSummary { get; private set; }

    public DateOnly JoiningDate { get; private set; }

    public int? ProbationMonths { get; private set; }

    public string? Conditions { get; private set; }

    public DateOnly? ExpiryDate { get; private set; }

    public OfferStatus Status { get; private set; }

    public Guid? ApprovedByEmployeeId { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset? RespondedAt { get; private set; }

    public DateTimeOffset? CandidateSignedAt { get; private set; }

    public string? DeclineReason { get; private set; }

    public string? WithdrawReason { get; private set; }

    private Offer()
    {
    }

    public static Offer Create(
        string offerNumber,
        Guid applicationId,
        Guid positionId,
        ContractType contractType,
        decimal salary,
        decimal? allowancesTotal,
        string? benefitsSummary,
        DateOnly joiningDate,
        int? probationMonths,
        string? conditions,
        DateOnly? expiryDate,
        int version = 1,
        Guid? supersedesOfferId = null)
    {
        if (string.IsNullOrWhiteSpace(offerNumber))
            throw new ArgumentException("Offer number is required.", nameof(offerNumber));

        if (applicationId == Guid.Empty)
            throw new ArgumentException("Application is required.", nameof(applicationId));

        if (positionId == Guid.Empty)
            throw new ArgumentException("Position is required.", nameof(positionId));

        if (salary <= 0)
            throw new ArgumentException("Salary must be greater than 0.", nameof(salary));

        if (expiryDate is not null && expiryDate < joiningDate)
            throw new ArgumentException("Expiry date cannot be before the joining date.", nameof(expiryDate));

        return new Offer
        {
            OfferNumber = offerNumber.Trim().ToUpperInvariant(),
            ApplicationId = applicationId,
            Version = version,
            SupersedesOfferId = supersedesOfferId,
            PositionId = positionId,
            ContractType = contractType,
            Salary = salary,
            AllowancesTotal = allowancesTotal,
            BenefitsSummary = string.IsNullOrWhiteSpace(benefitsSummary) ? null : benefitsSummary.Trim(),
            JoiningDate = joiningDate,
            ProbationMonths = probationMonths,
            Conditions = string.IsNullOrWhiteSpace(conditions) ? null : conditions.Trim(),
            ExpiryDate = expiryDate,
            Status = OfferStatus.Draft
        };
    }

    public void SubmitForApproval()
    {
        if (Status != OfferStatus.Draft)
            throw new InvalidOperationException("Only a draft offer can be submitted for approval.");

        Status = OfferStatus.PendingApproval;
    }

    public void Approve(Guid approvedByEmployeeId, DateTimeOffset approvedAt)
    {
        if (Status != OfferStatus.PendingApproval)
            throw new InvalidOperationException("Only an offer pending approval can be approved.");

        Status = OfferStatus.Approved;
        ApprovedByEmployeeId = approvedByEmployeeId;
        ApprovedAt = approvedAt;
    }

    public void Send(DateTimeOffset sentAt)
    {
        if (Status != OfferStatus.Approved)
            throw new InvalidOperationException("Only an approved offer can be sent.");

        Status = OfferStatus.Sent;
        SentAt = sentAt;
    }

    public void Accept(DateTimeOffset respondedAt, DateTimeOffset signedAt)
    {
        if (Status != OfferStatus.Sent)
            throw new InvalidOperationException("Only a sent offer can be accepted.");

        Status = OfferStatus.Accepted;
        RespondedAt = respondedAt;
        CandidateSignedAt = signedAt;
    }

    public void Decline(string? reason, DateTimeOffset respondedAt)
    {
        if (Status != OfferStatus.Sent)
            throw new InvalidOperationException("Only a sent offer can be declined.");

        Status = OfferStatus.Declined;
        RespondedAt = respondedAt;
        DeclineReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void Withdraw(string? reason)
    {
        if (Status is not (OfferStatus.Draft or OfferStatus.PendingApproval or OfferStatus.Approved or OfferStatus.Sent))
            throw new InvalidOperationException("This offer can no longer be withdrawn.");

        Status = OfferStatus.Withdrawn;
        WithdrawReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }

    public void MarkExpired()
    {
        if (Status != OfferStatus.Sent)
            throw new InvalidOperationException("Only a sent offer can expire.");

        Status = OfferStatus.Expired;
    }

    public void MarkSuperseded()
    {
        if (Status is OfferStatus.Accepted or OfferStatus.Withdrawn or OfferStatus.Superseded)
            throw new InvalidOperationException("This offer can no longer be superseded.");

        Status = OfferStatus.Superseded;
    }
}
