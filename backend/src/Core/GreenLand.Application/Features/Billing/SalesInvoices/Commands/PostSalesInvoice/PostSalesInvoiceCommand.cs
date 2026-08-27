using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;

/// <summary>A distinct permission from <c>billing:sales-invoices:write</c> -- posting an invoice
/// has a real GL impact, so drafting one and being able to post it are separate grants (maker-checker,
/// spec §58), matching how Journal Entry approve/post is already separated from drafting.</summary>
public sealed record PostSalesInvoiceCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:post";
}
