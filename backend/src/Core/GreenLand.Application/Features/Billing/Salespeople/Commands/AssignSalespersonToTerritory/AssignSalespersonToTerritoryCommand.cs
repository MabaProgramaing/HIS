using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToTerritory;

/// <summary>Assigns (or re-assigns, or clears with <c>SalesTerritoryId</c> null) which sales
/// territory a salesperson belongs to -- a separate command from salesperson creation, the same
/// after-the-fact-dimension pattern <c>AssignSalespersonToSalesInvoiceCommand</c> already
/// established.</summary>
public sealed record AssignSalespersonToTerritoryCommand(Guid SalespersonId, Guid? SalesTerritoryId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:write";
}
