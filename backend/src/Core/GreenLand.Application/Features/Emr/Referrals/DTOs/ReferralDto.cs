namespace GreenLand.Application.Features.Emr.Referrals.DTOs;

public sealed record ReferralDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    Guid ReferringProviderId,
    Guid? ReceivingProviderId,
    string Specialty,
    string Reason,
    string Urgency,
    Guid? DiagnosisId,
    string? SupportingNotes,
    string ReferralType,
    string Direction,
    string Status,
    string? Outcome,
    DateTimeOffset ReferredAt,
    DateTimeOffset CreatedAt,
    Guid? SpecialtyItemId = null,
    Guid? ReasonItemId = null,
    Guid? OutcomeReasonItemId = null);
