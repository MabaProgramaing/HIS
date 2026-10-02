using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.Commands.OverridePurchaseInvoiceMatch;

/// <summary>
/// Accepts a three-way-match variance so the invoice may post. Held behind its own permission, apart from
/// the ability to post invoices at all, because it is the one action that lets money go out for a sum that
/// disagrees with what was ordered and received.
/// </summary>
public sealed record OverridePurchaseInvoiceMatchCommand(Guid Id, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:purchase-invoices:override-match";
}
