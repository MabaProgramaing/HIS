using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Customers.Commands.CreateCustomer;

public sealed record CreateCustomerCommand(string Code, string Name, string? Email, decimal CreditLimit, int PaymentTermsDays)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:customers:write";
}
