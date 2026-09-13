using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Common;

/// <summary>
/// The supported way for another module to move stock without holding an Inventory ledger grant.
/// Inventory keeps ownership of the transaction: callers describe a business intent and get back the
/// immutable transaction id to reconcile against (Pharmacy spec §8.1).
///
/// Every operation is keyed by a caller-supplied <c>sourceKey</c> and is idempotent on it: a retried
/// call finds the movement already posted and returns the same id instead of issuing the stock twice
/// (Pharmacy spec §51, §53.5).
/// </summary>
public interface IInventoryStockGateway
{
    /// <summary>Available quantity for an item in a warehouse, optionally narrowed to one lot.</summary>
    Task<decimal> GetAvailableQuantityAsync(
        Guid itemId, Guid warehouseId, Guid? stockLotId, CancellationToken cancellationToken);

    /// <summary>
    /// Lots that may be dispensed from, in FEFO order. Excludes expired, recall-blocked and
    /// non-available stock, so a caller cannot select a lot it is not allowed to use.
    /// </summary>
    Task<IReadOnlyList<EligibleLot>> GetEligibleLotsAsync(
        Guid itemId, Guid warehouseId, DateOnly asOf, CancellationToken cancellationToken);

    /// <summary>
    /// Takes quantity off the shelf against a business document. Fails rather than going negative,
    /// and refuses a lot that is not eligible.
    /// </summary>
    Task<Result<Guid>> IssueAsync(StockIssueRequest request, CancellationToken cancellationToken);

    /// <summary>Puts previously issued quantity back, referencing the movement it reverses.</summary>
    Task<Result<Guid>> ReturnAsync(StockReturnRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Days of cover per item and warehouse (HIS-052): on-hand against the recent rate of issue, and the
    /// supplier's measured lead time. The same reader the inventory replenishment page uses, so the
    /// pharmacy shortage board shows the figure Inventory would, not a second calculation of it.
    /// </summary>
    Task<IReadOnlyList<StockCoverDto>> GetStockCoverAsync(
        IReadOnlyList<Guid> itemIds, IReadOnlyList<Guid> warehouseIds, CancellationToken cancellationToken);
}

/// <param name="SourceKey">Stable per business line; the idempotency key for the movement.</param>
/// <param name="ReasonCode">Short business reason recorded on the ledger row.</param>
public sealed record StockIssueRequest(
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    string SourceKey,
    string? ReasonCode = null,
    Guid? StockLotId = null,
    Guid? LocationId = null);

public sealed record StockReturnRequest(
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    string SourceKey,
    string? ReasonCode = null,
    Guid? StockLotId = null,
    Guid? LocationId = null);

/// <param name="AvailableQuantity">Quantity in <see cref="StockStatus.Available"/> for this lot in this warehouse.</param>
public sealed record EligibleLot(
    Guid StockLotId,
    string LotNumber,
    DateOnly? ExpiryDate,
    decimal AvailableQuantity);

/// <summary>
/// Runs inside the caller's command transaction, so the ledger row, the balance projection and the
/// caller's own business record commit together. The advisory lock is the same one
/// <c>PostInventoryTransactionCommandHandler</c> takes, so a gateway issue and a direct ledger post
/// serialize against each other for the same item/warehouse.
/// </summary>
public sealed class InventoryStockGateway(
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDateTimeProvider clock) : IInventoryStockGateway
{
    public async Task<decimal> GetAvailableQuantityAsync(
        Guid itemId, Guid warehouseId, Guid? stockLotId, CancellationToken cancellationToken)
    {
        var query = dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == itemId && b.WarehouseId == warehouseId && b.StockStatus == StockStatus.Available);

        if (stockLotId is { } lotId)
            query = query.Where(b => b.StockLotId == lotId);

        return await query.SumAsync(b => b.QuantityOnHand, cancellationToken);
    }

    public Task<IReadOnlyList<StockCoverDto>> GetStockCoverAsync(
        IReadOnlyList<Guid> itemIds, IReadOnlyList<Guid> warehouseIds, CancellationToken cancellationToken) =>
        StockCoverReader.ReadAsync(dbContext, warehouseIds, itemIds, StockCoverReader.DefaultWindowDays, clock.UtcNow, cancellationToken);

    public async Task<IReadOnlyList<EligibleLot>> GetEligibleLotsAsync(
        Guid itemId, Guid warehouseId, DateOnly asOf, CancellationToken cancellationToken)
    {
        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == itemId
                        && b.WarehouseId == warehouseId
                        && b.StockStatus == StockStatus.Available
                        && b.StockLotId != null
                        && b.QuantityOnHand > 0)
            .GroupBy(b => b.StockLotId!.Value)
            .Select(g => new { StockLotId = g.Key, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToListAsync(cancellationToken);

        if (balances.Count == 0)
            return [];

        var lotIds = balances.Select(b => b.StockLotId).ToList();

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id) && !l.IsRecallBlocked)
            .Select(l => new { l.Id, l.LotNumber, l.ExpiryDate })
            .ToListAsync(cancellationToken);

        // FEFO: earliest expiry first. A lot with no expiry date sorts last -- it carries no urgency,
        // and putting it first would push dated stock past its shelf life (Pharmacy spec §10).
        return lots
            .Where(l => l.ExpiryDate is null || l.ExpiryDate >= asOf)
            .Join(balances, l => l.Id, b => b.StockLotId, (l, b) => new EligibleLot(l.Id, l.LotNumber, l.ExpiryDate, b.Quantity))
            .OrderBy(l => l.ExpiryDate ?? DateOnly.MaxValue)
            .ThenBy(l => l.LotNumber)
            .ToList();
    }

    public async Task<Result<Guid>> IssueAsync(StockIssueRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return Result.Failure<Guid>(Error.Validation("Stock.InvalidQuantity", "Quantity must be greater than zero."));

        if (string.IsNullOrWhiteSpace(request.SourceKey))
            return Result.Failure<Guid>(Error.Validation("Stock.MissingSourceKey", "A source key is required so the movement is replay-safe."));

        var existing = await FindExistingAsync(request.SourceKey, InventoryTransactionType.Issue, cancellationToken);
        if (existing is { } alreadyPosted)
            return Result.Success(alreadyPosted);

        await concurrencyLock.AcquireAsync(request.ItemId, request.WarehouseId, cancellationToken);

        var setupError = await ValidateItemAndWarehouseAsync(request.ItemId, request.WarehouseId, request.LocationId, cancellationToken);
        if (setupError is not null)
            return Result.Failure<Guid>(setupError);

        if (request.StockLotId is { } lotId)
        {
            var lotError = await ValidateLotAsync(lotId, request.ItemId, cancellationToken);
            if (lotError is not null)
                return Result.Failure<Guid>(lotError);
        }

        var available = await GetAvailableQuantityAsync(request.ItemId, request.WarehouseId, request.StockLotId, cancellationToken);

        if (available < request.Quantity)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Stock.InsufficientStock",
                $"Cannot issue {request.Quantity} -- only {available} is available."));
        }

        var lot = request.StockLotId is { } id
            ? await dbContext.StockLots.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, cancellationToken)
            : null;

        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.Issue,
            request.ItemId,
            request.WarehouseId,
            request.Quantity,
            request.LocationId,
            request.SourceKey,
            request.ReasonCode,
            lotNumber: lot?.LotNumber,
            expiryDate: lot?.ExpiryDate,
            stockLotId: request.StockLotId);

        dbContext.InventoryTransactions.Add(transaction);
        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        transaction.RaiseIssued();

        return Result.Success(transaction.Id);
    }

    public async Task<Result<Guid>> ReturnAsync(StockReturnRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return Result.Failure<Guid>(Error.Validation("Stock.InvalidQuantity", "Quantity must be greater than zero."));

        if (string.IsNullOrWhiteSpace(request.SourceKey))
            return Result.Failure<Guid>(Error.Validation("Stock.MissingSourceKey", "A source key is required so the movement is replay-safe."));

        var existing = await FindExistingAsync(request.SourceKey, InventoryTransactionType.ReturnIn, cancellationToken);
        if (existing is { } alreadyPosted)
            return Result.Success(alreadyPosted);

        await concurrencyLock.AcquireAsync(request.ItemId, request.WarehouseId, cancellationToken);

        var setupError = await ValidateItemAndWarehouseAsync(request.ItemId, request.WarehouseId, request.LocationId, cancellationToken);
        if (setupError is not null)
            return Result.Failure<Guid>(setupError);

        var lot = request.StockLotId is { } id
            ? await dbContext.StockLots.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, cancellationToken)
            : null;

        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.ReturnIn,
            request.ItemId,
            request.WarehouseId,
            request.Quantity,
            request.LocationId,
            request.SourceKey,
            request.ReasonCode,
            lotNumber: lot?.LotNumber,
            expiryDate: lot?.ExpiryDate,
            stockLotId: request.StockLotId);

        dbContext.InventoryTransactions.Add(transaction);
        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);

        return Result.Success(transaction.Id);
    }

    private async Task<Guid?> FindExistingAsync(string sourceKey, InventoryTransactionType type, CancellationToken cancellationToken)
    {
        var id = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ReferenceNumber == sourceKey && t.Type == type)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return id;
    }

    private async Task<Error?> ValidateItemAndWarehouseAsync(
        Guid itemId, Guid warehouseId, Guid? locationId, CancellationToken cancellationToken)
    {
        var itemExists = await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == itemId, cancellationToken);
        if (!itemExists)
            return Error.Validation("Stock.InvalidItem", "The specified item does not exist.");

        var warehouseExists = await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == warehouseId, cancellationToken);
        if (!warehouseExists)
            return Error.Validation("Stock.InvalidWarehouse", "The specified warehouse does not exist.");

        if (locationId is { } location)
        {
            var locationValid = await dbContext.WarehouseLocations.AsNoTracking()
                .AnyAsync(l => l.Id == location && l.WarehouseId == warehouseId, cancellationToken);

            if (!locationValid)
                return Error.Validation("Stock.InvalidLocation", "The specified location does not belong to the warehouse.");
        }

        return null;
    }

    private async Task<Error?> ValidateLotAsync(Guid stockLotId, Guid itemId, CancellationToken cancellationToken)
    {
        var lot = await dbContext.StockLots.AsNoTracking()
            .Where(l => l.Id == stockLotId)
            .Select(l => new { l.ItemId, l.ExpiryDate, l.IsRecallBlocked })
            .FirstOrDefaultAsync(cancellationToken);

        if (lot is null)
            return Error.Validation("Stock.InvalidLot", "The specified lot does not exist.");

        if (lot.ItemId != itemId)
            return Error.Validation("Stock.LotItemMismatch", "The specified lot does not belong to this item.");

        // These are hard stops rather than warnings: the pharmacy spec forbids dispensing expired
        // or recalled stock outright (§10).
        if (lot.IsRecallBlocked)
            return Error.Conflict("Stock.LotRecallBlocked", "This lot is blocked by a recall and cannot be issued.");

        if (lot.ExpiryDate is { } expiry && expiry < DateOnly.FromDateTime(clock.UtcNow.UtcDateTime))
            return Error.Conflict("Stock.LotExpired", $"This lot expired on {expiry:yyyy-MM-dd} and cannot be issued.");

        return null;
    }
}
