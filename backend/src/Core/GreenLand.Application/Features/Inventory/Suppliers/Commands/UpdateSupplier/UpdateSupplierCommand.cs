using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Suppliers.Commands.UpdateSupplier;

public sealed record UpdateSupplierCommand(Guid Id, string Name, string? ContactEmail, string? ContactPhone, string? ArabicName = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:suppliers:write";
}
