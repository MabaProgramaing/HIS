using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts;
using GreenLand.Application.Features.Billing.Discounts.DTOs;
using GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Queries.ListPurchaseInvoices;

public sealed class ListPurchaseInvoicesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPurchaseInvoicesQuery, Result<IReadOnlyList<PurchaseInvoiceDto>>>
{
    public async Task<Result<IReadOnlyList<PurchaseInvoiceDto>>> Handle(ListPurchaseInvoicesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PurchaseInvoices.AsNoTracking();

        if (request.SupplierId is { } supplierId)
            query = query.Where(i => i.SupplierId == supplierId);

        if (request.BranchId is { } branchId)
            query = query.Where(i => i.BranchId == branchId);

        if (request.CompanyId is { } companyId)
            query = query.Where(i => i.CompanyId == companyId);

        // Order before projecting to the DTO -- EF can't translate an OrderBy over a member of a
        // record just constructed in the same query (the AR equivalent of this handler shipped with
        // that bug; ordering the raw entity here avoids repeating it).
        var rows = await query
            .OrderByDescending(i => i.InvoiceDate)
            .ThenByDescending(i => i.Number)
            .Join(dbContext.BillingSuppliers.AsNoTracking(), i => i.SupplierId, s => s.Id, (i, s) => new { Invoice = i, Supplier = s })
            .ToListAsync(cancellationToken);

        var referenceIds = rows
            .Where(r => r.Invoice.PurchaseInvoiceReferenceId is not null)
            .Select(r => r.Invoice.PurchaseInvoiceReferenceId!.Value)
            .Distinct()
            .ToList();

        var references = referenceIds.Count == 0
            ? []
            : await dbContext.PurchaseInvoiceReferences.AsNoTracking()
                .Where(r => referenceIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, cancellationToken);

        var invoiceIds = rows.Select(r => r.Invoice.Id).ToList();

        var lines = await dbContext.PurchaseInvoices.AsNoTracking()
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
            .GroupBy(x => x.Line.PurchaseInvoiceId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<PurchaseInvoiceLineDto>)g.OrderBy(x => x.Line.LineNumber).Select(x => new PurchaseInvoiceLineDto(
                    x.Line.Id, x.Line.LineNumber, x.Line.ItemId, x.ItemCode, x.ItemName, x.Line.Description, x.Line.Quantity,
                    x.Line.UnitPrice, x.Line.DiscountType, x.Line.DiscountValue, x.Line.DiscountAmount, x.Line.NetAmount,
                    x.Line.ExpenseAccountId, x.Line.TaxCodeId, x.Line.TaxGroupId, x.Line.TaxAmount, x.Line.LineTotal,
                    new InvoiceLineDiscountDto(
                        x.Line.DiscountRuleSetId, codes.SetCode(x.Line.DiscountRuleSetId),
                        x.Line.LineDiscountAmount, codes.RuleSetCode(x.Line.LineDiscountRuleId),
                        x.Line.ItemDiscountAmount, codes.RuleSetCode(x.Line.ItemDiscountRuleId),
                        x.Line.InvoiceDiscountAmount, codes.RuleSetCode(x.Line.InvoiceDiscountRuleId),
                        x.Line.TaxableAmount))).ToList());

        var invoices = rows.Select(r =>
        {
            var i = r.Invoice;
            var reference = i.PurchaseInvoiceReferenceId is { } id && references.TryGetValue(id, out var found) ? found : null;
            var match = PurchaseMatchPolicy.Evaluate(i, reference);

            return new PurchaseInvoiceDto(
                i.Id, i.Number, i.SupplierId, r.Supplier.Code, r.Supplier.Name, i.FiscalPeriodId, i.InvoiceDate, i.Description,
                i.PayableAccountId, i.ExpenseAccountId, i.TaxAccountId, i.Subtotal, i.DiscountTotal, i.TaxTotal,
                i.Amount, i.AmountPaid, i.AmountCredited, i.Balance,
                i.Status, i.JournalEntryId, i.VoidJournalEntryId, i.PurchaseInvoiceReferenceId,
                match.Outcome.ToString(), match.Detail, i.MatchOverrideReason, i.MatchOverriddenBy, i.SupplierInvoiceNumber,
                linesByInvoice.GetValueOrDefault(i.Id) ?? [],
                i.ContractId, i.DiscountRuleSetId, codes.SetCode(i.DiscountRuleSetId), i.HeaderDiscountType, i.HeaderDiscountValue,
                i.CurrencyCode, i.ExchangeRate, i.ExchangeRateDate, i.ExchangeRateSource,
                i.JournalEntryId is null ? null : i.BaseAmount, i.JournalEntryId is null ? null : i.BaseBalance, i.CompanyId,
                i.LandedCostAllocationId, i.BranchId);
        }).ToList();

        return Result.Success<IReadOnlyList<PurchaseInvoiceDto>>(invoices);
    }
}
