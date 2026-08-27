using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Budgets.DTOs;

namespace GreenLand.Application.Features.Billing.Budgets.Queries.ListBudgetLines;

public sealed record ListBudgetLinesQuery(Guid BudgetId) : IQuery<Result<IReadOnlyList<BudgetLineDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:budgets:read";
}
