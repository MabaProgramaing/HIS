using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Reports.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;
using static GreenLand.Application.Features.Hr.Reports.ReportRowBuilder;

namespace GreenLand.Application.Features.Hr.Reports.Queries.GetEmployeeReport;

/// <summary>Employee Reports (spec §107) -- Master/NewHires/Terminations are row-level listings;
/// Status/AgeDistribution/ServiceDuration/EmploymentTypes/DepartmentDistribution/GradeDistribution are
/// grouped counts.
///
/// <para>
/// <b>Terminations dates come from <see cref="OffboardingCase.LastWorkingDate"/> (HIS-213).</b> This used
/// to read <c>AuditableEntity.UpdatedAt</c> and said so, on the grounds that "no dedicated termination-date
/// field exists yet (Offboarding is a later phase, per the roadmap)". <b>That precondition has been met</b>
/// -- the Offboarding module ships, and <c>OffboardingCase</c> carries exactly the missing field.
/// </para>
///
/// <para>
/// <b>Why the proxy was wrong rather than merely imprecise.</b> <c>UpdatedAt</c> is the row's last
/// modification timestamp, not an event date, so <i>any</i> later edit to a terminated employee's record --
/// a name correction, a document upload, a bulk touch by a migration -- silently moved that employee's
/// reported termination date to the edit date. And it failed in <b>one direction only</b>: dates could only
/// ever drift later, so leavers slowly migrated into recent periods and turnover looked more recent than it
/// was.
/// </para>
///
/// <para>
/// <b><see cref="TerminationDateOf"/> keeps the fallback</b>, and does not delete the proxy, because
/// employees terminated before Offboarding existed have no <c>OffboardingCase</c> row at all. See its own
/// remarks for why falling back beats excluding them.
/// </para></summary>
public sealed class GetEmployeeReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetEmployeeReportQuery, Result<ReportResultDto>>
{
    private sealed record EmployeeRow(
        Guid Id, string EmployeeNumber, string Name, DateOnly DateOfBirth, DateOnly HireDate, EmployeeType EmployeeType,
        EmploymentStatus EmploymentStatus, DateTimeOffset? UpdatedAt, string PositionCode, Guid? JobGradeId,
        Guid OrgUnitId, string OrgUnitName, Guid FacilityId, string FacilityName,
        // Attached after the projection rather than joined into it, so the query stays the shape the
        // comment above it defends. Defaulted, so the projection below is unchanged.
        DateOnly? LastWorkingDate = null);

    public async Task<Result<ReportResultDto>> Handle(GetEmployeeReportQuery request, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        // Filtering happens before projecting into EmployeeRow, not after -- EF Core cannot translate a
        // Where predicate that reads a property off a client-side record reconstructed from a prior Select
        // (confirmed live: it throws "could not be translated" the first time this path is ever exercised
        // with a non-null FacilityId/OrgUnitId, which no test had done before). Filtering the raw join
        // aliases instead keeps every predicate on real entity properties, which translates fine.
        var query =
            from e in dbContext.Employees.AsNoTracking()
            join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
            join u in dbContext.OrgUnits.AsNoTracking() on p.OrgUnitId equals u.Id
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id
            select new { e, p, u, f };

        if (request.FacilityId is not null)
            query = query.Where(x => x.f.Id == request.FacilityId);

        if (request.OrgUnitId is not null)
            query = query.Where(x => x.u.Id == request.OrgUnitId);

        var rows = await query
            .Select(x => new EmployeeRow(
                x.e.Id, x.e.EmployeeNumber, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.DateOfBirth, x.e.HireDate, x.e.EmployeeType,
                x.e.EmploymentStatus, x.e.UpdatedAt, x.p.Code, x.p.JobGradeId, x.u.Id, x.u.Name, x.f.Id, x.f.Name))
            .ToListAsync(cancellationToken);

        // One extra query, not one per row: the real termination dates, newest per employee (HIS-213).
        // Every leaver has at most a handful of offboarding cases and most have one, so this is bounded by
        // the number of people who have ever left rather than by the employee table.
        //
        // Max is taken in memory rather than as a server-side GroupBy/Max: SQLite -- this codebase's test
        // fixture -- will not translate an aggregate over DateOnly, and a report that throws on the fixture
        // is a report no test can cover, which is how the defect above survived in the first place.
        //
        // No OffboardingCaseStatus filter. A case states its LastWorkingDate from the moment it is
        // Initiated, and who counts as terminated is already decided by the employee's own EmploymentStatus;
        // gating on case status as well would drop leavers whose paperwork is still open.
        var lastWorkingDates = await dbContext.OffboardingCases.AsNoTracking()
            .Select(c => new { c.EmployeeId, c.LastWorkingDate })
            .ToListAsync(cancellationToken);

        var lastWorkingDateByEmployee = lastWorkingDates
            .GroupBy(c => c.EmployeeId)
            .ToDictionary(g => g.Key, g => g.Max(c => c.LastWorkingDate));

        rows = rows
            .Select(row => lastWorkingDateByEmployee.TryGetValue(row.Id, out var lastWorkingDate)
                ? row with { LastWorkingDate = lastWorkingDate }
                : row)
            .ToList();

        if (request.ReportType == EmployeeReportType.GradeDistribution)
            return Result.Success(await BuildGradeDistributionAsync(rows, request, cancellationToken));

        return request.ReportType switch
        {
            EmployeeReportType.Master => Result.Success(BuildMaster(rows, request)),
            EmployeeReportType.NewHires => Result.Success(BuildNewHires(rows, request)),
            EmployeeReportType.Terminations => Result.Success(BuildTerminations(rows, request)),
            EmployeeReportType.Status => Result.Success(BuildGrouped(rows, request, x => x.EmploymentStatus.ToString(), "status", "Status")),
            EmployeeReportType.AgeDistribution => Result.Success(BuildGrouped(rows, request, x => AgeBucket(x.DateOfBirth, today), "ageBand", "Age Band")),
            EmployeeReportType.ServiceDuration => Result.Success(BuildGrouped(rows, request, x => ServiceBucket(x.HireDate, today), "serviceBand", "Years of Service")),
            EmployeeReportType.EmploymentTypes => Result.Success(BuildGrouped(rows, request, x => x.EmployeeType.ToString(), "employeeType", "Employment Type")),
            EmployeeReportType.DepartmentDistribution => Result.Success(BuildGrouped(rows, request, x => x.OrgUnitName, "orgUnit", "Department")),
            _ => Result.Failure<ReportResultDto>(Error.Validation("Report.InvalidType", "Unsupported employee report type."))
        };
    }

    private static ReportResultDto BuildMaster(List<EmployeeRow> rows, GetEmployeeReportQuery request)
    {
        var columns = new List<ReportColumn>
        {
            new("employeeNumber", "Employee Number"), new("name", "Name"), new("hireDate", "Hire Date"),
            new("employeeType", "Employment Type"), new("employmentStatus", "Status"), new("position", "Position Code"),
            new("orgUnit", "Department"), new("facility", "Facility")
        };

        var data = rows.OrderBy(x => x.EmployeeNumber).Select(x => Row(columns,
            x.EmployeeNumber, x.Name, x.HireDate, x.EmployeeType.ToString(), x.EmploymentStatus.ToString(), x.PositionCode, x.OrgUnitName, x.FacilityName));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildNewHires(List<EmployeeRow> rows, GetEmployeeReportQuery request)
    {
        var filtered = rows.Where(x =>
            (request.PeriodStart is null || x.HireDate >= request.PeriodStart) &&
            (request.PeriodEnd is null || x.HireDate <= request.PeriodEnd));

        var columns = new List<ReportColumn>
        {
            new("employeeNumber", "Employee Number"), new("name", "Name"), new("hireDate", "Hire Date"),
            new("position", "Position Code"), new("orgUnit", "Department"), new("employeeType", "Employment Type")
        };

        var data = filtered.OrderBy(x => x.HireDate).Select(x => Row(columns,
            x.EmployeeNumber, x.Name, x.HireDate, x.PositionCode, x.OrgUnitName, x.EmployeeType.ToString()));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    /// <summary>
    /// When an employee actually left (HIS-213): the offboarding case's <c>LastWorkingDate</c> if there is
    /// one, and only otherwise the audit column.
    ///
    /// <para>
    /// <b>The fallback is kept deliberately, and falls back rather than excluding.</b> Employees terminated
    /// before the Offboarding module existed have no <c>OffboardingCase</c> row, and dropping them would
    /// change the <i>number</i> of terminations rather than only their dates -- turnover would fall, the
    /// Terminations listing would lose its whole history, and neither change would look like an error. An
    /// approximate date for a real leaver is a smaller lie than no leaver at all, and the column is already
    /// labelled "Terminated Around", which is honest about exactly this row.
    /// </para>
    /// </summary>
    private static DateOnly? TerminationDateOf(EmployeeRow row) =>
        row.LastWorkingDate
        ?? (row.UpdatedAt is { } updatedAt ? DateOnly.FromDateTime(updatedAt.UtcDateTime) : null);

    private static ReportResultDto BuildTerminations(List<EmployeeRow> rows, GetEmployeeReportQuery request)
    {
        var filtered = rows
            .Where(x => x.EmploymentStatus is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased
                && TerminationDateOf(x) is not null)
            .Select(x => new { Row = x, TerminationDate = TerminationDateOf(x)!.Value })
            .Where(x =>
                (request.PeriodStart is null || x.TerminationDate >= request.PeriodStart) &&
                (request.PeriodEnd is null || x.TerminationDate <= request.PeriodEnd));

        var columns = new List<ReportColumn>
        {
            new("employeeNumber", "Employee Number"), new("name", "Name"), new("lastPosition", "Last Position"),
            new("orgUnit", "Department"), new("terminatedAround", "Terminated Around")
        };

        // Employee number breaks the tie, because a LastWorkingDate is a date rather than an instant and
        // several people genuinely leave on the same day -- without it, the page boundary of a paged report
        // could show the same person twice or nobody.
        var data = filtered
            .OrderByDescending(x => x.TerminationDate).ThenBy(x => x.Row.EmployeeNumber, StringComparer.Ordinal)
            .Select(x => Row(columns,
                x.Row.EmployeeNumber, x.Row.Name, x.Row.PositionCode, x.Row.OrgUnitName, x.TerminationDate));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private static ReportResultDto BuildGrouped(
        List<EmployeeRow> rows, GetEmployeeReportQuery request, Func<EmployeeRow, string> classify, string key, string label)
    {
        var columns = new List<ReportColumn> { new(key, label), new("count", "Employee Count") };

        var data = rows.GroupBy(classify)
            .OrderByDescending(g => g.Count())
            .Select(g => Row(columns, g.Key, g.Count()));

        return Paginate(columns, data, request.PageNumber, request.PageSize);
    }

    private async Task<ReportResultDto> BuildGradeDistributionAsync(List<EmployeeRow> rows, GetEmployeeReportQuery request, CancellationToken cancellationToken)
    {
        var gradeIds = rows.Where(x => x.JobGradeId is not null).Select(x => x.JobGradeId!.Value).Distinct().ToList();
        var gradeNames = await dbContext.JobGrades.AsNoTracking()
            .Where(g => gradeIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => g.Name, cancellationToken);

        return BuildGrouped(rows, request, x => x.JobGradeId is null ? "(No Grade)" : gradeNames.GetValueOrDefault(x.JobGradeId.Value, "(Unknown Grade)"), "grade", "Job Grade");
    }

    private static string AgeBucket(DateOnly dateOfBirth, DateOnly today)
    {
        var age = today.Year - dateOfBirth.Year;
        if (dateOfBirth > today.AddYears(-age))
            age--;

        return age switch
        {
            < 25 => "Under 25",
            < 35 => "25-34",
            < 45 => "35-44",
            < 55 => "45-54",
            < 65 => "55-64",
            _ => "65+"
        };
    }

    private static string ServiceBucket(DateOnly hireDate, DateOnly today)
    {
        var years = today.Year - hireDate.Year;
        if (hireDate > today.AddYears(-years))
            years--;

        return years switch
        {
            < 1 => "Under 1 year",
            < 3 => "1-2 years",
            < 5 => "3-4 years",
            < 10 => "5-9 years",
            _ => "10+ years"
        };
    }

}
