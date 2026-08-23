namespace GreenLand.Application.Features.Hr.CostCenters.DTOs;

public sealed record CostCenterDto(
    Guid Id,
    Guid FacilityId,
    string FacilityName,
    string Code,
    string Name,
    string? ArabicName,
    bool IsActive,
    DateTimeOffset CreatedAt);
