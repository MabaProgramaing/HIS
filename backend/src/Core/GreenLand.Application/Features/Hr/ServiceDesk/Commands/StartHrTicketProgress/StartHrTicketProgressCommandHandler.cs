using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.StartHrTicketProgress;

public sealed class StartHrTicketProgressCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<StartHrTicketProgressCommand, Result>
{
    public async Task<Result> Handle(StartHrTicketProgressCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<HrTicket>();

        var ticket = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (ticket is null)
            return Result.Failure(Error.NotFound("HrTicket.NotFound", $"Ticket '{request.Id}' was not found."));

        if (ticket.Status != TicketStatus.Assigned)
            return Result.Failure(Error.Conflict("HrTicket.InvalidState", "Only an assigned ticket can move into progress."));

        ticket.StartProgress();
        repository.Update(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
