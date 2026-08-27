namespace GreenLand.Application.Features.Emr.Procedures.DTOs;

public sealed record ProcedureRecordDto(
    Guid Id,
    Guid PatientId,
    Guid? EncounterId,
    Guid? ClinicalOrderId,
    Guid? ProcedureDefinitionId,
    string ProcedureName,
    Guid? IndicationDiagnosisId,
    string? Indication,
    DateTimeOffset PerformedAt,
    string? Location,
    Guid ProviderId,
    string? Assistants,
    string? Findings,
    string? Complications,
    string? Outcome,
    string? MaterialsUsed,
    string? Notes);
