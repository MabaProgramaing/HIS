using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterConflicts;

public sealed class ListRosterConflictsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRosterConflictsQuery, Result<List<RosterConflictDto>>>
{
    public async Task<Result<List<RosterConflictDto>>> Handle(ListRosterConflictsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RosterConflicts.AsNoTracking().Where(c => c.RosterPeriodId == request.RosterPeriodId);

        if (!request.IncludeResolved)
            query = query.Where(c => c.ResolvedAt == null);

        var items = await (
            from c in query
            join emp in dbContext.Employees.AsNoTracking() on c.EmployeeId equals emp.Id into employees
            from emp in employees.DefaultIfEmpty()
            orderby c.CreatedAt
            select new { c.Id, c.RosterPeriodId, c.RosterEntryId, c.EmployeeId, EmployeeName = emp != null ? emp.Name.FirstName + " " + emp.Name.LastName : null, c.Type, c.Severity, c.Description, c.ResolvedAt })
            .ToListAsync(cancellationToken);

        // Severity is persisted as a string column (HasConversion<string>()), so ordering by it in SQL would
        // sort alphabetically ("Blocking" < "Critical" < "Information" < "Warning") instead of by actual
        // severity -- order by the real enum value here, after materializing.
        var ordered = items
            .OrderByDescending(x => x.Severity)
            .Select(x => new RosterConflictDto(x.Id, x.RosterPeriodId, x.RosterEntryId, x.EmployeeId, x.EmployeeName, x.Type.ToString(), x.Severity.ToString(), x.Description, x.ResolvedAt))
            .ToList();

        return Result.Success(ordered);
    }
}
