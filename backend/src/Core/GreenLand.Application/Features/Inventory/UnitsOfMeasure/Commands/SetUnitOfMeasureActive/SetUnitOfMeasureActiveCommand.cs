using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.SetUnitOfMeasureActive;

public sealed record SetUnitOfMeasureActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:units-of-measure:write";
}
