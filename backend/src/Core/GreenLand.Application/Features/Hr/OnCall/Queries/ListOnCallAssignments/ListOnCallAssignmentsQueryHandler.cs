using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OnCall.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.OnCall.Queries.ListOnCallAssignments;

public sealed class ListOnCallAssignmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListOnCallAssignmentsQuery, Result<List<OnCallAssignmentDto>>>
{
    public async Task<Result<List<OnCallAssignmentDto>>> Handle(ListOnCallAssignmentsQuery request, CancellationToken cancellationToken)
    {
        var fromUtc = new DateTimeOffset(request.DateFrom.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtc = new DateTimeOffset(request.DateTo.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        var query = dbContext.OnCallAssignments.AsNoTracking()
            .Where(a => a.ScheduledStart >= fromUtc && a.ScheduledStart < toUtc);

        if (request.EmployeeId is not null)
            query = query.Where(a => a.EmployeeId == request.EmployeeId);

        if (request.OrgUnitId is not null)
            query = query.Where(a => a.OrgUnitId == request.OrgUnitId);

        var items = await (
            from a in query
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            join o in dbContext.OrgUnits.AsNoTracking() on a.OrgUnitId equals o.Id
            join b in dbContext.Employees.AsNoTracking() on a.BackupEmployeeId equals b.Id into backupJoin
            from backup in backupJoin.DefaultIfEmpty()
            orderby a.ScheduledStart descending
            select new OnCallAssignmentDto(
                a.Id, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, a.OrgUnitId, o.Name,
                a.Type.ToString(), a.Priority, a.BackupEmployeeId,
                backup == null ? null : backup.Name.FirstName + " " + backup.Name.LastName,
                a.ScheduledStart, a.ScheduledEnd))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
