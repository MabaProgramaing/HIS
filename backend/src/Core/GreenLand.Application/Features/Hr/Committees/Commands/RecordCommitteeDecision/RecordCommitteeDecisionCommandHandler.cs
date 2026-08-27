using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Committees.Commands.RecordCommitteeDecision;

/// <summary>
/// Records a real, structured decision (spec §208 -- not just uploaded minutes). The quorum check here is
/// a genuine gate, not decorative: a decision cannot be recorded for a meeting that either hasn't been
/// held yet or whose real, currently-recorded attendance never reached <see cref="CommitteeMeeting.QuorumRequired"/>.
/// </summary>
public sealed class RecordCommitteeDecisionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordCommitteeDecisionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordCommitteeDecisionCommand request, CancellationToken cancellationToken)
    {
        var meeting = await unitOfWork.Repository<CommitteeMeeting>().GetByIdAsync(request.CommitteeMeetingId, cancellationToken);

        if (meeting is null)
            return Result.Failure<Guid>(Error.NotFound("CommitteeMeeting.NotFound", $"Committee meeting '{request.CommitteeMeetingId}' was not found."));

        if (meeting.Status != CommitteeMeetingStatus.Held)
            return Result.Failure<Guid>(Error.Conflict("CommitteeMeeting.NotHeld", "A decision can only be recorded for a meeting that has been held."));

        var attendeeCount = await dbContext.CommitteeMeetingAttendees.AsNoTracking()
            .CountAsync(a => a.CommitteeMeetingId == request.CommitteeMeetingId, cancellationToken);

        if (!meeting.IsQuorumMet(attendeeCount))
            return Result.Failure<Guid>(Error.Conflict(
                "CommitteeMeeting.QuorumNotMet", $"Quorum was not met ({attendeeCount}/{meeting.QuorumRequired} attended) -- a decision cannot be recorded."));

        var recorderIsActiveMember = await dbContext.CommitteeMembers.AsNoTracking()
            .AnyAsync(m => m.CommitteeId == meeting.CommitteeId && m.EmployeeId == request.RecordedByEmployeeId && m.IsActive, cancellationToken);

        if (!recorderIsActiveMember)
            return Result.Failure<Guid>(Error.Validation(
                "CommitteeDecision.InvalidRecorder", "The recording employee must be an active member of this committee."));

        var decision = CommitteeDecision.Create(
            request.CommitteeMeetingId, request.CaseReferenceType, request.CaseReferenceId, request.DecisionSummary,
            request.DecisionOutcome, dateTimeProvider.UtcNow, request.RecordedByEmployeeId);

        await unitOfWork.Repository<CommitteeDecision>().AddAsync(decision, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(decision.Id);
    }
}
