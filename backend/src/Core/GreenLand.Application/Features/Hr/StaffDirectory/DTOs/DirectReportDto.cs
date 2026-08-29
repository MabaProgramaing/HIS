namespace GreenLand.Application.Features.Hr.StaffDirectory.DTOs;

/// <summary>One effective-dated <see cref="GreenLand.Domain.Entities.Hr.EmploymentAssignment"/> period
/// naming this employee as manager (spec §29: "Organizational chart based on effective-dated direct
/// manager relationships"). <see cref="IsActingOrTemporary"/> surfaces the spec's own "Display
/// acting/temporary manager status with date ranges" requirement, derived from the assignment's own
/// <c>ChangeType</c> rather than a new field.</summary>
public sealed record DirectReportDto(
    Guid EmployeeId,
    string EmployeeNumber,
    string FullName,
    string? JobTitle,
    bool IsActingOrTemporary,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);
