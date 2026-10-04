using System.Security.Cryptography;
using System.Text;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Replenishment.Queries.GetStockCover;
using GreenLand.Application.Features.Inventory.Reservations;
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
    /// Undoes an issue as a correction (HIS-056): a paired inbound row linked to the issue through
    /// <see cref="InventoryTransaction.ReversalOfTransactionId"/>, on the same lot at the cost the
    /// issue carried. Not a receipt and not a patient return -- the ledger reads "this never
    /// happened", and the lot keeps its place in the FEFO order.
    /// </summary>
    Task<Result<Guid>> ReverseIssueAsync(StockIssueReversalRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Days of cover per item and warehouse (HIS-052): on-hand against the recent rate of issue, and the
    /// supplier's measured lead time. The same reader the inventory replenishment page uses, so the
    /// pharmacy shortage board shows the figure Inventory would, not a second calculation of it.
    /// </summary>
    Task<IReadOnlyList<StockCoverDto>> GetStockCoverAsync(
        IReadOnlyList<Guid> itemIds, IReadOnlyList<Guid> warehouseIds, CancellationToken cancellationToken);

    /// <summary>
    /// Holds quantity for a business document (HIS-074; spec §8 table "Stock reservation --
    /// Pharmacy: request/track business reference; Inventory: own reservation effect"). The same
    /// hard hold the Inventory reservation command posts -- Available to Reserved under the advisory
    /// lock -- through this port so the caller acts under its own permission. Idempotent on
    /// <see cref="StockReservationRequest.SourceKey"/>: an active reservation for the same key is
    /// returned rather than doubled.
    /// </summary>
    Task<Result<Guid>> ReserveAsync(StockReservationRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Issues held quantity straight out of the Reserved bucket to whoever it was held for, and
    /// returns the issue transaction. Idempotent on <see cref="ReservationIssueRequest.SourceKey"/>.
    /// </summary>
    Task<Result<Guid>> ConvertReservationToIssueAsync(ReservationIssueRequest request, CancellationToken cancellationToken);

    /// <summary>Gives a reservation's remaining hold back to Available. A reservation that is no longer active is left alone (success).</summary>
    Task<Result> ReleaseReservationAsync(Guid reservationId, bool expired, CancellationToken cancellationToken);

    /// <summary>The reservation as the ledger knows it, or null.</summary>
    Task<StockReservationSnapshot?> GetReservationAsync(Guid reservationId, CancellationToken cancellationToken);

    /// <summary>
    /// Asks a supplying store for stock it already holds (HIS-076; spec §11 "Procurement/Inventory
    /// owns purchase requisitions"): Inventory's own <see cref="DepartmentRequisition"/>, numbered by
    /// the document sequence and submitted, with each line carrying the requesting department's
    /// clinical constraints. The caller saves -- the requisition joins whatever else the command is
    /// writing in one transaction.
    /// </summary>
    Task<Result<DepartmentRequisitionHandle>> CreateDepartmentRequisitionAsync(
        DepartmentRequisitionRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Holds stock nobody should use, as Inventory's own quarantine does (HIS-077; spec §21): the
    /// paired ledger legs out of <paramref name="request"/>'s current status and into
    /// <see cref="StockStatus.Quarantine"/>, under the item/warehouse advisory lock. Returns the
    /// inbound leg's transaction id so the caller can point its own record at the movement. Releasing
    /// it again is Inventory's <c>ReleaseQuarantinedStockCommand</c> and its own permission -- undoing
    /// a quality hold is not something the raising module should be able to do by itself.
    /// </summary>
    Task<Result<Guid>> QuarantineAsync(StockQuarantineRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Moves stock between two of Inventory's own places as a real, lot-explicit
    /// <see cref="StockTransfer"/> (HIS-078; spec §38 "ward stock issue as a real transfer, never a
    /// hidden quantity"). Created, submitted and approved in one step, because the approval this
    /// stands for has already happened: a pharmacist ran the replenishment. Dispatch and receipt stay
    /// Inventory's own commands, so the stock does not move until a picker moves it. The caller saves.
    /// </summary>
    Task<Result<StockTransferHandle>> CreateStockTransferAsync(
        StockTransferRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Writes stock off for good (HIS-124; spec §28, §21.2). The one movement in this module with
    /// <b>no reversing entry</b>: once it is posted the quantity is gone, which is why it runs
    /// through Inventory's own <see cref="DisposalRequest"/> rather than posting a bare ledger row.
    ///
    /// <para>
    /// The request is created, approved and disposed in one call, the same shape
    /// <see cref="CreateStockTransferAsync"/> uses and for the same reason: <b>the approval this
    /// stands for has already happened</b> on the caller's side — a pharmacist authorised a
    /// destruction batch, with a witness where policy demands one. Inventory still owns the ledger
    /// and still keeps its own <c>DisposalRequest</c> row, so a write-off raised from Pharmacy and
    /// one raised from the store look the same in Inventory's records.
    /// </para>
    ///
    /// <para>
    /// Idempotent on <see cref="StockDisposalRequest.SourceKey"/>: a retried call finds the disposal
    /// already posted and returns the same transaction id. That matters more here than anywhere
    /// else, because a double post cannot be undone.
    /// </para>
    /// </summary>
    Task<Result<StockDisposalHandle>> DisposeAsync(StockDisposalRequest request, CancellationToken cancellationToken);
}

/// <param name="TransactionId">The <see cref="InventoryTransactionType.DisposalOut"/> row. What proves the quantity is gone.</param>
/// <param name="DisposalRequestId">Inventory's own record of the write-off, for its disposal report.</param>
/// <param name="Number">The document number Inventory assigned, so the pharmacy certificate can name it.</param>
public sealed record StockDisposalHandle(Guid TransactionId, Guid DisposalRequestId, string Number);

/// <param name="SourceKey">Stable per destruction line; the idempotency key. A write-off has no reversing entry, so this is the only thing standing between a retry and a second write-off.</param>
/// <param name="SourceStockStatus">Which bucket the stock is being destroyed out of. Quarantine by default: condemned stock should already be held (HIS-077), and destroying straight from Available silently skips that step.</param>
/// <param name="DisposedByUserId">Who carried the destruction out. Kept apart from the witness because Inventory's own rule is that the two are different people, and one field for both would quietly defeat it.</param>
public sealed record StockDisposalRequest(
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    Guid UomId,
    DisposalReason Reason,
    DisposalMethod Method,
    string Justification,
    string SourceKey,
    StockStatus SourceStockStatus = StockStatus.Quarantine,
    Guid? StockLotId = null,
    string? LotNumber = null,
    Guid? LocationId = null,
    Guid? DisposedByUserId = null,
    Guid? WitnessedByUserId = null,
    string? CertificateReference = null,
    string? ReferenceNumber = null);

/// <param name="StockLotId">The lot to send. Lot-explicit by design: a ward trolley that cannot say which lot it holds cannot be recalled from.</param>
public sealed record StockTransferLineRequest(
    Guid ItemId,
    decimal Quantity,
    Guid? StockLotId = null,
    string? LotNumber = null,
    DateOnly? ExpiryDate = null,
    Guid? SourceLocationId = null,
    Guid? DestinationLocationId = null);

public sealed record StockTransferRequest(
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    IReadOnlyList<StockTransferLineRequest> Lines,
    Guid? RequestedByUserId = null,
    string? ReferenceNumber = null,
    string? Notes = null);

public sealed record StockTransferHandle(Guid Id, string Number);

/// <param name="FromStatus">Where the quantity is now; only stock that is actually there can be held.</param>
public sealed record StockQuarantineRequest(
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    string ReasonCode,
    Guid? StockLotId = null,
    Guid? LocationId = null,
    StockStatus FromStatus = StockStatus.Available,
    string? ReferenceNumber = null);

/// <summary>What the requesting department wants of one item, and the constraints it attaches (spec §11).</summary>
public sealed record DepartmentRequisitionLineRequest(
    Guid ItemId,
    decimal Quantity,
    Guid? RequiredManufacturerId = null,
    Guid? DoseFormItemId = null,
    Guid? StorageConditionItemId = null,
    bool RequiresColdChain = false,
    SubstitutionAcceptability SubstitutionAcceptability = SubstitutionAcceptability.AnyEquivalent,
    SupplyPriority Priority = SupplyPriority.Routine);

public sealed record DepartmentRequisitionRequest(
    Guid RequestingWarehouseId,
    Guid SupplyingWarehouseId,
    IReadOnlyList<DepartmentRequisitionLineRequest> Lines,
    DepartmentRequisitionPriority Priority = DepartmentRequisitionPriority.Routine,
    DateOnly? NeededByDate = null,
    Guid? DestinationLocationId = null,
    Guid? RequestedByUserId = null,
    string? Notes = null);

/// <summary>The created requisition, enough for the caller to link to it without re-reading Inventory.</summary>
public sealed record DepartmentRequisitionHandle(Guid Id, string Number);

/// <param name="SourceKey">Stable per business document; the idempotency key for the hold.</param>
/// <param name="SourceReferenceType">What the reservation is for, e.g. "PharmacyOrder"; shown to whoever reads the reservation.</param>
public sealed record StockReservationRequest(
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    string SourceKey,
    string SourceReferenceType,
    Guid SourceReferenceId,
    ReservationType Type = ReservationType.Patient,
    Guid? StockLotId = null,
    Guid? LocationId = null,
    DateTimeOffset? ExpiresAt = null,
    string? Notes = null);

public sealed record ReservationIssueRequest(
    Guid ReservationId,
    decimal Quantity,
    string SourceKey,
    string? ReasonCode = null);

public sealed record StockReservationSnapshot(
    Guid Id,
    string Number,
    Guid ItemId,
    Guid WarehouseId,
    Guid? StockLotId,
    Guid? LocationId,
    decimal Quantity,
    decimal RemainingQuantity,
    ReservationStatus Status,
    DateTimeOffset? ExpiresAt);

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

/// <param name="IssueTransactionId">The <see cref="InventoryTransactionType.Issue"/> row being undone.</param>
/// <param name="SourceKey">Stable per business line; the idempotency key for the reversal.</param>
public sealed record StockIssueReversalRequest(
    Guid IssueTransactionId,
    string SourceKey,
    string? ReasonCode = null);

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
    IDateTimeProvider clock,
    IDocumentNumberGenerator documentNumberGenerator) : IInventoryStockGateway
{
    public async Task<Result<StockTransferHandle>> CreateStockTransferAsync(
        StockTransferRequest request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
        {
            return Result.Failure<StockTransferHandle>(
                Error.Validation("StockTransfer.NoLines", "A transfer needs at least one line."));
        }

        var warehouseIds = new[] { request.SourceWarehouseId, request.DestinationWarehouseId };

        var knownWarehouses = await dbContext.Warehouses.AsNoTracking()
            .CountAsync(w => warehouseIds.Contains(w.Id), cancellationToken);

        if (knownWarehouses != warehouseIds.Distinct().Count())
        {
            return Result.Failure<StockTransferHandle>(
                Error.Validation("StockTransfer.InvalidWarehouse", "One or more specified warehouses do not exist."));
        }

        var number = await documentNumberGenerator.GenerateAsync("TRF", cancellationToken);

        StockTransfer transfer;

        try
        {
            transfer = StockTransfer.Create(
                _ => number, request.SourceWarehouseId, request.DestinationWarehouseId,
                referenceNumber: request.ReferenceNumber, requestedByUserId: request.RequestedByUserId,
                notes: request.Notes);

            foreach (var line in request.Lines)
            {
                transfer.AddLine(
                    line.ItemId, line.Quantity, line.StockLotId, line.LotNumber, line.ExpiryDate,
                    line.SourceLocationId, line.DestinationLocationId);
            }

            transfer.Submit();
            transfer.RecordApprovalOutcome(true);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<StockTransferHandle>(Error.Validation("StockTransfer.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<StockTransferHandle>(Error.Validation("StockTransfer.Invalid", ex.Message));
        }

        dbContext.StockTransfers.Add(transfer);

        return Result.Success(new StockTransferHandle(transfer.Id, transfer.Number));
    }

    public async Task<Result<Guid>> QuarantineAsync(StockQuarantineRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return Result.Failure<Guid>(Error.Validation("Stock.InvalidQuantity", "Quarantined quantity must be positive."));

        if (request.FromStatus is StockStatus.Quarantine)
            return Result.Failure<Guid>(Error.Validation("Stock.AlreadyQuarantined", "That stock is already quarantined."));

        await concurrencyLock.AcquireAsync(request.ItemId, request.WarehouseId, cancellationToken);

        var onHand = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == request.ItemId
                        && b.WarehouseId == request.WarehouseId
                        && b.LocationId == request.LocationId
                        && b.StockLotId == request.StockLotId
                        && b.StockStatus == request.FromStatus)
            .SumAsync(b => b.QuantityOnHand, cancellationToken);

        if (onHand <= 0)
        {
            // Nothing left to hold: already issued, already held, or never landed. The caller's own
            // record still stands -- the decision was made -- so this is reported, not thrown.
            return Result.Failure<Guid>(Error.Conflict(
                "Stock.NothingToQuarantine",
                $"No {request.FromStatus} stock of that lot remains in this store to quarantine."));
        }

        var quantity = Math.Min(onHand, request.Quantity);

        var lotNumber = request.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        // The same pair Inventory posts when a quality decision moves stock between statuses
        // (QualityInspectionFeature): out of the bucket it is in, into the one it earned. The
        // Quarantine* types read the other way round -- QuarantineIn is the outbound leg of a
        // release -- so using them here would subtract from the bucket this is meant to fill.
        var outLeg = InventoryTransaction.Create(
            InventoryTransactionType.StatusChangeOut, request.ItemId, request.WarehouseId, quantity,
            locationId: request.LocationId, referenceNumber: request.ReferenceNumber, reasonCode: request.ReasonCode,
            lotNumber: lotNumber, stockLotId: request.StockLotId, stockStatus: request.FromStatus);

        var inLeg = InventoryTransaction.Create(
            InventoryTransactionType.StatusChangeIn, request.ItemId, request.WarehouseId, quantity,
            locationId: request.LocationId, referenceNumber: request.ReferenceNumber, reasonCode: request.ReasonCode,
            lotNumber: lotNumber, stockLotId: request.StockLotId, stockStatus: StockStatus.Quarantine);

        foreach (var transaction in new[] { outLeg, inLeg })
        {
            dbContext.InventoryTransactions.Add(transaction);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        }

        return Result.Success(inLeg.Id);
    }

    public async Task<Result<DepartmentRequisitionHandle>> CreateDepartmentRequisitionAsync(
        DepartmentRequisitionRequest request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
        {
            return Result.Failure<DepartmentRequisitionHandle>(
                Error.Validation("DepartmentRequisition.NoLines", "A requisition needs at least one line."));
        }

        var warehouseIds = new[] { request.RequestingWarehouseId, request.SupplyingWarehouseId };

        var knownWarehouses = await dbContext.Warehouses.AsNoTracking()
            .CountAsync(w => warehouseIds.Contains(w.Id), cancellationToken);

        if (knownWarehouses != warehouseIds.Distinct().Count())
        {
            return Result.Failure<DepartmentRequisitionHandle>(
                Error.Validation("DepartmentRequisition.InvalidWarehouse", "One or more specified warehouses do not exist."));
        }

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();

        var knownItems = await dbContext.Items.AsNoTracking()
            .CountAsync(i => itemIds.Contains(i.Id), cancellationToken);

        if (knownItems != itemIds.Count)
        {
            return Result.Failure<DepartmentRequisitionHandle>(
                Error.Validation("DepartmentRequisition.InvalidItem", "One or more specified items do not exist."));
        }

        var number = await documentNumberGenerator.GenerateAsync("DRQ", cancellationToken);

        DepartmentRequisition requisition;

        try
        {
            requisition = DepartmentRequisition.Create(
                _ => number, request.RequestingWarehouseId, request.SupplyingWarehouseId, request.Priority,
                request.NeededByDate, null, null, null, request.DestinationLocationId,
                request.RequestedByUserId, request.Notes);

            foreach (var line in request.Lines)
            {
                requisition.AddLine(
                    line.ItemId, line.Quantity, null, line.RequiredManufacturerId, line.DoseFormItemId,
                    line.StorageConditionItemId, line.RequiresColdChain, line.SubstitutionAcceptability, line.Priority);
            }

            requisition.Submit();
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<DepartmentRequisitionHandle>(Error.Validation("DepartmentRequisition.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<DepartmentRequisitionHandle>(Error.Validation("DepartmentRequisition.Invalid", ex.Message));
        }

        dbContext.DepartmentRequisitions.Add(requisition);

        return Result.Success(new DepartmentRequisitionHandle(requisition.Id, requisition.Number));
    }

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

    public async Task<Result<Guid>> ReverseIssueAsync(StockIssueReversalRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.SourceKey))
            return Result.Failure<Guid>(Error.Validation("Stock.MissingSourceKey", "A source key is required so the movement is replay-safe."));

        var existing = await FindExistingAsync(request.SourceKey, InventoryTransactionType.PositiveAdjustment, cancellationToken);
        if (existing is { } alreadyPosted)
            return Result.Success(alreadyPosted);

        var original = await dbContext.InventoryTransactions.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.IssueTransactionId, cancellationToken);

        if (original is null)
            return Result.Failure<Guid>(Error.NotFound("Stock.IssueNotFound", "The issue being reversed does not exist."));

        if (original.Type != InventoryTransactionType.Issue)
            return Result.Failure<Guid>(Error.Conflict("Stock.NotAnIssue", "Only an issue can be reversed through this path."));

        var alreadyReversed = await dbContext.InventoryTransactions.AsNoTracking()
            .AnyAsync(t => t.ReversalOfTransactionId == original.Id, cancellationToken);

        if (alreadyReversed)
            return Result.Failure<Guid>(Error.Conflict("Stock.AlreadyReversed", "This issue has already been reversed."));

        await concurrencyLock.AcquireAsync(original.ItemId, original.WarehouseId, cancellationToken);

        // The same shape the ledger's own reversal command posts -- an adjustment of the opposite
        // direction linked to the original -- but carrying the lot, so the quantity lands back on
        // the balance it left and FEFO sees it again.
        var reversal = InventoryTransaction.Create(
            InventoryTransactionType.PositiveAdjustment,
            original.ItemId,
            original.WarehouseId,
            original.Quantity,
            original.LocationId,
            request.SourceKey,
            request.ReasonCode,
            reversalOfTransactionId: original.Id,
            lotNumber: original.LotNumber,
            expiryDate: original.ExpiryDate,
            stockLotId: original.StockLotId);

        dbContext.InventoryTransactions.Add(reversal);
        await StockBalanceProjector.ApplyAsync(dbContext, reversal, cancellationToken);

        // Undoing an issue restores the value the issue took out, not whatever the average has
        // drifted to since; only when the issue was never costed is there nothing better than the
        // current average.
        if (original.UnitCost is { } unitCost && unitCost > 0)
        {
            var currency = await dbContext.ItemCostStates.AsNoTracking()
                .Where(c => c.ItemId == original.ItemId && c.WarehouseId == original.WarehouseId)
                .Select(c => c.CurrencyCode)
                .FirstOrDefaultAsync(cancellationToken);

            currency ??= await InventoryCostProjector.BaseCurrencyAsync(dbContext, cancellationToken);
            await InventoryCostProjector.AbsorbAsync(dbContext, reversal, unitCost, currency, cancellationToken);
        }
        else
        {
            await InventoryCostProjector.ApplyAsync(dbContext, reversal, cancellationToken);
        }

        return Result.Success(reversal.Id);
    }

    /// <summary>
    /// The reservation number for a source key, which is also the <b>idempotency key</b>: a replay
    /// looks the active reservation up by it, so this has to be deterministic and collision-free.
    ///
    /// <para>
    /// <b>Why this exists (HIS-143).</b> The number used to be `"RSV-" + sourceKey` with nothing
    /// bounding it, while <c>StockReservationConfiguration</c> declares
    /// <c>Number.HasMaxLength(32)</c>. Pharmacy's key is <c>PHARM-ORD-{id:N}</c> -- 42 characters,
    /// so the number was 46 -- and PostgreSQL refused it with <c>22001: value too long</c> on
    /// <b>every verified inpatient order</b>. It had never been seen because the reservation tests
    /// run on SQLite, and <b>SQLite does not enforce varchar lengths at all</b>.
    /// </para>
    ///
    /// <para>
    /// <b>The fix is here rather than in pharmacy's key</b> so that no caller can overflow the column
    /// -- every source key in the codebase today is 41 to 77 characters, so shortening one would have
    /// left the rest as traps. The number stays <b>readable</b>: a truncated prefix keeps it
    /// recognisable to the person reading a hold, and a short hash <i>of the whole key</i> keeps it
    /// unique. A bare hash would fit just as well and tell a human nothing.
    /// </para>
    ///
    /// <para>
    /// <b>Nothing already numbered changes.</b> A key that already fits is returned untouched, and
    /// every reservation that exists today necessarily fits -- a longer one could never have been
    /// inserted. So no existing hold is orphaned and no replay stops finding the reservation it made:
    /// the new form only ever applies to keys that previously could not be stored at all.
    /// </para>
    ///
    /// <para>
    /// The unique index on <c>Number</c> is the backstop: two different keys sharing both a 19-character
    /// prefix and a 32-bit hash would be refused at insert rather than silently sharing a hold.
    /// </para>
    /// </summary>
    public static string ReservationNumber(string sourceKey)
    {
        const int maxLength = 32;
        const string prefix = "RSV-";
        const int hashLength = 8;

        var candidate = prefix + sourceKey;

        if (candidate.Length <= maxLength)
            return candidate;

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sourceKey)))
            .ToLowerInvariant()[..hashLength];

        // prefix + truncated key + '-' + hash == exactly maxLength.
        var room = maxLength - prefix.Length - 1 - hashLength;

        return prefix + sourceKey[..room] + "-" + hash;
    }

    public async Task<Result<Guid>> ReserveAsync(StockReservationRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return Result.Failure<Guid>(Error.Validation("Reservation.InvalidQuantity", "Reserved quantity must be positive."));

        if (string.IsNullOrWhiteSpace(request.SourceKey))
            return Result.Failure<Guid>(Error.Validation("Stock.MissingSourceKey", "A source key is required so the hold is replay-safe."));

        if (request.ExpiresAt is { } expiry && expiry <= clock.UtcNow)
            return Result.Failure<Guid>(Error.Validation("Reservation.ExpiryInPast", "The expiry must be in the future."));

        // The number doubles as the idempotency key: a replay finds the active reservation it made.
        var number = ReservationNumber(request.SourceKey);
        var existing = await dbContext.StockReservations.AsNoTracking()
            .Where(r => r.Number == number && r.Status == ReservationStatus.Active)
            .Select(r => (Guid?)r.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is { } alreadyHeld)
            return Result.Success(alreadyHeld);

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

        var available = await ReservationAvailability.AvailableQuantityAsync(
            dbContext, request.ItemId, request.WarehouseId, request.StockLotId, request.LocationId, cancellationToken);

        if (available < request.Quantity)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Reservation.InsufficientAvailableStock",
                $"Cannot reserve {request.Quantity}; only {available} is available and unreserved."));
        }

        var reservation = StockReservation.Create(
            _ => number, request.ItemId, request.WarehouseId, request.Quantity, request.Type, ReservationStrength.Hard,
            request.SourceReferenceId, request.SourceReferenceType, ownerUserId: null,
            request.StockLotId, request.LocationId, request.ExpiresAt, request.Notes);

        dbContext.StockReservations.Add(reservation);
        await PostReservationLegsAsync(reservation, request.Quantity, hold: true, cancellationToken);

        return Result.Success(reservation.Id);
    }

    public async Task<Result<Guid>> ConvertReservationToIssueAsync(ReservationIssueRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return Result.Failure<Guid>(Error.Validation("Stock.InvalidQuantity", "Quantity must be greater than zero."));

        if (string.IsNullOrWhiteSpace(request.SourceKey))
            return Result.Failure<Guid>(Error.Validation("Stock.MissingSourceKey", "A source key is required so the movement is replay-safe."));

        var existing = await FindExistingAsync(request.SourceKey, InventoryTransactionType.Issue, cancellationToken);
        if (existing is { } alreadyPosted)
            return Result.Success(alreadyPosted);

        var reservation = await dbContext.StockReservations.FirstOrDefaultAsync(r => r.Id == request.ReservationId, cancellationToken);

        if (reservation is null)
            return Result.Failure<Guid>(Error.NotFound("Reservation.NotFound", $"Reservation '{request.ReservationId}' was not found."));

        await concurrencyLock.AcquireAsync(reservation.ItemId, reservation.WarehouseId, cancellationToken);

        var held = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == reservation.ItemId && b.WarehouseId == reservation.WarehouseId
                        && b.LocationId == reservation.LocationId && b.StockLotId == reservation.StockLotId
                        && b.StockStatus == StockStatus.Reserved)
            .SumAsync(b => b.QuantityOnHand, cancellationToken);

        if (held < request.Quantity)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "Reservation.InsufficientStock", $"Cannot issue {request.Quantity}; only {held} is held for this reservation."));
        }

        try
        {
            reservation.Consume(request.Quantity, clock.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("Reservation.CannotConsume", ex.Message));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Reservation.InvalidQuantity", ex.Message));
        }

        var lot = reservation.StockLotId is { } id
            ? await dbContext.StockLots.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id, cancellationToken)
            : null;

        // The same shape as an ordinary issue -- the caller's source key as the reference, the
        // reservation's bucket as the source -- so the caller's line reconciles to it like any other.
        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue,
            reservation.ItemId,
            reservation.WarehouseId,
            request.Quantity,
            reservation.LocationId,
            request.SourceKey,
            request.ReasonCode ?? "RESERVATION_ISSUE",
            lotNumber: lot?.LotNumber,
            expiryDate: lot?.ExpiryDate,
            stockLotId: reservation.StockLotId,
            stockStatus: StockStatus.Reserved);

        dbContext.InventoryTransactions.Add(issue);
        await StockBalanceProjector.ApplyAsync(dbContext, issue, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, issue, cancellationToken);
        issue.RaiseIssued();

        return Result.Success(issue.Id);
    }

    public async Task<Result> ReleaseReservationAsync(Guid reservationId, bool expired, CancellationToken cancellationToken)
    {
        var reservation = await dbContext.StockReservations.FirstOrDefaultAsync(r => r.Id == reservationId, cancellationToken);

        if (reservation is null)
            return Result.Failure(Error.NotFound("Reservation.NotFound", $"Reservation '{reservationId}' was not found."));

        if (reservation.Status != ReservationStatus.Active)
            return Result.Success();

        await concurrencyLock.AcquireAsync(reservation.ItemId, reservation.WarehouseId, cancellationToken);

        var released = reservation.Release(clock.UtcNow, expired);
        await PostReservationLegsAsync(reservation, released, hold: false, cancellationToken);

        return Result.Success();
    }

    public async Task<StockReservationSnapshot?> GetReservationAsync(Guid reservationId, CancellationToken cancellationToken)
    {
        var r = await dbContext.StockReservations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == reservationId, cancellationToken);

        return r is null
            ? null
            : new StockReservationSnapshot(r.Id, r.Number, r.ItemId, r.WarehouseId, r.StockLotId, r.LocationId, r.Quantity, r.RemainingQuantity, r.Status, r.ExpiresAt);
    }

    /// <summary>
    /// The paired status move that puts quantity into, or takes it out of, the Reserved bucket -- the
    /// same two legs <c>ReservationLedger.PostHoldAsync</c> posts for the Inventory command, written
    /// through the context this port already owns. Total on-hand never changes; only the bucket does.
    /// </summary>
    private async Task PostReservationLegsAsync(StockReservation reservation, decimal quantity, bool hold, CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            return;

        var lotNumber = reservation.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        var (outStatus, inStatus) = hold
            ? (StockStatus.Available, StockStatus.Reserved)
            : (StockStatus.Reserved, StockStatus.Available);

        var reason = hold ? "RESERVATION_HOLD" : "RESERVATION_RELEASE";

        var outLeg = InventoryTransaction.Create(
            InventoryTransactionType.ReservationHold, reservation.ItemId, reservation.WarehouseId, quantity,
            locationId: reservation.LocationId, referenceNumber: reservation.Number, reasonCode: reason,
            lotNumber: lotNumber, stockLotId: reservation.StockLotId, stockStatus: outStatus);
        var inLeg = InventoryTransaction.Create(
            InventoryTransactionType.ReservationRelease, reservation.ItemId, reservation.WarehouseId, quantity,
            locationId: reservation.LocationId, referenceNumber: reservation.Number, reasonCode: reason,
            lotNumber: lotNumber, stockLotId: reservation.StockLotId, stockStatus: inStatus);

        foreach (var transaction in new[] { outLeg, inLeg })
        {
            dbContext.InventoryTransactions.Add(transaction);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        }
    }


    public async Task<Result<StockDisposalHandle>> DisposeAsync(
        StockDisposalRequest request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
        {
            return Result.Failure<StockDisposalHandle>(
                Error.Validation("Stock.InvalidQuantity", "A destroyed quantity must be positive."));
        }

        if (string.IsNullOrWhiteSpace(request.SourceKey))
        {
            return Result.Failure<StockDisposalHandle>(
                Error.Validation("Stock.MissingSourceKey", "A write-off needs an idempotency key: it cannot be undone."));
        }

        // Checked before the lock and before anything is written. A disposal has no reversing entry,
        // so a retry that posted a second one would destroy stock nobody destroyed.
        if (await FindExistingAsync(request.SourceKey, InventoryTransactionType.DisposalOut, cancellationToken) is { } already)
        {
            var existing = await dbContext.DisposalRequests.AsNoTracking()
                .Where(d => d.PostedTransactionId == already)
                .Select(d => new { d.Id, d.Number })
                .FirstOrDefaultAsync(cancellationToken);

            return Result.Success(new StockDisposalHandle(
                already, existing?.Id ?? Guid.Empty, existing?.Number ?? request.SourceKey));
        }

        await concurrencyLock.AcquireAsync(request.ItemId, request.WarehouseId, cancellationToken);

        var onHand = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == request.ItemId
                        && b.WarehouseId == request.WarehouseId
                        && b.StockStatus == request.SourceStockStatus
                        && (request.StockLotId == null || b.StockLotId == request.StockLotId))
            .SumAsync(b => (decimal?)b.QuantityOnHand, cancellationToken) ?? 0m;

        if (onHand < request.Quantity)
        {
            // Not clamped to what is there, unlike a quarantine hold. Destroying less than the batch
            // says would leave the pharmacy record and the ledger disagreeing about what was burned,
            // and the caller has to see that rather than have it rounded away.
            return Result.Failure<StockDisposalHandle>(Error.Conflict(
                "Stock.NothingToDispose",
                $"Only {onHand} of that lot remains in {request.SourceStockStatus} status; {request.Quantity} cannot be destroyed."));
        }

        var lotNumber = request.LotNumber;

        if (lotNumber is null && request.StockLotId is { } lotId)
        {
            lotNumber = await dbContext.StockLots.AsNoTracking()
                .Where(l => l.Id == lotId)
                .Select(l => l.LotNumber)
                .FirstOrDefaultAsync(cancellationToken);
        }

        // Numbered from Inventory’s own DISPOSAL counter, the same one its disposal page uses.
        var number = await documentNumberGenerator.GenerateAsync("DISPOSAL", cancellationToken);

        DisposalRequest disposal;

        try
        {
            // Inventory's own record, created through its own aggregate: a write-off raised from
            // Pharmacy and one raised from the store then look identical in Inventory's reports.
            disposal = DisposalRequest.Create(
                _ => number,
                request.ItemId,
                request.Quantity,
                request.UomId,
                request.WarehouseId,
                request.Reason,
                request.Method,
                request.Justification,
                clock.UtcNow,
                request.SourceStockStatus,
                request.LocationId,
                request.StockLotId,
                lotNumber);

            // Created, submitted and approved in one step, because the approval this stands for has
            // already happened on the caller's side -- a pharmacist authorised the destruction, with
            // a witness where policy demanded one. Inventory still owns the ledger entry.
            disposal.Submit();
            disposal.Approve(request.DisposedByUserId ?? request.WitnessedByUserId, clock.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<StockDisposalHandle>(Error.Validation("Disposal.Invalid", ex.Message));
        }

        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.DisposalOut,
            request.ItemId,
            request.WarehouseId,
            request.Quantity,
            locationId: request.LocationId,
            // The source key is the reference number, which is what makes FindExistingAsync above
            // able to recognise a retry at all.
            referenceNumber: request.SourceKey,
            reasonCode: $"DISPOSAL_{request.Reason.ToString().ToUpperInvariant()}",
            lotNumber: lotNumber,
            stockLotId: request.StockLotId,
            stockStatus: request.SourceStockStatus);

        dbContext.InventoryTransactions.Add(transaction);
        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);

        try
        {
            disposal.MarkDisposed(
                transaction.Id, clock.UtcNow, request.DisposedByUserId, request.WitnessedByUserId, request.CertificateReference);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<StockDisposalHandle>(Error.Validation("Disposal.InvalidEvidence", ex.Message));
        }

        dbContext.DisposalRequests.Add(disposal);

        return Result.Success(new StockDisposalHandle(transaction.Id, disposal.Id, disposal.Number));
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
