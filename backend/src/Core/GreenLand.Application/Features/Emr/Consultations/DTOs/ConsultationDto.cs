namespace GreenLand.Application.Features.Emr.Consultations.DTOs;

public sealed record ConsultationDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    Guid? ReferralId,
    Guid RequestingProviderId,
    string RequestedSpecialty,
    string ClinicalQuestion,
    string Priority,
    Guid? ConsultantId,
    string? Response,
    string? Recommendations,
    string? FollowUpInstructions,
    string Status,
    DateTimeOffset RequestedAt,
    DateTimeOffset? RespondedAt,
    DateTimeOffset CreatedAt,
    Guid? RequestedSpecialtyItemId = null,
    Guid? DeclineCancelReasonItemId = null);
