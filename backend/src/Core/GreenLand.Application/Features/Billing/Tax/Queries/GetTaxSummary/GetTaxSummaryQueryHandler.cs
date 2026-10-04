using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports;
using GreenLand.Application.Features.Billing.Tax.DTOs;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Tax.Queries.GetTaxSummary;

public sealed class GetTaxSummaryQueryHandler(IApplicationDbContext dbContext) : IRequestHandler<GetTaxSummaryQuery, Result<TaxSummaryDto>>
{
    public async Task<Result<TaxSummaryDto>> Handle(GetTaxSummaryQuery request, CancellationToken cancellationToken)
    {
        var resolution = await PeriodToDateActivity.ResolvePeriodAsync(dbContext, request.FiscalPeriodId, cancellationToken);

        if (resolution is null)
            return Result.Failure<TaxSummaryDto>(Error.Validation("TaxSummary.PeriodNotFound", $"Fiscal period '{request.FiscalPeriodId}' was not found."));

        var periodIdsInYearToDate = await dbContext.FiscalPeriods.AsNoTracking()
            .Where(p => p.FiscalYearId == resolution.FiscalYear.Id && p.EndDate <= resolution.Period.EndDate)
            .Select(p => p.Id)
            .ToListAsync(cancellationToken);

        // A reversed entry (a voided invoice) takes its tax back out, the same way it does in the GL.
        var transactions = await dbContext.TaxTransactions.AsNoTracking()
            .Where(t => periodIdsInYearToDate.Contains(t.FiscalPeriodId) && (request.CompanyId == null || t.CompanyId == request.CompanyId))
            .Join(dbContext.JournalEntries.AsNoTracking(), t => t.JournalEntryId, e => e.Id, (t, e) => new { t.Direction, t.TaxAmount, t.TaxableAmount, t.RateApplied, e.Status })
            .Where(t => t.Status != JournalEntryStatus.Reversed)
            .Select(t => new { t.Direction, t.TaxAmount, t.TaxableAmount, t.RateApplied })
            .ToListAsync(cancellationToken);

        var totalOutputTax = transactions.Where(t => t.Direction == TaxDirection.Output).Sum(t => t.TaxAmount);
        var totalInputTax = transactions.Where(t => t.Direction == TaxDirection.Input).Sum(t => t.TaxAmount);

        decimal Taxable(TaxDirection direction, bool zeroRatedOnly) =>
            transactions.Where(t => t.Direction == direction && (!zeroRatedOnly || t.RateApplied == 0)).Sum(t => t.TaxableAmount);

        return Result.Success(new TaxSummaryDto(
            totalOutputTax, totalInputTax, totalOutputTax - totalInputTax,
            Taxable(TaxDirection.Output, false), Taxable(TaxDirection.Input, false),
            Taxable(TaxDirection.Output, true), Taxable(TaxDirection.Input, true)));
    }
}
