using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.UpdateUnitOfMeasure;

public sealed record UpdateUnitOfMeasureCommand(Guid Id, string Name, string? ArabicName) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:units-of-measure:write";

    public string EntityName => "UnitOfMeasure";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Unit of measure {Id} updated";
}
