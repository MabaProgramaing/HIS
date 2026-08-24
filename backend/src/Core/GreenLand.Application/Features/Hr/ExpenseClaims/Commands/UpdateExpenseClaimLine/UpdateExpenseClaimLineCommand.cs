using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.UpdateExpenseClaimLine;

public sealed record UpdateExpenseClaimLineCommand(Guid Id, ExpenseCategory Category, decimal Amount, string Currency, string? Description)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:expense-claims:write";
}
