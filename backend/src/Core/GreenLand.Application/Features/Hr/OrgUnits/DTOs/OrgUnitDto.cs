namespace GreenLand.Application.Features.Hr.OrgUnits.DTOs;

public sealed record OrgUnitDto(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    Guid? ParentId,
    string? ParentName,
    string Code,
    string Name,
    string? ArabicName,
    string Type,
    Guid? CostCenterId,
    string? CostCenterName,
    bool IsActive,
    DateTimeOffset CreatedAt,
    Guid? HeadEmployeeId,
    string? HeadEmployeeName);
