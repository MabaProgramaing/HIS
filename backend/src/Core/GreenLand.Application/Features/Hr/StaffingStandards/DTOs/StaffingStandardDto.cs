namespace GreenLand.Application.Features.Hr.StaffingStandards.DTOs;

public sealed record StaffingStandardDto(
    Guid Id,
    Guid OrgUnitId,
    string OrgUnitName,
    Guid JobId,
    string JobName,
    string MetricType,
    decimal WorkloadUnitsPerStaff,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    bool IsActive,
    DateTimeOffset CreatedAt);
