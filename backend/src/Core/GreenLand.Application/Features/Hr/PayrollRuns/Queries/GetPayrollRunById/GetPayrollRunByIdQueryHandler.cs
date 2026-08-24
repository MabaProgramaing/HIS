using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollRuns.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Queries.GetPayrollRunById;

public sealed class GetPayrollRunByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPayrollRunByIdQuery, Result<PayrollRunDto>>
{
    public async Task<Result<PayrollRunDto>> Handle(GetPayrollRunByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from r in dbContext.PayrollRuns.AsNoTracking()
            where r.Id == request.Id
            join f in dbContext.Facilities.AsNoTracking() on r.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            select new PayrollRunDto(
                r.Id, r.PayrollRunNumber, r.FacilityId, f == null ? null : f.Name, r.RunType.ToString(), r.PayPeriodStart, r.PayPeriodEnd,
                r.Status.ToString(), r.CurrentApprovalStage == null ? null : r.CurrentApprovalStage.ToString(), r.HasExceptions, r.ExceptionSummary,
                r.AdjustsPayrollRunId, r.ReversalOfPayrollRunId, r.RejectionReason, r.CancellationReason, r.ReversalReason,
                r.FinalizedAt, r.LockedAt, r.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<PayrollRunDto>(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
