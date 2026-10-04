using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.SalesInvoices.Commands.PostSalesInvoice;

/// <summary>A distinct permission from <c>billing:sales-invoices:write</c> -- posting an invoice
/// has a real GL impact, so drafting one and being able to post it are separate grants (maker-checker,
/// spec §58), matching how Journal Entry approve/post is already separated from drafting.
/// <paramref name="OverrideCreditLimit"/> lets a holder of <c>billing:credit:override</c> post past the
/// customer's credit limit (spec §13); the override is recorded.</summary>
public sealed record PostSalesInvoiceCommand(Guid Id, bool OverrideCreditLimit = false, bool OverrideSalesControls = false) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:post";
}
