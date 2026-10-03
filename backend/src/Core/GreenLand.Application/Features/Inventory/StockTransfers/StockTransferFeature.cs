using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.StockTransfers;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record StockTransferLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal Quantity,
    decimal DispatchedQuantity,
    decimal ReceivedQuantity,
    decimal VarianceQuantity,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    bool HasDiscrepancy,
    TransferDiscrepancyResolution DiscrepancyResolution,
    string? DiscrepancyNote);

public sealed record StockTransferDto(
    Guid Id,
    string Number,
    Guid SourceWarehouseId,
    string SourceWarehouseName,
    string? SourceWarehouseArabicName,
    Guid DestinationWarehouseId,
    string DestinationWarehouseName,
    string? DestinationWarehouseArabicName,
    StockTransferStatus Status,
    Guid? DepartmentRequisitionId,
    string? DepartmentRequisitionNumber,
    string? ReferenceNumber,
    Guid? DispatchedByUserId,
    string? DispatchedByUserName,
    DateTimeOffset? DispatchedAt,
    Guid? ReceivedByUserId,
    string? ReceivedByUserName,
    DateTimeOffset? ReceivedAt,
    string? Notes,
    decimal TotalDispatchedQuantity,
    decimal TotalReceivedQuantity,
    decimal TotalVarianceQuantity,
    bool HasDiscrepancy,
    DateTimeOffset CreatedAt,
    IReadOnlyList<StockTransferLineDto> Lines);

public sealed record StockTransferSummaryDto(
    Guid Id,
    string Number,
    string SourceWarehouseName,
    string? SourceWarehouseArabicName,
    string DestinationWarehouseName,
    string? DestinationWarehouseArabicName,
    StockTransferStatus Status,
    decimal TotalDispatchedQuantity,
    decimal TotalVarianceQuantity,
    bool HasDiscrepancy,
    DateTimeOffset CreatedAt);

public sealed record CreateStockTransferLineInput(
    Guid ItemId,
    decimal Quantity,
    Guid? StockLotId = null,
    Guid? SourceLocationId = null,
    Guid? DestinationLocationId = null);

// ---- Create ------------------------------------------------------------------------------------

public sealed record CreateStockTransferCommand(
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    IReadOnlyList<CreateStockTransferLineInput> Lines,
    Guid? DepartmentRequisitionId = null,
    string? ReferenceNumber = null,
    string? Notes = null,
    bool SubmitImmediately = true) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:transfers:write";

    public string EntityName => "StockTransfer";

    public IEnumerable<Guid?> WarehouseIds => [SourceWarehouseId, DestinationWarehouseId];
}

/// <summary>
/// Drafts a multi-step transfer (spec §15). Nothing moves here — the stock leaves on dispatch and
/// arrives on receipt, which is the whole reason this exists alongside the one-step quick transfer.
/// </summary>
public sealed class CreateStockTransferCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService)
    : IRequestHandler<CreateStockTransferCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateStockTransferCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
            return Result.Failure<Guid>(Error.Validation("StockTransfer.NoLines", "A transfer needs at least one line."));

        var warehouseIds = new[] { request.SourceWarehouseId, request.DestinationWarehouseId };

        var knownWarehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .CountAsync(cancellationToken);

        if (knownWarehouses != warehouseIds.Distinct().Count())
            return Result.Failure<Guid>(Error.Validation("StockTransfer.InvalidWarehouse", "One or more specified warehouses do not exist."));

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();

        var knownItems = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .CountAsync(cancellationToken);

        if (knownItems != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("StockTransfer.InvalidItem", "One or more specified items do not exist."));

        var lotNumbers = await LotNumberLookup.ForAsync(dbContext, request.Lines.Select(l => l.StockLotId), cancellationToken);

        var number = await documentNumberGenerator.GenerateAsync("STR", cancellationToken);

        StockTransfer transfer;

        try
        {
            transfer = StockTransfer.Create(
                _ => number, request.SourceWarehouseId, request.DestinationWarehouseId,
                request.DepartmentRequisitionId, request.ReferenceNumber, currentUserService.UserId, request.Notes);

            foreach (var line in request.Lines)
            {
                transfer.AddLine(
                    line.ItemId, line.Quantity, line.StockLotId,
                    line.StockLotId is { } lotId ? lotNumbers.GetValueOrDefault(lotId) : null,
                    expiryDate: null, line.SourceLocationId, line.DestinationLocationId);
            }

            if (request.SubmitImmediately)
                transfer.Submit();
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("StockTransfer.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("StockTransfer.Invalid", ex.Message));
        }

        await unitOfWork.Repository<StockTransfer>().AddAsync(transfer, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(transfer.Id);
    }
}

internal static class LotNumberLookup
{
    internal static async Task<Dictionary<Guid, string>> ForAsync(
        IApplicationDbContext dbContext, IEnumerable<Guid?> stockLotIds, CancellationToken cancellationToken)
    {
        var ids = stockLotIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();

        if (ids.Count == 0)
            return [];

        return await dbContext.StockLots.AsNoTracking()
            .Where(l => ids.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber })
            .ToDictionaryAsync(l => l.Id, l => l.LotNumber, cancellationToken);
    }
}

// ---- Approve -------------------------------------------------------------------------------------

public sealed record ApproveStockTransferCommand(Guid Id, bool Approved)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:transfers:approve";

    public string EntityName => "StockTransfer";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockTransfer;
}

public sealed class ApproveStockTransferCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ApproveStockTransferCommand, Result>
{
    public async Task<Result> Handle(ApproveStockTransferCommand request, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.StockTransfers.FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transfer is null)
            return Result.Failure(Error.NotFound("StockTransfer.NotFound", $"Transfer '{request.Id}' was not found."));

        try
        {
            transfer.RecordApprovalOutcome(request.Approved);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("StockTransfer.CannotApprove", ex.Message));
        }

        unitOfWork.Repository<StockTransfer>().Update(transfer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Dispatch ------------------------------------------------------------------------------------

public sealed record DispatchLineInput(Guid LineId, decimal Quantity);

public sealed record DispatchStockTransferCommand(Guid Id, IReadOnlyList<DispatchLineInput> Lines)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:transfers:write";

    public string EntityName => "StockTransfer";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockTransfer;
}

/// <summary>
/// Sends the stock (spec §15). Quantity leaves the source's Available and enters
/// <see cref="StockStatus.InTransit"/> at the destination, which belongs to neither store's usable
/// balance — that is what stops in-flight stock being issued twice or quietly disappearing.
/// Split shipments are supported: dispatching less than the line's quantity leaves the remainder to
/// go on a later run.
/// </summary>
public sealed class DispatchStockTransferCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    ICurrentUserService currentUserService)
    : IRequestHandler<DispatchStockTransferCommand, Result>
{
    public async Task<Result> Handle(DispatchStockTransferCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } dispatchedByUserId)
            return Result.Failure(Error.Validation("StockTransfer.NoDispatcher", "A dispatch must be recorded by a signed-in user."));

        if (request.Lines.Count == 0)
            return Result.Failure(Error.Validation("StockTransfer.NothingToDispatch", "Specify at least one line to dispatch."));

        var transfer = await dbContext.StockTransfers
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transfer is null)
            return Result.Failure(Error.NotFound("StockTransfer.NotFound", $"Transfer '{request.Id}' was not found."));

        var linesById = transfer.Lines.ToDictionary(l => l.Id);

        if (request.Lines.Any(l => !linesById.ContainsKey(l.LineId)))
            return Result.Failure(Error.Validation("StockTransfer.InvalidLine", "One or more lines do not belong to this transfer."));

        // Verify every line can actually ship before moving any of them: a half-dispatched transfer
        // would leave the document and the ledger disagreeing about what left the building.
        // THE ONE THAT MATTERS MOST OF THE NINE: this loop walked request.Lines, so the acquisition
        // order was whatever order the CLIENT submitted them in. Two users dispatching the same transfer
        // lines in different sequences could each hold the lock the other was waiting for -- no load
        // spike or unlucky query plan required, just two people doing an ordinary thing in a different
        // order. That is the same defect HIS-162 found in the goods-receipt path (HIS-183).
        foreach (var input in request.Lines.InLockOrder(i => (linesById[i.LineId].ItemId, transfer.SourceWarehouseId)))
        {
            var line = linesById[input.LineId];

            await concurrencyLock.AcquireAsync(line.ItemId, transfer.SourceWarehouseId, cancellationToken);

            var available = await dbContext.StockBalances.AsNoTracking()
                .Where(b => b.ItemId == line.ItemId
                            && b.WarehouseId == transfer.SourceWarehouseId
                            && b.StockLotId == line.StockLotId
                            && b.StockStatus == StockStatus.Available)
                .SumAsync(b => b.QuantityOnHand, cancellationToken);

            if (available < input.Quantity)
            {
                var itemCode = await dbContext.Items.AsNoTracking()
                    .Where(i => i.Id == line.ItemId).Select(i => i.Code).FirstAsync(cancellationToken);

                return Result.Failure(Error.Conflict(
                    "StockTransfer.InsufficientStock",
                    $"Cannot dispatch {input.Quantity} of {itemCode}; only {available} is available at the source."));
            }
        }

        try
        {
            foreach (var input in request.Lines)
                transfer.RecordDispatch(input.LineId, input.Quantity);

            transfer.MarkDispatched(dispatchedByUserId, dateTimeProvider.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("StockTransfer.InvalidDispatch", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("StockTransfer.CannotDispatch", ex.Message));
        }

        unitOfWork.Repository<StockTransfer>().Update(transfer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var input in request.Lines)
        {
            var line = linesById[input.LineId];

            var outLeg = InventoryTransaction.Create(
                InventoryTransactionType.TransferInTransitOut,
                line.ItemId, transfer.SourceWarehouseId, input.Quantity,
                locationId: line.SourceLocationId,
                referenceNumber: transfer.Number,
                reasonCode: "TRANSFER_DISPATCH",
                lotNumber: line.LotNumber,
                expiryDate: line.ExpiryDate,
                destinationWarehouseId: transfer.DestinationWarehouseId,
                stockLotId: line.StockLotId,
                stockStatus: StockStatus.Available);

            var inTransitLeg = InventoryTransaction.Create(
                InventoryTransactionType.TransferIn,
                line.ItemId, transfer.DestinationWarehouseId, input.Quantity,
                referenceNumber: transfer.Number,
                reasonCode: "TRANSFER_DISPATCH",
                lotNumber: line.LotNumber,
                expiryDate: line.ExpiryDate,
                stockLotId: line.StockLotId,
                stockStatus: StockStatus.InTransit);

            foreach (var transaction in new[] { outLeg, inTransitLeg })
            {
                await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
                await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            }

            // Dispatch relieves the source at its average and carries that cost into the in-transit
            // bucket at the destination -- no new purchase cost is created by moving stock (spec §25.2).
            var dispatchedCurrency = await InventoryCostProjector.CurrencyOfAsync(dbContext, outLeg.ItemId, outLeg.WarehouseId, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, outLeg, cancellationToken);
            if (outLeg.UnitCost is { } dispatchedCost)
                await InventoryCostProjector.AbsorbAsync(dbContext, inTransitLeg, dispatchedCost, dispatchedCurrency, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Receive --------------------------------------------------------------------------------------

public sealed record ReceiveLineInput(Guid LineId, decimal Quantity);

public sealed record ReceiveStockTransferCommand(Guid Id, IReadOnlyList<ReceiveLineInput> Lines)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:transfers:receive";

    public string EntityName => "StockTransfer";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockTransfer;
}

/// <summary>
/// The destination counts what arrived (spec §15.3). Received quantity moves from in-transit into
/// Available; anything dispatched but not received stays in transit as a recorded variance rather
/// than being written off, because stock that left one store and did not reach another is a loss
/// somebody has to account for.
/// </summary>
public sealed class ReceiveStockTransferCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    ICurrentUserService currentUserService)
    : IRequestHandler<ReceiveStockTransferCommand, Result>
{
    public async Task<Result> Handle(ReceiveStockTransferCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } receivedByUserId)
            return Result.Failure(Error.Validation("StockTransfer.NoReceiver", "A receipt must be confirmed by a signed-in user."));

        var transfer = await dbContext.StockTransfers
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transfer is null)
            return Result.Failure(Error.NotFound("StockTransfer.NotFound", $"Transfer '{request.Id}' was not found."));

        var linesById = transfer.Lines.ToDictionary(l => l.Id);

        if (request.Lines.Any(l => !linesById.ContainsKey(l.LineId)))
            return Result.Failure(Error.Validation("StockTransfer.InvalidLine", "One or more lines do not belong to this transfer."));

        try
        {
            foreach (var input in request.Lines)
                transfer.RecordReceipt(input.LineId, input.Quantity);

            transfer.ConfirmReceipt(receivedByUserId, dateTimeProvider.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("StockTransfer.InvalidReceipt", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("StockTransfer.CannotReceive", ex.Message));
        }

        unitOfWork.Repository<StockTransfer>().Update(transfer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // Client-submitted order again, on the receiving leg (HIS-183).
        foreach (var input in request.Lines.InLockOrder(i => (linesById[i.LineId].ItemId, transfer.DestinationWarehouseId)))
        {
            var line = linesById[input.LineId];

            await concurrencyLock.AcquireAsync(line.ItemId, transfer.DestinationWarehouseId, cancellationToken);

            var outOfTransit = InventoryTransaction.Create(
                InventoryTransactionType.StatusChangeOut,
                line.ItemId, transfer.DestinationWarehouseId, input.Quantity,
                referenceNumber: transfer.Number,
                reasonCode: "TRANSFER_RECEIPT",
                lotNumber: line.LotNumber,
                expiryDate: line.ExpiryDate,
                stockLotId: line.StockLotId,
                stockStatus: StockStatus.InTransit);

            var intoAvailable = InventoryTransaction.Create(
                InventoryTransactionType.StatusChangeIn,
                line.ItemId, transfer.DestinationWarehouseId, input.Quantity,
                locationId: line.DestinationLocationId,
                referenceNumber: transfer.Number,
                reasonCode: "TRANSFER_RECEIPT",
                lotNumber: line.LotNumber,
                expiryDate: line.ExpiryDate,
                stockLotId: line.StockLotId,
                stockStatus: StockStatus.Available);

            foreach (var transaction in new[] { outOfTransit, intoAvailable })
            {
                await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
                await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            }

            // Receiving only moves the quantity from in-transit into available within the same
            // warehouse. The cost already arrived on dispatch, so re-costing here would double it.
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Resolve discrepancy ----------------------------------------------------------------------------

public sealed record ResolveTransferDiscrepancyCommand(
    Guid Id, Guid LineId, TransferDiscrepancyResolution Resolution, string? Note)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:transfers:write";

    public string EntityName => "StockTransferLine";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockTransfer;
}

/// <summary>
/// Settles a variance (spec §15.3). Writing off or accepting a shortage clears the in-transit
/// quantity that never arrived — leaving it there would show phantom stock at the destination
/// forever.
/// </summary>
public sealed class ResolveTransferDiscrepancyCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<ResolveTransferDiscrepancyCommand, Result>
{
    public async Task<Result> Handle(ResolveTransferDiscrepancyCommand request, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.StockTransfers
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transfer is null)
            return Result.Failure(Error.NotFound("StockTransfer.NotFound", $"Transfer '{request.Id}' was not found."));

        var line = transfer.Lines.FirstOrDefault(l => l.Id == request.LineId);

        if (line is null)
            return Result.Failure(Error.NotFound("StockTransfer.LineNotFound", "That line is not on this transfer."));

        var variance = line.VarianceQuantity;

        try
        {
            transfer.ResolveDiscrepancy(request.LineId, request.Resolution, request.Note);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("StockTransfer.InvalidResolution", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("StockTransfer.CannotResolve", ex.Message));
        }

        unitOfWork.Repository<StockTransfer>().Update(transfer);

        // A shortage that is accepted or written off never arrived: clear the stranded in-transit
        // quantity so the destination stops showing stock it does not have. "Found in transit" and
        // "under investigation" leave it where it is, because the goods may still turn up.
        var clearsInTransit = request.Resolution
            is TransferDiscrepancyResolution.AcceptedShortage
            or TransferDiscrepancyResolution.WrittenOff
            or TransferDiscrepancyResolution.ReturnedToSource;

        if (variance > 0 && clearsInTransit)
        {
            await concurrencyLock.AcquireAsync(line.ItemId, transfer.DestinationWarehouseId, cancellationToken);

            var writeOff = InventoryTransaction.Create(
                InventoryTransactionType.StatusChangeOut,
                line.ItemId, transfer.DestinationWarehouseId, variance,
                referenceNumber: transfer.Number,
                reasonCode: $"TRANSFER_{request.Resolution.ToString().ToUpperInvariant()}",
                lotNumber: line.LotNumber,
                expiryDate: line.ExpiryDate,
                stockLotId: line.StockLotId,
                stockStatus: StockStatus.InTransit);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(writeOff, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, writeOff, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, writeOff, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Close ------------------------------------------------------------------------------------------

public sealed record CloseStockTransferCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:transfers:write";

    public string EntityName => "StockTransfer";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockTransfer;
}

public sealed class CloseStockTransferCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CloseStockTransferCommand, Result>
{
    public async Task<Result> Handle(CloseStockTransferCommand request, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.StockTransfers
            .Include(t => t.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.Id, cancellationToken);

        if (transfer is null)
            return Result.Failure(Error.NotFound("StockTransfer.NotFound", $"Transfer '{request.Id}' was not found."));

        try
        {
            transfer.Close();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("StockTransfer.CannotClose", ex.Message));
        }

        unitOfWork.Repository<StockTransfer>().Update(transfer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries -----------------------------------------------------------------------------------------

public sealed record GetStockTransferByIdQuery(Guid Id) : IQuery<Result<StockTransferDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:transfers:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetStockTransferByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStockTransferByIdQuery, Result<StockTransferDto>>
{
    public async Task<Result<StockTransferDto>> Handle(GetStockTransferByIdQuery request, CancellationToken cancellationToken)
    {
        var transfer = await dbContext.StockTransfers.AsNoTracking()
            .Where(t => t.Id == request.Id)
            .InFacility(dbContext, request.FacilityId, t => t.SourceWarehouseId, t => t.DestinationWarehouseId)
            .Select(t => new
            {
                t.Id,
                t.Number,
                t.SourceWarehouseId,
                t.DestinationWarehouseId,
                t.Status,
                t.DepartmentRequisitionId,
                t.ReferenceNumber,
                t.DispatchedByUserId,
                t.DispatchedAt,
                t.ReceivedByUserId,
                t.ReceivedAt,
                t.Notes,
                t.CreatedAt,
                Lines = t.Lines.Select(l => new
                {
                    l.Id,
                    l.ItemId,
                    l.Quantity,
                    l.DispatchedQuantity,
                    l.ReceivedQuantity,
                    l.StockLotId,
                    l.LotNumber,
                    l.ExpiryDate,
                    l.DiscrepancyResolution,
                    l.DiscrepancyNote,
                }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (transfer is null)
            return Result.Failure<StockTransferDto>(Error.NotFound("StockTransfer.NotFound", $"Transfer '{request.Id}' was not found."));

        var warehouseIds = new[] { transfer.SourceWarehouseId, transfer.DestinationWarehouseId };

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var itemIds = transfer.Lines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var requisitionNumber = transfer.DepartmentRequisitionId is { } requisitionId
            ? await dbContext.DepartmentRequisitions.AsNoTracking().Where(r => r.Id == requisitionId).Select(r => r.Number).FirstOrDefaultAsync(cancellationToken)
            : null;

        var userIds = new[] { transfer.DispatchedByUserId, transfer.ReceivedByUserId }
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();

        var userNames = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Username })
            .ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);

        var lineDtos = transfer.Lines
            .Select(l => new StockTransferLineDto(
                l.Id, l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, items[l.ItemId].ArabicName,
                l.Quantity, l.DispatchedQuantity, l.ReceivedQuantity, l.DispatchedQuantity - l.ReceivedQuantity,
                l.StockLotId, l.LotNumber, l.ExpiryDate,
                l.DispatchedQuantity > 0 && l.DispatchedQuantity != l.ReceivedQuantity,
                l.DiscrepancyResolution, l.DiscrepancyNote))
            .ToList();

        return Result.Success(new StockTransferDto(
            transfer.Id, transfer.Number,
            transfer.SourceWarehouseId, warehouses[transfer.SourceWarehouseId].Name, warehouses[transfer.SourceWarehouseId].ArabicName,
            transfer.DestinationWarehouseId, warehouses[transfer.DestinationWarehouseId].Name, warehouses[transfer.DestinationWarehouseId].ArabicName,
            transfer.Status, transfer.DepartmentRequisitionId, requisitionNumber, transfer.ReferenceNumber,
            transfer.DispatchedByUserId, transfer.DispatchedByUserId is { } d ? userNames.GetValueOrDefault(d) : null,
            transfer.DispatchedAt,
            transfer.ReceivedByUserId, transfer.ReceivedByUserId is { } r ? userNames.GetValueOrDefault(r) : null,
            transfer.ReceivedAt, transfer.Notes,
            lineDtos.Sum(l => l.DispatchedQuantity), lineDtos.Sum(l => l.ReceivedQuantity),
            lineDtos.Sum(l => l.VarianceQuantity), lineDtos.Any(l => l.HasDiscrepancy),
            transfer.CreatedAt, lineDtos));
    }
}

public sealed record ListStockTransfersQuery(
    string? Search,
    Guid? AfterId,
    int PageSize = 20,
    StockTransferStatus? Status = null,
    bool? WithDiscrepanciesOnly = null) : IQuery<Result<CursorPagedResult<StockTransferSummaryDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:transfers:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListStockTransfersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListStockTransfersQuery, Result<CursorPagedResult<StockTransferSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<StockTransferSummaryDto>>> Handle(
        ListStockTransfersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.StockTransfers.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, t => t.SourceWarehouseId, t => t.DestinationWarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(t => t.Number.Contains(search) || (t.ReferenceNumber != null && t.ReferenceNumber.Contains(search)));
        }

        if (request.Status is { } status)
            query = query.Where(t => t.Status == status);

        if (request.WithDiscrepanciesOnly == true)
            query = query.Where(t => t.Lines.Any(l => l.DispatchedQuantity > 0 && l.DispatchedQuantity != l.ReceivedQuantity));

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(t => t.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var rows = await query
            .OrderByDescending(t => t.Id)
            .Take(pageSize + 1)
            .Select(t => new
            {
                t.Id,
                t.Number,
                t.SourceWarehouseId,
                t.DestinationWarehouseId,
                t.Status,
                t.CreatedAt,
                TotalDispatched = t.Lines.Sum(l => l.DispatchedQuantity),
                TotalVariance = t.Lines.Sum(l => l.DispatchedQuantity - l.ReceivedQuantity),
                HasDiscrepancy = t.Lines.Any(l => l.DispatchedQuantity > 0 && l.DispatchedQuantity != l.ReceivedQuantity),
            })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;

        var warehouseIds = pageRows.SelectMany(r => new[] { r.SourceWarehouseId, r.DestinationWarehouseId }).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var dtos = pageRows
            .Select(r => new StockTransferSummaryDto(
                r.Id, r.Number,
                warehouses[r.SourceWarehouseId].Name, warehouses[r.SourceWarehouseId].ArabicName,
                warehouses[r.DestinationWarehouseId].Name, warehouses[r.DestinationWarehouseId].ArabicName,
                r.Status, r.TotalDispatched, r.TotalVariance, r.HasDiscrepancy, r.CreatedAt))
            .ToList();

        var nextCursor = hasMore ? dtos[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<StockTransferSummaryDto>(dtos, nextCursor, totalCount));
    }
}
