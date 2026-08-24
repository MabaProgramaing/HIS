using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.AddExpenseClaimLine;

public sealed record AddExpenseClaimLineCommand(Guid ExpenseClaimId, ExpenseCategory Category, decimal Amount, string Currency, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:expense-claims:write";
}
