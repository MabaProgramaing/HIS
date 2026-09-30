using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.QualityInspections;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record QualityInspectionLineDto(
    Guid Id,
    Guid GoodsReceiptLineId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    string? LotNumber,
    decimal ReceivedQuantity,
    decimal AcceptedQuantity,
    decimal RejectedQuantity,
    decimal DamagedQuantity,
    decimal MissingQuantity,
    decimal ExtraQuantity,
    bool SpecificationVariance,
    bool TemperatureDeviation,
    QualityInspectionLineOutcome Outcome,
    RejectedMaterialDisposition Disposition,
    string? Notes);

public sealed record QualityInspectionDto(
    Guid Id,
    string Number,
    Guid GoodsReceiptId,
    string GoodsReceiptNumber,
    Guid InspectorUserId,
    string? InspectorUserName,
    DateTimeOffset InspectedAt,
    QualityInspectionStatus Status,
    string? Notes,
    decimal TotalAcceptedQuantity,
    decimal TotalRejectedQuantity,
    IReadOnlyList<QualityInspectionLineDto> Lines);

public sealed record QualityInspectionSummaryDto(
    Guid Id,
    string Number,
    Guid GoodsReceiptId,
    string GoodsReceiptNumber,
    DateTimeOffset InspectedAt,
    QualityInspectionStatus Status,
    decimal TotalAcceptedQuantity,
    decimal TotalRejectedQuantity);

/// <summary>A goods receipt still awaiting inspection — the inspector's worklist (spec §6.8).</summary>
public sealed record PendingInspectionDto(
    Guid GoodsReceiptId,
    string Number,
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    string SupplierName,
    string? SupplierArabicName,
    string WarehouseName,
    string? WarehouseArabicName,
    DateTimeOffset ReceivedAt,
    GoodsReceiptStatus Status,
    int UninspectedLineCount,
    decimal PendingQuantity);

public sealed record RecordInspectionLineInput(
    Guid GoodsReceiptLineId,
    decimal AcceptedQuantity,
    decimal RejectedQuantity,
    decimal DamagedQuantity = 0m,
    decimal MissingQuantity = 0m,
    decimal ExtraQuantity = 0m,
    bool SpecificationVariance = false,
    bool TemperatureDeviation = false,
    RejectedMaterialDisposition Disposition = RejectedMaterialDisposition.Pending,
    string? Notes = null);

// ---- Record inspection -----------------------------------------------------------------------

public sealed record RecordQualityInspectionCommand(
    Guid GoodsReceiptId,
    IReadOnlyList<RecordInspectionLineInput> Lines,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:inspect:write";

    public string EntityName => "QualityInspection";

    public Guid DocumentId => GoodsReceiptId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.GoodsReceipt;
}

/// <summary>
/// The quality decision that turns received stock into usable stock, or takes it out of play
/// (spec §6.8, §34). Each inspected batch produces a paired ledger status-move: accepted quantity
/// leaves PendingInspection and enters Available; rejected quantity leaves PendingInspection and
/// enters Quarantine (disposition still open) or Rejected (disposition decided). Missing quantity
/// leaves PendingInspection and enters nothing — it was never physically there, so it is written
/// off rather than moved.
///
/// Runs inside TransactionBehavior's per-command transaction, so the inspection record, the receipt
/// status change, and every ledger leg commit together.
/// </summary>
public sealed class RecordQualityInspectionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService)
    : IRequestHandler<RecordQualityInspectionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RecordQualityInspectionCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } inspectorUserId)
            return Result.Failure<Guid>(Error.Validation("QualityInspection.NoInspector", "An inspection must be recorded by a signed-in user."));

        if (request.Lines.Count == 0)
            return Result.Failure<Guid>(Error.Validation("QualityInspection.NoLines", "An inspection needs at least one line."));

        var goodsReceipt = await dbContext.GoodsReceipts
            .Include(g => g.Lines)
            .FirstOrDefaultAsync(g => g.Id == request.GoodsReceiptId, cancellationToken);

        if (goodsReceipt is null)
            return Result.Failure<Guid>(Error.NotFound("QualityInspection.GoodsReceiptNotFound", $"Goods receipt '{request.GoodsReceiptId}' was not found."));

        if (goodsReceipt.Status is GoodsReceiptStatus.Voided)
            return Result.Failure<Guid>(Error.Conflict("QualityInspection.ReceiptVoided", "A voided goods receipt cannot be inspected."));

        if (goodsReceipt.Status is GoodsReceiptStatus.Inspected)
            return Result.Failure<Guid>(Error.Conflict("QualityInspection.AlreadyInspected", "This goods receipt has already been fully inspected."));

        // Segregation of duties (spec §31.2): the person who took delivery cannot also clear it.
        if (goodsReceipt.ReceivedByUserId == inspectorUserId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "QualityInspection.InspectorIsReceiver",
                "The person who received this delivery cannot also inspect it; a different inspector is required."));
        }

        var receiptLinesById = goodsReceipt.Lines.ToDictionary(l => l.Id);

        if (request.Lines.Any(l => !receiptLinesById.ContainsKey(l.GoodsReceiptLineId)))
            return Result.Failure<Guid>(Error.Validation("QualityInspection.InvalidLine", "One or more lines do not belong to the specified goods receipt."));

        if (request.Lines.Select(l => l.GoodsReceiptLineId).Distinct().Count() != request.Lines.Count)
            return Result.Failure<Guid>(Error.Validation("QualityInspection.DuplicateLine", "The same receipt line appears more than once on this inspection."));

        var alreadyInspectedLineIds = await dbContext.QualityInspectionLines.AsNoTracking()
            .Where(l => receiptLinesById.Keys.Contains(l.GoodsReceiptLineId))
            .Select(l => l.GoodsReceiptLineId)
            .ToListAsync(cancellationToken);

        if (request.Lines.Any(l => alreadyInspectedLineIds.Contains(l.GoodsReceiptLineId)))
            return Result.Failure<Guid>(Error.Conflict("QualityInspection.LineAlreadyInspected", "One or more of these batches has already been inspected."));

        var number = await documentNumberGenerator.GenerateAsync("QI", cancellationToken);

        var inspection = QualityInspection.Create(
            _ => number, goodsReceipt.Id, inspectorUserId, dateTimeProvider.UtcNow, request.Notes);

        foreach (var lineInput in request.Lines)
        {
            var receiptLine = receiptLinesById[lineInput.GoodsReceiptLineId];

            try
            {
                inspection.AddLine(
                    lineInput.GoodsReceiptLineId,
                    receiptLine.ItemId,
                    receiptLine.Quantity,
                    lineInput.AcceptedQuantity,
                    lineInput.RejectedQuantity,
                    lineInput.DamagedQuantity,
                    lineInput.MissingQuantity,
                    lineInput.ExtraQuantity,
                    lineInput.SpecificationVariance,
                    lineInput.TemperatureDeviation,
                    lineInput.Disposition,
                    lineInput.Notes);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("QualityInspection.InvalidLine", ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                return Result.Failure<Guid>(Error.Conflict("QualityInspection.InvalidLine", ex.Message));
            }
        }

        var inspectedLineIds = alreadyInspectedLineIds
            .Concat(request.Lines.Select(l => l.GoodsReceiptLineId))
            .ToHashSet();

        var allReceiptLinesInspected = goodsReceipt.Lines.All(l => inspectedLineIds.Contains(l.Id));

        inspection.Complete(allReceiptLinesInspected, goodsReceipt.PurchaseOrderId);
        goodsReceipt.RecordInspection(allReceiptLinesInspected);

        await unitOfWork.Repository<QualityInspection>().AddAsync(inspection, cancellationToken);
        unitOfWork.Repository<GoodsReceipt>().Update(goodsReceipt);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var line in inspection.Lines.InLockOrder(l => (l.ItemId, goodsReceipt.WarehouseId)))
        {
            var receiptLine = receiptLinesById[line.GoodsReceiptLineId];

            // Locks are taken in the one canonical order (HIS-183): one warehouse here, so the order is by item. Two concurrent callers
            // walking the same lines in different sequences could otherwise each hold the lock the
            // other needs. Transaction-scoped locks are never released mid-loop, so a fixed sequence
            // is all that is required -- the acquisition stays where it was.
            await concurrencyLock.AcquireAsync(line.ItemId, goodsReceipt.WarehouseId, cancellationToken);

            // Everything leaves the PendingInspection bucket in one leg, then re-enters whichever
            // bucket it earned — missing quantity simply does not come back.
            var outboundQuantity = line.AcceptedQuantity + line.RejectedQuantity + line.MissingQuantity;

            await PostAsync(
                InventoryTransactionType.StatusChangeOut, StockStatus.PendingInspection, outboundQuantity,
                line, receiptLine, goodsReceipt, inspection.Number, cancellationToken);

            if (line.AcceptedQuantity > 0)
            {
                await PostAsync(
                    InventoryTransactionType.QuarantineRelease, StockStatus.Available, line.AcceptedQuantity,
                    line, receiptLine, goodsReceipt, inspection.Number, cancellationToken);
            }

            if (line.RejectedQuantity > 0)
            {
                await PostAsync(
                    InventoryTransactionType.StatusChangeIn, line.RejectedIntoStatus, line.RejectedQuantity,
                    line, receiptLine, goodsReceipt, inspection.Number, cancellationToken);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(inspection.Id);
    }

    private async Task PostAsync(
        InventoryTransactionType type,
        StockStatus status,
        decimal quantity,
        QualityInspectionLine line,
        GoodsReceiptLine receiptLine,
        GoodsReceipt goodsReceipt,
        string reference,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            return;

        var transaction = InventoryTransaction.Create(
            type,
            line.ItemId,
            goodsReceipt.WarehouseId,
            quantity,
            locationId: receiptLine.LocationId,
            referenceNumber: reference,
            reasonCode: "QUALITY_INSPECTION",
            lotNumber: receiptLine.LotNumber,
            expiryDate: receiptLine.ExpiryDate,
            stockLotId: receiptLine.StockLotId,
            stockStatus: status);

        await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
    }
}

// ---- Set disposition -------------------------------------------------------------------------

public sealed record SetRejectedDispositionCommand(
    Guid QualityInspectionId,
    Guid LineId,
    RejectedMaterialDisposition Disposition) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:inspect:write";

    public string EntityName => "QualityInspectionLine";

    public string? EntityId => LineId.ToString();

    public Guid DocumentId => QualityInspectionId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.QualityInspection;
}

/// <summary>
/// Decides where already-rejected material goes (spec §6.8). Deliberately does not move stock:
/// quarantined material only leaves the Quarantine bucket when a supplier return ships it or a
/// release puts it back, both of which are their own audited commands.
/// </summary>
public sealed class SetRejectedDispositionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SetRejectedDispositionCommand, Result>
{
    public async Task<Result> Handle(SetRejectedDispositionCommand request, CancellationToken cancellationToken)
    {
        var inspection = await dbContext.QualityInspections
            .Include(q => q.Lines)
            .FirstOrDefaultAsync(q => q.Id == request.QualityInspectionId, cancellationToken);

        if (inspection is null)
            return Result.Failure(Error.NotFound("QualityInspection.NotFound", $"Inspection '{request.QualityInspectionId}' was not found."));

        var line = inspection.Lines.FirstOrDefault(l => l.Id == request.LineId);

        if (line is null)
            return Result.Failure(Error.NotFound("QualityInspection.LineNotFound", "That line was not found on this inspection."));

        try
        {
            line.SetDisposition(request.Disposition);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("QualityInspection.InvalidDisposition", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("QualityInspection.InvalidDisposition", ex.Message));
        }

        unitOfWork.Repository<QualityInspection>().Update(inspection);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries -----------------------------------------------------------------------------------

public sealed record GetQualityInspectionByIdQuery(Guid Id) : IQuery<Result<QualityInspectionDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:inspect:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetQualityInspectionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetQualityInspectionByIdQuery, Result<QualityInspectionDto>>
{
    public async Task<Result<QualityInspectionDto>> Handle(GetQualityInspectionByIdQuery request, CancellationToken cancellationToken)
    {
        var inspection = await dbContext.QualityInspections.AsNoTracking()
            .Where(q => q.Id == request.Id)
            .Where(q => request.FacilityId == null || dbContext.GoodsReceipts.Any(g => g.Id == q.GoodsReceiptId && FacilityScope.WarehouseIds(dbContext, request.FacilityId.Value).Contains(g.WarehouseId)))
            .Select(q => new
            {
                q.Id,
                q.Number,
                q.GoodsReceiptId,
                q.InspectorUserId,
                q.InspectedAt,
                q.Status,
                q.Notes,
                Lines = q.Lines.Select(l => new
                {
                    l.Id,
                    l.GoodsReceiptLineId,
                    l.ItemId,
                    l.ReceivedQuantity,
                    l.AcceptedQuantity,
                    l.RejectedQuantity,
                    l.DamagedQuantity,
                    l.MissingQuantity,
                    l.ExtraQuantity,
                    l.SpecificationVariance,
                    l.TemperatureDeviation,
                    l.Outcome,
                    l.Disposition,
                    l.Notes,
                }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (inspection is null)
            return Result.Failure<QualityInspectionDto>(Error.NotFound("QualityInspection.NotFound", $"Inspection '{request.Id}' was not found."));

        var goodsReceiptNumber = await dbContext.GoodsReceipts.AsNoTracking()
            .Where(g => g.Id == inspection.GoodsReceiptId)
            .Select(g => g.Number)
            .FirstAsync(cancellationToken);

        var itemIds = inspection.Lines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var receiptLineIds = inspection.Lines.Select(l => l.GoodsReceiptLineId).ToList();

        var lotNumbers = await dbContext.GoodsReceiptLines.AsNoTracking()
            .Where(l => receiptLineIds.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber })
            .ToDictionaryAsync(l => l.Id, l => l.LotNumber, cancellationToken);

        var inspectorUserName = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.Id == inspection.InspectorUserId)
            .Select(u => u.Username)
            .FirstOrDefaultAsync(cancellationToken);

        var lineDtos = inspection.Lines
            .Select(l => new QualityInspectionLineDto(
                l.Id, l.GoodsReceiptLineId, l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, items[l.ItemId].ArabicName,
                lotNumbers.GetValueOrDefault(l.GoodsReceiptLineId), l.ReceivedQuantity, l.AcceptedQuantity, l.RejectedQuantity,
                l.DamagedQuantity, l.MissingQuantity, l.ExtraQuantity, l.SpecificationVariance, l.TemperatureDeviation,
                l.Outcome, l.Disposition, l.Notes))
            .ToList();

        return Result.Success(new QualityInspectionDto(
            inspection.Id, inspection.Number, inspection.GoodsReceiptId, goodsReceiptNumber,
            inspection.InspectorUserId, inspectorUserName, inspection.InspectedAt, inspection.Status, inspection.Notes,
            lineDtos.Sum(l => l.AcceptedQuantity), lineDtos.Sum(l => l.RejectedQuantity), lineDtos));
    }
}

public sealed record ListQualityInspectionsQuery(string? Search, Guid? AfterId, int PageSize = 20, Guid? GoodsReceiptId = null)
    : IQuery<Result<CursorPagedResult<QualityInspectionSummaryDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:inspect:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListQualityInspectionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListQualityInspectionsQuery, Result<CursorPagedResult<QualityInspectionSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<QualityInspectionSummaryDto>>> Handle(
        ListQualityInspectionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.QualityInspections.AsNoTracking();
        // An inspection sits under its receipt, and the receipt names the warehouse.
        if (request.FacilityId is { } facilityId)
        {
            var facilityWarehouseIds = FacilityScope.WarehouseIds(dbContext, facilityId);
            query = query.Where(q => dbContext.GoodsReceipts.Any(g => g.Id == q.GoodsReceiptId && facilityWarehouseIds.Contains(g.WarehouseId)));
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(q => q.Number.Contains(search));
        }

        if (request.GoodsReceiptId is { } goodsReceiptId)
            query = query.Where(q => q.GoodsReceiptId == goodsReceiptId);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(q => q.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var inspections = await query
            .OrderByDescending(q => q.Id)
            .Take(pageSize + 1)
            .Join(dbContext.GoodsReceipts.AsNoTracking(), q => q.GoodsReceiptId, g => g.Id, (q, g) => new QualityInspectionSummaryDto(
                q.Id, q.Number, g.Id, g.Number, q.InspectedAt, q.Status,
                q.Lines.Sum(l => l.AcceptedQuantity), q.Lines.Sum(l => l.RejectedQuantity)))
            .ToListAsync(cancellationToken);

        var hasMore = inspections.Count > pageSize;
        var pageItems = hasMore ? inspections.Take(pageSize).ToList() : inspections;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<QualityInspectionSummaryDto>(pageItems, nextCursor, totalCount));
    }
}

/// <summary>The inspector worklist: receipts with batches still awaiting a decision (spec §6.8).</summary>
public sealed record ListPendingInspectionsQuery(Guid? WarehouseId = null)
    : IQuery<Result<IReadOnlyList<PendingInspectionDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:inspect:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListPendingInspectionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPendingInspectionsQuery, Result<IReadOnlyList<PendingInspectionDto>>>
{
    public async Task<Result<IReadOnlyList<PendingInspectionDto>>> Handle(
        ListPendingInspectionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.GoodsReceipts.AsNoTracking()
            .Where(g => g.Status == GoodsReceiptStatus.PendingInspection || g.Status == GoodsReceiptStatus.PartiallyInspected);
        query = query.InFacility(dbContext, request.FacilityId, g => g.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(g => g.WarehouseId == warehouseId);

        // Ordered client-side: SQLite cannot ORDER BY a DateTimeOffset, and the worklist is a
        // bounded set (only receipts still awaiting inspection), so materializing first is cheap.
        var receipts = await query
            .Select(g => new
            {
                g.Id,
                g.Number,
                g.PurchaseOrderId,
                g.WarehouseId,
                g.ReceivedAt,
                g.Status,
                Lines = g.Lines.Select(l => new { l.Id, l.Quantity }).ToList(),
            })
            .ToListAsync(cancellationToken);

        if (receipts.Count == 0)
            return Result.Success<IReadOnlyList<PendingInspectionDto>>([]);

        var allLineIds = receipts.SelectMany(r => r.Lines.Select(l => l.Id)).ToList();

        var inspectedLineIds = await dbContext.QualityInspectionLines.AsNoTracking()
            .Where(l => allLineIds.Contains(l.GoodsReceiptLineId))
            .Select(l => l.GoodsReceiptLineId)
            .ToListAsync(cancellationToken);

        var inspected = inspectedLineIds.ToHashSet();

        var purchaseOrderIds = receipts.Select(r => r.PurchaseOrderId).Distinct().ToList();

        var purchaseOrders = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => purchaseOrderIds.Contains(p.Id))
            .Select(p => new { p.Id, p.Number, p.SupplierId })
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var supplierIds = purchaseOrders.Values.Select(p => p.SupplierId).Distinct().ToList();

        var suppliers = await dbContext.Suppliers.AsNoTracking()
            .Where(s => supplierIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Name, s.ArabicName })
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var warehouseIds = receipts.Select(r => r.WarehouseId).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var results = receipts
            .Select(r =>
            {
                var uninspected = r.Lines.Where(l => !inspected.Contains(l.Id)).ToList();
                var purchaseOrder = purchaseOrders[r.PurchaseOrderId];
                var supplier = suppliers[purchaseOrder.SupplierId];
                var warehouse = warehouses[r.WarehouseId];

                return new PendingInspectionDto(
                    r.Id, r.Number, purchaseOrder.Id, purchaseOrder.Number,
                    supplier.Name, supplier.ArabicName, warehouse.Name, warehouse.ArabicName,
                    r.ReceivedAt, r.Status, uninspected.Count, uninspected.Sum(l => l.Quantity));
            })
            // A PartiallyInspected receipt whose remaining batches were all cleared has nothing left
            // to show an inspector, even though its header status has not caught up yet.
            .Where(r => r.UninspectedLineCount > 0)
            .OrderBy(r => r.ReceivedAt)
            .ToList();

        return Result.Success<IReadOnlyList<PendingInspectionDto>>(results);
    }
}
