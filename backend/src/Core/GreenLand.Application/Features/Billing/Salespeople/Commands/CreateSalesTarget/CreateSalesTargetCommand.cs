using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesTarget;

public sealed record CreateSalesTargetCommand(Guid SalespersonId, Guid FiscalPeriodId, decimal TargetAmount)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:write";
}
