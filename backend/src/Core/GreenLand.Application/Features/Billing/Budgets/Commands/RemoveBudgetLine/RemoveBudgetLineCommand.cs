using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.RemoveBudgetLine;

/// <summary>Drops one planned amount from a revision or a forecast. An original is fixed: change it by revising it.</summary>
public sealed record RemoveBudgetLineCommand(Guid BudgetId, Guid LineId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:budgets:write";
}
