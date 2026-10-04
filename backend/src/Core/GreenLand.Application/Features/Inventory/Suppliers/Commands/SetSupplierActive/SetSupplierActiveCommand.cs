using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Suppliers.Commands.SetSupplierActive;

public sealed record SetSupplierActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:suppliers:write";

    public string EntityName => "Supplier";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Supplier {Id} {(IsActive ? "activated" : "deactivated")}";
}
