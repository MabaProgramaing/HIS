namespace GreenLand.Application.Features.Emr.Consultations.DTOs;

/// <summary>A consultation still awaiting a consultant's response, with patient identity (spec §58).</summary>
public sealed record PendingConsultationWorklistItemDto(
    Guid Id,
    Guid PatientId,
    string PatientFirstName,
    string PatientLastName,
    string Mrn,
    string RequestedSpecialty,
    string ClinicalQuestion,
    string Priority,
    string Status,
    Guid RequestingProviderId,
    string? RequestingProviderName,
    DateTimeOffset RequestedAt);
