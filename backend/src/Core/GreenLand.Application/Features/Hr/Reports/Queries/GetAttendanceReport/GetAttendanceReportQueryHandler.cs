using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetAttendanceReport;

/// <summary>
/// Attendance Reports (spec §110). Late/EarlyLeave/MissingPunch/Absence read the pre-computed
/// <see cref="Domain.Entities.Hr.AttendanceRecord"/> fields the Attendance Engine already set
/// (LateMinutes/EarlyLeaveMinutes/HasMissingPunch/IsAbsent) rather than re-deriving them from raw punches --
/// no report-time comparison against Shift start/end is needed since the engine already did that.
/// </summary>
public sealed class GetAttendanceReportQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAttendanceReportQuery, Result<ReportResultDto>>
{
    private sealed record EmployeeScope(Guid Id, string Name, string EmployeeNumber, Guid OrgUnitId, string OrgUnitName);

    public async Task<Result<ReportResultDto>> Handle(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        return request.ReportType switch
        {
            AttendanceReportType.DailyAttendance => Result.Success(await BuildDailyAttendanceAsync(request, cancellationToken)),
            AttendanceReportType.LateEmployees => Result.Success(await BuildAttendanceFilterAsync(request, cancellationToken, r => r.LateMinutes > 0, "lateMinutes", "Late Minutes", r => r.LateMinutes)),
            AttendanceReportType.EarlyLeave => Result.Success(await BuildAttendanceFilterAsync(request, cancellationToken, r => r.EarlyLeaveMinutes > 0, "earlyLeaveMinutes", "Early Leave Minutes", r => r.EarlyLeaveMinutes)),
            AttendanceReportType.MissingPunch => Result.Success(await BuildMissingPunchAsync(request, cancellationToken)),
            AttendanceReportType.Absence => Result.Success(await BuildAbsenceAsync(request, cancellationToken)),
            AttendanceReportType.Overtime => Result.Success(await BuildOvertimeAsync(request, cancellationToken)),
            AttendanceReportType.AttendanceAdjustments => Result.Success(await BuildAdjustmentsAsync(request, cancellationToken)),
            AttendanceReportType.DepartmentAttendance => Result.Success(await BuildDepartmentAttendanceAsync(request, cancellationToken)),
            _ => Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported attendance report type."))
        };
    }

    private async Task<Dictionary<Guid, EmployeeScope>> GetEmployeeScopeAsync(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        // Filtering happens before projecting into EmployeeScope, not after -- EF Core cannot translate a
        // Where predicate that reads a property off a client-side record reconstructed from a prior Select
        // (see GetEmployeeReportQueryHandler's own note on this exact issue). Filtering the raw join aliases
        // instead keeps every predicate on real entity properties, which translates fine -- and lets the
        // FacilityId filter join p.FacilityId directly instead of a correlated Positions.Any subquery.
        var query =
            from e in dbContext.Employees.AsNoTracking()
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            select new { e, p, u };

        if (request.OrgUnitId is not null)
            query = query.Where(x => x.u.Id == request.OrgUnitId);

        if (request.FacilityId is not null)
            query = query.Where(x => x.p.FacilityId == request.FacilityId);

        return await query
            .Select(x => new EmployeeScope(x.e.Id, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber, x.u.Id, x.u.Name))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
    }

    private async Task<ReportResultDto> BuildDailyAttendanceAsync(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var records = await dbContext.AttendanceRecords.AsNoTracking()
            .Where(r => r.AttendanceDate >= request.PeriodStart && r.AttendanceDate <= request.PeriodEnd && scope.Keys.Contains(r.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("date", "Date"), new("checkIn", "Check In"),
            new("checkOut", "Check Out"), new("workingMinutes", "Working Minutes"), new("requiredMinutes", "Required Minutes"),
            new("isAbsent", "Absent"), new("isOnApprovedLeave", "On Approved Leave")
        };

        var data = records.OrderBy(r => r.AttendanceDate).ThenBy(r => scope[r.EmployeeId].Name).Select(r => Row(columns,
            scope[r.EmployeeId].Name, scope[r.EmployeeId].OrgUnitName, r.AttendanceDate, r.CheckInAt, r.CheckOutAt,
            r.WorkingMinutes, r.RequiredMinutes, r.IsAbsent, r.IsOnApprovedLeave));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildAttendanceFilterAsync(
        GetAttendanceReportQuery request, CancellationToken cancellationToken,
        Func<Domain.Entities.Hr.AttendanceRecord, bool> predicate, string valueKey, string valueLabel, Func<Domain.Entities.Hr.AttendanceRecord, int> valueSelector)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var records = await dbContext.AttendanceRecords.AsNoTracking()
            .Where(r => r.AttendanceDate >= request.PeriodStart && r.AttendanceDate <= request.PeriodEnd && scope.Keys.Contains(r.EmployeeId))
            .ToListAsync(cancellationToken);

        var filtered = records.Where(predicate).ToList();

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("date", "Date"),
            new("checkIn", "Check In"), new("checkOut", "Check Out"), new(valueKey, valueLabel)
        };

        var data = filtered.OrderByDescending(valueSelector).Select(r => Row(columns,
            scope[r.EmployeeId].Name, scope[r.EmployeeId].OrgUnitName, r.AttendanceDate, r.CheckInAt, r.CheckOutAt, valueSelector(r)));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildMissingPunchAsync(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var records = await dbContext.AttendanceRecords.AsNoTracking()
            .Where(r => r.AttendanceDate >= request.PeriodStart && r.AttendanceDate <= request.PeriodEnd
                && r.HasMissingPunch && scope.Keys.Contains(r.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("date", "Date"),
            new("checkIn", "Check In"), new("checkOut", "Check Out")
        };

        var data = records.OrderBy(r => r.AttendanceDate).Select(r => Row(columns,
            scope[r.EmployeeId].Name, scope[r.EmployeeId].OrgUnitName, r.AttendanceDate, r.CheckInAt, r.CheckOutAt));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildAbsenceAsync(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var absences = await dbContext.AbsenceRecords.AsNoTracking()
            .Where(a => a.AbsenceDate >= request.PeriodStart && a.AbsenceDate <= request.PeriodEnd && scope.Keys.Contains(a.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("date", "Date"),
            new("absenceType", "Absence Type"), new("isEscalated", "Escalated")
        };

        var data = absences.OrderBy(a => a.AbsenceDate).Select(a => Row(columns,
            scope[a.EmployeeId].Name, scope[a.EmployeeId].OrgUnitName, a.AbsenceDate, a.AbsenceType.ToString(), a.IsEscalated));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildOvertimeAsync(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var overtime = await dbContext.OvertimeRequests.AsNoTracking()
            .Where(o => o.OvertimeDate >= request.PeriodStart && o.OvertimeDate <= request.PeriodEnd && scope.Keys.Contains(o.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("date", "Date"), new("type", "Type"),
            new("requestedHours", "Requested Hours"), new("status", "Status"), new("validatedActualMinutes", "Validated Actual Minutes")
        };

        var data = overtime.OrderByDescending(o => o.OvertimeDate).Select(o => Row(columns,
            scope[o.EmployeeId].Name, scope[o.EmployeeId].OrgUnitName, o.OvertimeDate, o.Type.ToString(),
            o.RequestedHours, o.Status.ToString(), o.ValidatedActualMinutes));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildAdjustmentsAsync(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var adjustments = await dbContext.AttendanceAdjustmentRequests.AsNoTracking()
            .Where(a => a.AttendanceDate >= request.PeriodStart && a.AttendanceDate <= request.PeriodEnd && scope.Keys.Contains(a.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("date", "Date"),
            new("adjustmentType", "Adjustment Type"), new("status", "Status"), new("stage", "Stage"), new("reason", "Reason")
        };

        var data = adjustments.OrderByDescending(a => a.AttendanceDate).Select(a => Row(columns,
            scope[a.EmployeeId].Name, scope[a.EmployeeId].OrgUnitName, a.AttendanceDate, a.AdjustmentType.ToString(),
            a.Status.ToString(), a.CurrentStage == null ? null : a.CurrentStage.Value.ToString(), a.Reason));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildDepartmentAttendanceAsync(GetAttendanceReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var records = await dbContext.AttendanceRecords.AsNoTracking()
            .Where(r => r.AttendanceDate >= request.PeriodStart && r.AttendanceDate <= request.PeriodEnd && scope.Keys.Contains(r.EmployeeId))
            .ToListAsync(cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("orgUnit", "Department"), new("recordCount", "Attendance Records"), new("absentDays", "Absent Days"),
            new("lateMinutes", "Total Late Minutes"), new("earlyLeaveMinutes", "Total Early Leave Minutes"),
            new("overtimeMinutes", "Total Overtime Minutes"), new("missingPunchCount", "Missing Punch Count")
        };

        var data = records
            .GroupBy(r => scope[r.EmployeeId].OrgUnitName)
            .OrderByDescending(g => g.Sum(r => r.LateMinutes))
            .Select(g => Row(columns, g.Key, g.Count(), g.Count(r => r.IsAbsent), g.Sum(r => r.LateMinutes),
                g.Sum(r => r.EarlyLeaveMinutes), g.Sum(r => r.OvertimeMinutes), g.Count(r => r.HasMissingPunch)));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }
}
