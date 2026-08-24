using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollRuns.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Queries.ListPayrollRuns;

public sealed class ListPayrollRunsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayrollRunsQuery, Result<IReadOnlyList<PayrollRunDto>>>
{
    public async Task<Result<IReadOnlyList<PayrollRunDto>>> Handle(ListPayrollRunsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PayrollRuns.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(r => r.FacilityId == request.FacilityId);

        if (request.Status is not null)
            query = query.Where(r => r.Status == request.Status);

        var runs = await (
            from r in query
            join f in dbContext.Facilities.AsNoTracking() on r.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            orderby r.CreatedAt descending
            select new PayrollRunDto(
                r.Id, r.PayrollRunNumber, r.FacilityId, f == null ? null : f.Name, r.RunType.ToString(), r.PayPeriodStart, r.PayPeriodEnd,
                r.Status.ToString(), r.CurrentApprovalStage == null ? null : r.CurrentApprovalStage.ToString(), r.HasExceptions, r.ExceptionSummary,
                r.AdjustsPayrollRunId, r.ReversalOfPayrollRunId, r.RejectionReason, r.CancellationReason, r.ReversalReason,
                r.FinalizedAt, r.LockedAt, r.CreatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PayrollRunDto>>(runs);
    }
}
