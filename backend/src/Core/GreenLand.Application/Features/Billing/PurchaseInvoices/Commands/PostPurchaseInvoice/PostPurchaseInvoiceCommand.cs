using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.PostPurchaseInvoice;

/// <summary>A distinct permission from <c>billing:purchase-invoices:write</c> -- posting an invoice
/// has a real GL impact, so drafting one and being able to post it are separate grants (maker-checker,
/// spec §58), mirroring <c>billing:sales-invoices:post</c> on the AR side.</summary>
public sealed record PostPurchaseInvoiceCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:post";
}
