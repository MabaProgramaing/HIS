using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Applications.Queries.GetApplicationComparison;

public sealed class GetApplicationComparisonQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetApplicationComparisonQuery, Result<List<ApplicationComparisonRowDto>>>
{
    public async Task<Result<List<ApplicationComparisonRowDto>>> Handle(GetApplicationComparisonQuery request, CancellationToken cancellationToken)
    {
        var applications = await (
            from a in dbContext.JobApplications.AsNoTracking()
            where a.RequisitionId == request.RequisitionId
            join c in dbContext.Candidates.AsNoTracking() on a.CandidateId equals c.Id
            select new { a.Id, a.ApplicationNumber, a.CandidateId, CandidateName = c.Name.FirstName + " " + c.Name.LastName, a.Stage })
            .ToListAsync(cancellationToken);

        var applicationIds = applications.Select(a => a.Id).ToList();

        var interviewCounts = await dbContext.Interviews.AsNoTracking()
            .Where(i => applicationIds.Contains(i.ApplicationId))
            .GroupBy(i => i.ApplicationId)
            .Select(g => new { ApplicationId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var scorecardStats = await (
            from s in dbContext.InterviewScorecards.AsNoTracking()
            join i in dbContext.Interviews.AsNoTracking() on s.InterviewId equals i.Id
            where applicationIds.Contains(i.ApplicationId)
            group s by i.ApplicationId into g
            select new
            {
                ApplicationId = g.Key,
                Count = g.Count(),
                AverageTechnical = g.Average(x => (double?)x.TechnicalScore),
                AverageBehavioral = g.Average(x => (double?)x.BehavioralScore),
                AverageClinical = g.Average(x => (double?)x.ClinicalScore),
                AverageOverall = g.Average(x => (double?)x.OverallScore),
                RecommendCount = g.Count(x => x.Recommendation == InterviewRecommendation.StronglyRecommend || x.Recommendation == InterviewRecommendation.Recommend),
                NotRecommendCount = g.Count(x => x.Recommendation == InterviewRecommendation.NotRecommend || x.Recommendation == InterviewRecommendation.StronglyNotRecommend)
            })
            .ToListAsync(cancellationToken);

        var rows = applications.Select(a =>
        {
            var interviewCount = interviewCounts.FirstOrDefault(x => x.ApplicationId == a.Id)?.Count ?? 0;
            var stats = scorecardStats.FirstOrDefault(x => x.ApplicationId == a.Id);

            return new ApplicationComparisonRowDto(
                a.Id, a.ApplicationNumber, a.CandidateId, a.CandidateName, a.Stage.ToString(), interviewCount,
                stats?.Count ?? 0, stats?.AverageTechnical, stats?.AverageBehavioral, stats?.AverageClinical,
                stats?.AverageOverall, stats?.RecommendCount ?? 0, stats?.NotRecommendCount ?? 0);
        })
        .OrderByDescending(r => r.AverageOverallScore)
        .ToList();

        return Result.Success(rows);
    }
}
