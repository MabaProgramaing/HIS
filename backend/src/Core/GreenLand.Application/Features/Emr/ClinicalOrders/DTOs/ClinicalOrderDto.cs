namespace GreenLand.Application.Features.Emr.ClinicalOrders.DTOs;

public sealed record ClinicalOrderDto(
    Guid Id,
    Guid PatientId,
    Guid EncounterId,
    string OrderType,
    string Priority,
    Guid OrderingProviderId,
    DateTimeOffset OrderedAt,
    DateTimeOffset? RequestedAt,
    string ClinicalIndication,
    string? Instructions,
    string Status,
    string? CancellationReason,
    Guid? RelatedDiagnosisId,
    Guid? LabTestDefinitionId = null,
    Guid? RadiologyStudyDefinitionId = null,
    Guid? ProcedureDefinitionId = null,
    string? OrderableName = null);
