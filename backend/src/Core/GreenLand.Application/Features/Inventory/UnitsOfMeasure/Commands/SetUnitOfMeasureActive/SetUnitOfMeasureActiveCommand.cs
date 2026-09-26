using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.SetUnitOfMeasureActive;

public sealed record SetUnitOfMeasureActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:units-of-measure:write";

    public string EntityName => "UnitOfMeasure";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Unit of measure {Id} {(IsActive ? "activated" : "deactivated")}";
}
