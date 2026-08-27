using GreenLand.Application.Features.Hr.WorkloadAssessments;

namespace GreenLand.Application.Features.Hr.Dashboards.DTOs;

public sealed record ClinicalStaffingByFacilityRowDto(Guid FacilityId, string FacilityName, int CurrentHeadcount, decimal CurrentFte);

public sealed record ClinicalStaffingByOrgUnitRowDto(
    Guid OrgUnitId, string OrgUnitName, string OrgUnitType, Guid FacilityId, string? FacilityName, int CurrentHeadcount, decimal CurrentFte);

public sealed record SkillMixRowDto(Guid JobId, string JobName, int CurrentHeadcount, decimal PercentOfTotal);

public sealed record ClinicalCoverageSummaryDto(int CurrentHeadcount, int RequiredHeadcount, int Gap);

/// <summary>The Clinical Workforce Dashboard (spec §117). See
/// <see cref="Queries.GetClinicalWorkforceDashboard.GetClinicalWorkforceDashboardQueryHandler"/> for exactly
/// how each figure is derived and which existing calculator/report logic it reuses.</summary>
public sealed record ClinicalWorkforceDashboardDto(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    IReadOnlyList<ClinicalStaffingByFacilityRowDto> StaffByFacility,
    IReadOnlyList<ClinicalStaffingByOrgUnitRowDto> StaffByOrgUnit,
    IReadOnlyList<StaffingCoverageRowDto> Coverage,
    IReadOnlyList<SkillMixRowDto> SkillMix,
    decimal? CredentialCompliancePercent,
    int LicenseExpirationsNext90Days,
    decimal? PrivilegeCompliancePercent,
    decimal? TrainingCompliancePercent,
    ClinicalCoverageSummaryDto? NurseCoverage,
    ClinicalCoverageSummaryDto? PhysicianCoverage,
    int OnCallAssignmentCount,
    int OvertimeRiskFindingCount);
