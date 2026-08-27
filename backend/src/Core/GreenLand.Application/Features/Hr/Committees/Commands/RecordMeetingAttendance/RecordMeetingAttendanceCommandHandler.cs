using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Committees.Commands.RecordMeetingAttendance;

public sealed class RecordMeetingAttendanceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordMeetingAttendanceCommand, Result<CommitteeMeetingDto>>
{
    public async Task<Result<CommitteeMeetingDto>> Handle(RecordMeetingAttendanceCommand request, CancellationToken cancellationToken)
    {
        var meeting = await unitOfWork.Repository<CommitteeMeeting>().GetByIdAsync(request.CommitteeMeetingId, cancellationToken);

        if (meeting is null)
            return Result.Failure<CommitteeMeetingDto>(Error.NotFound("CommitteeMeeting.NotFound", $"Committee meeting '{request.CommitteeMeetingId}' was not found."));

        if (meeting.Status == CommitteeMeetingStatus.Cancelled)
            return Result.Failure<CommitteeMeetingDto>(Error.Conflict("CommitteeMeeting.Cancelled", "Attendance cannot be recorded for a cancelled meeting."));

        var requestedIds = request.EmployeeIds.Distinct().ToList();

        var validEmployeeCount = await dbContext.Employees.AsNoTracking().CountAsync(e => requestedIds.Contains(e.Id), cancellationToken);

        if (validEmployeeCount != requestedIds.Count)
            return Result.Failure<CommitteeMeetingDto>(Error.Validation("CommitteeMeeting.InvalidEmployee", "One or more specified employees do not exist."));

        var alreadyRecordedIds = await dbContext.CommitteeMeetingAttendees.AsNoTracking()
            .Where(a => a.CommitteeMeetingId == request.CommitteeMeetingId && requestedIds.Contains(a.EmployeeId))
            .Select(a => a.EmployeeId)
            .ToListAsync(cancellationToken);

        var newIds = requestedIds.Except(alreadyRecordedIds).ToList();
        var now = dateTimeProvider.UtcNow;
        var attendeeRepository = unitOfWork.Repository<CommitteeMeetingAttendee>();

        foreach (var employeeId in newIds)
        {
            var attendee = CommitteeMeetingAttendee.Create(request.CommitteeMeetingId, employeeId, now);
            await attendeeRepository.AddAsync(attendee, cancellationToken);
        }

        if (newIds.Count > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        var totalAttendeeCount = await dbContext.CommitteeMeetingAttendees.AsNoTracking()
            .CountAsync(a => a.CommitteeMeetingId == request.CommitteeMeetingId, cancellationToken);

        var committee = await dbContext.Committees.AsNoTracking().FirstAsync(c => c.Id == meeting.CommitteeId, cancellationToken);

        var dto = new CommitteeMeetingDto(
            meeting.Id, meeting.CommitteeId, committee.Name, meeting.ScheduledAt, meeting.Status.ToString(), meeting.QuorumRequired,
            totalAttendeeCount, meeting.IsQuorumMet(totalAttendeeCount), meeting.CreatedAt);

        return Result.Success(dto);
    }
}
