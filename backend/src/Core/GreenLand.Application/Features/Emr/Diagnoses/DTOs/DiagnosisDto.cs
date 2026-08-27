namespace GreenLand.Application.Features.Emr.Diagnoses.DTOs;

public sealed record DiagnosisDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    Guid? ProblemId,
    string CodeSystem,
    string Code,
    string CodeDisplay,
    string ClinicalText,
    string DiagnosisType,
    string Status,
    Guid? ProviderId,
    DateTimeOffset DiagnosedAt,
    Guid? DiagnosisDefinitionId = null);
