using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Suppliers.Commands.UpdateSupplier;

public sealed record UpdateSupplierCommand(Guid Id, string Name, string? ContactEmail, string? ContactPhone, string? ArabicName = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:suppliers:write";

    public string EntityName => "Supplier";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Supplier {Id} updated";
}
