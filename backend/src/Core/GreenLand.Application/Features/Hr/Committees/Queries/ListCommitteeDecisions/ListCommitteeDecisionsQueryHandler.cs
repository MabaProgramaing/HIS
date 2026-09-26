using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Committees.Queries.ListCommitteeDecisions;

public sealed class ListCommitteeDecisionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCommitteeDecisionsQuery, Result<PagedResult<CommitteeDecisionDto>>>
{
    public async Task<Result<PagedResult<CommitteeDecisionDto>>> Handle(ListCommitteeDecisionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CommitteeDecisions.AsNoTracking();

        if (request.CommitteeMeetingId is not null)
            query = query.Where(d => d.CommitteeMeetingId == request.CommitteeMeetingId);

        if (!string.IsNullOrWhiteSpace(request.CaseReferenceType))
            query = query.Where(d => d.CaseReferenceType == request.CaseReferenceType);

        if (request.CaseReferenceId is not null)
            query = query.Where(d => d.CaseReferenceId == request.CaseReferenceId);

        var joined =
            from d in query
            join e in dbContext.Employees.AsNoTracking() on d.RecordedByEmployeeId equals e.Id
            orderby d.DecidedAt descending, d.Id
            select new { d, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new CommitteeDecisionDto(
                x.d.Id, x.d.CommitteeMeetingId, x.d.CaseReferenceType, x.d.CaseReferenceId, x.d.DecisionSummary,
                x.d.DecisionOutcome.ToString(), x.d.DecidedAt, x.d.RecordedByEmployeeId, x.e.Name.FirstName + " " + x.e.Name.LastName))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<CommitteeDecisionDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
