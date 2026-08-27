using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Budgets.DTOs;

namespace GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgets;

public sealed record ListBudgetsQuery : IQuery<Result<IReadOnlyList<BudgetDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:budgets:read";
}
