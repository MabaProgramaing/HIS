using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A question the pharmacist put to the prescriber about an order, and the answer (spec §16). The
/// pharmacy owns the clinical conversation; notifying the prescriber is the shared platform's job,
/// so there is no channel or delivery state here.
/// </summary>
public sealed class PrescriberClarification : AuditableEntity
{
    public Guid PharmacyOrderId { get; private set; }

    /// <summary>The order version the question was raised against.</summary>
    public int OrderVersion { get; private set; }

    /// <summary>What kind of problem prompted the question -- the same structured vocabulary as verification findings.</summary>
    public VerificationIssueType IssueType { get; private set; }

    public string Question { get; private set; } = null!;

    public Guid RaisedByUserId { get; private set; }

    public DateTimeOffset RaisedAt { get; private set; }

    /// <summary>The prescriber the question was directed at, resolved from the clinical order.</summary>
    public Guid? PrescriberUserId { get; private set; }

    public ClarificationStatus Status { get; private set; }

    public string? Response { get; private set; }

    public Guid? RespondedByUserId { get; private set; }

    /// <summary>
    /// The allergy record this question is about (spec §19; HIS-087). Set when pharmacy asks the
    /// prescriber to confirm or correct an allergy rather than the order: the answer belongs to that
    /// row, and without the link a reviewer cannot tell which of three recorded allergies was queried.
    /// </summary>
    public Guid? RelatedAllergyId { get; private set; }

    /// <summary>Links the question to the allergy it is about.</summary>
    public void AboutAllergy(Guid allergyId) => RelatedAllergyId = allergyId;

    public DateTimeOffset? RespondedAt { get; private set; }

    private PrescriberClarification()
    {
    }

    public static PrescriberClarification Create(
        Guid pharmacyOrderId,
        int orderVersion,
        VerificationIssueType issueType,
        string question,
        Guid raisedByUserId,
        DateTimeOffset raisedAt,
        Guid? prescriberUserId = null)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (string.IsNullOrWhiteSpace(question))
            throw new ArgumentException("A question is required.", nameof(question));

        if (raisedByUserId == Guid.Empty)
            throw new ArgumentException("A raising user is required.", nameof(raisedByUserId));

        return new PrescriberClarification
        {
            PharmacyOrderId = pharmacyOrderId,
            OrderVersion = orderVersion,
            IssueType = issueType,
            Question = question.Trim(),
            RaisedByUserId = raisedByUserId,
            RaisedAt = raisedAt,
            PrescriberUserId = prescriberUserId,
            Status = ClarificationStatus.Open,
        };
    }

    public void Answer(string response, Guid respondedByUserId, DateTimeOffset respondedAt)
    {
        if (string.IsNullOrWhiteSpace(response))
            throw new ArgumentException("A response is required.", nameof(response));

        if (Status is not ClarificationStatus.Open)
            throw new InvalidOperationException($"A clarification in status '{Status}' cannot be answered.");

        Status = ClarificationStatus.Answered;
        Response = response.Trim();
        RespondedByUserId = respondedByUserId;
        RespondedAt = respondedAt;
    }

    /// <summary>Announces a new question so the shared platform can raise the prescriber's task (spec §3.3, §49.2).</summary>
    public void RaiseRaised(Guid patientId) =>
        AddDomainEvent(new ClarificationRequestedDomainEvent(
            Id, PharmacyOrderId, patientId, PrescriberUserId, IssueType.ToString()));

    public void RaiseResolved(Guid patientId) =>
        AddDomainEvent(new ClarificationResolvedDomainEvent(Id, PharmacyOrderId, patientId));

    /// <summary>Closes a question that no longer applies -- e.g. the prescriber amended the order instead of replying.</summary>
    public void Withdraw()
    {
        if (Status is not ClarificationStatus.Open)
            throw new InvalidOperationException($"A clarification in status '{Status}' cannot be withdrawn.");

        Status = ClarificationStatus.Withdrawn;
    }
}
