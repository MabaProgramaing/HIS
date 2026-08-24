using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Warehouses.Commands.UpdateWarehouse;

public sealed record UpdateWarehouseCommand(Guid Id, string Name) : ICommand<Result>;
