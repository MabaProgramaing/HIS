namespace GreenLand.Application.Features.Hr.SalaryStructures.DTOs;

public sealed record SalaryBandDto(
    Guid Id,
    Guid JobGradeId,
    string JobGradeName,
    Guid? FacilityId,
    string? FacilityName,
    decimal MinSalary,
    decimal MidSalary,
    decimal MaxSalary,
    bool IsActive,
    DateTimeOffset CreatedAt);
