using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Queries.ListBankReconciliations;

public sealed class ListBankReconciliationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBankReconciliationsQuery, Result<IReadOnlyList<BankReconciliationSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<BankReconciliationSummaryDto>>> Handle(ListBankReconciliationsQuery request, CancellationToken cancellationToken)
    {
        var reconciliations = await dbContext.BankReconciliations.AsNoTracking()
            .Where(r => r.BankAccountId == request.BankAccountId)
            .OrderByDescending(r => r.StatementDate)
            .Select(r => new BankReconciliationSummaryDto(r.Id, r.BankAccountId, r.StatementDate, r.StatementEndingBalance, r.Status.ToString()))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<BankReconciliationSummaryDto>>(reconciliations);
    }
}
