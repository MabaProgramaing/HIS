using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts;
using GreenLand.Application.Features.Billing.Discounts.DTOs;
using GreenLand.Application.Features.Billing.SalesInvoices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Queries.ListSalesInvoices;

public sealed class ListSalesInvoicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesInvoicesQuery, Result<IReadOnlyList<SalesInvoiceDto>>>
{
    public async Task<Result<IReadOnlyList<SalesInvoiceDto>>> Handle(ListSalesInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesInvoices.AsNoTracking();

        if (request.CustomerId is { } customerId)
            query = query.Where(i => i.CustomerId == customerId);

        if (request.BranchId is { } branchId)
            query = query.Where(i => i.BranchId == branchId);

        if (request.CompanyId is { } companyId)
            query = query.Where(i => i.CompanyId == companyId);

        // Order before projecting to the DTO -- EF can't translate an OrderBy over a member of a
        // record just constructed in the same query (it did here originally: an OrderByDescending
        // after .Join(...resultSelector: new SalesInvoiceDto(...)) threw at runtime, not build time,
        // since it's only caught when the query actually compiles).
        var rows = await query
            .OrderByDescending(i => i.InvoiceDate)
            .ThenByDescending(i => i.Number)
            .Join(dbContext.Customers.AsNoTracking(), i => i.CustomerId, c => c.Id, (i, c) => new { Invoice = i, c.Code, c.Name })
            .ToListAsync(cancellationToken);

        var invoiceIds = rows.Select(r => r.Invoice.Id).ToList();

        var lines = await dbContext.SalesInvoices.AsNoTracking()
            .Where(i => invoiceIds.Contains(i.Id))
            .SelectMany(i => i.Lines)
            .GroupJoin(dbContext.Items.AsNoTracking(), l => l.ItemId, item => item.Id, (l, items) => new { Line = l, Items = items })
            .SelectMany(x => x.Items.DefaultIfEmpty(), (x, item) => new { x.Line, ItemCode = item == null ? null : item.Code, ItemName = item == null ? null : item.Name })
            .ToListAsync(cancellationToken);

        var codes = await DiscountCodeLookup.LoadAsync(
            dbContext,
            rows.Select(r => r.Invoice.DiscountRuleSetId).Concat(lines.Select(x => x.Line.DiscountRuleSetId)),
            lines.SelectMany(x => new[] { x.Line.LineDiscountRuleId, x.Line.ItemDiscountRuleId, x.Line.InvoiceDiscountRuleId }),
            cancellationToken);

        var linesByInvoice = lines
            .GroupBy(x => x.Line.SalesInvoiceId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<SalesInvoiceLineDto>)g.OrderBy(x => x.Line.LineNumber).Select(x => new SalesInvoiceLineDto(
                    x.Line.Id, x.Line.LineNumber, x.Line.ItemId, x.ItemCode, x.ItemName, x.Line.Description, x.Line.Quantity,
                    x.Line.UnitPrice, x.Line.DiscountType, x.Line.DiscountValue, x.Line.DiscountAmount, x.Line.NetAmount,
                    x.Line.RevenueAccountId, x.Line.TaxCodeId, x.Line.TaxGroupId, x.Line.TaxAmount, x.Line.LineTotal,
                    new InvoiceLineDiscountDto(
                        x.Line.DiscountRuleSetId, codes.SetCode(x.Line.DiscountRuleSetId),
                        x.Line.LineDiscountAmount, codes.RuleSetCode(x.Line.LineDiscountRuleId),
                        x.Line.ItemDiscountAmount, codes.RuleSetCode(x.Line.ItemDiscountRuleId),
                        x.Line.InvoiceDiscountAmount, codes.RuleSetCode(x.Line.InvoiceDiscountRuleId),
                        x.Line.TaxableAmount))).ToList());

        var invoices = rows.Select(r =>
        {
            var i = r.Invoice;
            return new SalesInvoiceDto(
                i.Id, i.Number, i.CustomerId, r.Code, r.Name, i.FiscalPeriodId, i.InvoiceDate, i.Description,
                i.ReceivableAccountId, i.RevenueAccountId, i.TaxAccountId, i.Subtotal, i.DiscountTotal, i.TaxTotal,
                i.Amount, i.AmountPaid, i.AmountCredited, i.Balance,
                i.Status, i.JournalEntryId, i.VoidJournalEntryId, i.SalespersonId,
                linesByInvoice.GetValueOrDefault(i.Id) ?? [],
                i.ContractId, i.DiscountRuleSetId, codes.SetCode(i.DiscountRuleSetId), i.HeaderDiscountType, i.HeaderDiscountValue,
                i.CurrencyCode, i.ExchangeRate, i.ExchangeRateDate, i.ExchangeRateSource,
                i.JournalEntryId is null ? null : i.BaseAmount, i.JournalEntryId is null ? null : i.BaseBalance, i.CompanyId, i.BranchId);
        }).ToList();

        return Result.Success<IReadOnlyList<SalesInvoiceDto>>(invoices);
    }
}
