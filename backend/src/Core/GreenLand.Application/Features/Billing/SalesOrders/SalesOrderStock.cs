using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reservations;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesOrders;

/// <summary>
/// Where a sales order touches real stock (spec §126). Reservation reuses Inventory's own
/// <see cref="StockReservation"/> -- a hard hold that moves quantity from Available to Reserved, so it stays
/// On Hand but can no longer be promised to anyone else -- rather than a parallel sales-side concept, and
/// delivery issues it out of that bucket the way <c>ConvertReservationToIssueCommandHandler</c> does.
///
/// Every movement is made against one concrete balance bucket (lot and location), earliest expiry first:
/// the projection is kept per bucket, so a hold or issue that named no lot would take stock out of a
/// bucket that holds none. Each movement is saved before the next, because the projector finds a bucket
/// by querying the database and would not see one created earlier in the same unsaved batch. All of it
/// runs inside the command's transaction, so a failure part-way leaves nothing behind.
/// </summary>
internal sealed class SalesOrderStock(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider clock)
{
    /// <summary>What a sales-order reservation's <see cref="StockReservation.SourceReferenceId"/> points at.</summary>
    public const string ReservationSource = "SalesOrderLine";

    private sealed record Bucket(Guid? LocationId, Guid? StockLotId, string? LotNumber, decimal Quantity);

    /// <summary>
    /// Holds as much of every goods line's open quantity as is available now. A shortfall is not an error --
    /// an order may be confirmed for goods not yet in stock, and <see cref="SalesOrder.Status"/> only reaches
    /// Reserved once every line is fully held; reserving again later picks up what has arrived since.
    /// </summary>
    public async Task ReserveOpenQuantitiesAsync(SalesOrder order, CancellationToken cancellationToken)
    {
        if (order.WarehouseId is not { } warehouseId)
            return;

        // One global lock order (by item) so two orders reserving the same items cannot deadlock.
        var lines = order.Lines.Where(l => l.OpenToReserve > 0).OrderBy(l => l.ItemId).ThenBy(l => l.LineNumber).ToList();

        foreach (var line in lines)
        {
            var itemId = line.ItemId!.Value;
            await concurrencyLock.AcquireAsync(itemId, warehouseId, cancellationToken);

            var remaining = line.OpenToReserve;

            foreach (var bucket in await AvailableBucketsAsync(itemId, warehouseId, cancellationToken))
            {
                var take = Math.Min(remaining, bucket.Quantity);

                if (take <= 0)
                    break;

                var number = await documentNumberGenerator.GenerateAsync("RSV", cancellationToken);

                var reservation = StockReservation.Create(
                    _ => number, itemId, warehouseId, take, ReservationType.SalesOrder, ReservationStrength.Hard,
                    line.Id, ReservationSource, currentUser.UserId, bucket.StockLotId, bucket.LocationId,
                    notes: $"Sales order {order.Number} line {line.LineNumber}");

                await unitOfWork.Repository<StockReservation>().AddAsync(reservation, cancellationToken);
                await ReservationLedger.PostHoldAsync(unitOfWork, dbContext, reservation, take, hold: true, cancellationToken);
                order.RecordReservation(line.Id, take);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                remaining -= take;
            }
        }
    }

    /// <summary>Gives back everything still held for the order -- on cancellation.</summary>
    public async Task ReleaseAllAsync(SalesOrder order, CancellationToken cancellationToken)
    {
        var lineIds = order.Lines.Select(l => l.Id).ToList();

        var reservations = await dbContext.StockReservations
            .Where(r => r.SourceReferenceType == ReservationSource && r.SourceReferenceId != null
                && lineIds.Contains(r.SourceReferenceId.Value) && r.Status == ReservationStatus.Active)
            .ToListAsync(cancellationToken);

        foreach (var reservation in reservations.OrderBy(r => r.ItemId).ThenBy(r => r.WarehouseId))
        {
            await concurrencyLock.AcquireAsync(reservation.ItemId, reservation.WarehouseId, cancellationToken);

            var released = reservation.Release(clock.UtcNow);
            unitOfWork.Repository<StockReservation>().Update(reservation);
            await ReservationLedger.PostHoldAsync(unitOfWork, dbContext, reservation, released, hold: false, cancellationToken);

            if (released > 0)
                order.ReleaseReservation(reservation.SourceReferenceId!.Value, released);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        // Anything the order still counts as held was released from the Inventory side already -- the stock
        // is back in Available, so only the order's own figure needs to catch up.
        foreach (var line in order.Lines.Where(l => l.ReservedQuantity > 0))
            order.ReleaseReservation(line.Id, line.ReservedQuantity);
    }

    /// <summary>
    /// Takes <paramref name="quantity"/> of a line off the shelf for a delivery: the first
    /// <paramref name="fromReserved"/> out of the line's own reservations (oldest first, each from the bucket
    /// it holds), the rest from Available stock. Fails -- and the command rolls back -- rather than ship
    /// what is not there.
    /// </summary>
    public async Task<Result> IssueAsync(
        SalesOrder order, SalesOrderLine line, decimal quantity, decimal fromReserved, string deliveryNumber, CancellationToken cancellationToken)
    {
        var itemId = line.ItemId!.Value;
        var warehouseId = order.WarehouseId!.Value;
        await concurrencyLock.AcquireAsync(itemId, warehouseId, cancellationToken);

        var reservations = await dbContext.StockReservations
            .Where(r => r.SourceReferenceType == ReservationSource && r.SourceReferenceId == line.Id && r.Status == ReservationStatus.Active)
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);

        var outstanding = fromReserved;

        foreach (var reservation in reservations)
        {
            var take = Math.Min(outstanding, reservation.RemainingQuantity);

            if (take <= 0)
                break;

            reservation.Consume(take, clock.UtcNow);
            unitOfWork.Repository<StockReservation>().Update(reservation);

            var lotNumber = reservation.StockLotId is { } lotId
                ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
                : null;

            await PostIssueAsync(itemId, warehouseId, take, reservation.LocationId, reservation.StockLotId, lotNumber, StockStatus.Reserved, deliveryNumber, cancellationToken);
            outstanding -= take;
        }

        // A hold released from the Inventory side is already back in Available, so whatever the order
        // still counted as reserved is simply taken from there with the rest.
        var unreserved = quantity - fromReserved + outstanding;

        if (unreserved <= 0)
            return Result.Success();

        var buckets = await AvailableBucketsAsync(itemId, warehouseId, cancellationToken);
        var available = buckets.Sum(b => b.Quantity);

        if (available < unreserved)
        {
            return Result.Failure(Error.Conflict(
                "SalesOrder.InsufficientStock",
                $"Line {line.LineNumber} needs {unreserved} more than it has reserved, but only {available} is available in the warehouse."));
        }

        foreach (var bucket in buckets)
        {
            var take = Math.Min(unreserved, bucket.Quantity);

            if (take <= 0)
                break;

            await PostIssueAsync(itemId, warehouseId, take, bucket.LocationId, bucket.StockLotId, bucket.LotNumber, StockStatus.Available, deliveryNumber, cancellationToken);
            unreserved -= take;
        }

        return Result.Success();
    }

    /// <summary>
    /// Puts <paramref name="quantity"/> of an item a delivery shipped back on the shelf -- a customer return, or the
    /// whole delivery being voided. Stock goes back into the lot and location it left from, at the unit cost it
    /// was issued at (spec §184: the cost of sale is reversed at its original cost, not today's average), so the
    /// inventory bridge journals Dr Inventory / Cr Cost of Goods Sold for exactly what the delivery charged. What
    /// earlier returns from the same delivery put back is subtracted first, so no bucket is returned twice.
    /// </summary>
    public async Task<Result> ReturnToStockAsync(
        Guid itemId, Guid warehouseId, string deliveryNumber, decimal quantity, string reasonCode, string currencyCode, CancellationToken cancellationToken)
    {
        await concurrencyLock.AcquireAsync(itemId, warehouseId, cancellationToken);

        var movements = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ItemId == itemId && t.WarehouseId == warehouseId && t.ReferenceNumber == deliveryNumber
                && ((t.Type == InventoryTransactionType.Issue && t.ReasonCode == InventoryReasonCodes.SalesDelivery)
                    || (t.Type == InventoryTransactionType.ReturnIn
                        && (t.ReasonCode == InventoryReasonCodes.SalesReturn || t.ReasonCode == InventoryReasonCodes.SalesDeliveryVoid))))
            .Select(t => new { t.Type, t.LocationId, t.StockLotId, t.LotNumber, t.Quantity, t.TotalCost, t.CreatedAt })
            .ToListAsync(cancellationToken);

        var buckets = movements
            .GroupBy(m => new { m.LocationId, m.StockLotId })
            .Select(g =>
            {
                var issued = g.Where(m => m.Type == InventoryTransactionType.Issue).ToList();
                var issuedQuantity = issued.Sum(m => m.Quantity);
                var costed = issued.Where(m => m.TotalCost is not null).ToList();
                decimal? unitCost = costed.Count == 0 ? null : costed.Sum(m => m.TotalCost!.Value) / costed.Sum(m => m.Quantity);

                return new
                {
                    g.Key.LocationId,
                    g.Key.StockLotId,
                    LotNumber = issued.Select(m => m.LotNumber).FirstOrDefault(),
                    FirstIssuedAt = issued.Count == 0 ? DateTimeOffset.MaxValue : issued.Min(m => m.CreatedAt),
                    Open = issuedQuantity - g.Where(m => m.Type == InventoryTransactionType.ReturnIn).Sum(m => m.Quantity),
                    UnitCost = unitCost,
                };
            })
            .Where(b => b.Open > 0)
            .OrderBy(b => b.FirstIssuedAt)
            .ToList();

        var returnable = buckets.Sum(b => b.Open);

        if (returnable < quantity)
        {
            return Result.Failure(Error.Validation(
                "SalesReturn.NotDelivered", $"Delivery {deliveryNumber} shipped only {returnable} of this item that has not already come back; {quantity} cannot be returned."));
        }

        var remaining = quantity;

        foreach (var bucket in buckets)
        {
            var take = Math.Min(remaining, bucket.Open);

            if (take <= 0)
                break;

            var receipt = InventoryTransaction.Create(
                InventoryTransactionType.ReturnIn, itemId, warehouseId, take,
                locationId: bucket.LocationId,
                referenceNumber: deliveryNumber,
                reasonCode: reasonCode,
                lotNumber: bucket.LotNumber,
                stockLotId: bucket.StockLotId,
                stockStatus: StockStatus.Available);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(receipt, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, receipt, cancellationToken);

            if (bucket.UnitCost is { } unitCost)
            {
                var rounded = Math.Round(unitCost, 6);
                await InventoryCostProjector.AbsorbAsync(dbContext, receipt, rounded, currencyCode, cancellationToken);
                InventoryFifoCosting.AddLayer(dbContext, receipt, rounded, currencyCode, clock.UtcNow);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            remaining -= take;
        }

        return Result.Success();
    }

    private async Task PostIssueAsync(
        Guid itemId, Guid warehouseId, decimal quantity, Guid? locationId, Guid? stockLotId, string? lotNumber,
        StockStatus fromStatus, string deliveryNumber, CancellationToken cancellationToken)
    {
        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue, itemId, warehouseId, quantity,
            locationId: locationId,
            referenceNumber: deliveryNumber,
            reasonCode: InventoryReasonCodes.SalesDelivery,
            lotNumber: lotNumber,
            stockLotId: stockLotId,
            stockStatus: fromStatus);

        issue.RaiseIssued();

        await unitOfWork.Repository<InventoryTransaction>().AddAsync(issue, cancellationToken);
        await StockBalanceProjector.ApplyAsync(dbContext, issue, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, issue, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Available buckets that may be sold from, earliest expiry first: a recalled or expired lot is
    /// never offered, and undated stock goes last because it carries no urgency.</summary>
    private async Task<IReadOnlyList<Bucket>> AvailableBucketsAsync(Guid itemId, Guid warehouseId, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == itemId && b.WarehouseId == warehouseId && b.StockStatus == StockStatus.Available && b.QuantityOnHand > 0)
            .Select(b => new { b.LocationId, b.StockLotId, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var lotIds = balances.Where(b => b.StockLotId != null).Select(b => b.StockLotId!.Value).Distinct().ToList();

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber, l.ExpiryDate, l.IsRecallBlocked })
            .ToDictionaryAsync(l => l.Id, cancellationToken);

        return balances
            .Select(b => new { Balance = b, Lot = b.StockLotId is { } id ? lots.GetValueOrDefault(id) : null })
            .Where(x => x.Balance.StockLotId is null || (x.Lot is not null && !x.Lot.IsRecallBlocked && (x.Lot.ExpiryDate is null || x.Lot.ExpiryDate >= today)))
            .OrderBy(x => x.Lot?.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(x => x.Lot?.LotNumber)
            .Select(x => new Bucket(x.Balance.LocationId, x.Balance.StockLotId, x.Lot?.LotNumber, x.Balance.QuantityOnHand))
            .ToList();
    }
}
