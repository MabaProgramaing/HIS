using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateCommissionRule;

public sealed record CreateCommissionRuleCommand(Guid SalespersonId, decimal MinimumRevenue, decimal CommissionPercentage)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:write";
}
