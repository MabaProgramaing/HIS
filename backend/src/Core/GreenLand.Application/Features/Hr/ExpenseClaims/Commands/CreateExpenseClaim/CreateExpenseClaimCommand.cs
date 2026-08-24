using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.ExpenseClaims.Commands.CreateExpenseClaim;

public sealed record CreateExpenseClaimCommand(Guid EmployeeId, string ClaimNumber, string Currency, Guid? CostCenterId)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:expense-claims:write";
}
