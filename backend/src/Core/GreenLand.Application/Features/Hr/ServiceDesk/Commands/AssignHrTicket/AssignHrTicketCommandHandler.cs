using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.AssignHrTicket;

public sealed class AssignHrTicketCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AssignHrTicketCommand, Result>
{
    public async Task<Result> Handle(AssignHrTicketCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<HrTicket>();

        var ticket = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (ticket is null)
            return Result.Failure(Error.NotFound("HrTicket.NotFound", $"Ticket '{request.Id}' was not found."));

        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed)
            return Result.Failure(Error.Conflict("HrTicket.InvalidState", "Cannot assign an agent to a resolved or closed ticket."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.AgentEmployeeId, cancellationToken) is null)
            return Result.Failure(Error.Validation("Employee.NotFound", $"Employee '{request.AgentEmployeeId}' was not found."));

        ticket.AssignAgent(request.AgentEmployeeId);
        repository.Update(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
