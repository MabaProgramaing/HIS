using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.StaffDirectory.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.StaffDirectory.Queries.GetDirectReports;

public sealed class GetDirectReportsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<GetDirectReportsQuery, Result<IReadOnlyList<DirectReportDto>>>
{
    private static readonly AssignmentChangeType[] TemporaryChangeTypes =
        [AssignmentChangeType.ActingAssignment, AssignmentChangeType.TemporaryAssignment, AssignmentChangeType.Secondment];

    public async Task<Result<IReadOnlyList<DirectReportDto>>> Handle(GetDirectReportsQuery request, CancellationToken cancellationToken)
    {
        var asOfDate = request.AsOfDate ?? DateOnly.FromDateTime(dateTimeProvider.UtcNow.Date);

        var items = await (
            from a in dbContext.EmploymentAssignments.AsNoTracking()
            where a.ManagerId == request.ManagerEmployeeId && a.EffectiveFrom <= asOfDate && (a.EffectiveTo == null || a.EffectiveTo >= asOfDate)
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            join p in dbContext.Positions.AsNoTracking() on a.PositionId equals p.Id
            join j in dbContext.Jobs.AsNoTracking() on p.JobId equals j.Id into jobs
            from j in jobs.DefaultIfEmpty()
            orderby e.Name.FirstName, e.Name.LastName
            select new DirectReportDto(
                e.Id, e.EmployeeNumber, e.Name.FirstName + " " + e.Name.LastName, j != null ? j.Name : null,
                a.ChangeType != null && TemporaryChangeTypes.Contains(a.ChangeType.Value), a.EffectiveFrom, a.EffectiveTo))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<DirectReportDto>>(items);
    }
}
