using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Discounts;
using GreenLand.Application.Features.Billing.Discounts.DTOs;
using GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

using GreenLand.Application.Features.Billing.Currencies;

namespace GreenLand.Application.Features.Billing.SalesOrders;

/// <summary>A quotation, order or line as the API shows it. The progress quantities are zero on a quotation.</summary>
public sealed record SalesDocumentLineDto(
    Guid Id,
    int LineNumber,
    Guid? ItemId,
    string? ItemCode,
    string? ItemName,
    string? Description,
    decimal Quantity,
    decimal UnitPrice,
    InvoiceDiscountType? DiscountType,
    decimal DiscountValue,
    decimal DiscountAmount,
    decimal NetAmount,
    Guid? RevenueAccountId,
    Guid? TaxCodeId,
    Guid? TaxGroupId,
    decimal TaxAmount,
    decimal LineTotal,
    InvoiceLineDiscountDto Discount,
    decimal ReservedQuantity,
    decimal DeliveredQuantity,
    decimal InvoicedQuantity);

/// <summary>The document-level inputs to pricing a quotation or order.</summary>
internal sealed record SalesDocumentHeader(
    Guid CustomerId,
    DateOnly Date,
    Guid? ContractId,
    Guid? SalespersonId,
    Guid? DiscountRuleSetId,
    InvoiceDiscountType? DiscountType,
    decimal DiscountValue,
    string? CurrencyCode = null,
    decimal ExchangeRate = 1m);

/// <summary>
/// What quotations and orders share with invoices before anything is saved: the same reference-data checks
/// and the same pricing path (<see cref="InvoicePricingResolver"/>), and -- when one document is raised from
/// another -- the rules for carrying lines over and for proving the carried figures still hold.
/// </summary>
internal static class SalesDocuments
{
    /// <param name="documentName">The error-code prefix, e.g. "SalesOrder".</param>
    public static async Task<Result<InvoicePricingInputs>> ValidateAndPriceAsync(
        IApplicationDbContext dbContext, string documentName, SalesDocumentHeader header, IReadOnlyList<InvoiceLineSpec> lines,
        CancellationToken cancellationToken)
    {
        var customer = await dbContext.Customers.AsNoTracking()
            .Where(c => c.Id == header.CustomerId)
            .Select(c => new { c.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        if (customer is null)
            return Fail(documentName, "InvalidCustomer", "The specified customer does not exist.");

        if (!customer.IsActive)
            return Fail(documentName, "InactiveCustomer", "The specified customer is deactivated.");

        if (header.ContractId is { } contractId
            && !await dbContext.Contracts.AsNoTracking().AnyAsync(c => c.Id == contractId && c.IsActive, cancellationToken))
        {
            return Fail(documentName, "InvalidContract", "The specified contract does not exist or is deactivated.");
        }

        if (header.SalespersonId is { } salespersonId
            && !await dbContext.Salespeople.AsNoTracking().AnyAsync(s => s.Id == salespersonId && s.IsActive, cancellationToken))
        {
            return Fail(documentName, "InvalidSalesperson", "The specified salesperson does not exist or is deactivated.");
        }

        var itemIds = lines.Select(l => l.ItemId).OfType<Guid>().Distinct().ToList();
        var activeItems = await dbContext.Items.AsNoTracking().CountAsync(i => itemIds.Contains(i.Id) && i.IsActive, cancellationToken);

        if (activeItems != itemIds.Count)
            return Fail(documentName, "InvalidItem", "Every item must exist and be active.");

        var accountIds = lines.Select(l => l.AccountId).OfType<Guid>().Distinct().ToList();
        var postingAccounts = await dbContext.Accounts.AsNoTracking()
            .CountAsync(a => accountIds.Contains(a.Id) && a.IsActive && a.IsPostingAccount, cancellationToken);

        if (postingAccounts != accountIds.Count)
            return Fail(documentName, "InvalidAccount", "Every line's revenue account must be an active posting account.");

        return await new InvoicePricingResolver(dbContext).ResolveAsync(
            new InvoiceHeaderSpec(
                DiscountDirection.Sales, header.Date, header.CustomerId, null, header.ContractId,
                header.DiscountRuleSetId, header.DiscountType, header.DiscountValue, header.ExchangeRate),
            lines,
            cancellationToken);
    }

    /// <summary>
    /// The currency a new quotation or order is priced in: the one asked for, else the customer's own, else the base
    /// currency -- at the buying rate on the document date, as invoices are (spec §45). The header comes back carrying it.
    /// </summary>
    public static async Task<Result<SalesDocumentHeader>> WithCurrencyAsync(
        IApplicationDbContext dbContext, SalesDocumentHeader header, string? requestedCurrency, bool useCustomerDefault, CancellationToken cancellationToken)
    {
        var customerCurrency = useCustomerDefault
            ? await dbContext.Customers.AsNoTracking().Where(c => c.Id == header.CustomerId).Select(c => c.CurrencyCode).FirstOrDefaultAsync(cancellationToken)
            : null;

        var currency = await DocumentCurrencies.ForDraftAsync(
            dbContext, requestedCurrency ?? customerCurrency, null, header.Date, cancellationToken, ExchangeRateType.Buying);

        if (currency.IsFailure)
            return Result.Failure<SalesDocumentHeader>(currency.FirstError);

        return Result.Success(currency.Value is { IsBaseCurrency: false } c
            ? header with { CurrencyCode = c.Code, ExchangeRate = c.Rate }
            : header with { CurrencyCode = null, ExchangeRate = 1m });
    }

    public static InvoiceLineSpec SpecFrom(SalesInvoiceLineInput line) => new(
        line.ItemId, line.Description, line.Quantity, line.UnitPrice, line.RevenueAccountId, line.TaxCodeId, line.TaxGroupId,
        line.DiscountType, line.DiscountValue, line.DiscountRuleSetId);

    /// <summary><paramref name="quantity"/> of an earlier document's line, keyed again exactly as it was --
    /// same price, discount choice and tax -- with a fixed discount scaled to the part carried.</summary>
    public static SalesInvoiceLineInput CarryOver(PricedSalesLine line, Guid? revenueAccountId, decimal quantity, RoundingRule? lineRounding = null) => new(
        line.ItemId, line.Description, quantity, line.UnitPrice, line.DiscountType, line.DiscountValueFor(quantity, lineRounding),
        revenueAccountId, line.TaxCodeId, line.TaxGroupId, line.DiscountRuleSetId);

    /// <summary>
    /// The document-wide manual discount to key on a document carrying only part of <paramref name="source"/>.
    /// A percentage carries as it is. A fixed amount was agreed for the whole document, so a part carries
    /// the share the source's own lines were given of it -- the sum of those lines' Invoice-stage discounts,
    /// scaled to the quantity carried -- which is exactly what re-pricing then shares back out to them.
    /// </summary>
    public static decimal HeaderDiscountValueFor(
        PricedSalesDocument source, IEnumerable<(PricedSalesLine Line, decimal Quantity)> carried, RoundingRule? invoiceRounding = null)
    {
        if (source.HeaderDiscountType != InvoiceDiscountType.FixedAmount)
            return source.HeaderDiscountValue;

        return carried.Sum(c => c.Quantity == c.Line.Quantity
            ? c.Line.InvoiceDiscountAmount
            : Round(c.Line.InvoiceDiscountAmount * c.Quantity / c.Line.Quantity, invoiceRounding));
    }

    private static decimal Round(decimal value, RoundingRule? rule) => rule is null ? Math.Round(value, 4) : rule.Round(value);

    /// <summary>
    /// The lines whose re-priced figures differ from what the source charged for the same quantity (see
    /// <see cref="PricedSalesLine.CarriesOverTo"/>) -- a price change the customer has not agreed to, which
    /// the conversion refuses unless the user explicitly accepts the new pricing.
    /// </summary>
    public static Error? Divergence(
        string documentName, IReadOnlyList<(PricedSalesLine Source, decimal Quantity)> carried, IReadOnlyList<PricedSalesLine> repriced)
    {
        var changed = Enumerable.Range(0, carried.Count)
            .Where(i => !carried[i].Source.CarriesOverTo(repriced[i], carried[i].Quantity))
            .Select(i => $"line {carried[i].Source.LineNumber} ({carried[i].Source.NetAmount / carried[i].Source.Quantity * carried[i].Quantity:0.####} net before, {repriced[i].NetAmount:0.####} now)")
            .ToList();

        return changed.Count == 0
            ? null
            : Error.Validation(
                $"{documentName}.PricingChanged",
                $"The discounts or tax that apply today price {string.Join(", ", changed)} differently from what was agreed. "
                + "Review the change and convert again accepting the new pricing, or correct the discount and tax setup.");
    }

    public static async Task<IReadOnlyList<SalesDocumentLineDto>> LineDtosAsync(
        IApplicationDbContext dbContext, IEnumerable<PricedSalesLine> lines, CancellationToken cancellationToken)
    {
        var all = lines.OrderBy(l => l.LineNumber).ToList();
        var itemIds = all.Select(l => l.ItemId).OfType<Guid>().Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var codes = await DiscountCodeLookup.LoadAsync(
            dbContext,
            all.Select(l => l.DiscountRuleSetId),
            all.SelectMany(l => new[] { l.LineDiscountRuleId, l.ItemDiscountRuleId, l.InvoiceDiscountRuleId }),
            cancellationToken);

        return all.Select(l =>
        {
            var item = l.ItemId is { } itemId ? items.GetValueOrDefault(itemId) : null;
            var order = l as SalesOrderLine;

            return new SalesDocumentLineDto(
                l.Id, l.LineNumber, l.ItemId, item?.Code, item?.Name, l.Description, l.Quantity, l.UnitPrice,
                l.DiscountType, l.DiscountValue, l.DiscountAmount, l.NetAmount,
                (l as SalesOrderLine)?.RevenueAccountId ?? (l as QuotationLine)?.RevenueAccountId,
                l.TaxCodeId, l.TaxGroupId, l.TaxAmount, l.LineTotal,
                new InvoiceLineDiscountDto(
                    l.DiscountRuleSetId, codes.SetCode(l.DiscountRuleSetId),
                    l.LineDiscountAmount, codes.RuleSetCode(l.LineDiscountRuleId),
                    l.ItemDiscountAmount, codes.RuleSetCode(l.ItemDiscountRuleId),
                    l.InvoiceDiscountAmount, codes.RuleSetCode(l.InvoiceDiscountRuleId),
                    l.TaxableAmount),
                order?.ReservedQuantity ?? 0m, order?.DeliveredQuantity ?? 0m, order?.InvoicedQuantity ?? 0m);
        }).ToList();
    }

    private static Result<InvoicePricingInputs> Fail(string documentName, string code, string message) =>
        Result.Failure<InvoicePricingInputs>(Error.Validation($"{documentName}.{code}", message));
}
