using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkloadAssessments.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.GetRequiredStaffingForAssessment;

/// <summary>
/// Live workload-based staffing computation (spec §87): for the assessment's org unit, finds every active
/// <see cref="StaffingStandard"/> effective at some point during the assessment's period, reads the
/// matching workload metric the assessment actually recorded, and computes
/// RequiredHeadcount = Ceiling(metric value / <see cref="StaffingStandard.WorkloadUnitsPerStaff"/>) against
/// the org unit's real current filled headcount for that job (a live <see cref="Position"/> count, not a
/// stored field) -- deliberately never cached, so a later edit to either the assessment's metrics or the
/// standard's rate is reflected the next time this runs, with no stale row to invalidate.
/// </summary>
public sealed class GetRequiredStaffingForAssessmentQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRequiredStaffingForAssessmentQuery, Result<RequiredStaffingForAssessmentDto>>
{
    public async Task<Result<RequiredStaffingForAssessmentDto>> Handle(
        GetRequiredStaffingForAssessmentQuery request, CancellationToken cancellationToken)
    {
        var assessment = await dbContext.WorkloadAssessments.AsNoTracking()
            .FirstOrDefaultAsync(w => w.Id == request.AssessmentId, cancellationToken);

        if (assessment is null)
        {
            return Result.Failure<RequiredStaffingForAssessmentDto>(
                Error.NotFound("WorkloadAssessment.NotFound", $"Workload assessment '{request.AssessmentId}' was not found."));
        }

        var orgUnit = await dbContext.OrgUnits.AsNoTracking().FirstOrDefaultAsync(u => u.Id == assessment.OrgUnitId, cancellationToken);

        // "Effective at the assessment's period" = the standard's own effective window overlaps the
        // assessment's period at all, matching how every other effective-dated lookup in this codebase
        // (LeavePolicy, PayrollComponent) resolves "which row applies as of a date range."
        var standards = await dbContext.StaffingStandards.AsNoTracking()
            .Where(s => s.OrgUnitId == assessment.OrgUnitId && s.IsActive
                && s.EffectiveFrom <= assessment.PeriodEnd
                && (s.EffectiveTo == null || s.EffectiveTo >= assessment.PeriodStart))
            .ToListAsync(cancellationToken);

        var jobIds = standards.Select(s => s.JobId).Distinct().ToList();

        var jobNames = await dbContext.Jobs.AsNoTracking()
            .Where(j => jobIds.Contains(j.Id))
            .ToDictionaryAsync(j => j.Id, j => j.Name, cancellationToken);

        var filledCounts = await dbContext.Positions.AsNoTracking()
            .Where(p => p.OrgUnitId == assessment.OrgUnitId && p.Status == PositionStatus.Filled && jobIds.Contains(p.JobId))
            .GroupBy(p => p.JobId)
            .Select(g => new { JobId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.JobId, x => x.Count, cancellationToken);

        var rows = new List<RequiredStaffingRowDto>();

        foreach (var standard in standards)
        {
            var metricValue = assessment.GetMetricValue(standard.MetricType);

            // No recorded value for this standard's metric this period -- nothing to compute against,
            // so this standard is silently skipped rather than treated as a zero requirement.
            if (metricValue is null)
                continue;

            var requiredHeadcount = (int)Math.Ceiling(metricValue.Value / standard.WorkloadUnitsPerStaff);
            var currentFilled = filledCounts.GetValueOrDefault(standard.JobId, 0);

            rows.Add(new RequiredStaffingRowDto(
                standard.Id, standard.JobId, jobNames.GetValueOrDefault(standard.JobId, "(unknown job)"),
                standard.MetricType.ToString(), metricValue.Value, standard.WorkloadUnitsPerStaff,
                requiredHeadcount, currentFilled, requiredHeadcount - currentFilled));
        }

        return Result.Success(new RequiredStaffingForAssessmentDto(
            assessment.Id, assessment.OrgUnitId, orgUnit?.Name ?? "(unknown org unit)",
            assessment.PeriodStart, assessment.PeriodEnd, rows.OrderBy(r => r.JobName).ToList()));
    }
}
