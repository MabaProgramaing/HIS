using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Interviews.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Interviews.Queries.GetInterviewById;

public sealed class GetInterviewByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInterviewByIdQuery, Result<InterviewDto>>
{
    public async Task<Result<InterviewDto>> Handle(GetInterviewByIdQuery request, CancellationToken cancellationToken)
    {
        var interview = await dbContext.Interviews.AsNoTracking().FirstOrDefaultAsync(i => i.Id == request.Id, cancellationToken);

        if (interview is null)
            return Result.Failure<InterviewDto>(Error.NotFound("Interview.NotFound", $"Interview '{request.Id}' was not found."));

        var panelMembers = await (
            from m in dbContext.InterviewPanelMembers.AsNoTracking()
            where m.InterviewId == request.Id
            join e in dbContext.Employees.AsNoTracking() on m.EmployeeId equals e.Id
            select new InterviewPanelMemberDto(
                m.Id, m.InterviewId, m.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, m.IsLead, m.ConflictOfInterestDeclared, m.ConflictOfInterestNotes))
            .ToListAsync(cancellationToken);

        var scorecards = await (
            from s in dbContext.InterviewScorecards.AsNoTracking()
            where s.InterviewId == request.Id
            join e in dbContext.Employees.AsNoTracking() on s.EmployeeId equals e.Id
            select new InterviewScorecardDto(
                s.Id, s.InterviewId, s.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, s.TechnicalScore, s.BehavioralScore,
                s.ClinicalScore, s.OverallScore, s.Comments, s.Recommendation.ToString(), s.SubmittedAt))
            .ToListAsync(cancellationToken);

        var dto = new InterviewDto(
            interview.Id, interview.ApplicationId, interview.InterviewType.ToString(), interview.ScheduledAt, interview.DurationMinutes,
            interview.Location, interview.VideoLink, interview.Status.ToString(), interview.Notes, interview.CreatedAt, panelMembers, scorecards);

        return Result.Success(dto);
    }
}
