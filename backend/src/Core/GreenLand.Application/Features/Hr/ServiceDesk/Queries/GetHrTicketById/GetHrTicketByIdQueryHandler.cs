using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ServiceDesk.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Queries.GetHrTicketById;

public sealed class GetHrTicketByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetHrTicketByIdQuery, Result<HrTicketDto>>
{
    public async Task<Result<HrTicketDto>> Handle(GetHrTicketByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from t in dbContext.HrTickets.AsNoTracking()
            where t.Id == request.Id
            join e in dbContext.Employees.AsNoTracking() on t.EmployeeId equals e.Id
            join a in dbContext.Employees.AsNoTracking() on t.AssignedAgentEmployeeId equals a.Id into agentJoin
            from a in agentJoin.DefaultIfEmpty()
            select new HrTicketDto(
                t.Id, t.TicketNumber, t.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, e.EmployeeNumber,
                t.Category.ToString(), t.Priority.ToString(), t.Subject, t.Description, t.DueBy,
                t.AssignedAgentEmployeeId, a == null ? null : a.Name.FirstName + " " + a.Name.LastName,
                t.Status.ToString(), t.EscalationReason, t.ResolutionNotes, t.ResolvedAt, t.ClosedAt, t.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<HrTicketDto>(Error.NotFound("HrTicket.NotFound", $"Ticket '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
