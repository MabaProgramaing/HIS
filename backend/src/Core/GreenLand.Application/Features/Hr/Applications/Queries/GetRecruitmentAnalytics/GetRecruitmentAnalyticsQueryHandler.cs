using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Applications.Queries.GetRecruitmentAnalytics;

public sealed class GetRecruitmentAnalyticsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRecruitmentAnalyticsQuery, Result<RecruitmentAnalyticsDto>>
{
    public async Task<Result<RecruitmentAnalyticsDto>> Handle(GetRecruitmentAnalyticsQuery request, CancellationToken cancellationToken)
    {
        var closedRequisitions = await dbContext.RecruitmentRequisitions.AsNoTracking()
            .Where(r => r.Status == RequisitionStatus.Closed && r.PublishedAt != null && r.ClosedAt != null)
            .Select(r => new { r.PublishedAt, r.ClosedAt })
            .ToListAsync(cancellationToken);

        var timeToFillDays = closedRequisitions.Count == 0
            ? (double?)null
            : closedRequisitions.Average(r => (r.ClosedAt!.Value - r.PublishedAt!.Value).TotalDays);

        var hiredApplications = await dbContext.JobApplications.AsNoTracking()
            .Where(a => a.Stage == ApplicationStage.Hired)
            .Select(a => new { a.AppliedAt, HiredAt = a.StageEnteredAt })
            .ToListAsync(cancellationToken);

        var timeToHireDays = hiredApplications.Count == 0
            ? (double?)null
            : hiredApplications.Average(a => (a.HiredAt - a.AppliedAt).TotalDays);

        var totalApplications = await dbContext.JobApplications.AsNoTracking().CountAsync(cancellationToken);
        var totalHires = hiredApplications.Count;

        var conversionRate = totalApplications == 0 ? (double?)null : totalHires * 100.0 / totalApplications;

        var respondedOffers = await dbContext.Offers.AsNoTracking()
            .Where(o => o.Status == OfferStatus.Accepted || o.Status == OfferStatus.Declined)
            .Select(o => o.Status)
            .ToListAsync(cancellationToken);

        var offerAcceptanceRate = respondedOffers.Count == 0
            ? (double?)null
            : respondedOffers.Count(s => s == OfferStatus.Accepted) * 100.0 / respondedOffers.Count;

        var candidateSources = await dbContext.Candidates.AsNoTracking()
            .Select(c => new { c.Id, c.RecruitmentSource })
            .ToListAsync(cancellationToken);

        var applicationCandidateStages = await dbContext.JobApplications.AsNoTracking()
            .Select(a => new { a.CandidateId, a.Stage })
            .ToListAsync(cancellationToken);

        var sourceEffectiveness = (
            from cs in candidateSources
            join a in applicationCandidateStages on cs.Id equals a.CandidateId
            group a by cs.RecruitmentSource into g
            select new SourceEffectivenessDto(g.Key.ToString(), g.Count(), g.Count(a => a.Stage == ApplicationStage.Hired)))
            .OrderByDescending(s => s.ApplicationCount)
            .ToList();

        return Result.Success(new RecruitmentAnalyticsDto(
            timeToFillDays, timeToHireDays, totalApplications, totalHires, conversionRate, offerAcceptanceRate, sourceEffectiveness));
    }
}
