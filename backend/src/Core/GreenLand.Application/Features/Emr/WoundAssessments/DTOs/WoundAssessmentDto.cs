namespace GreenLand.Application.Features.Emr.WoundAssessments.DTOs;

public sealed record WoundAssessmentDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    Guid? AnatomicalStructureId,
    string Laterality,
    string Location,
    string WoundType,
    decimal? LengthCm,
    decimal? WidthCm,
    decimal? DepthCm,
    string? Stage,
    string? Appearance,
    string? Exudate,
    string? Odor,
    string? SurroundingSkin,
    int? Pain,
    string? Treatment,
    string? Dressing,
    DateOnly? FollowUpDate,
    Guid AssessedBy,
    DateTimeOffset AssessedAt);
