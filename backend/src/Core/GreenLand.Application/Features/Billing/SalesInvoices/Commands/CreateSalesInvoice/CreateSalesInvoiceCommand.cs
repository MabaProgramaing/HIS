using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;

/// <param name="ReceivableAccountId">Left null, resolved from the "SalesInvoicePosted" posting rule
/// (spec §83) -- see <c>PostingRuleResolver</c>. An explicit value here always wins.</param>
/// <param name="RevenueAccountId">Same fallback as <paramref name="ReceivableAccountId"/>.</param>
public sealed record CreateSalesInvoiceCommand(
    Guid CustomerId,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    Guid? ReceivableAccountId,
    Guid? RevenueAccountId,
    decimal Amount,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:write";
}
