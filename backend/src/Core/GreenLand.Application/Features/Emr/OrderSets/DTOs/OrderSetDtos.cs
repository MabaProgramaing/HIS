namespace GreenLand.Application.Features.Emr.OrderSets.DTOs;

public sealed record OrderSetItemDto(
    Guid Id,
    string OrderType,
    string OrderableName,
    string DefaultPriority,
    string? DefaultInstructions,
    bool SelectedByDefault,
    int DisplayOrder,
    Guid? LabTestDefinitionId,
    Guid? RadiologyStudyDefinitionId,
    Guid? ProcedureDefinitionId);

public sealed record OrderSetDto(
    Guid Id,
    string Name,
    string? NameAr,
    Guid? SpecialtyItemId,
    string? Specialty,
    Guid? IndicationDiagnosisId,
    string? Indication,
    string? Description,
    int Version,
    string Status,
    Guid? SupersedesOrderSetId,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? RetiredAt,
    IReadOnlyList<OrderSetItemDto> Items);

public sealed record ClinicianOrderFavouriteDto(
    Guid Id,
    string OrderType,
    string OrderableName,
    string DefaultPriority,
    string? DefaultInstructions,
    Guid? LabTestDefinitionId,
    Guid? RadiologyStudyDefinitionId,
    Guid? ProcedureDefinitionId);
