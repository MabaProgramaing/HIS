using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Applications.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Applications.Queries.ListApplications;

public sealed class ListApplicationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListApplicationsQuery, Result<PagedResult<JobApplicationDto>>>
{
    public async Task<Result<PagedResult<JobApplicationDto>>> Handle(ListApplicationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.JobApplications.AsNoTracking();

        if (request.RequisitionId is not null)
            query = query.Where(a => a.RequisitionId == request.RequisitionId);

        if (request.CandidateId is not null)
            query = query.Where(a => a.CandidateId == request.CandidateId);

        if (request.Stage is not null)
            query = query.Where(a => a.Stage == request.Stage);

        if (request.IsActive is not null)
            query = query.Where(a => a.IsActive == request.IsActive);

        var joined =
            from a in query
            join c in dbContext.Candidates.AsNoTracking() on a.CandidateId equals c.Id
            join r in dbContext.RecruitmentRequisitions.AsNoTracking() on a.RequisitionId equals r.Id
            orderby a.CreatedAt descending, a.Id
            select new { a, c, r };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new JobApplicationDto(
                x.a.Id, x.a.ApplicationNumber, x.a.CandidateId, x.c.Name.FirstName + " " + x.c.Name.LastName, x.c.CandidateNumber,
                x.a.RequisitionId, x.r.RequisitionNumber, x.a.Stage.ToString(), x.a.AppliedAt, x.a.StageEnteredAt, x.a.RejectedAt,
                x.a.RejectionReason, x.a.HiredEmployeeId, x.a.IsActive, x.a.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<JobApplicationDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
