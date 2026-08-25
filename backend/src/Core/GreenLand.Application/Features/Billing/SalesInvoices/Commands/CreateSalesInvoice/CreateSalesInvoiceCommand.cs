using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CreateSalesInvoice;

public sealed record CreateSalesInvoiceCommand(
    Guid CustomerId,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    Guid ReceivableAccountId,
    Guid RevenueAccountId,
    decimal Amount,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:write";
}
