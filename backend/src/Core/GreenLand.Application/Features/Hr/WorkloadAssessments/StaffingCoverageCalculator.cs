using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments;

public sealed record StaffingCoverageRowDto(
    Guid OrgUnitId,
    string OrgUnitName,
    Guid FacilityId,
    Guid JobId,
    string JobName,
    string MetricType,
    int RequiredHeadcount,
    int CurrentHeadcount,
    int Gap);

/// <summary>
/// Workload-based required-vs-current coverage (spec §87) computed across every org unit in scope that has
/// at least one recorded <see cref="WorkloadAssessment"/> -- the "as of now" sibling of
/// <c>GetRequiredStaffingForAssessmentQueryHandler</c> (which computes the same thing for one specific
/// assessment) and of <c>GetWorkforceReportQueryHandler</c>'s private SkillGaps builder (which runs the
/// identical computation bounded to a caller-supplied period). This helper is deliberately NOT period-bound:
/// it always reads each org unit's most recently recorded assessment, matching how the Clinical Workforce
/// Dashboard (spec §117, "Current Coverage") and Predictive Analytics' Understaffing Risk (spec §119) both
/// want a live, current-state answer rather than a historical-period one. Extracted as a shared static
/// helper (this build's "one real computation, not nested MediatR dispatch" convention -- see
/// <c>WorkforcePlanningCalculator</c>) so both of those consumers genuinely reuse one computation instead of
/// each re-deriving it a second time.
/// </summary>
public static class StaffingCoverageCalculator
{
    public static async Task<List<StaffingCoverageRowDto>> ComputeAsync(
        IApplicationDbContext dbContext, Guid? facilityId, Guid? orgUnitId, CancellationToken cancellationToken)
    {
        var orgUnitsQuery = dbContext.OrgUnits.AsNoTracking().AsQueryable();

        if (facilityId is not null)
            orgUnitsQuery = orgUnitsQuery.Where(u => u.FacilityId == facilityId);

        if (orgUnitId is not null)
            orgUnitsQuery = orgUnitsQuery.Where(u => u.Id == orgUnitId);

        var orgUnits = await orgUnitsQuery.Select(u => new { u.Id, u.Name, u.FacilityId }).ToListAsync(cancellationToken);
        var orgUnitIds = orgUnits.Select(u => u.Id).ToList();

        if (orgUnitIds.Count == 0)
            return [];

        var assessments = await dbContext.WorkloadAssessments.AsNoTracking()
            .Where(a => orgUnitIds.Contains(a.OrgUnitId))
            .ToListAsync(cancellationToken);

        if (assessments.Count == 0)
            return [];

        var latestAssessmentByOrgUnit = assessments
            .GroupBy(a => a.OrgUnitId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.PeriodEnd).First());

        var assessedOrgUnitIds = latestAssessmentByOrgUnit.Keys.ToList();

        var standards = await dbContext.StaffingStandards.AsNoTracking()
            .Where(s => assessedOrgUnitIds.Contains(s.OrgUnitId) && s.IsActive)
            .ToListAsync(cancellationToken);

        standards = standards
            .Where(s => s.EffectiveFrom <= latestAssessmentByOrgUnit[s.OrgUnitId].PeriodEnd
                && (s.EffectiveTo == null || s.EffectiveTo >= latestAssessmentByOrgUnit[s.OrgUnitId].PeriodStart))
            .ToList();

        var jobIds = standards.Select(s => s.JobId).Distinct().ToList();

        var jobNames = await dbContext.Jobs.AsNoTracking()
            .Where(j => jobIds.Contains(j.Id))
            .ToDictionaryAsync(j => j.Id, j => j.Name, cancellationToken);

        var filledCounts = await dbContext.Positions.AsNoTracking()
            .Where(p => assessedOrgUnitIds.Contains(p.OrgUnitId) && p.Status == PositionStatus.Filled && jobIds.Contains(p.JobId))
            .GroupBy(p => new { p.OrgUnitId, p.JobId })
            .Select(g => new { g.Key.OrgUnitId, g.Key.JobId, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var filledMap = filledCounts.ToDictionary(x => (x.OrgUnitId, x.JobId), x => x.Count);
        var orgUnitInfo = orgUnits.ToDictionary(u => u.Id, u => (u.Name, u.FacilityId));

        var rows = new List<StaffingCoverageRowDto>();

        foreach (var standard in standards)
        {
            var assessment = latestAssessmentByOrgUnit[standard.OrgUnitId];
            var metricValue = assessment.GetMetricValue(standard.MetricType);

            if (metricValue is null)
                continue;

            var required = (int)Math.Ceiling(metricValue.Value / standard.WorkloadUnitsPerStaff);
            var current = filledMap.GetValueOrDefault((standard.OrgUnitId, standard.JobId), 0);
            var (name, unitFacilityId) = orgUnitInfo[standard.OrgUnitId];

            rows.Add(new StaffingCoverageRowDto(
                standard.OrgUnitId, name, unitFacilityId, standard.JobId, jobNames.GetValueOrDefault(standard.JobId, "(unknown job)"),
                standard.MetricType.ToString(), required, current, required - current));
        }

        return rows;
    }
}
