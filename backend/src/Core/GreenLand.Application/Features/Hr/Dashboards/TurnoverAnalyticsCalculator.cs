using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Dashboards;

/// <summary>
/// Turnover Analytics (spec §201) -- extends <see cref="WorkforcePlanning.WorkforcePlanningCalculator"/>'s
/// flat per-org-unit <c>turnoverRate</c> (terminations / current headcount) into a real breakdown by
/// Facility/Department(OrgUnit)/Job/Manager/Employee Type/Tenure bucket, plus a split by termination-reason
/// category -- using only data already captured (spec explicitly rules out new tracking). A dedicated query
/// rather than folding into <see cref="Queries.GetExecutiveHrDashboard.GetExecutiveHrDashboardQueryHandler"/>,
/// so that handler's response shape stays unchanged for its existing consumers.
///
/// A departed <see cref="Employee"/> (<see cref="EmploymentStatus.Terminated"/>,
/// <see cref="EmploymentStatus.Retired"/>, or <see cref="EmploymentStatus.Deceased"/> -- the latter two
/// are the same real departure, just with a more precise reason-derived status since the P1 gap-analysis
/// competency/enum pass) always has exactly one <see cref="OffboardingCase"/> that reached
/// <see cref="OffboardingCaseStatus.Closed"/> -- that is the only path any of the three statuses is ever
/// reached (see <see cref="OffboardingCase"/>'s own doc comment). The case's
/// <see cref="OffboardingCase.TerminationReason"/> is therefore the real reason source (an employee with
/// no matching closed case -- data predating that invariant -- falls into "Unknown" rather than a guessed
/// category).
///
/// <see cref="TerminationReason"/>'s 7 real values are mapped into 4 honest categories, not guessed:
/// Resignation -&gt; Voluntary; EmployerTermination -&gt; Involuntary; Retirement -&gt; Retirement;
/// ContractExpiration/EndOfTraining/EndOfSecondment -&gt; ContractExpiration (all three are a fixed-term
/// arrangement or assignment reaching its already-scheduled end, not a resignation or an employer-initiated
/// termination for cause); Death -&gt; a fifth "Other" category, since forcing it into one of the four spec
/// buckets would misrepresent it either way.
///
/// Every rate uses the same "terminations in period / current headcount" simplification the calculator
/// already documents (not a true start/end-of-period average) -- current headcount excludes this period's
/// own terminations since they are no longer <see cref="EmploymentStatus.Active"/>, so a dimension value
/// can show terminations with zero current headcount (rate left null) when it was fully vacated.
/// </summary>
public static class TurnoverAnalyticsCalculator
{
    private static readonly Dictionary<TerminationReason, string> ReasonCategoryMap = new()
    {
        [TerminationReason.Resignation] = "Voluntary",
        [TerminationReason.EmployerTermination] = "Involuntary",
        [TerminationReason.Retirement] = "Retirement",
        [TerminationReason.ContractExpiration] = "ContractExpiration",
        [TerminationReason.EndOfTraining] = "ContractExpiration",
        [TerminationReason.EndOfSecondment] = "ContractExpiration",
        [TerminationReason.Death] = "Other"
    };

    private sealed record TerminationRow(
        Guid EmployeeId, Guid FacilityId, Guid OrgUnitId, Guid JobId, Guid? ManagerId, EmployeeType EmployeeType, string TenureBucket);

    private sealed record ActiveRow(Guid FacilityId, Guid OrgUnitId, Guid JobId, Guid? ManagerId, EmployeeType EmployeeType, string TenureBucket);

    public static async Task<TurnoverAnalyticsDto> ComputeAsync(
        IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider,
        DateOnly periodStart, DateOnly periodEnd, Guid? facilityId, CancellationToken cancellationToken)
    {
        var periodStartInstant = new DateTimeOffset(periodStart.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var periodEndInstant = new DateTimeOffset(periodEnd.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        var terminatedQuery =
            from e in dbContext.Employees.AsNoTracking()
            where (e.EmploymentStatus == EmploymentStatus.Terminated || e.EmploymentStatus == EmploymentStatus.Retired
                    || e.EmploymentStatus == EmploymentStatus.Deceased)
                && e.UpdatedAt != null && e.UpdatedAt >= periodStartInstant && e.UpdatedAt <= periodEndInstant
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select new { e.Id, e.HireDate, e.UpdatedAt, e.EmployeeType, e.CurrentManagerId, p.FacilityId, p.OrgUnitId, p.JobId };

        if (facilityId is not null)
            terminatedQuery = terminatedQuery.Where(x => x.FacilityId == facilityId);

        var terminated = await terminatedQuery.ToListAsync(cancellationToken);

        var employeeIds = terminated.Select(t => t.Id).ToList();

        var reasonByEmployee = await dbContext.OffboardingCases.AsNoTracking()
            .Where(c => employeeIds.Contains(c.EmployeeId) && c.Status == OffboardingCaseStatus.Closed)
            .Select(c => new { c.EmployeeId, c.TerminationReason, c.ClosedAt })
            .ToListAsync(cancellationToken);

        var latestReasonByEmployee = reasonByEmployee
            .GroupBy(x => x.EmployeeId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ClosedAt).First().TerminationReason);

        var terminationRows = terminated
            .Select(t => new TerminationRow(
                t.Id, t.FacilityId, t.OrgUnitId, t.JobId, t.CurrentManagerId, t.EmployeeType,
                GetTenureBucket(t.HireDate, DateOnly.FromDateTime((t.UpdatedAt ?? dateTimeProvider.UtcNow).UtcDateTime))))
            .ToList();

        var totalTerminations = terminationRows.Count;

        var byReasonCategory = terminated
            .Select(t => latestReasonByEmployee.TryGetValue(t.Id, out var reason) ? ReasonCategoryMap.GetValueOrDefault(reason, "Other") : "Unknown")
            .GroupBy(category => category)
            .Select(g => new TurnoverReasonCategoryDto(g.Key, g.Count(), totalTerminations == 0 ? 0m : Math.Round(g.Count() * 100m / totalTerminations, 2)))
            .OrderByDescending(x => x.Count)
            .ToList();

        var activeQuery =
            from e in dbContext.Employees.AsNoTracking()
            where e.EmploymentStatus == EmploymentStatus.Active
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            select new { e.HireDate, e.EmployeeType, e.CurrentManagerId, p.FacilityId, p.OrgUnitId, p.JobId };

        if (facilityId is not null)
            activeQuery = activeQuery.Where(x => x.FacilityId == facilityId);

        var active = await activeQuery.ToListAsync(cancellationToken);

        var activeRows = active
            .Select(a => new ActiveRow(a.FacilityId, a.OrgUnitId, a.JobId, a.CurrentManagerId, a.EmployeeType, GetTenureBucket(a.HireDate, today)))
            .ToList();

        var facilityIds = terminationRows.Select(t => t.FacilityId).Concat(activeRows.Select(a => a.FacilityId)).Distinct().ToList();
        var orgUnitIds = terminationRows.Select(t => t.OrgUnitId).Concat(activeRows.Select(a => a.OrgUnitId)).Distinct().ToList();
        var jobIds = terminationRows.Select(t => t.JobId).Concat(activeRows.Select(a => a.JobId)).Distinct().ToList();
        var managerIds = terminationRows.Select(t => t.ManagerId).Concat(activeRows.Select(a => a.ManagerId))
            .Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();

        var facilityNames = await dbContext.Facilities.AsNoTracking()
            .Where(f => facilityIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Name, cancellationToken);
        var orgUnitNames = await dbContext.OrgUnits.AsNoTracking()
            .Where(o => orgUnitIds.Contains(o.Id)).ToDictionaryAsync(o => o.Id, o => o.Name, cancellationToken);
        var jobNames = await dbContext.Jobs.AsNoTracking()
            .Where(j => jobIds.Contains(j.Id)).ToDictionaryAsync(j => j.Id, j => j.Name, cancellationToken);
        var managerNames = await dbContext.Employees.AsNoTracking()
            .Where(m => managerIds.Contains(m.Id))
            .Select(m => new { m.Id, m.Name.FirstName, m.Name.LastName })
            .ToDictionaryAsync(m => m.Id, m => m.FirstName + " " + m.LastName, cancellationToken);

        var byFacility = BuildBreakdown(
            terminationRows, activeRows, t => t.FacilityId, a => a.FacilityId,
            id => id, id => facilityNames.GetValueOrDefault(id, "Unknown"));

        var byDepartment = BuildBreakdown(
            terminationRows, activeRows, t => t.OrgUnitId, a => a.OrgUnitId,
            id => id, id => orgUnitNames.GetValueOrDefault(id, "Unknown"));

        var byJob = BuildBreakdown(
            terminationRows, activeRows, t => t.JobId, a => a.JobId,
            id => id, id => jobNames.GetValueOrDefault(id, "Unknown"));

        var byManager = BuildBreakdown(
            terminationRows, activeRows, t => t.ManagerId ?? Guid.Empty, a => a.ManagerId ?? Guid.Empty,
            id => id == Guid.Empty ? (Guid?)null : id, id => id == Guid.Empty ? "No manager" : managerNames.GetValueOrDefault(id, "Unknown"));

        var byEmployeeType = BuildBreakdown(
            terminationRows, activeRows, t => t.EmployeeType, a => a.EmployeeType,
            _ => (Guid?)null, type => type.ToString());

        var byTenureBucket = BuildBreakdown(
            terminationRows, activeRows, t => t.TenureBucket, a => a.TenureBucket,
            _ => (Guid?)null, bucket => bucket);

        return new TurnoverAnalyticsDto(
            periodStart, periodEnd, totalTerminations, byReasonCategory, byFacility, byDepartment, byJob, byManager, byEmployeeType,
            OrderTenureBuckets(byTenureBucket));
    }

    private static List<TurnoverDimensionRowDto> BuildBreakdown<TKey>(
        List<TerminationRow> terminationRows, List<ActiveRow> activeRows,
        Func<TerminationRow, TKey> terminationKey, Func<ActiveRow, TKey> activeKey,
        Func<TKey, Guid?> idOf, Func<TKey, string> nameOf)
        where TKey : notnull
    {
        var terminationCounts = terminationRows.GroupBy(terminationKey).ToDictionary(g => g.Key, g => g.Count());
        var headcounts = activeRows.GroupBy(activeKey).ToDictionary(g => g.Key, g => g.Count());

        var keys = terminationCounts.Keys.Union(headcounts.Keys);

        return keys
            .Select(key =>
            {
                var terminationCount = terminationCounts.GetValueOrDefault(key, 0);
                var headcount = headcounts.GetValueOrDefault(key, 0);
                var rate = headcount == 0 ? (decimal?)null : Math.Round(terminationCount * 100m / headcount, 2);
                return new TurnoverDimensionRowDto(nameOf(key), idOf(key), terminationCount, headcount, rate);
            })
            .OrderByDescending(r => r.TerminationCount)
            .ThenBy(r => r.Key)
            .ToList();
    }

    private static readonly string[] TenureBucketOrder = ["<1 year", "1-3 years", "3-5 years", "5-10 years", "10+ years"];

    private static List<TurnoverDimensionRowDto> OrderTenureBuckets(List<TurnoverDimensionRowDto> rows) =>
        rows.OrderBy(r => Array.IndexOf(TenureBucketOrder, r.Key)).ToList();

    private static string GetTenureBucket(DateOnly hireDate, DateOnly asOf)
    {
        var years = (asOf.DayNumber - hireDate.DayNumber) / 365.25;

        return years switch
        {
            < 1 => "<1 year",
            < 3 => "1-3 years",
            < 5 => "3-5 years",
            < 10 => "5-10 years",
            _ => "10+ years"
        };
    }
}
