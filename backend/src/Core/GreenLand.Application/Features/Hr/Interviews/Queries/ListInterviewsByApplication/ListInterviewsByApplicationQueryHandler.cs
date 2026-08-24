using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Interviews.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Interviews.Queries.ListInterviewsByApplication;

public sealed class ListInterviewsByApplicationQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInterviewsByApplicationQuery, Result<List<InterviewDto>>>
{
    public async Task<Result<List<InterviewDto>>> Handle(ListInterviewsByApplicationQuery request, CancellationToken cancellationToken)
    {
        var interviews = await dbContext.Interviews.AsNoTracking()
            .Where(i => i.ApplicationId == request.ApplicationId)
            .OrderBy(i => i.ScheduledAt)
            .ToListAsync(cancellationToken);

        var interviewIds = interviews.Select(i => i.Id).ToList();

        var panelMembers = await (
            from m in dbContext.InterviewPanelMembers.AsNoTracking()
            where interviewIds.Contains(m.InterviewId)
            join e in dbContext.Employees.AsNoTracking() on m.EmployeeId equals e.Id
            select new InterviewPanelMemberDto(
                m.Id, m.InterviewId, m.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, m.IsLead, m.ConflictOfInterestDeclared, m.ConflictOfInterestNotes))
            .ToListAsync(cancellationToken);

        var scorecards = await (
            from s in dbContext.InterviewScorecards.AsNoTracking()
            where interviewIds.Contains(s.InterviewId)
            join e in dbContext.Employees.AsNoTracking() on s.EmployeeId equals e.Id
            select new InterviewScorecardDto(
                s.Id, s.InterviewId, s.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, s.TechnicalScore, s.BehavioralScore,
                s.ClinicalScore, s.OverallScore, s.Comments, s.Recommendation.ToString(), s.SubmittedAt))
            .ToListAsync(cancellationToken);

        var items = interviews.Select(i => new InterviewDto(
            i.Id, i.ApplicationId, i.InterviewType.ToString(), i.ScheduledAt, i.DurationMinutes, i.Location, i.VideoLink,
            i.Status.ToString(), i.Notes, i.CreatedAt,
            panelMembers.Where(p => p.InterviewId == i.Id).ToList(),
            scorecards.Where(s => s.InterviewId == i.Id).ToList()))
            .ToList();

        return Result.Success(items);
    }
}
