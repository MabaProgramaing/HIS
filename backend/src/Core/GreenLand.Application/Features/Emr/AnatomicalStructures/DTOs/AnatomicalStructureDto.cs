namespace GreenLand.Application.Features.Emr.AnatomicalStructures.DTOs;

public sealed record AnatomicalStructureDto(
    Guid Id,
    string Code,
    string DisplayName,
    string AnatomicalSystem,
    string AnatomicalRegion,
    bool SupportsLaterality,
    Guid? ParentStructureId);
