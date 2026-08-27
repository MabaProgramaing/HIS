using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.VoidSalesInvoice;

public sealed record VoidSalesInvoiceCommand(Guid Id, DateOnly VoidDate) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:post";
}
