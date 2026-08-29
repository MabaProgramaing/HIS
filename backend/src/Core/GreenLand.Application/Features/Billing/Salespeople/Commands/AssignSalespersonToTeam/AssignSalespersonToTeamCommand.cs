using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.AssignSalespersonToTeam;

/// <summary>Assigns (or re-assigns, or clears with <c>SalesTeamId</c> null) which sales team a
/// salesperson belongs to -- a separate command from salesperson creation, the same after-the-fact-
/// dimension pattern <c>AssignSalespersonToTerritoryCommand</c> already established.</summary>
public sealed record AssignSalespersonToTeamCommand(Guid SalespersonId, Guid? SalesTeamId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:write";
}
