using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollBankPayments.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollBankPayments.Queries.ListPayrollBankBatches;

public sealed class ListPayrollBankBatchesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPayrollBankBatchesQuery, Result<List<PayrollBankBatchDto>>>
{
    public async Task<Result<List<PayrollBankBatchDto>>> Handle(ListPayrollBankBatchesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PayrollBankBatches.AsNoTracking();

        if (request.PayrollRunId is not null)
            query = query.Where(b => b.PayrollRunId == request.PayrollRunId);

        var batches = await (
            from b in query
            join r in dbContext.PayrollRuns.AsNoTracking() on b.PayrollRunId equals r.Id
            orderby b.GeneratedAt descending
            select new PayrollBankBatchDto(b.Id, b.PayrollRunId, r.PayrollRunNumber, b.BatchNumber, b.FacilityBankAccountId, b.BankName, b.Status.ToString(), b.GeneratedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(batches);
    }
}
