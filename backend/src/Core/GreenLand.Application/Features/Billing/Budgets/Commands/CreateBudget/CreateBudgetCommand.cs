using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.CreateBudget;

/// <summary>Creates an empty budget container for one fiscal year (spec §51), always at
/// <see cref="GreenLand.Domain.Entities.Billing.BudgetVersion.Original"/> -- see that enum's own
/// remarks. Lines are added afterward one at a time via <c>AddBudgetLineCommand</c>.</summary>
public sealed record CreateBudgetCommand(string Code, string Name, Guid FiscalYearId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:budgets:write";
}
