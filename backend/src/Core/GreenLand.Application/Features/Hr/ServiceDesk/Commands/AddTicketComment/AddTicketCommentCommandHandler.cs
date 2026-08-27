using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ServiceDesk.Commands.AddTicketComment;

public sealed class AddTicketCommentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<AddTicketCommentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddTicketCommentCommand request, CancellationToken cancellationToken)
    {
        var ticket = await unitOfWork.Repository<HrTicket>().GetByIdAsync(request.TicketId, cancellationToken);

        if (ticket is null)
            return Result.Failure<Guid>(Error.NotFound("HrTicket.NotFound", $"Ticket '{request.TicketId}' was not found."));

        if (ticket.Status == TicketStatus.Closed)
            return Result.Failure<Guid>(Error.Conflict("HrTicket.Closed", "Cannot comment on a closed ticket."));

        var comment = TicketComment.Create(request.TicketId, request.AuthorEmployeeId, request.AuthorName, request.Body);

        await unitOfWork.Repository<TicketComment>().AddAsync(comment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(comment.Id);
    }
}
