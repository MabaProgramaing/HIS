using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.SubmitExpenseClaim;

public sealed record SubmitExpenseClaimCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:expense-claims:write";
}
