using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The administrative record of sending a patient's care to another provider (spec §49) --
/// distinct from <see cref="Consultation"/>, which is the clinical Q&amp;A act itself. A
/// consultation may optionally reference the referral that triggered it, but neither requires
/// the other (an external referral may have no tracked consultation; a same-admission "curbside"
/// consultation may have no formal referral).
/// </summary>
public sealed class Referral : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public Guid ReferringProviderId { get; private set; }

    public Guid? ReceivingProviderId { get; private set; }

    /// <summary>Coded specialty ("specialty" catalog, policy §16); <see cref="Specialty"/> keeps the text snapshot.</summary>
    public Guid? SpecialtyItemId { get; private set; }

    public string Specialty { get; private set; } = null!;

    /// <summary>Coded referral reason ("reason-referral" catalog, policy §16); <see cref="Reason"/> keeps the text snapshot.</summary>
    public Guid? ReasonItemId { get; private set; }

    public string Reason { get; private set; } = null!;

    public OrderPriority Urgency { get; private set; }

    public Guid? DiagnosisId { get; private set; }

    public string? SupportingNotes { get; private set; }

    public ReferralType ReferralType { get; private set; }

    public ReferralDirection Direction { get; private set; }

    public ReferralStatus Status { get; private set; }

    public string? Outcome { get; private set; }

    /// <summary>Coded decline/cancel reason ("reason-referral-rejection" catalog, policy §16); <see cref="Outcome"/> keeps the text snapshot.</summary>
    public Guid? OutcomeReasonItemId { get; private set; }

    public DateTimeOffset ReferredAt { get; private set; }

    private Referral()
    {
    }

    public static Referral Create(
        Guid patientId,
        Guid encounterId,
        Guid referringProviderId,
        string specialty,
        string reason,
        OrderPriority urgency,
        ReferralType referralType,
        ReferralDirection direction,
        DateTimeOffset referredAt,
        Guid? receivingProviderId = null,
        Guid? diagnosisId = null,
        string? supportingNotes = null,
        Guid? specialtyItemId = null,
        Guid? reasonItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (referringProviderId == Guid.Empty)
            throw new ArgumentException("Referring provider is required.", nameof(referringProviderId));

        if (string.IsNullOrWhiteSpace(specialty))
            throw new ArgumentException("Specialty is required.", nameof(specialty));

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason is required.", nameof(reason));

        var referral = new Referral
        {
            PatientId = patientId,
            EncounterId = encounterId,
            ReferringProviderId = referringProviderId,
            ReceivingProviderId = receivingProviderId,
            SpecialtyItemId = specialtyItemId,
            Specialty = specialty.Trim(),
            ReasonItemId = reasonItemId,
            Reason = reason.Trim(),
            Urgency = urgency,
            DiagnosisId = diagnosisId,
            SupportingNotes = string.IsNullOrWhiteSpace(supportingNotes) ? null : supportingNotes.Trim(),
            ReferralType = referralType,
            Direction = direction,
            Status = ReferralStatus.Pending,
            ReferredAt = referredAt,
        };

        referral.AddDomainEvent(new ReferralCreatedDomainEvent(referral.Id, referral.PatientId, referral.Specialty, referral.Urgency));

        return referral;
    }

    public void Accept(Guid? receivingProviderId)
    {
        if (receivingProviderId is not null)
            ReceivingProviderId = receivingProviderId;

        TransitionTo(ReferralStatus.Accepted, null, ReferralStatus.Pending);
    }

    public void Complete(string outcome)
    {
        if (string.IsNullOrWhiteSpace(outcome))
            throw new ArgumentException("An outcome is required to complete a referral.", nameof(outcome));

        TransitionTo(ReferralStatus.Completed, outcome.Trim(), ReferralStatus.Pending, ReferralStatus.Accepted);
    }

    public void Decline(string reason, Guid? reasonItemId = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to decline a referral.", nameof(reason));

        OutcomeReasonItemId = reasonItemId;
        TransitionTo(ReferralStatus.Declined, reason.Trim(), ReferralStatus.Pending);
    }

    public void Cancel(string reason, Guid? reasonItemId = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to cancel a referral.", nameof(reason));

        OutcomeReasonItemId = reasonItemId;
        TransitionTo(ReferralStatus.Cancelled, reason.Trim(), ReferralStatus.Pending, ReferralStatus.Accepted);
    }

    private void TransitionTo(ReferralStatus target, string? outcome, params ReferralStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
            throw new InvalidOperationException($"Cannot move a referral from status '{Status}' to '{target}'.");

        var previousStatus = Status;
        Status = target;

        if (outcome is not null)
            Outcome = outcome;

        AddDomainEvent(new ReferralStatusChangedDomainEvent(Id, PatientId, previousStatus, target, outcome));
    }
}
