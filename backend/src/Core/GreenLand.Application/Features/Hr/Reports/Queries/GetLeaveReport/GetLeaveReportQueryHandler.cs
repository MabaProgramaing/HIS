using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeavePolicies;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetLeaveReport;

/// <summary>
/// Leave Reports (spec §112). LeaveLiability values each employee's <see cref="LeaveBalance.RemainingBalance"/>
/// at a daily rate derived from their active <see cref="EmploymentContract.BaseSalary"/> divided by the
/// number of days in the current calendar month -- the exact same "BaseSalary / calendarDaysInPeriod" daily
/// rate <c>PayrollCalculationRunner</c> already uses for <see cref="PayrollCalculationMethod.UnpaidLeaveDaysRate"/>,
/// anchored to the current month since a liability valuation is inherently "as of now," not tied to any one
/// payroll run. This build has no per-leave-type monetary rate, so this is the only honest way to value it.
/// ExpiringLeave resolves each employee's applicable <see cref="LeavePolicy"/> via <see cref="LeavePolicyMatcher"/>
/// (the same resolution <c>RunLeaveAccrualCommand</c> uses) and flags balances where the policy allows carry
/// forward and its <see cref="LeavePolicy.ExpiryMonthsAfterYearEnd"/> puts the expiry date within DaysAhead --
/// this build posts expiry as an explicit ledger event but stores no expiry date directly on
/// <see cref="LeaveBalance"/>, so it must be derived from policy. The Absence sub-report is leave-attributed
/// absence specifically (an <see cref="AbsenceRecord"/> with a linked <see cref="LeaveRequest"/>), distinct
/// from the Attendance module's general Absence report which covers unauthorized/no-show absence too.
/// </summary>
public sealed class GetLeaveReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider, ICurrentUserService currentUser)
    : IRequestHandler<GetLeaveReportQuery, Result<ReportResultDto>>
{
    private sealed record EmployeeScope(
        Guid Id, string Name, string EmployeeNumber, Guid OrgUnitId, string OrgUnitName,
        Guid FacilityId, EmployeeType EmployeeType, Gender Gender, int? JobGradeLevel);

    public async Task<Result<ReportResultDto>> Handle(GetLeaveReportQuery request, CancellationToken cancellationToken)
    {
        return request.ReportType switch
        {
            LeaveReportType.LeaveBalance => Result.Success(await BuildLeaveBalanceAsync(request, cancellationToken)),
            LeaveReportType.LeaveUtilization => Result.Success(await BuildLeaveUtilizationAsync(request, cancellationToken)),
            LeaveReportType.LeaveLiability => Result.Success(await BuildLeaveLiabilityAsync(request, cancellationToken)),
            LeaveReportType.Absence => Result.Success(await BuildAbsenceAsync(request, cancellationToken)),
            LeaveReportType.CarryForward => Result.Success(await BuildCarryForwardAsync(request, cancellationToken)),
            LeaveReportType.ExpiringLeave => Result.Success(await BuildExpiringLeaveAsync(request, cancellationToken)),
            _ => Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported leave report type."))
        };
    }

    private async Task<Dictionary<Guid, EmployeeScope>> GetEmployeeScopeAsync(GetLeaveReportQuery request, CancellationToken cancellationToken)
    {
        var query =
            from e in dbContext.Employees.AsNoTracking()
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            select new { e, p, u };

        if (request.OrgUnitId is not null)
            query = query.Where(x => x.u.Id == request.OrgUnitId);

        if (request.FacilityId is not null)
            query = query.Where(x => x.p.FacilityId == request.FacilityId);

        var rows = await query.ToListAsync(cancellationToken);

        var gradeIds = rows.Where(x => x.p.JobGradeId != null).Select(x => x.p.JobGradeId!.Value).Distinct().ToList();
        var gradeLevels = await dbContext.JobGrades.AsNoTracking().Where(g => gradeIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => g.Level, cancellationToken);

        return rows.ToDictionary(x => x.e.Id, x => new EmployeeScope(
            x.e.Id, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber, x.u.Id, x.u.Name, x.p.FacilityId,
            x.e.EmployeeType, x.e.Gender, x.p.JobGradeId == null ? null : gradeLevels.GetValueOrDefault(x.p.JobGradeId.Value)));
    }

    private async Task<ReportResultDto> BuildLeaveBalanceAsync(GetLeaveReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var balances = await dbContext.LeaveBalances.AsNoTracking()
            .Where(b => b.PolicyYear == request.PolicyYear && scope.Keys.Contains(b.EmployeeId))
            .ToListAsync(cancellationToken);

        var leaveTypeNames = await dbContext.LeaveTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("leaveType", "Leave Type"),
            new("opening", "Opening"), new("accrued", "Accrued"), new("adjusted", "Adjusted"), new("reserved", "Reserved"),
            new("consumed", "Consumed"), new("expired", "Expired"), new("encashed", "Encashed"), new("remaining", "Remaining")
        };

        var data = balances.OrderBy(b => scope[b.EmployeeId].Name).Select(b => Row(columns,
            scope[b.EmployeeId].Name, scope[b.EmployeeId].OrgUnitName, leaveTypeNames.GetValueOrDefault(b.LeaveTypeId, "(unknown)"),
            b.OpeningBalance, b.AccruedToDate, b.AdjustedToDate, b.ReservedToDate, b.ConsumedToDate, b.ExpiredToDate,
            b.EncashedToDate, b.RemainingBalance));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildLeaveUtilizationAsync(GetLeaveReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var balances = await dbContext.LeaveBalances.AsNoTracking()
            .Where(b => b.PolicyYear == request.PolicyYear && scope.Keys.Contains(b.EmployeeId))
            .ToListAsync(cancellationToken);

        var leaveTypeNames = await dbContext.LeaveTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("leaveType", "Leave Type"),
            new("entitlement", "Entitlement"), new("consumed", "Consumed"), new("utilizationPercent", "Utilization %")
        };

        var data = balances.Select(b =>
        {
            var entitlement = b.OpeningBalance + b.AccruedToDate + b.AdjustedToDate;
            var utilization = entitlement <= 0 ? (decimal?)null : Math.Round(b.ConsumedToDate * 100m / entitlement, 1);

            return Row(columns, scope[b.EmployeeId].Name, scope[b.EmployeeId].OrgUnitName,
                leaveTypeNames.GetValueOrDefault(b.LeaveTypeId, "(unknown)"), entitlement, b.ConsumedToDate, utilization);
        }).OrderByDescending(r => r["utilizationPercent"] as decimal? ?? 0);

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildLeaveLiabilityAsync(GetLeaveReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var balances = await dbContext.LeaveBalances.AsNoTracking()
            .Where(b => b.PolicyYear == request.PolicyYear && b.RemainingBalance > 0 && scope.Keys.Contains(b.EmployeeId))
            .ToListAsync(cancellationToken);

        var leaveTypeNames = await dbContext.LeaveTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var employeeIds = balances.Select(b => b.EmployeeId).Distinct().ToList();
        var baseSalaries = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.Status == ContractStatus.Active && employeeIds.Contains(c.EmployeeId) && c.BaseSalary != null)
            .ToDictionaryAsync(c => c.EmployeeId, c => c.BaseSalary!.Value, cancellationToken);

        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("leaveType", "Leave Type"),
            new("remainingDays", "Remaining Days"), new("dailyRate", "Daily Rate"), new("liability", "Liability")
        };

        // dailyRate/liability are both derived directly from the employee's own base salary (spec §106) --
        // masked together behind the report-wide sensitive-data tier, same as Payroll's monetary columns.
        var showSensitive = currentUser.HasPermission(ReportResultDto.SensitiveDataPermissionCode);

        var data = balances
            .Where(b => baseSalaries.ContainsKey(b.EmployeeId))
            .Select(b =>
            {
                var dailyRate = Math.Round(baseSalaries[b.EmployeeId] / daysInMonth, 2);
                var liability = Math.Round(dailyRate * b.RemainingBalance, 2);
                return (Liability: liability, Row: Row(columns, scope[b.EmployeeId].Name, scope[b.EmployeeId].OrgUnitName,
                    leaveTypeNames.GetValueOrDefault(b.LeaveTypeId, "(unknown)"), b.RemainingBalance,
                    showSensitive ? dailyRate : ReportResultDto.RedactedPlaceholder,
                    showSensitive ? liability : (object)ReportResultDto.RedactedPlaceholder));
            })
            .OrderByDescending(x => x.Liability)
            .Select(x => x.Row);

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildAbsenceAsync(GetLeaveReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);
        var periodStart = request.PeriodStart ?? new DateOnly(request.PolicyYear, 1, 1);
        var periodEnd = request.PeriodEnd ?? new DateOnly(request.PolicyYear, 12, 31);

        var absences = await (
            from a in dbContext.AbsenceRecords.AsNoTracking()
            where a.AbsenceDate >= periodStart && a.AbsenceDate <= periodEnd && a.LeaveRequestId != null && scope.Keys.Contains(a.EmployeeId)
            join lr in dbContext.LeaveRequests.AsNoTracking() on a.LeaveRequestId equals lr.Id
            select new { a.EmployeeId, a.AbsenceDate, a.AbsenceType, lr.LeaveTypeId })
            .ToListAsync(cancellationToken);

        var leaveTypeNames = await dbContext.LeaveTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("date", "Date"),
            new("leaveType", "Leave Type"), new("absenceType", "Absence Type")
        };

        var data = absences.OrderBy(a => a.AbsenceDate).Select(a => Row(columns,
            scope[a.EmployeeId].Name, scope[a.EmployeeId].OrgUnitName, a.AbsenceDate,
            leaveTypeNames.GetValueOrDefault(a.LeaveTypeId, "(unknown)"), a.AbsenceType.ToString()));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildCarryForwardAsync(GetLeaveReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);

        var entries = await dbContext.LeaveLedgerEntries.AsNoTracking()
            .Where(l => l.PolicyYear == request.PolicyYear && l.EntryType == LeaveLedgerEntryType.CarryForward && scope.Keys.Contains(l.EmployeeId))
            .ToListAsync(cancellationToken);

        var leaveTypeNames = await dbContext.LeaveTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("leaveType", "Leave Type"),
            new("amount", "Carried-Forward Days"), new("effectiveDate", "Effective Date")
        };

        var data = entries.OrderByDescending(l => l.Amount).Select(l => Row(columns,
            scope[l.EmployeeId].Name, scope[l.EmployeeId].OrgUnitName, leaveTypeNames.GetValueOrDefault(l.LeaveTypeId, "(unknown)"),
            l.Amount, l.EffectiveDate));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildExpiringLeaveAsync(GetLeaveReportQuery request, CancellationToken cancellationToken)
    {
        var scope = await GetEmployeeScopeAsync(request, cancellationToken);
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);
        var horizon = today.AddDays(request.DaysAhead);

        var balances = await dbContext.LeaveBalances.AsNoTracking()
            .Where(b => b.PolicyYear == request.PolicyYear && b.RemainingBalance > 0 && scope.Keys.Contains(b.EmployeeId))
            .ToListAsync(cancellationToken);

        var leaveTypeNames = await dbContext.LeaveTypes.AsNoTracking().ToDictionaryAsync(t => t.Id, t => t.Name, cancellationToken);

        var columns = new List<ReportColumn>
        {
            new("employee", "Employee"), new("orgUnit", "Department"), new("leaveType", "Leave Type"),
            new("remainingDays", "Remaining Days"), new("expiryDate", "Expiry Date")
        };

        var data = new List<Dictionary<string, object?>>();

        foreach (var balance in balances)
        {
            var emp = scope[balance.EmployeeId];

            var policy = await LeavePolicyMatcher.MatchAsync(
                dbContext, balance.LeaveTypeId, emp.FacilityId, emp.EmployeeType, emp.Gender, emp.JobGradeLevel, today, cancellationToken);

            if (policy is null || !policy.CarryForwardAllowed || policy.ExpiryMonthsAfterYearEnd is null)
                continue;

            var expiryDate = new DateOnly(request.PolicyYear + 1, 1, 1).AddMonths(policy.ExpiryMonthsAfterYearEnd.Value);

            if (expiryDate < today || expiryDate > horizon)
                continue;

            data.Add(Row(columns, emp.Name, emp.OrgUnitName, leaveTypeNames.GetValueOrDefault(balance.LeaveTypeId, "(unknown)"),
                balance.RemainingBalance, expiryDate));
        }

        var ordered = data.OrderBy(d => d["expiryDate"]);
        return Paginate(columns, ordered, request.PageNumber, request.PageSize);
    }
}
