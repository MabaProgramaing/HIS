using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.CloseHrTicket;

public sealed class CloseHrTicketCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CloseHrTicketCommand, Result>
{
    public async Task<Result> Handle(CloseHrTicketCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<HrTicket>();

        var ticket = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (ticket is null)
            return Result.Failure(Error.NotFound("HrTicket.NotFound", $"Ticket '{request.Id}' was not found."));

        if (ticket.Status != TicketStatus.Resolved)
            return Result.Failure(Error.Conflict("HrTicket.InvalidState", "Only a resolved ticket can be closed."));

        ticket.Close(dateTimeProvider.UtcNow);
        repository.Update(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
