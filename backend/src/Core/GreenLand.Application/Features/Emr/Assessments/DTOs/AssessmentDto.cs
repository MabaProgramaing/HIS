namespace GreenLand.Application.Features.Emr.Assessments.DTOs;

public sealed record AssessmentDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    string AssessmentType,
    decimal? Score,
    string? Interpretation,
    string Findings,
    string? Notes,
    Guid AssessedBy,
    DateTimeOffset AssessedAt,
    Guid? AssessmentTypeItemId = null,
    Guid? CorrectsAssessmentId = null,
    DateTimeOffset? EnteredInErrorAt = null,
    string? EnteredInErrorReason = null);
