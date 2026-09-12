using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Commands.SetWarehouseLocationActive;

public sealed record SetWarehouseLocationActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:warehouse-locations:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.WarehouseLocation;
}
