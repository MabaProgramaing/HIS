using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Commands.CreateUnitOfMeasure;

public sealed record CreateUnitOfMeasureCommand(string Code, string Name, string? ArabicName) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:units-of-measure:write";

    public string EntityName => "UnitOfMeasure";

    public string? Summary => $"Unit of measure {Code} created";
}
