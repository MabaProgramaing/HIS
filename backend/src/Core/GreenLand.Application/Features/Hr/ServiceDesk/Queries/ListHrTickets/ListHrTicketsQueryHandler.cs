using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Queries.ListHrTickets;

public sealed class ListHrTicketsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListHrTicketsQuery, Result<PagedResult<HrTicketDto>>>
{
    public async Task<Result<PagedResult<HrTicketDto>>> Handle(ListHrTicketsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.HrTickets.AsNoTracking();

        if (request.EmployeeId is not null)
            query = query.Where(t => t.EmployeeId == request.EmployeeId);

        if (request.AssignedAgentEmployeeId is not null)
            query = query.Where(t => t.AssignedAgentEmployeeId == request.AssignedAgentEmployeeId);

        if (request.Category is not null)
            query = query.Where(t => t.Category == request.Category);

        if (request.Status is not null)
            query = query.Where(t => t.Status == request.Status);

        var joined =
            from t in query
            join e in dbContext.Employees.AsNoTracking() on t.EmployeeId equals e.Id
            join a in dbContext.Employees.AsNoTracking() on t.AssignedAgentEmployeeId equals a.Id into agentJoin
            from a in agentJoin.DefaultIfEmpty()
            orderby t.CreatedAt descending, t.Id
            select new { t, e, a };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new HrTicketDto(
                x.t.Id, x.t.TicketNumber, x.t.EmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName, x.e.EmployeeNumber,
                x.t.Category.ToString(), x.t.Priority.ToString(), x.t.Subject, x.t.Description, x.t.DueBy,
                x.t.AssignedAgentEmployeeId, x.a == null ? null : x.a.Name.FirstName + " " + x.a.Name.LastName,
                x.t.Status.ToString(), x.t.EscalationReason, x.t.ResolutionNotes, x.t.ResolvedAt, x.t.ClosedAt, x.t.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<HrTicketDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
