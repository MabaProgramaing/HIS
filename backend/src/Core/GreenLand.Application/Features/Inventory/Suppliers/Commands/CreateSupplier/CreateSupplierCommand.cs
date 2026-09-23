using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Suppliers.Commands.CreateSupplier;

public sealed record CreateSupplierCommand(string Code, string Name, string? ContactEmail, string? ContactPhone, string? ArabicName = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:suppliers:write";

    public string EntityName => "Supplier";

    public string? Summary => $"Supplier {Code} created";
}
