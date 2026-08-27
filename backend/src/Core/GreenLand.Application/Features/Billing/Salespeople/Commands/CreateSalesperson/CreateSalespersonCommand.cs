using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Salespeople.Commands.CreateSalesperson;

public sealed record CreateSalespersonCommand(string Code, string Name, string? Email, decimal CommissionPercentage)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:salespeople:write";
}
