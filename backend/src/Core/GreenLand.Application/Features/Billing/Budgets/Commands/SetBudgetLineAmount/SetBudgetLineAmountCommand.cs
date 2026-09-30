using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.SetBudgetLineAmount;

/// <summary>Changes one planned amount in a revision or a forecast. An original is fixed: change it by revising it.</summary>
public sealed record SetBudgetLineAmountCommand(Guid BudgetId, Guid LineId, decimal BudgetedAmount) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:budgets:write";
}
