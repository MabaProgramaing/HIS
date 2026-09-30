using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterEntries;

public sealed class ListRosterEntriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRosterEntriesQuery, Result<List<RosterEntryDto>>>
{
    public async Task<Result<List<RosterEntryDto>>> Handle(ListRosterEntriesQuery request, CancellationToken cancellationToken)
    {
        var items = await (
            from e in dbContext.RosterEntries.AsNoTracking()
            where e.RosterPeriodId == request.RosterPeriodId
            join s in dbContext.Shifts.AsNoTracking() on e.ShiftId equals s.Id
            join emp in dbContext.Employees.AsNoTracking() on e.EmployeeId equals emp.Id into employees
            from emp in employees.DefaultIfEmpty()
            orderby e.EntryDate
            select new RosterEntryDto(
                e.Id, e.RosterPeriodId, e.EmployeeId, emp != null ? emp.Name.FirstName + " " + emp.Name.LastName : null,
                e.ShiftId, s.Code, s.Name, e.EntryDate, e.Notes,
                s.StartTime, s.EndTime, s.CrossesMidnight))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
