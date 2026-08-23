namespace GreenLand.Application.Features.Emr.ImagingStudies.DTOs;

public sealed record ImagingStudyDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    Guid? ClinicalOrderId,
    string Modality,
    string BodyPart,
    string Laterality,
    DateTimeOffset? RequestedAt,
    DateTimeOffset? PerformedAt,
    Guid OrderingProviderId,
    string Indication,
    string Status,
    Guid? RadiologistId,
    string? Report,
    string? Impression,
    string? Findings,
    Guid? RelatedDiagnosisId,
    string? ExternalImageReference,
    bool IsExternal,
    string? SourceFacility);
