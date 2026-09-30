using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Behaviors;

/// <summary>
/// Facility scope for inventory writes. The read side (HIS-022/025/026/040) filters what a
/// facility-bound caller sees; this is what stops them acting on it anyway -- posting to, ordering
/// for, counting or transferring against a warehouse of another facility, or driving a document
/// that belongs to one, by naming an id the nav never showed them.
///
/// Runs after authorization, for two markers. <see cref="IWarehouseScopedCommand"/> names its
/// warehouses outright; every one must lie in the caller's facility, or the write is refused with
/// the same <c>Warehouse.NotFound</c> the HIS-040 reads give (a scoped caller cannot learn a
/// warehouse exists). <see cref="IDocumentScopedCommand"/> names a document; its placement is looked
/// up through <see cref="DocumentPlacementResolver"/>, and a document outside the facility gets the
/// same <c>NotFound</c> an unknown id gets, worded for its kind -- indistinguishable, which is the
/// point. A document that does not exist at all is left to the handler, which already says so.
///
/// An unrestricted caller (the cross-facility permission, or no linked facility) is not checked;
/// nothing here costs them a query.
/// </summary>
public sealed class WarehouseScopeBehavior<TRequest, TResponse>(
    ICurrentUserFacilityScopeResolver facilityScopeResolver,
    IApplicationDbContext dbContext)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
    where TResponse : Result
{
    /// <summary>Inventory's own permission, the same one that lifts the read-side scope.</summary>
    public const string CrossFacilityPermissionCode = "inventory:reports:cross-facility:read";

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is not IWarehouseScopedCommand and not IDocumentScopedCommand)
            return await next(cancellationToken);

        var facilityId = await facilityScopeResolver.ResolveRestrictedFacilityIdAsync(CrossFacilityPermissionCode, cancellationToken);

        if (facilityId is not { } restrictedTo)
            return await next(cancellationToken);

        if (request is IWarehouseScopedCommand byWarehouse)
        {
            var named = byWarehouse.WarehouseIds.Where(id => id is not null).Select(id => id!.Value).Distinct().ToList();

            if (!await AllInFacilityAsync(named, restrictedTo, cancellationToken))
            {
                return ResultFactory.CreateFailure<TResponse>(
                    Error.NotFound("Warehouse.NotFound", "The warehouse was not found."));
            }
        }

        if (request is IDocumentScopedCommand byDocument)
        {
            var placement = await DocumentPlacementResolver.ResolveAsync(dbContext, byDocument.DocumentKind, byDocument.DocumentId, cancellationToken);

            if (placement is not null)
            {
                var inFacility = placement.FacilityId is { } own
                    ? own == restrictedTo
                    : await AllInFacilityAsync(placement.WarehouseIds.Where(id => id is not null).Select(id => id!.Value).Distinct().ToList(), restrictedTo, cancellationToken);

                if (!inFacility)
                {
                    return ResultFactory.CreateFailure<TResponse>(Error.NotFound(
                        $"{byDocument.DocumentKind}.NotFound", $"{byDocument.DocumentKind} '{byDocument.DocumentId}' was not found."));
                }
            }
        }

        return await next(cancellationToken);
    }

    private async Task<bool> AllInFacilityAsync(IReadOnlyCollection<Guid> warehouseIds, Guid facilityId, CancellationToken cancellationToken)
    {
        if (warehouseIds.Count == 0)
            return true;

        // One query for every id the request names; an id that is unknown counts as outside.
        var inside = await dbContext.Warehouses.AsNoTracking()
            .CountAsync(w => warehouseIds.Contains(w.Id) && w.FacilityId == facilityId, cancellationToken);

        return inside == warehouseIds.Count;
    }
}
