using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Budgets.Commands.AddBudgetLine;

public sealed record AddBudgetLineCommand(Guid BudgetId, Guid AccountId, Guid? CostCenterId, Guid FiscalPeriodId, decimal BudgetedAmount)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:budgets:write";
}
