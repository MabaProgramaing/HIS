using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Quarantine;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>One quantity of stock currently held out of circulation (spec §21).</summary>
public sealed record QuarantinedStockDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    Guid? LocationId,
    string? LocationName,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    StockStatus StockStatus,
    decimal Quantity);

// ---- Query -------------------------------------------------------------------------------------

/// <summary>
/// Everything currently held in quarantine or rejected (spec §21). Reads the balance projection
/// rather than the ledger: the question is "what is being held right now", which is exactly what the
/// projection answers.
/// </summary>
public sealed record ListQuarantinedStockQuery(Guid? WarehouseId = null, bool IncludeRejected = true)
    : IQuery<Result<IReadOnlyList<QuarantinedStockDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:ledger:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListQuarantinedStockQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListQuarantinedStockQuery, Result<IReadOnlyList<QuarantinedStockDto>>>
{
    public async Task<Result<IReadOnlyList<QuarantinedStockDto>>> Handle(
        ListQuarantinedStockQuery request, CancellationToken cancellationToken)
    {
        var statuses = request.IncludeRejected
            ? new[] { StockStatus.Quarantine, StockStatus.Rejected }
            : [StockStatus.Quarantine];

        var query = dbContext.StockBalances.AsNoTracking()
            .Where(b => statuses.Contains(b.StockStatus) && b.QuantityOnHand > 0);
        query = query.InFacility(dbContext, request.FacilityId, b => b.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(b => b.WarehouseId == warehouseId);

        var balances = await query
            .Select(b => new { b.ItemId, b.WarehouseId, b.LocationId, b.StockLotId, b.StockStatus, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        if (balances.Count == 0)
            return Result.Success<IReadOnlyList<QuarantinedStockDto>>([]);

        var itemIds = balances.Select(b => b.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouseIds = balances.Select(b => b.WarehouseId).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Code, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var locationIds = balances.Where(b => b.LocationId.HasValue).Select(b => b.LocationId!.Value).Distinct().ToList();

        var locationNames = await dbContext.WarehouseLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .Select(l => new { l.Id, l.Name })
            .ToDictionaryAsync(l => l.Id, l => l.Name, cancellationToken);

        var lotIds = balances.Where(b => b.StockLotId.HasValue).Select(b => b.StockLotId!.Value).Distinct().ToList();

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber, l.ExpiryDate })
            .ToDictionaryAsync(l => l.Id, cancellationToken);

        var results = balances
            .Select(b => new QuarantinedStockDto(
                b.ItemId, items[b.ItemId].Code, items[b.ItemId].Name, items[b.ItemId].ArabicName,
                b.WarehouseId, warehouses[b.WarehouseId].Code, warehouses[b.WarehouseId].Name,
                warehouses[b.WarehouseId].ArabicName,
                b.LocationId, b.LocationId is { } loc ? locationNames.GetValueOrDefault(loc) : null,
                b.StockLotId,
                b.StockLotId is { } lot ? lots.GetValueOrDefault(lot)?.LotNumber : null,
                b.StockLotId is { } lot2 ? lots.GetValueOrDefault(lot2)?.ExpiryDate : null,
                b.StockStatus, b.QuantityOnHand))
            .OrderBy(d => d.ItemCode)
            .ToList();

        return Result.Success<IReadOnlyList<QuarantinedStockDto>>(results);
    }
}

// ---- Release -------------------------------------------------------------------------------------

public sealed record ReleaseQuarantinedStockCommand(
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    Guid? StockLotId = null,
    Guid? LocationId = null,
    StockStatus FromStatus = StockStatus.Quarantine,
    string? Reason = null) : ICommand<Result>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:quarantine:release";

    public string EntityName => "QuarantineRelease";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Puts held stock back into circulation (spec §21). Deliberately a separate, separately-permissioned
/// command rather than a flag on inspection: releasing quarantined material is the decision that
/// undoes a quality hold, and it is approval-enabled through the
/// <c>Integration/QuarantineRelease/</c> workflow seam.
/// </summary>
public sealed class ReleaseQuarantinedStockCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    ICurrentUserService currentUserService)
    : IRequestHandler<ReleaseQuarantinedStockCommand, Result>
{
    public async Task<Result> Handle(ReleaseQuarantinedStockCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } releasedByUserId)
            return Result.Failure(Error.Validation("QuarantineRelease.NoUser", "A release must be recorded by a signed-in user."));

        if (request.Quantity <= 0)
            return Result.Failure(Error.Validation("QuarantineRelease.InvalidQuantity", "Released quantity must be positive."));

        if (request.FromStatus is not (StockStatus.Quarantine or StockStatus.Rejected))
        {
            return Result.Failure(Error.Validation(
                "QuarantineRelease.InvalidStatus", "Only quarantined or rejected stock can be released."));
        }

        await concurrencyLock.AcquireAsync(request.ItemId, request.WarehouseId, cancellationToken);

        var held = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == request.ItemId
                        && b.WarehouseId == request.WarehouseId
                        && b.LocationId == request.LocationId
                        && b.StockLotId == request.StockLotId
                        && b.StockStatus == request.FromStatus)
            .SumAsync(b => b.QuantityOnHand, cancellationToken);

        if (held < request.Quantity)
        {
            return Result.Failure(Error.Conflict(
                "QuarantineRelease.InsufficientHeldStock",
                $"Cannot release {request.Quantity}; only {held} is held in {request.FromStatus} for this item."));
        }

        var lotNumber = request.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        var reasonCode = string.IsNullOrWhiteSpace(request.Reason) ? "QUARANTINE_RELEASE" : request.Reason.Trim();

        var releaseOut = InventoryTransaction.Create(
            InventoryTransactionType.QuarantineIn,
            request.ItemId,
            request.WarehouseId,
            request.Quantity,
            locationId: request.LocationId,
            reasonCode: reasonCode,
            lotNumber: lotNumber,
            stockLotId: request.StockLotId,
            stockStatus: request.FromStatus);

        var releaseIn = InventoryTransaction.Create(
            InventoryTransactionType.QuarantineRelease,
            request.ItemId,
            request.WarehouseId,
            request.Quantity,
            locationId: request.LocationId,
            reasonCode: reasonCode,
            lotNumber: lotNumber,
            stockLotId: request.StockLotId,
            stockStatus: StockStatus.Available);

        releaseIn.RaiseQuarantineReleased(releasedByUserId);

        foreach (var transaction in new[] { releaseOut, releaseIn })
        {
            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
