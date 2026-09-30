using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudgetVersion;

/// <summary>
/// Makes a revision (which replaces the budget it revises) or a forecast (an estimate that never controls) from an existing budget,
/// starting with a copy of all its lines.
/// </summary>
public sealed record CreateBudgetVersionCommand(Guid SourceBudgetId, BudgetVersion Version, string Code, string Name)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:budgets:write";
}
