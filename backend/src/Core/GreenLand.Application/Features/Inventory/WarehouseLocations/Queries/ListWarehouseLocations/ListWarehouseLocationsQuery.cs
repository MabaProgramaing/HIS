using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.WarehouseLocations.DTOs;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.ListWarehouseLocations;

public sealed record ListWarehouseLocationsQuery(Guid WarehouseId) : IQuery<Result<IReadOnlyList<WarehouseLocationDto>>>;
