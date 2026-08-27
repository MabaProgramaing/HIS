using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.CreateUnitOfMeasure;

public sealed record CreateUnitOfMeasureCommand(string Code, string Name, string? ArabicName) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "inventory:units-of-measure:write";
}
