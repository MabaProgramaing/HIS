using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.DTOs;

/// <summary>One (Job, WorkloadMetricType) row of the live required-vs-current staffing computation for a
/// <see cref="WorkloadAssessment"/> (spec §87) -- <see cref="RequiredHeadcount"/> is
/// Ceiling(metric value / <see cref="WorkloadUnitsPerStaff"/>), never stored, always recomputed from the
/// matching active <see cref="StaffingStandard"/> and the assessment's own recorded metric value.</summary>
public sealed record RequiredStaffingRowDto(
    Guid StaffingStandardId,
    Guid JobId,
    string JobName,
    string MetricType,
    decimal MetricValue,
    decimal WorkloadUnitsPerStaff,
    int RequiredHeadcount,
    int CurrentFilledHeadcount,
    int ShortfallOrSurplus);

public sealed record RequiredStaffingForAssessmentDto(
    Guid WorkloadAssessmentId,
    Guid OrgUnitId,
    string OrgUnitName,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    IReadOnlyList<RequiredStaffingRowDto> Rows);
