using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Customers.Commands.AssignCustomerGroup;

/// <summary>Puts a customer in a customer group, or takes them out of any with a null group.</summary>
public sealed record AssignCustomerGroupCommand(Guid CustomerId, Guid? CustomerGroupId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:customers:write";
}
