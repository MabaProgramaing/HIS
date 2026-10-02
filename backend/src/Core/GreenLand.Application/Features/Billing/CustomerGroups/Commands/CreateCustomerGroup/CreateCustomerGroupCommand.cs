using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CustomerGroups.Commands.CreateCustomerGroup;

public sealed record CreateCustomerGroupCommand(string Code, string NameEn, string? NameAr) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:customers:write";
}
