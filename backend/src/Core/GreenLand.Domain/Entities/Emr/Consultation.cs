using GreenLand.Domain.Common;
using GreenLand.Domain.Events;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// The clinical Q&amp;A act of one provider asking another a specific clinical question and
/// getting an answer back (spec §50). Request and response fields live on one entity, not split
/// into a request/result pair like ClinicalOrder/LaboratoryResult -- spec lists both under one
/// continuous "Consultations shall support" list, describing one lifecycle rather than two
/// linked facts. Optionally references the Referral that triggered it, but stands alone when
/// there isn't one (e.g. a same-admission "curbside" consult with no formal referral).
/// </summary>
public sealed class Consultation : AuditableEntity
{
    public Guid PatientId { get; private set; }

    public Guid EncounterId { get; private set; }

    public Guid? ReferralId { get; private set; }

    public Guid RequestingProviderId { get; private set; }

    /// <summary>Coded specialty ("specialty" catalog, policy §16); <see cref="RequestedSpecialty"/> keeps the text snapshot.</summary>
    public Guid? RequestedSpecialtyItemId { get; private set; }

    public string RequestedSpecialty { get; private set; } = null!;

    public string ClinicalQuestion { get; private set; } = null!;

    public OrderPriority Priority { get; private set; }

    public Guid? ConsultantId { get; private set; }

    public string? Response { get; private set; }

    public string? Recommendations { get; private set; }

    public string? FollowUpInstructions { get; private set; }

    public ConsultationStatus Status { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset? RespondedAt { get; private set; }

    /// <summary>Coded decline/cancel reason ("reason-cancellation" catalog, policy §16); the Response field keeps the text snapshot.</summary>
    public Guid? DeclineCancelReasonItemId { get; private set; }

    private Consultation()
    {
    }

    public static Consultation Create(
        Guid patientId,
        Guid encounterId,
        Guid requestingProviderId,
        string requestedSpecialty,
        string clinicalQuestion,
        OrderPriority priority,
        DateTimeOffset requestedAt,
        Guid? referralId = null,
        Guid? requestedSpecialtyItemId = null)
    {
        if (patientId == Guid.Empty)
            throw new ArgumentException("Patient is required.", nameof(patientId));

        if (encounterId == Guid.Empty)
            throw new ArgumentException("Encounter is required.", nameof(encounterId));

        if (requestingProviderId == Guid.Empty)
            throw new ArgumentException("Requesting provider is required.", nameof(requestingProviderId));

        if (string.IsNullOrWhiteSpace(requestedSpecialty))
            throw new ArgumentException("Requested specialty is required.", nameof(requestedSpecialty));

        if (string.IsNullOrWhiteSpace(clinicalQuestion))
            throw new ArgumentException("Clinical question is required.", nameof(clinicalQuestion));

        var consultation = new Consultation
        {
            PatientId = patientId,
            EncounterId = encounterId,
            ReferralId = referralId,
            RequestingProviderId = requestingProviderId,
            RequestedSpecialtyItemId = requestedSpecialtyItemId,
            RequestedSpecialty = requestedSpecialty.Trim(),
            ClinicalQuestion = clinicalQuestion.Trim(),
            Priority = priority,
            Status = ConsultationStatus.Requested,
            RequestedAt = requestedAt,
        };

        consultation.AddDomainEvent(new ConsultationRequestedDomainEvent(
            consultation.Id, consultation.PatientId, consultation.RequestedSpecialty, consultation.ClinicalQuestion));

        return consultation;
    }

    public void Accept(Guid consultantId)
    {
        if (consultantId == Guid.Empty)
            throw new ArgumentException("A consultant is required to accept a consultation.", nameof(consultantId));

        ConsultantId = consultantId;

        TransitionTo(ConsultationStatus.Accepted, null, ConsultationStatus.Requested);
    }

    public void Complete(string response, string? recommendations, string? followUpInstructions, DateTimeOffset respondedAt)
    {
        if (string.IsNullOrWhiteSpace(response))
            throw new ArgumentException("A response is required to complete a consultation.", nameof(response));

        Response = response.Trim();
        Recommendations = string.IsNullOrWhiteSpace(recommendations) ? null : recommendations.Trim();
        FollowUpInstructions = string.IsNullOrWhiteSpace(followUpInstructions) ? null : followUpInstructions.Trim();
        RespondedAt = respondedAt;

        TransitionTo(ConsultationStatus.Completed, Response, ConsultationStatus.Requested, ConsultationStatus.Accepted);
    }

    public void Decline(string reason, Guid? reasonItemId = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to decline a consultation.", nameof(reason));

        DeclineCancelReasonItemId = reasonItemId;
        TransitionTo(ConsultationStatus.Declined, reason.Trim(), ConsultationStatus.Requested);
    }

    public void Cancel(string reason, Guid? reasonItemId = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("A reason is required to cancel a consultation.", nameof(reason));

        DeclineCancelReasonItemId = reasonItemId;
        TransitionTo(ConsultationStatus.Cancelled, reason.Trim(), ConsultationStatus.Requested, ConsultationStatus.Accepted);
    }

    private void TransitionTo(ConsultationStatus target, string? response, params ConsultationStatus[] allowedFrom)
    {
        if (!allowedFrom.Contains(Status))
            throw new InvalidOperationException($"Cannot move a consultation from status '{Status}' to '{target}'.");

        var previousStatus = Status;
        Status = target;

        AddDomainEvent(new ConsultationStatusChangedDomainEvent(Id, PatientId, previousStatus, target, response));
    }
}
