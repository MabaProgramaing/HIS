using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Suppliers.Commands.CreateSupplier;

public sealed record CreateSupplierCommand(string Code, string Name, string? Email, int PaymentTermsDays)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:suppliers:write";
}
