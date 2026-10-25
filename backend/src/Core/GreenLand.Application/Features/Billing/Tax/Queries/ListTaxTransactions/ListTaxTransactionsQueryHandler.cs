using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Queries.ListTaxTransactions;

public sealed class ListTaxTransactionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListTaxTransactionsQuery, Result<IReadOnlyList<TaxTransactionDto>>>
{
    public async Task<Result<IReadOnlyList<TaxTransactionDto>>> Handle(ListTaxTransactionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.TaxTransactions.AsNoTracking().AsQueryable();

        if (request.FiscalPeriodId is { } fiscalPeriodId)
            query = query.Where(t => t.FiscalPeriodId == fiscalPeriodId);

        if (request.CompanyId is { } companyId)
            query = query.Where(t => t.CompanyId == companyId);

        var transactions = await query.OrderByDescending(t => t.TransactionDate).ToListAsync(cancellationToken);

        var taxCodeIds = transactions.Select(t => t.TaxCodeId).Distinct().ToList();
        var taxCodesById = await dbContext.TaxCodes.AsNoTracking()
            .Where(t => taxCodeIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.Code, cancellationToken);

        var dtos = transactions
            .Select(t => new TaxTransactionDto(
                t.Id, t.TaxCodeId, taxCodesById[t.TaxCodeId], t.Direction.ToString(), t.TransactionDate,
                t.TaxableAmount, t.RateApplied, t.TaxAmount, t.FiscalPeriodId, t.JournalEntryId, t.Description,
                t.IsReversal, t.SourceLineNumber))
            .ToList();

        return Result.Success<IReadOnlyList<TaxTransactionDto>>(dtos);
    }
}
