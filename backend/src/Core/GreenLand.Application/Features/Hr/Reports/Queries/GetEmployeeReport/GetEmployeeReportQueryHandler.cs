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
/// grouped counts. Terminations, like the Workforce Planning and Predictive Analytics turnover
/// computations, uses <see cref="GreenLand.Domain.Common.AuditableEntity.UpdatedAt"/> as the termination-date signal since no dedicated
/// termination-date field exists yet (Offboarding is a later phase, per the roadmap).</summary>
public sealed class GetEmployeeReportQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetEmployeeReportQuery, Result<ReportResultDto>>
{
    private sealed record EmployeeRow(
        Guid Id, string EmployeeNumber, string Name, DateOnly DateOfBirth, DateOnly HireDate, EmployeeType EmployeeType,
        EmploymentStatus EmploymentStatus, DateTimeOffset? UpdatedAt, string PositionCode, Guid? JobGradeId,
        Guid OrgUnitId, string OrgUnitName, Guid FacilityId, string FacilityName);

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

    private static ReportResultDto BuildTerminations(List<EmployeeRow> rows, GetEmployeeReportQuery request)
    {
        var filtered = rows
            .Where(x => x.EmploymentStatus is EmploymentStatus.Terminated or EmploymentStatus.Retired or EmploymentStatus.Deceased
                && x.UpdatedAt is not null)
            .Where(x =>
                (request.PeriodStart is null || DateOnly.FromDateTime(x.UpdatedAt!.Value.UtcDateTime) >= request.PeriodStart) &&
                (request.PeriodEnd is null || DateOnly.FromDateTime(x.UpdatedAt!.Value.UtcDateTime) <= request.PeriodEnd));

        var columns = new List<ReportColumn>
        {
            new("employeeNumber", "Employee Number"), new("name", "Name"), new("lastPosition", "Last Position"),
            new("orgUnit", "Department"), new("terminatedAround", "Terminated Around")
        };

        var data = filtered.OrderByDescending(x => x.UpdatedAt).Select(x => Row(columns,
            x.EmployeeNumber, x.Name, x.PositionCode, x.OrgUnitName, DateOnly.FromDateTime(x.UpdatedAt!.Value.UtcDateTime)));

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
