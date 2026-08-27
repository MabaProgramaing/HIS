using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Application.Features.Hr.WorkforceCosting;
using GreenLand.Application.Features.Hr.WorkforceCosting.DTOs;
using GreenLand.Application.Features.Hr.WorkforcePlanning;
using GreenLand.Application.Features.Hr.WorkforcePlanning.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetWorkforceReport;

/// <summary>
/// Workforce Reports (spec §108) -- every sub-type reuses <see cref="WorkforcePlanningCalculator"/> or
/// <see cref="WorkforceCostingCalculator"/> instead of recomputing headcount/turnover/cost figures from
/// scratch, per this build's "one real computation per figure" convention (see those calculators'
/// own doc comments for exactly what each figure measures and its documented simplifications).
///
/// WorkforceDemand surfaces each org unit's approved <see cref="WorkforceEstablishment"/>-derived Required
/// Headcount -- the honest, already-approved-plan meaning of "demand" this build can support, not a
/// statistical forecast (see the Predictive Analytics feature for the one forward-looking figure this build
/// attempts, and its own documented limits).
///
/// SkillGaps reuses the workload-based required-vs-current-by-Job computation (spec §87, the same one
/// <c>GetRequiredStaffingForAssessmentQueryHandler</c> runs for a single assessment) across every org unit
/// in scope that has an active <see cref="WorkloadAssessment"/> overlapping the period -- Job is the closest
/// tracked "skill" proxy at the staffing-standard level; this build has no separate org-unit-level
/// required-competency dataset to report a true skill gap against.
/// </summary>
public sealed class GetWorkforceReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetWorkforceReportQuery, Result<ReportResultDto>>
{
    private const int DefaultRetirementAge = 60;
    private const int DefaultRetirementRiskWindowYears = 5;

    public async Task<Result<ReportResultDto>> Handle(GetWorkforceReportQuery request, CancellationToken cancellationToken)
    {
        if (request.ReportType == WorkforceReportType.WorkforceCost)
        {
            var costing = await WorkforceCostingCalculator.ComputeAsync(
                dbContext, request.PeriodStart, request.PeriodEnd, request.FacilityId, request.OrgUnitId, null, cancellationToken);

            return Result.Success(BuildWorkforceCost(costing.Rows, request));
        }

        if (request.ReportType == WorkforceReportType.SkillGaps)
            return Result.Success(await BuildSkillGapsAsync(request, cancellationToken));

        var summary = await WorkforcePlanningCalculator.ComputeAsync(
            dbContext, dateTimeProvider, request.PeriodStart, request.PeriodEnd, request.FacilityId, request.OrgUnitId,
            DefaultRetirementAge, DefaultRetirementRiskWindowYears, cancellationToken);

        return request.ReportType switch
        {
            WorkforceReportType.Headcount => Result.Success(BuildHeadcount(summary.Rows, request)),
            WorkforceReportType.Fte => Result.Success(BuildFte(summary.Rows, request)),
            WorkforceReportType.Vacancies => Result.Success(BuildVacancies(summary.Rows, request)),
            WorkforceReportType.Turnover => Result.Success(BuildTurnover(summary.Rows, request)),
            WorkforceReportType.Retention => Result.Success(BuildRetention(summary.Rows, request)),
            WorkforceReportType.Absenteeism => Result.Success(BuildAbsenteeism(summary.Rows, request)),
            WorkforceReportType.WorkforceDemand => Result.Success(BuildWorkforceDemand(summary.Rows, request)),
            WorkforceReportType.LaborCostPerDepartment => Result.Success(BuildLaborCost(summary.Rows, request)),
            _ => Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported workforce report type."))
        };
    }

    private static ReportResultDto BuildHeadcount(IReadOnlyList<WorkforcePlanningRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("facility", "Facility"),
            new("currentHeadcount", "Current Headcount"), new("requiredHeadcount", "Required Headcount")
        };

        var data = rows.OrderBy(r => r.OrgUnitName)
            .Select(r => Row(columns, r.OrgUnitName, r.FacilityName, r.CurrentHeadcount, r.RequiredHeadcount));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildFte(IReadOnlyList<WorkforcePlanningRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("facility", "Facility"),
            new("currentFte", "Current FTE"), new("requiredFte", "Required FTE")
        };

        var data = rows.OrderBy(r => r.OrgUnitName)
            .Select(r => Row(columns, r.OrgUnitName, r.FacilityName, r.CurrentFte, r.RequiredFte));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildVacancies(IReadOnlyList<WorkforcePlanningRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("facility", "Facility"), new("currentHeadcount", "Current Headcount"),
            new("requiredHeadcount", "Required Headcount"), new("vacancies", "Vacancies")
        };

        var data = rows.OrderByDescending(r => r.Vacancies)
            .Select(r => Row(columns, r.OrgUnitName, r.FacilityName, r.CurrentHeadcount, r.RequiredHeadcount, r.Vacancies));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildTurnover(IReadOnlyList<WorkforcePlanningRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("facility", "Facility"), new("turnoverRatePercent", "Turnover Rate %")
        };

        var data = rows.OrderByDescending(r => r.TurnoverRatePercent ?? 0)
            .Select(r => Row(columns, r.OrgUnitName, r.FacilityName, r.TurnoverRatePercent));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildRetention(IReadOnlyList<WorkforcePlanningRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("facility", "Facility"), new("retentionRatePercent", "Retention Rate %")
        };

        var data = rows.OrderBy(r => r.OrgUnitName)
            .Select(r => Row(columns, r.OrgUnitName, r.FacilityName, r.TurnoverRatePercent is null ? (decimal?)null : 100m - r.TurnoverRatePercent));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildAbsenteeism(IReadOnlyList<WorkforcePlanningRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("facility", "Facility"), new("absenceRatePercent", "Absence Rate %")
        };

        var data = rows.OrderByDescending(r => r.AbsenceRatePercent ?? 0)
            .Select(r => Row(columns, r.OrgUnitName, r.FacilityName, r.AbsenceRatePercent));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildWorkforceDemand(IReadOnlyList<WorkforcePlanningRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("facility", "Facility"), new("currentHeadcount", "Current Headcount"),
            new("requiredHeadcount", "Required Headcount (Approved Establishment)"), new("vacancies", "Vacancies")
        };

        var data = rows.OrderByDescending(r => r.Vacancies)
            .Select(r => Row(columns, r.OrgUnitName, r.FacilityName, r.CurrentHeadcount, r.RequiredHeadcount, r.Vacancies));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildLaborCost(IReadOnlyList<WorkforcePlanningRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("facility", "Facility"), new("laborCost", "Labor Cost")
        };

        var data = rows.OrderByDescending(r => r.LaborCost)
            .Select(r => Row(columns, r.OrgUnitName, r.FacilityName, r.LaborCost));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildWorkforceCost(IReadOnlyList<WorkforceCostingRowDto> rows, GetWorkforceReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("costCenter", "Cost Center"), new("salaryCost", "Salary Cost"),
            new("overtimeCost", "Overtime Cost"), new("allowanceCost", "Allowance Cost"), new("insuranceCost", "Insurance Cost"),
            new("employerContributionCost", "Employer Contribution"), new("benefitCost", "Benefit Cost"),
            new("trainingCost", "Training Cost"), new("totalCost", "Total Cost")
        };

        var data = rows.OrderByDescending(r => r.TotalCost)
            .Select(r => Row(columns, r.OrgUnitName, r.CostCenterName, r.SalaryCost, r.OvertimeCost, r.AllowanceCost,
                r.InsuranceCost, r.EmployerContributionCost, r.BenefitCost, r.TrainingCost, r.TotalCost));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildSkillGapsAsync(GetWorkforceReportQuery request, CancellationToken cancellationToken)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("job", "Job (Skill)"), new("metricType", "Workload Metric"),
            new("requiredHeadcount", "Required Headcount"), new("currentHeadcount", "Current Headcount"), new("gap", "Gap")
        };

        var orgUnitsQuery = dbContext.OrgUnits.AsNoTracking().AsQueryable();

        if (request.FacilityId is not null)
            orgUnitsQuery = orgUnitsQuery.Where(u => u.FacilityId == request.FacilityId);

        if (request.OrgUnitId is not null)
            orgUnitsQuery = orgUnitsQuery.Where(u => u.Id == request.OrgUnitId);

        var orgUnits = await orgUnitsQuery.Select(u => new { u.Id, u.Name }).ToListAsync(cancellationToken);
        var orgUnitIds = orgUnits.Select(u => u.Id).ToList();

        var assessments = await dbContext.WorkloadAssessments.AsNoTracking()
            .Where(a => orgUnitIds.Contains(a.OrgUnitId) && a.PeriodStart <= request.PeriodEnd && a.PeriodEnd >= request.PeriodStart)
            .ToListAsync(cancellationToken);

        if (assessments.Count == 0)
            return Paginate(columns, [], request.PageNumber, request.PageSize);

        // Most recent assessment per org unit within the requested period -- the same "which row applies"
        // convention the required-staffing computation for a single assessment already uses.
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
        var orgUnitNames = orgUnits.ToDictionary(u => u.Id, u => u.Name);

        var data = new List<Dictionary<string, object?>>();

        foreach (var standard in standards)
        {
            var assessment = latestAssessmentByOrgUnit[standard.OrgUnitId];
            var metricValue = assessment.GetMetricValue(standard.MetricType);

            if (metricValue is null)
                continue;

            var required = (int)Math.Ceiling(metricValue.Value / standard.WorkloadUnitsPerStaff);
            var current = filledMap.GetValueOrDefault((standard.OrgUnitId, standard.JobId), 0);

            data.Add(Row(columns, orgUnitNames.GetValueOrDefault(standard.OrgUnitId, "(unknown)"),
                jobNames.GetValueOrDefault(standard.JobId, "(unknown job)"), standard.MetricType.ToString(),
                required, current, required - current));
        }

        var ordered = data.OrderByDescending(d => (int)d["gap"]!);

        return Paginate(columns, ordered, request.PageNumber, request.PageSize);
    }
}
