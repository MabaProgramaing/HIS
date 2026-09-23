using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Facilities;

public sealed record InventoryFacilityDto(Guid Id, string Code, string Name, string? ArabicName);

/// <summary>
/// The facilities a cross-facility user can choose to work in from the inventory shell. Gated on
/// inventory's own cross-facility permission rather than HR's facilities right: being allowed to look
/// across sites is what makes the choice meaningful, and a storekeeper who may see every site's stock
/// need not be allowed to administer the sites themselves. Active facilities only -- a closed site is
/// not somewhere to work.
/// </summary>
public sealed record ListInventoryFacilitiesQuery
    : IQuery<Result<IReadOnlyList<InventoryFacilityDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:reports:cross-facility:read";
}

public sealed class ListInventoryFacilitiesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInventoryFacilitiesQuery, Result<IReadOnlyList<InventoryFacilityDto>>>
{
    public async Task<Result<IReadOnlyList<InventoryFacilityDto>>> Handle(
        ListInventoryFacilitiesQuery request, CancellationToken cancellationToken)
    {
        var facilities = await dbContext.Facilities.AsNoTracking()
            .Where(f => f.IsActive)
            .OrderBy(f => f.Name)
            .Select(f => new InventoryFacilityDto(f.Id, f.Code, f.Name, f.ArabicName))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<InventoryFacilityDto>>(facilities);
    }
}
