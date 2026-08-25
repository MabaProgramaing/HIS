using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.CancelSalesInvoice;

public sealed record CancelSalesInvoiceCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:write";
}
