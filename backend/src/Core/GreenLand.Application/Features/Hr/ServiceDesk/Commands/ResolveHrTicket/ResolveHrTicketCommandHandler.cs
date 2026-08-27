using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.ResolveHrTicket;

public sealed class ResolveHrTicketCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ResolveHrTicketCommand, Result>
{
    public async Task<Result> Handle(ResolveHrTicketCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<HrTicket>();

        var ticket = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (ticket is null)
            return Result.Failure(Error.NotFound("HrTicket.NotFound", $"Ticket '{request.Id}' was not found."));

        if (ticket.Status is not (TicketStatus.Assigned or TicketStatus.InProgress or TicketStatus.Escalated))
            return Result.Failure(Error.Conflict("HrTicket.InvalidState", "Only an assigned, in-progress, or escalated ticket can be resolved."));

        ticket.Resolve(request.ResolutionNotes, dateTimeProvider.UtcNow);
        repository.Update(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
