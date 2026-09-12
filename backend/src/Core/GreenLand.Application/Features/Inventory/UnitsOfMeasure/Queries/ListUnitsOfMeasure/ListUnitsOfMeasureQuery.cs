using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.UnitsOfMeasure.DTOs;

namespace GreenLand.Application.Features.Inventory.UnitsOfMeasure.Queries.ListUnitsOfMeasure;

public sealed record ListUnitsOfMeasureQuery(bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<UnitOfMeasureDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:units-of-measure:read";
}
