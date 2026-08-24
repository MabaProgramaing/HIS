using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CallBack.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CallBack.Queries.ListCallBackEvents;

public sealed class ListCallBackEventsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCallBackEventsQuery, Result<List<CallBackEventDto>>>
{
    public async Task<Result<List<CallBackEventDto>>> Handle(ListCallBackEventsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CallBackEvents.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(c => c.EmployeeId == request.EmployeeId);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        var items = await (
            from c in query
            join e in dbContext.Employees.AsNoTracking() on c.EmployeeId equals e.Id
            join cb in dbContext.Employees.AsNoTracking() on c.CalledByEmployeeId equals cb.Id
            orderby c.CallTime descending
            select new CallBackEventDto(
                c.Id, c.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, c.CallTime, c.CalledByEmployeeId,
                cb.Name.FirstName + " " + cb.Name.LastName, c.Reason, c.ArrivalAt, c.DepartureAt, c.WorkedHours,
                c.Compensation, c.Status.ToString()))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
