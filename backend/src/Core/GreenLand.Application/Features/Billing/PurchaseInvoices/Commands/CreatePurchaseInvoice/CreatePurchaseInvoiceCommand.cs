using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.CreatePurchaseInvoice;

/// <param name="ItemId">The Inventory item bought; null for a service or expense, which then needs a <paramref name="Description"/>.</param>
/// <param name="ExpenseAccountId">Null uses the invoice's own expense account.</param>
/// <param name="TaxCodeId">A single tax code, or <paramref name="TaxGroupId"/> for several -- never both. Neither means untaxed.</param>
/// <param name="DiscountType">A manual line discount -- or <paramref name="DiscountRuleSetId"/> to apply a
/// configured discount to the line instead. Automatic discounts apply either way.</param>
public sealed record PurchaseInvoiceLineInput(
    Guid? ItemId,
    string? Description,
    decimal Quantity,
    decimal UnitPrice,
    InvoiceDiscountType? DiscountType,
    decimal DiscountValue,
    Guid? ExpenseAccountId,
    Guid? TaxCodeId,
    Guid? TaxGroupId,
    Guid? DiscountRuleSetId = null);

/// <param name="ExpenseAccountId">Left null, resolved from the "PurchaseInvoicePosted" posting rule's
/// debit side (spec §83) -- see <c>PostingRuleResolver</c>. An explicit value here always wins.</param>
/// <param name="PayableAccountId">Same fallback as <paramref name="ExpenseAccountId"/>, the rule's credit side.</param>
/// <param name="TaxAccountId">The input tax account; same fallback, from the rule's tax account. Only
/// required when a line is taxed.</param>
/// <param name="ContractId">The contract the purchase is made under; makes its contract discounts apply.</param>
/// <param name="DiscountType">A manual invoice-wide discount -- or <paramref name="DiscountRuleSetId"/> to
/// apply a configured one instead.</param>
/// <param name="CurrencyCode">The transaction currency (spec §44); null uses the supplier's currency, else the base
/// currency. Every amount on the lines is in this currency.</param>
/// <param name="ExchangeRate">A rate entered by hand; null takes the recorded rate effective on the invoice date.</param>
/// <param name="CompanyId">The group company whose books the invoice belongs to; null in a single-company setup.</param>
public sealed record CreatePurchaseInvoiceCommand(
    Guid SupplierId,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    Guid? PayableAccountId,
    Guid? ExpenseAccountId,
    Guid? TaxAccountId,
    string? Description,
    IReadOnlyList<PurchaseInvoiceLineInput> Lines,
    string? SupplierInvoiceNumber = null,
    Guid? ContractId = null,
    Guid? DiscountRuleSetId = null,
    InvoiceDiscountType? DiscountType = null,
    decimal DiscountValue = 0m,
    string? CurrencyCode = null,
    decimal? ExchangeRate = null,
    Guid? CompanyId = null,
    Guid? BranchId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:write";
}
