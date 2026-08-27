using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToSalesInvoice;

/// <summary>Tags (or re-tags, or clears with <c>SalespersonId</c> null) which salesperson a sales
/// invoice's revenue is attributed to -- a separate command from invoice creation, the same
/// after-the-fact-dimension pattern <c>ReclassifyAccountCashFlowCommand</c> already established.</summary>
public sealed record AssignSalespersonToSalesInvoiceCommand(Guid SalesInvoiceId, Guid? SalespersonId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:sales-invoices:write";
}
