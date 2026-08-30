using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetRosterReport;

/// <summary>
/// Roster Reports (spec §111). StaffCoverage/Understaffing/Overstaffing are computed live from
/// <see cref="RosterRequirement"/> vs actual <see cref="RosterEntry"/> assignments over the period -- the
/// exact same "employee's current Position.JobId/JobGradeId matches the requirement" logic
/// <c>RosterConflictDetector</c> uses for its own Understaffing detection -- rather than reading stored
/// <see cref="RosterConflict"/> rows, because Overstaffing has no detector-side implementation to reuse (no
/// maximum-headcount field exists on <see cref="RosterRequirement"/>; see that detector's own doc comment),
/// and computing both from the same live pass keeps them consistent with each other and independent of
/// whether conflict detection was ever manually triggered for a period.
///
/// RestRuleViolations and OvertimeRisk, by contrast, DO reuse stored <see cref="RosterConflict"/> rows
/// (<see cref="RosterConflictType.RestViolation"/> and <see cref="RosterConflictType.MaxConsecutiveShiftViolation"/>
/// respectively) -- both are real detector-computed findings. This build has no roster-time overtime-hours
/// cap to compute a true "overtime risk" against directly, so MaxConsecutiveShiftViolation (more than 6
/// consecutive scheduled days, the detector's own fatigue/overtime-exposure signal) is the closest honest
/// proxy; <see cref="RosterConflictType.ExcessiveOvertime"/> itself is declared but never populated by the
/// detector, so it is not queried here.
/// </summary>
public sealed class GetRosterReportQueryHandler(IApplicationDbContext dbContext, ICurrentUserFacilityScopeResolver facilityScopeResolver)
    : IRequestHandler<GetRosterReportQuery, Result<ReportResultDto>>
{
    private sealed record CoverageRow(Guid OrgUnitId, string OrgUnitName, string ShiftName, string JobName, int RequiredTotal, int AssignedTotal);

    public async Task<Result<ReportResultDto>> Handle(GetRosterReportQuery request, CancellationToken cancellationToken)
    {
        // Spec §31 row-level scoping: this report is scoped by OrgUnitId, not FacilityId directly, so the
        // generic FacilityScopeBehavior (which only knows how to override a FacilityId property) can't apply
        // here -- resolved once, up front, as the set of org units the caller may see, then threaded through
        // every sub-report below (null means unrestricted).
        var restrictedFacilityId = await facilityScopeResolver.ResolveRestrictedFacilityIdAsync(cancellationToken);
        HashSet<Guid>? allowedOrgUnitIds = null;

        if (restrictedFacilityId is not null)
        {
            allowedOrgUnitIds = (await dbContext.OrgUnits.AsNoTracking()
                    .Where(o => o.FacilityId == restrictedFacilityId)
                    .Select(o => o.Id)
                    .ToListAsync(cancellationToken))
                .ToHashSet();

            if (request.OrgUnitId is not null && !allowedOrgUnitIds.Contains(request.OrgUnitId.Value))
            {
                return Result.Failure<ReportResultDto>(Error.Forbidden(
                    "Reports.FacilityRestricted", "You do not have access to reports for this org unit's facility."));
            }
        }

        switch (request.ReportType)
        {
            case RosterReportType.StaffCoverage:
            {
                var rows = await ComputeCoverageAsync(request, allowedOrgUnitIds, cancellationToken);
                return Result.Success(BuildStaffCoverage(rows, request));
            }
            case RosterReportType.Understaffing:
            {
                var rows = await ComputeCoverageAsync(request, allowedOrgUnitIds, cancellationToken);
                return Result.Success(BuildUnderOrOverstaffing(rows.Where(r => r.AssignedTotal < r.RequiredTotal).ToList(), request, isUnderstaffing: true));
            }
            case RosterReportType.Overstaffing:
            {
                var rows = await ComputeCoverageAsync(request, allowedOrgUnitIds, cancellationToken);
                return Result.Success(BuildUnderOrOverstaffing(rows.Where(r => r.AssignedTotal > r.RequiredTotal).ToList(), request, isUnderstaffing: false));
            }
            case RosterReportType.SkillMix:
                return Result.Success(await BuildSkillMixAsync(request, allowedOrgUnitIds, cancellationToken));
            case RosterReportType.OpenShifts:
                return Result.Success(await BuildOpenShiftsAsync(request, allowedOrgUnitIds, cancellationToken));
            case RosterReportType.ShiftSwaps:
                return Result.Success(await BuildShiftSwapsAsync(request, allowedOrgUnitIds, cancellationToken));
            case RosterReportType.RestRuleViolations:
                return Result.Success(await BuildConflictReportAsync(request, allowedOrgUnitIds, cancellationToken, RosterConflictType.RestViolation));
            case RosterReportType.OvertimeRisk:
                return Result.Success(await BuildConflictReportAsync(request, allowedOrgUnitIds, cancellationToken, RosterConflictType.MaxConsecutiveShiftViolation));
            default:
                return Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported roster report type."));
        }
    }

    private async Task<List<CoverageRow>> ComputeCoverageAsync(GetRosterReportQuery request, HashSet<Guid>? allowedOrgUnitIds, CancellationToken cancellationToken)
    {
        var requirementsQuery = dbContext.RosterRequirements.AsNoTracking().Where(r => r.IsActive);

        if (request.OrgUnitId is not null)
            requirementsQuery = requirementsQuery.Where(r => r.OrgUnitId == request.OrgUnitId);

        if (allowedOrgUnitIds is not null)
            requirementsQuery = requirementsQuery.Where(r => allowedOrgUnitIds.Contains(r.OrgUnitId));

        var requirements = await requirementsQuery.ToListAsync(cancellationToken);

        if (requirements.Count == 0)
            return [];

        var orgUnitIds = requirements.Select(r => r.OrgUnitId).Distinct().ToList();
        var orgUnitNames = await dbContext.OrgUnits.AsNoTracking().Where(u => orgUnitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);

        var shiftIds = requirements.Select(r => r.ShiftId).Distinct().ToList();
        var shiftNames = await dbContext.Shifts.AsNoTracking().Where(s => shiftIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var jobIds = requirements.Select(r => r.JobId).Distinct().ToList();
        var jobNames = await dbContext.Jobs.AsNoTracking().Where(j => jobIds.Contains(j.Id))
            .ToDictionaryAsync(j => j.Id, j => j.Name, cancellationToken);

        var periods = await dbContext.RosterPeriods.AsNoTracking()
            .Where(p => orgUnitIds.Contains(p.OrgUnitId) && p.PeriodStart <= request.PeriodEnd && p.PeriodEnd >= request.PeriodStart)
            .ToListAsync(cancellationToken);

        var periodIds = periods.Select(p => p.Id).ToList();
        var periodOrgUnit = periods.ToDictionary(p => p.Id, p => p.OrgUnitId);

        var entries = await dbContext.RosterEntries.AsNoTracking()
            .Where(e => periodIds.Contains(e.RosterPeriodId) && e.EmployeeId != null
                && e.EntryDate >= request.PeriodStart && e.EntryDate <= request.PeriodEnd)
            .ToListAsync(cancellationToken);

        var employeeIds = entries.Select(e => e.EmployeeId!.Value).Distinct().ToList();

        var employeeJobInfo = await (
            from emp in dbContext.Employees.AsNoTracking()
            where employeeIds.Contains(emp.Id)
            join pos in dbContext.Positions.AsNoTracking() on emp.CurrentPositionId equals pos.Id
            select new { EmployeeId = emp.Id, pos.JobId, pos.JobGradeId })
            .ToListAsync(cancellationToken);

        var jobInfoByEmployee = employeeJobInfo.ToDictionary(x => x.EmployeeId, x => (x.JobId, x.JobGradeId));

        var gradeIds = employeeJobInfo.Where(x => x.JobGradeId != null).Select(x => x.JobGradeId!.Value).Distinct().ToList();
        var gradeLevels = await dbContext.JobGrades.AsNoTracking().Where(g => gradeIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => g.Level, cancellationToken);

        var rows = new List<CoverageRow>();

        foreach (var requirement in requirements)
        {
            var eligibleDates = 0;

            for (var date = request.PeriodStart; date <= request.PeriodEnd; date = date.AddDays(1))
            {
                if (requirement.DayOfWeek is null || date.DayOfWeek == requirement.DayOfWeek)
                    eligibleDates++;
            }

            if (eligibleDates == 0)
                continue;

            var assigned = entries.Count(e =>
                periodOrgUnit.GetValueOrDefault(e.RosterPeriodId) == requirement.OrgUnitId
                && e.ShiftId == requirement.ShiftId
                && (requirement.DayOfWeek is null || e.EntryDate.DayOfWeek == requirement.DayOfWeek)
                && jobInfoByEmployee.TryGetValue(e.EmployeeId!.Value, out var info)
                && info.JobId == requirement.JobId
                && (requirement.MinimumJobGradeLevel is null
                    || (info.JobGradeId is not null && gradeLevels.TryGetValue(info.JobGradeId.Value, out var level)
                        && level >= requirement.MinimumJobGradeLevel)));

            rows.Add(new CoverageRow(requirement.OrgUnitId, orgUnitNames.GetValueOrDefault(requirement.OrgUnitId, "(unknown)"),
                shiftNames.GetValueOrDefault(requirement.ShiftId, "(unknown shift)"), jobNames.GetValueOrDefault(requirement.JobId, "(unknown job)"),
                eligibleDates * requirement.MinimumCount, assigned));
        }

        return rows;
    }

    private static ReportResultDto BuildStaffCoverage(List<CoverageRow> rows, GetRosterReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("shift", "Shift"), new("job", "Job"),
            new("required", "Required (Staff-Days)"), new("assigned", "Assigned (Staff-Days)"), new("coveragePercent", "Coverage %")
        };

        var data = rows.OrderBy(r => r.OrgUnitName).ThenBy(r => r.ShiftName).Select(r => Row(columns,
            r.OrgUnitName, r.ShiftName, r.JobName, r.RequiredTotal, r.AssignedTotal,
            r.RequiredTotal == 0 ? (decimal?)null : Math.Round(r.AssignedTotal * 100m / r.RequiredTotal, 1)));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildUnderOrOverstaffing(List<CoverageRow> rows, GetRosterReportQuery request, bool isUnderstaffing)
    {
        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("shift", "Shift"), new("job", "Job"),
            new("required", "Required (Staff-Days)"), new("assigned", "Assigned (Staff-Days)"), new("gap", isUnderstaffing ? "Shortfall" : "Surplus")
        };

        var ordered = isUnderstaffing
            ? rows.OrderByDescending(r => r.RequiredTotal - r.AssignedTotal)
            : rows.OrderByDescending(r => r.AssignedTotal - r.RequiredTotal);

        var data = ordered.Select(r => Row(columns, r.OrgUnitName, r.ShiftName, r.JobName, r.RequiredTotal, r.AssignedTotal,
            Math.Abs(r.RequiredTotal - r.AssignedTotal)));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildSkillMixAsync(GetRosterReportQuery request, HashSet<Guid>? allowedOrgUnitIds, CancellationToken cancellationToken)
    {
        var periodsQuery = dbContext.RosterPeriods.AsNoTracking()
            .Where(p => p.PeriodStart <= request.PeriodEnd && p.PeriodEnd >= request.PeriodStart);

        if (request.OrgUnitId is not null)
            periodsQuery = periodsQuery.Where(p => p.OrgUnitId == request.OrgUnitId);

        if (allowedOrgUnitIds is not null)
            periodsQuery = periodsQuery.Where(p => allowedOrgUnitIds.Contains(p.OrgUnitId));

        var periods = await periodsQuery.ToListAsync(cancellationToken);
        var periodIds = periods.Select(p => p.Id).ToList();
        var periodOrgUnit = periods.ToDictionary(p => p.Id, p => p.OrgUnitId);

        var entries = await dbContext.RosterEntries.AsNoTracking()
            .Where(e => periodIds.Contains(e.RosterPeriodId) && e.EmployeeId != null
                && e.EntryDate >= request.PeriodStart && e.EntryDate <= request.PeriodEnd)
            .ToListAsync(cancellationToken);

        var employeeIds = entries.Select(e => e.EmployeeId!.Value).Distinct().ToList();

        var jobInfo = await (
            from emp in dbContext.Employees.AsNoTracking()
            where employeeIds.Contains(emp.Id)
            join pos in dbContext.Positions.AsNoTracking() on emp.CurrentPositionId equals pos.Id
            join job in dbContext.Jobs.AsNoTracking() on pos.JobId equals job.Id
            select new { EmployeeId = emp.Id, JobName = job.Name })
            .ToListAsync(cancellationToken);

        var jobNameByEmployee = jobInfo.ToDictionary(x => x.EmployeeId, x => x.JobName);

        var orgUnitIds = periods.Select(p => p.OrgUnitId).Distinct().ToList();
        var orgUnitNames = await dbContext.OrgUnits.AsNoTracking().Where(u => orgUnitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("job", "Job (Skill)"),
            new("assignedShiftCount", "Assigned Shift Count"), new("distinctEmployeeCount", "Distinct Employees")
        };

        var data = entries
            .Where(e => jobNameByEmployee.ContainsKey(e.EmployeeId!.Value))
            .GroupBy(e => (OrgUnitId: periodOrgUnit[e.RosterPeriodId], Job: jobNameByEmployee[e.EmployeeId!.Value]))
            .OrderBy(g => orgUnitNames.GetValueOrDefault(g.Key.OrgUnitId, "(unknown)")).ThenByDescending(g => g.Count())
            .Select(g => Row(columns, orgUnitNames.GetValueOrDefault(g.Key.OrgUnitId, "(unknown)"), g.Key.Job, g.Count(),
                g.Select(e => e.EmployeeId).Distinct().Count()));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildOpenShiftsAsync(GetRosterReportQuery request, HashSet<Guid>? allowedOrgUnitIds, CancellationToken cancellationToken)
    {
        var periodsQuery = dbContext.RosterPeriods.AsNoTracking()
            .Where(p => p.PeriodStart <= request.PeriodEnd && p.PeriodEnd >= request.PeriodStart);

        if (request.OrgUnitId is not null)
            periodsQuery = periodsQuery.Where(p => p.OrgUnitId == request.OrgUnitId);

        if (allowedOrgUnitIds is not null)
            periodsQuery = periodsQuery.Where(p => allowedOrgUnitIds.Contains(p.OrgUnitId));

        var periods = await periodsQuery.ToListAsync(cancellationToken);
        var periodIds = periods.Select(p => p.Id).ToList();
        var periodOrgUnit = periods.ToDictionary(p => p.Id, p => p.OrgUnitId);

        var openEntries = await dbContext.RosterEntries.AsNoTracking()
            .Where(e => periodIds.Contains(e.RosterPeriodId) && e.EmployeeId == null
                && e.EntryDate >= request.PeriodStart && e.EntryDate <= request.PeriodEnd)
            .ToListAsync(cancellationToken);

        var shiftIds = openEntries.Select(e => e.ShiftId).Distinct().ToList();
        var shiftNames = await dbContext.Shifts.AsNoTracking().Where(s => shiftIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var orgUnitIds = periods.Select(p => p.OrgUnitId).Distinct().ToList();
        var orgUnitNames = await dbContext.OrgUnits.AsNoTracking().Where(u => orgUnitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("shift", "Shift"), new("date", "Date"), new("notes", "Notes")
        };

        var data = openEntries.OrderBy(e => e.EntryDate).Select(e => Row(columns,
            orgUnitNames.GetValueOrDefault(periodOrgUnit.GetValueOrDefault(e.RosterPeriodId), "(unknown)"),
            shiftNames.GetValueOrDefault(e.ShiftId, "(unknown shift)"), e.EntryDate, e.Notes));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildShiftSwapsAsync(GetRosterReportQuery request, HashSet<Guid>? allowedOrgUnitIds, CancellationToken cancellationToken)
    {
        var swaps = await (
            from s in dbContext.ShiftSwapRequests.AsNoTracking()
            join re in dbContext.RosterEntries.AsNoTracking() on s.RequesterEntryId equals re.Id
            join rp in dbContext.RosterPeriods.AsNoTracking() on re.RosterPeriodId equals rp.Id
            where re.EntryDate >= request.PeriodStart && re.EntryDate <= request.PeriodEnd
            select new { s.Id, s.Type, s.RequesterEmployeeId, s.TargetEmployeeId, s.Status, s.Reason, re.EntryDate, rp.OrgUnitId })
            .ToListAsync(cancellationToken);

        if (request.OrgUnitId is not null)
            swaps = swaps.Where(x => x.OrgUnitId == request.OrgUnitId).ToList();

        if (allowedOrgUnitIds is not null)
            swaps = swaps.Where(x => allowedOrgUnitIds.Contains(x.OrgUnitId)).ToList();

        var employeeIds = swaps.Select(x => x.RequesterEmployeeId)
            .Concat(swaps.Where(x => x.TargetEmployeeId != null).Select(x => x.TargetEmployeeId!.Value))
            .Distinct().ToList();

        var employeeNames = await dbContext.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.Name.FirstName + " " + e.Name.LastName, cancellationToken);

        var orgUnitIds = swaps.Select(x => x.OrgUnitId).Distinct().ToList();
        var orgUnitNames = await dbContext.OrgUnits.AsNoTracking().Where(u => orgUnitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("date", "Shift Date"), new("type", "Type"), new("requester", "Requester"),
            new("target", "Target"), new("status", "Status"), new("reason", "Reason")
        };

        var data = swaps.OrderByDescending(x => x.EntryDate).Select(x => Row(columns,
            orgUnitNames.GetValueOrDefault(x.OrgUnitId, "(unknown)"), x.EntryDate, x.Type.ToString(),
            employeeNames.GetValueOrDefault(x.RequesterEmployeeId, "(unknown)"),
            x.TargetEmployeeId is null ? null : employeeNames.GetValueOrDefault(x.TargetEmployeeId.Value, "(unknown)"),
            x.Status.ToString(), x.Reason));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildConflictReportAsync(
        GetRosterReportQuery request, HashSet<Guid>? allowedOrgUnitIds, CancellationToken cancellationToken, RosterConflictType conflictType)
    {
        var periodsQuery = dbContext.RosterPeriods.AsNoTracking()
            .Where(p => p.PeriodStart <= request.PeriodEnd && p.PeriodEnd >= request.PeriodStart);

        if (request.OrgUnitId is not null)
            periodsQuery = periodsQuery.Where(p => p.OrgUnitId == request.OrgUnitId);

        if (allowedOrgUnitIds is not null)
            periodsQuery = periodsQuery.Where(p => allowedOrgUnitIds.Contains(p.OrgUnitId));

        var periods = await periodsQuery.ToListAsync(cancellationToken);
        var periodIds = periods.Select(p => p.Id).ToList();
        var periodOrgUnit = periods.ToDictionary(p => p.Id, p => p.OrgUnitId);

        var conflicts = await dbContext.RosterConflicts.AsNoTracking()
            .Where(c => periodIds.Contains(c.RosterPeriodId) && c.Type == conflictType)
            .ToListAsync(cancellationToken);

        var orgUnitIds = periods.Select(p => p.OrgUnitId).Distinct().ToList();
        var orgUnitNames = await dbContext.OrgUnits.AsNoTracking().Where(u => orgUnitIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);

        var employeeIds = conflicts.Where(c => c.EmployeeId != null).Select(c => c.EmployeeId!.Value).Distinct().ToList();
        var employeeNames = await dbContext.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, e => e.Name.FirstName + " " + e.Name.LastName, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("employee", "Employee"), new("severity", "Severity"),
            new("description", "Description"), new("resolved", "Resolved")
        };

        var data = conflicts.OrderByDescending(c => c.Severity).Select(c => Row(columns,
            orgUnitNames.GetValueOrDefault(periodOrgUnit.GetValueOrDefault(c.RosterPeriodId), "(unknown)"),
            c.EmployeeId is null ? null : employeeNames.GetValueOrDefault(c.EmployeeId.Value, "(unknown)"),
            c.Severity.ToString(), c.Description, c.ResolvedAt != null));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }
}
