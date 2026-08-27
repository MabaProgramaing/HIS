using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Committees.Commands.ScheduleCommitteeMeeting;

public sealed class ScheduleCommitteeMeetingCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ScheduleCommitteeMeetingCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ScheduleCommitteeMeetingCommand request, CancellationToken cancellationToken)
    {
        var committee = await unitOfWork.Repository<Committee>().GetByIdAsync(request.CommitteeId, cancellationToken);

        if (committee is null)
            return Result.Failure<Guid>(Error.NotFound("Committee.NotFound", $"Committee '{request.CommitteeId}' was not found."));

        var meeting = CommitteeMeeting.Create(request.CommitteeId, request.ScheduledAt, request.QuorumRequired);

        await unitOfWork.Repository<CommitteeMeeting>().AddAsync(meeting, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(meeting.Id);
    }
}
