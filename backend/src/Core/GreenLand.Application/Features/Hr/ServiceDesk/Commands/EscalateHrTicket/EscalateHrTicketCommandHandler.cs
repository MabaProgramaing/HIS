using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.EscalateHrTicket;

public sealed class EscalateHrTicketCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<EscalateHrTicketCommand, Result>
{
    public async Task<Result> Handle(EscalateHrTicketCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<HrTicket>();

        var ticket = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (ticket is null)
            return Result.Failure(Error.NotFound("HrTicket.NotFound", $"Ticket '{request.Id}' was not found."));

        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed)
            return Result.Failure(Error.Conflict("HrTicket.InvalidState", "Cannot escalate a resolved or closed ticket."));

        ticket.Escalate(request.Reason);
        repository.Update(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
