using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntryChangeLogs;

public sealed class ListRosterEntryChangeLogsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRosterEntryChangeLogsQuery, Result<List<RosterEntryChangeLogDto>>>
{
    public async Task<Result<List<RosterEntryChangeLogDto>>> Handle(ListRosterEntryChangeLogsQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from c in dbContext.RosterEntryChangeLogs.AsNoTracking()
            where c.RosterEntryId == request.RosterEntryId
            join prevEmp in dbContext.Employees.AsNoTracking() on c.PreviousEmployeeId equals prevEmp.Id into prevEmps
            from prevEmp in prevEmps.DefaultIfEmpty()
            join newEmp in dbContext.Employees.AsNoTracking() on c.NewEmployeeId equals newEmp.Id into newEmps
            from newEmp in newEmps.DefaultIfEmpty()
            orderby c.ChangedAt descending
            select new RosterEntryChangeLogDto(
                c.Id, c.RosterEntryId, c.PreviousEmployeeId, prevEmp != null ? prevEmp.Name.FirstName + " " + prevEmp.Name.LastName : null,
                c.NewEmployeeId, newEmp != null ? newEmp.Name.FirstName + " " + newEmp.Name.LastName : null, c.ChangeReason, c.ChangedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
