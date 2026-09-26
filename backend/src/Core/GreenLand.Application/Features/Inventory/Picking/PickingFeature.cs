using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Picking;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record PickLineDto(
    Guid Id,
    Guid DepartmentRequisitionLineId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal RequestedQuantity,
    decimal PickedQuantity,
    Guid? SuggestedStockLotId,
    string? SuggestedLotNumber,
    DateOnly? SuggestedExpiryDate,
    Guid? PickedStockLotId,
    string? PickedLotNumber,
    DateOnly? PickedExpiryDate,
    bool IsLotOverride,
    string? OverrideReason,
    string? UnavailableReason,
    PickLineStatus Status);

public sealed record PickListDto(
    Guid Id,
    string Number,
    Guid DepartmentRequisitionId,
    string DepartmentRequisitionNumber,
    Guid SupplyingWarehouseId,
    string SupplyingWarehouseName,
    string? SupplyingWarehouseArabicName,
    PickListStatus Status,
    Guid? AssignedPickerUserId,
    string? AssignedPickerUserName,
    DateTimeOffset? CompletedAt,
    string? Notes,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PickLineDto> Lines);

public sealed record PickListSummaryDto(
    Guid Id,
    string Number,
    Guid DepartmentRequisitionId,
    string DepartmentRequisitionNumber,
    string SupplyingWarehouseName,
    string? SupplyingWarehouseArabicName,
    PickListStatus Status,
    int LineCount,
    int PendingLineCount,
    DateTimeOffset CreatedAt);

// ---- Generate pick list ---------------------------------------------------------------------------

public sealed record GeneratePickListCommand(Guid DepartmentRequisitionId, Guid? AssignedPickerUserId = null)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:picking:write";

    public string EntityName => "PickList";

    public Guid DocumentId => DepartmentRequisitionId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DepartmentRequisition;
}

/// <summary>
/// Turns an approved requisition into physical picking work (spec §17), suggesting a batch per line.
/// Generating the list does not move or reserve stock — it is instruction, not commitment; the stock
/// leaves when the pick is confirmed and issued.
/// </summary>
public sealed class GeneratePickListCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDocumentNumberGenerator documentNumberGenerator,
    IPickLotSuggestionService suggestionService)
    : IRequestHandler<GeneratePickListCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(GeneratePickListCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.DepartmentRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.DepartmentRequisitionId, cancellationToken);

        if (requisition is null)
            return Result.Failure<Guid>(Error.NotFound("PickList.RequisitionNotFound", $"Requisition '{request.DepartmentRequisitionId}' was not found."));

        if (requisition.Status != DepartmentRequisitionStatus.Approved)
            return Result.Failure<Guid>(Error.Conflict("PickList.RequisitionNotApproved", $"Cannot pick a requisition in {requisition.Status} status."));

        var openLines = requisition.Lines.Where(l => l.OutstandingQuantity > 0).ToList();

        if (openLines.Count == 0)
            return Result.Failure<Guid>(Error.Conflict("PickList.NothingOutstanding", "This requisition has nothing left to pick."));

        var number = await documentNumberGenerator.GenerateAsync("PCK", cancellationToken);

        var pickList = PickList.Create(
            _ => number, requisition.Id, requisition.SupplyingWarehouseId, request.AssignedPickerUserId);

        foreach (var line in openLines)
        {
            // Resolved per item, because picking strategy and minimum shelf life are configured by
            // item category, not once for the whole requisition.
            var suggestion = await suggestionService.SuggestAsync(
                line.ItemId, requisition.SupplyingWarehouseId, line.OutstandingQuantity,
                cancellationToken: cancellationToken);

            var best = suggestion.Lots.FirstOrDefault();

            pickList.AddLine(
                line.Id, line.ItemId, line.OutstandingQuantity,
                best?.StockLotId, best?.LotNumber, best?.ExpiryDate, best?.LocationId);
        }

        requisition.StartPicking();

        await unitOfWork.Repository<PickList>().AddAsync(pickList, cancellationToken);
        unitOfWork.Repository<DepartmentRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(pickList.Id);
    }
}

// ---- Confirm a pick ---------------------------------------------------------------------------------

public sealed record ConfirmPickCommand(
    Guid PickListId,
    Guid LineId,
    decimal PickedQuantity,
    Guid? PickedStockLotId = null,
    string? PickedLotNumber = null,
    DateOnly? PickedExpiryDate = null,
    Guid? PickedLocationId = null,
    string? OverrideReason = null) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:picking:write";

    public string EntityName => "PickLine";

    public string? EntityId => LineId.ToString();

    public Guid DocumentId => PickListId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PickList;
}

/// <summary>
/// Records what the picker actually took (spec §17.1, §17.2). Overriding the suggested lot needs both
/// a reason and the <c>inventory:picking:override</c> permission: a reason alone documents the
/// deviation, but only the permission decides who is allowed to make it in the first place.
///
/// The picked batch is re-checked against the same eligibility rules the suggestion used, because a
/// picker naming a lot directly must not be able to route around them — an expired or recalled batch
/// is refused here even though nothing suggested it.
/// </summary>
public sealed class ConfirmPickCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<ConfirmPickCommand, Result>
{
    public async Task<Result> Handle(ConfirmPickCommand request, CancellationToken cancellationToken)
    {
        var pickList = await dbContext.PickLists
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PickListId, cancellationToken);

        if (pickList is null)
            return Result.Failure(Error.NotFound("PickList.NotFound", $"Pick list '{request.PickListId}' was not found."));

        var line = pickList.Lines.FirstOrDefault(l => l.Id == request.LineId);

        if (line is null)
            return Result.Failure(Error.NotFound("PickList.LineNotFound", "That line is not on this pick list."));

        var isOverride = line.SuggestedStockLotId is not null
                         && request.PickedStockLotId is not null
                         && line.SuggestedStockLotId != request.PickedStockLotId;

        if (isOverride && string.IsNullOrWhiteSpace(request.OverrideReason))
        {
            return Result.Failure(Error.Validation(
                "PickList.OverrideReasonRequired",
                "Picking a lot other than the suggested one requires a reason."));
        }

        if (isOverride && !currentUserService.HasPermission("inventory:picking:override"))
        {
            return Result.Failure(Error.Forbidden(
                "PickList.OverrideNotPermitted",
                "Overriding the suggested lot requires the picking-override permission."));
        }

        if (request.PickedStockLotId is { } pickedLotId)
        {
            var pickedLot = await dbContext.StockLots.AsNoTracking()
                .Where(l => l.Id == pickedLotId)
                .Select(l => new { l.LotNumber, l.ExpiryDate, l.IsRecallBlocked })
                .FirstOrDefaultAsync(cancellationToken);

            if (pickedLot is null)
                return Result.Failure(Error.Validation("PickList.UnknownLot", "The specified lot does not exist."));

            if (pickedLot.IsRecallBlocked)
                return Result.Failure(Error.Conflict("PickList.LotRecallBlocked", "That lot is blocked by a recall and cannot be picked."));

            var today = DateOnly.FromDateTime(dateTimeProvider.UtcNow.UtcDateTime);

            if (pickedLot.ExpiryDate is { } expiry && expiry <= today)
                return Result.Failure(Error.Conflict("PickList.LotExpired", "That lot has expired and cannot be picked."));
        }

        try
        {
            pickList.ConfirmPick(
                request.LineId, request.PickedQuantity, request.PickedStockLotId, request.PickedLotNumber,
                request.PickedExpiryDate, request.PickedLocationId, request.OverrideReason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("PickList.InvalidPick", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PickList.InvalidPick", ex.Message));
        }

        unitOfWork.Repository<PickList>().Update(pickList);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record MarkPickLineUnavailableCommand(Guid PickListId, Guid LineId, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:picking:write";

    public string EntityName => "PickLine";

    public string? EntityId => LineId.ToString();

    public Guid DocumentId => PickListId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PickList;
}

public sealed class MarkPickLineUnavailableCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<MarkPickLineUnavailableCommand, Result>
{
    public async Task<Result> Handle(MarkPickLineUnavailableCommand request, CancellationToken cancellationToken)
    {
        var pickList = await dbContext.PickLists
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PickListId, cancellationToken);

        if (pickList is null)
            return Result.Failure(Error.NotFound("PickList.NotFound", $"Pick list '{request.PickListId}' was not found."));

        try
        {
            pickList.MarkLineUnavailable(request.LineId, request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("PickList.InvalidReason", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PickList.CannotMarkUnavailable", ex.Message));
        }

        unitOfWork.Repository<PickList>().Update(pickList);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Complete pick and issue ---------------------------------------------------------------------

public sealed record CompletePickAndIssueCommand(Guid PickListId)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:picking:issue";

    public string EntityName => "PickList";

    public string? EntityId => PickListId.ToString();

    public Guid DocumentId => PickListId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PickList;
}

/// <summary>
/// Closes the pick and moves the stock (spec §14.2, §15). Each picked line posts a pair of ledger
/// entries: out of the supplying store's Available, and into <see cref="StockStatus.InTransit"/> at
/// the requesting store. In-transit rather than available at the destination is the point — the
/// department has not confirmed the goods yet, so nobody should be able to issue them onward.
///
/// The lot posted is the one the picker actually took, never the suggestion, so the traceability
/// record matches the physical stock on the ward (spec §17.2).
/// </summary>
public sealed class CompletePickAndIssueCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    ICurrentUserService currentUserService)
    : IRequestHandler<CompletePickAndIssueCommand, Result>
{
    public async Task<Result> Handle(CompletePickAndIssueCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } issuedByUserId)
            return Result.Failure(Error.Validation("PickList.NoIssuer", "An issue must be recorded by a signed-in user."));

        var pickList = await dbContext.PickLists
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PickListId, cancellationToken);

        if (pickList is null)
            return Result.Failure(Error.NotFound("PickList.NotFound", $"Pick list '{request.PickListId}' was not found."));

        var requisition = await dbContext.DepartmentRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == pickList.DepartmentRequisitionId, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("PickList.RequisitionNotFound", "The requisition behind this pick list was not found."));

        var pickedLines = pickList.Lines.Where(l => l.PickedQuantity > 0).ToList();

        if (pickedLines.Count == 0)
            return Result.Failure(Error.Conflict("PickList.NothingPicked", "Nothing was picked on this list."));

        // Check every line before moving any of them: a half-issued requisition would leave the
        // paperwork and the ledger telling different stories about what left the store.
        foreach (var line in pickedLines.InLockOrder(l => (l.ItemId, pickList.SupplyingWarehouseId)))
        {
            // Locks are taken in the one canonical order (HIS-183): one warehouse here, so the order is by item. Two concurrent callers
            // walking the same lines in different sequences could otherwise each hold the lock the
            // other needs. Transaction-scoped locks are never released mid-loop, so a fixed sequence
            // is all that is required -- the acquisition stays where it was.
            await concurrencyLock.AcquireAsync(line.ItemId, pickList.SupplyingWarehouseId, cancellationToken);

            var available = await dbContext.StockBalances.AsNoTracking()
                .Where(b => b.ItemId == line.ItemId
                            && b.WarehouseId == pickList.SupplyingWarehouseId
                            && b.StockLotId == line.PickedStockLotId
                            && b.StockStatus == StockStatus.Available)
                .SumAsync(b => b.QuantityOnHand, cancellationToken);

            if (available < line.PickedQuantity)
            {
                var itemCode = await dbContext.Items.AsNoTracking()
                    .Where(i => i.Id == line.ItemId).Select(i => i.Code).FirstAsync(cancellationToken);

                return Result.Failure(Error.Conflict(
                    "PickList.InsufficientStock",
                    $"Cannot issue {line.PickedQuantity} of {itemCode}; only {available} is available in the picked lot."));
            }
        }

        try
        {
            pickList.Complete(dateTimeProvider.UtcNow);

            foreach (var line in pickedLines)
                requisition.RecordIssue(line.DepartmentRequisitionLineId, line.PickedQuantity);

            requisition.MarkIssued(issuedByUserId, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PickList.CannotIssue", ex.Message));
        }

        unitOfWork.Repository<PickList>().Update(pickList);
        unitOfWork.Repository<DepartmentRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var line in pickedLines)
        {
            var outLeg = InventoryTransaction.Create(
                InventoryTransactionType.TransferInTransitOut,
                line.ItemId,
                pickList.SupplyingWarehouseId,
                line.PickedQuantity,
                locationId: line.PickedLocationId,
                referenceNumber: requisition.Number,
                reasonCode: "DEPARTMENT_ISSUE",
                lotNumber: line.PickedLotNumber,
                expiryDate: line.PickedExpiryDate,
                destinationWarehouseId: requisition.RequestingWarehouseId,
                stockLotId: line.PickedStockLotId,
                stockStatus: StockStatus.Available);

            var inTransitLeg = InventoryTransaction.Create(
                InventoryTransactionType.TransferIn,
                line.ItemId,
                requisition.RequestingWarehouseId,
                line.PickedQuantity,
                referenceNumber: requisition.Number,
                reasonCode: "DEPARTMENT_ISSUE",
                lotNumber: line.PickedLotNumber,
                expiryDate: line.PickedExpiryDate,
                stockLotId: line.PickedStockLotId,
                stockStatus: StockStatus.InTransit);

            foreach (var transaction in new[] { outLeg, inTransitLeg })
            {
                await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
                await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
                await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Confirm receipt at the department -------------------------------------------------------------

public sealed record ConfirmRequisitionReceiptCommand(Guid DepartmentRequisitionId)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:transfers:receive";

    public string EntityName => "DepartmentRequisition";

    public string? EntityId => DepartmentRequisitionId.ToString();

    public Guid DocumentId => DepartmentRequisitionId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DepartmentRequisition;
}

/// <summary>
/// The department confirms the goods arrived, which is what finally makes them usable: the in-transit
/// quantity moves into Available at the requesting store. Until this happens the stock belongs to
/// nobody's available balance, which is exactly what stops it being issued twice.
/// </summary>
public sealed class ConfirmRequisitionReceiptCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    ICurrentUserService currentUserService)
    : IRequestHandler<ConfirmRequisitionReceiptCommand, Result>
{
    public async Task<Result> Handle(ConfirmRequisitionReceiptCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } receivedByUserId)
            return Result.Failure(Error.Validation("DepartmentRequisition.NoReceiver", "A receipt must be confirmed by a signed-in user."));

        var requisition = await dbContext.DepartmentRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.DepartmentRequisitionId, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("DepartmentRequisition.NotFound", $"Requisition '{request.DepartmentRequisitionId}' was not found."));

        if (requisition.Status != DepartmentRequisitionStatus.InTransit)
            return Result.Failure(Error.Conflict("DepartmentRequisition.NotInTransit", $"Cannot confirm receipt of a requisition in {requisition.Status} status."));

        var inTransit = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == requisition.RequestingWarehouseId && b.StockStatus == StockStatus.InTransit && b.QuantityOnHand > 0)
            .Select(b => new { b.ItemId, b.StockLotId, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var issuedItemIds = requisition.Lines.Where(l => l.IssuedQuantity > 0).Select(l => l.ItemId).ToHashSet();
        var relevant = inTransit.Where(b => issuedItemIds.Contains(b.ItemId)).ToList();

        try
        {
            requisition.ConfirmReceipt(receivedByUserId, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DepartmentRequisition.CannotConfirmReceipt", ex.Message));
        }

        unitOfWork.Repository<DepartmentRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var lotNumbers = await LotNumbersAsync(dbContext, relevant.Select(b => b.StockLotId), cancellationToken);

        foreach (var balance in relevant.InLockOrder(b => (b.ItemId, requisition.RequestingWarehouseId)))
        {
            // Locks are taken in the one canonical order (HIS-183): one warehouse here, so the order is by item. Two concurrent callers
            // walking the same lines in different sequences could otherwise each hold the lock the
            // other needs. Transaction-scoped locks are never released mid-loop, so a fixed sequence
            // is all that is required -- the acquisition stays where it was.
            await concurrencyLock.AcquireAsync(balance.ItemId, requisition.RequestingWarehouseId, cancellationToken);

            var lotNumber = balance.StockLotId is { } lotId ? lotNumbers.GetValueOrDefault(lotId) : null;

            var outOfTransit = InventoryTransaction.Create(
                InventoryTransactionType.StatusChangeOut,
                balance.ItemId, requisition.RequestingWarehouseId, balance.QuantityOnHand,
                referenceNumber: requisition.Number,
                reasonCode: "DEPARTMENT_RECEIPT",
                lotNumber: lotNumber,
                stockLotId: balance.StockLotId,
                stockStatus: StockStatus.InTransit);

            var intoAvailable = InventoryTransaction.Create(
                InventoryTransactionType.StatusChangeIn,
                balance.ItemId, requisition.RequestingWarehouseId, balance.QuantityOnHand,
                locationId: requisition.DestinationLocationId,
                referenceNumber: requisition.Number,
                reasonCode: "DEPARTMENT_RECEIPT",
                lotNumber: lotNumber,
                stockLotId: balance.StockLotId,
                stockStatus: StockStatus.Available);

            foreach (var transaction in new[] { outOfTransit, intoAvailable })
            {
                await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
                await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
                await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    internal static async Task<Dictionary<Guid, string>> LotNumbersAsync(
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

// ---- Queries -----------------------------------------------------------------------------------------

public sealed record GetPickListByIdQuery(Guid Id) : IQuery<Result<PickListDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:picking:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetPickListByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPickListByIdQuery, Result<PickListDto>>
{
    public async Task<Result<PickListDto>> Handle(GetPickListByIdQuery request, CancellationToken cancellationToken)
    {
        var pickList = await dbContext.PickLists.AsNoTracking()
            .Where(p => p.Id == request.Id)
            .InFacility(dbContext, request.FacilityId, p => p.SupplyingWarehouseId)
            .Select(p => new
            {
                p.Id,
                p.Number,
                p.DepartmentRequisitionId,
                p.SupplyingWarehouseId,
                p.Status,
                p.AssignedPickerUserId,
                p.CompletedAt,
                p.Notes,
                p.CreatedAt,
                Lines = p.Lines.Select(l => new
                {
                    l.Id,
                    l.DepartmentRequisitionLineId,
                    l.ItemId,
                    l.RequestedQuantity,
                    l.PickedQuantity,
                    l.SuggestedStockLotId,
                    l.SuggestedLotNumber,
                    l.SuggestedExpiryDate,
                    l.PickedStockLotId,
                    l.PickedLotNumber,
                    l.PickedExpiryDate,
                    l.OverrideReason,
                    l.UnavailableReason,
                    l.Status,
                }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (pickList is null)
            return Result.Failure<PickListDto>(Error.NotFound("PickList.NotFound", $"Pick list '{request.Id}' was not found."));

        var requisitionNumber = await dbContext.DepartmentRequisitions.AsNoTracking()
            .Where(r => r.Id == pickList.DepartmentRequisitionId)
            .Select(r => r.Number)
            .FirstAsync(cancellationToken);

        var warehouse = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == pickList.SupplyingWarehouseId)
            .Select(w => new { w.Name, w.ArabicName })
            .FirstAsync(cancellationToken);

        var itemIds = pickList.Lines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var pickerName = pickList.AssignedPickerUserId is { } pickerId
            ? await dbContext.AppUsers.AsNoTracking().Where(u => u.Id == pickerId).Select(u => u.Username).FirstOrDefaultAsync(cancellationToken)
            : null;

        var lineDtos = pickList.Lines
            .Select(l => new PickLineDto(
                l.Id, l.DepartmentRequisitionLineId, l.ItemId,
                items[l.ItemId].Code, items[l.ItemId].Name, items[l.ItemId].ArabicName,
                l.RequestedQuantity, l.PickedQuantity,
                l.SuggestedStockLotId, l.SuggestedLotNumber, l.SuggestedExpiryDate,
                l.PickedStockLotId, l.PickedLotNumber, l.PickedExpiryDate,
                l.SuggestedStockLotId is not null && l.PickedStockLotId is not null && l.SuggestedStockLotId != l.PickedStockLotId,
                l.OverrideReason, l.UnavailableReason, l.Status))
            .ToList();

        return Result.Success(new PickListDto(
            pickList.Id, pickList.Number, pickList.DepartmentRequisitionId, requisitionNumber,
            pickList.SupplyingWarehouseId, warehouse.Name, warehouse.ArabicName,
            pickList.Status, pickList.AssignedPickerUserId, pickerName,
            pickList.CompletedAt, pickList.Notes, pickList.CreatedAt, lineDtos));
    }
}

/// <summary>The picking worklist: lists still needing work, oldest first.</summary>
public sealed record ListPickListsQuery(PickListStatus? Status = null, Guid? SupplyingWarehouseId = null)
    : IQuery<Result<IReadOnlyList<PickListSummaryDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:picking:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListPickListsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPickListsQuery, Result<IReadOnlyList<PickListSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<PickListSummaryDto>>> Handle(
        ListPickListsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PickLists.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, p => p.SupplyingWarehouseId);

        if (request.Status is { } status)
            query = query.Where(p => p.Status == status);
        else
            query = query.Where(p => p.Status == PickListStatus.Open || p.Status == PickListStatus.InProgress);

        if (request.SupplyingWarehouseId is { } warehouseId)
            query = query.Where(p => p.SupplyingWarehouseId == warehouseId);

        var rows = await query
            .Select(p => new
            {
                p.Id,
                p.Number,
                p.DepartmentRequisitionId,
                p.SupplyingWarehouseId,
                p.Status,
                p.CreatedAt,
                LineCount = p.Lines.Count,
                PendingLineCount = p.Lines.Count(l => l.Status == PickLineStatus.Pending),
            })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return Result.Success<IReadOnlyList<PickListSummaryDto>>([]);

        var requisitionIds = rows.Select(r => r.DepartmentRequisitionId).Distinct().ToList();

        var requisitionNumbers = await dbContext.DepartmentRequisitions.AsNoTracking()
            .Where(r => requisitionIds.Contains(r.Id))
            .Select(r => new { r.Id, r.Number })
            .ToDictionaryAsync(r => r.Id, r => r.Number, cancellationToken);

        var warehouseIds = rows.Select(r => r.SupplyingWarehouseId).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var dtos = rows
            .Select(r => new PickListSummaryDto(
                r.Id, r.Number, r.DepartmentRequisitionId, requisitionNumbers.GetValueOrDefault(r.DepartmentRequisitionId, string.Empty),
                warehouses[r.SupplyingWarehouseId].Name, warehouses[r.SupplyingWarehouseId].ArabicName,
                r.Status, r.LineCount, r.PendingLineCount, r.CreatedAt))
            // Ordered client-side: SQLite cannot ORDER BY a DateTimeOffset, and the open worklist is
            // a bounded set.
            .OrderBy(r => r.CreatedAt)
            .ToList();

        return Result.Success<IReadOnlyList<PickListSummaryDto>>(dtos);
    }
}
