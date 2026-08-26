using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Committees.Commands.HoldCommitteeMeeting;

public sealed class HoldCommitteeMeetingCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<HoldCommitteeMeetingCommand, Result>
{
    public async Task<Result> Handle(HoldCommitteeMeetingCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CommitteeMeeting>();
        var meeting = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (meeting is null)
            return Result.Failure(Error.NotFound("CommitteeMeeting.NotFound", $"Committee meeting '{request.Id}' was not found."));

        if (meeting.Status != CommitteeMeetingStatus.Scheduled)
            return Result.Failure(Error.Conflict("CommitteeMeeting.NotScheduled", "Only a scheduled meeting can be marked held."));

        meeting.MarkHeld();
        repository.Update(meeting);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
