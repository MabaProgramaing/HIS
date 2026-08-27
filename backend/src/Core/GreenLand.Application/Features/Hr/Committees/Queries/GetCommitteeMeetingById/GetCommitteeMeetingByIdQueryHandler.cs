using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Committees.Queries.GetCommitteeMeetingById;

public sealed class GetCommitteeMeetingByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCommitteeMeetingByIdQuery, Result<CommitteeMeetingDetailDto>>
{
    public async Task<Result<CommitteeMeetingDetailDto>> Handle(GetCommitteeMeetingByIdQuery request, CancellationToken cancellationToken)
    {
        var raw = await (
            from m in dbContext.CommitteeMeetings.AsNoTracking()
            where m.Id == request.Id
            join c in dbContext.Committees.AsNoTracking() on m.CommitteeId equals c.Id
            select new { m, c.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (raw is null)
            return Result.Failure<CommitteeMeetingDetailDto>(Error.NotFound("CommitteeMeeting.NotFound", $"Committee meeting '{request.Id}' was not found."));

        var attendees = await (
            from a in dbContext.CommitteeMeetingAttendees.AsNoTracking()
            where a.CommitteeMeetingId == request.Id
            join e in dbContext.Employees.AsNoTracking() on a.EmployeeId equals e.Id
            orderby a.RecordedAt
            select new CommitteeMeetingAttendeeDto(a.Id, a.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, a.RecordedAt))
            .ToListAsync(cancellationToken);

        var meetingDto = new CommitteeMeetingDto(
            raw.m.Id, raw.m.CommitteeId, raw.Name, raw.m.ScheduledAt, raw.m.Status.ToString(), raw.m.QuorumRequired,
            attendees.Count, raw.m.IsQuorumMet(attendees.Count), raw.m.CreatedAt);

        return Result.Success(new CommitteeMeetingDetailDto(meetingDto, attendees));
    }
}
