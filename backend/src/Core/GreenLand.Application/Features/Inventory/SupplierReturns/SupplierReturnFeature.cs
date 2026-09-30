using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.SupplierReturns;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record SupplierReturnLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal Quantity,
    StockStatus FromStatus,
    Guid? StockLotId,
    string? LotNumber,
    Guid? LocationId,
    string? LocationName,
    decimal? UnitCost,
    string? ConditionNote);

public sealed record SupplierReturnDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string SupplierName,
    string? SupplierArabicName,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    Guid? SourceGoodsReceiptId,
    string? SourceGoodsReceiptNumber,
    Guid? PurchaseOrderId,
    string? PurchaseOrderNumber,
    Guid? QualityInspectionId,
    string? QualityInspectionNumber,
    SupplierReturnReason Reason,
    SupplierReturnStatus Status,
    string? ReferenceNumber,
    string? Notes,
    DateTimeOffset? CompletedAt,
    decimal TotalQuantity,
    decimal? TotalValue,
    IReadOnlyList<SupplierReturnLineDto> Lines);

public sealed record SupplierReturnSummaryDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string SupplierName,
    string? SupplierArabicName,
    string WarehouseName,
    string? WarehouseArabicName,
    SupplierReturnReason Reason,
    SupplierReturnStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    decimal TotalQuantity);

public sealed record CreateSupplierReturnLineInput(
    Guid ItemId,
    decimal Quantity,
    StockStatus FromStatus = StockStatus.Rejected,
    Guid? StockLotId = null,
    Guid? LocationId = null,
    decimal? UnitCost = null,
    string? ConditionNote = null);

// ---- Create --------------------------------------------------------------------------------

public sealed record CreateSupplierReturnCommand(
    Guid SupplierId,
    Guid WarehouseId,
    SupplierReturnReason Reason,
    IReadOnlyList<CreateSupplierReturnLineInput> Lines,
    Guid? SourceGoodsReceiptId = null,
    Guid? PurchaseOrderId = null,
    Guid? QualityInspectionId = null,
    string? ReferenceNumber = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:supplier-returns:write";

    public string EntityName => "SupplierReturn";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Drafts a return (spec §6.9). Creating one moves no stock — that happens on Complete — so a return
/// can be prepared and checked before the goods physically leave.
/// </summary>
public sealed class CreateSupplierReturnCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateSupplierReturnCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSupplierReturnCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
            return Result.Failure<Guid>(Error.Validation("SupplierReturn.NoLines", "A supplier return needs at least one line."));

        if (!await dbContext.Suppliers.AsNoTracking().AnyAsync(s => s.Id == request.SupplierId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("SupplierReturn.InvalidSupplier", "The specified supplier does not exist."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("SupplierReturn.InvalidWarehouse", "The specified warehouse does not exist."));

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();

        var knownItemCount = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .CountAsync(cancellationToken);

        if (knownItemCount != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("SupplierReturn.InvalidItem", "One or more specified items do not exist."));

        if (request.SourceGoodsReceiptId is { } receiptId
            && !await dbContext.GoodsReceipts.AsNoTracking().AnyAsync(g => g.Id == receiptId, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Validation("SupplierReturn.InvalidGoodsReceipt", "The specified goods receipt does not exist."));
        }

        var number = await documentNumberGenerator.GenerateAsync("SRN", cancellationToken);

        var supplierReturn = SupplierReturn.Create(
            _ => number, request.SupplierId, request.WarehouseId, request.Reason,
            request.SourceGoodsReceiptId, request.PurchaseOrderId, request.QualityInspectionId,
            request.ReferenceNumber, request.Notes);

        var lotNumbers = await LotNumbersAsync(dbContext, request.Lines.Select(l => l.StockLotId), cancellationToken);

        foreach (var line in request.Lines)
        {
            try
            {
                supplierReturn.AddLine(
                    line.ItemId, line.Quantity, line.FromStatus, line.StockLotId,
                    line.StockLotId is { } lotId ? lotNumbers.GetValueOrDefault(lotId) : null,
                    stockSerialId: null, line.LocationId, line.UnitCost, line.ConditionNote);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("SupplierReturn.InvalidLine", ex.Message));
            }
        }

        await unitOfWork.Repository<SupplierReturn>().AddAsync(supplierReturn, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(supplierReturn.Id);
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

// ---- Complete ------------------------------------------------------------------------------

public sealed record CompleteSupplierReturnCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:supplier-returns:write";

    public string EntityName => "SupplierReturn";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.SupplierReturn;
}

/// <summary>
/// Ships the return: posts one outbound ledger entry per line and closes the record (spec §6.9).
/// Each line leaves the status bucket it was actually held in — rejected material returns out of
/// Rejected or Quarantine, not out of Available — so the hold is cleared rather than stranded.
/// </summary>
public sealed class CompleteSupplierReturnCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    ICurrentUserService currentUserService)
    : IRequestHandler<CompleteSupplierReturnCommand, Result>
{
    public async Task<Result> Handle(CompleteSupplierReturnCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } completedByUserId)
            return Result.Failure(Error.Validation("SupplierReturn.NoUser", "A return must be completed by a signed-in user."));

        var supplierReturn = await dbContext.SupplierReturns
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (supplierReturn is null)
            return Result.Failure(Error.NotFound("SupplierReturn.NotFound", $"Supplier return '{request.Id}' was not found."));

        if (supplierReturn.Status != SupplierReturnStatus.Draft)
            return Result.Failure(Error.Conflict("SupplierReturn.NotDraft", $"Cannot complete a supplier return in {supplierReturn.Status} status."));

        // Check every line against the bucket it claims to leave before moving any of them: a return
        // that half-ships would leave the paperwork saying one thing and the ledger another.
        foreach (var line in supplierReturn.Lines.InLockOrder(l => (l.ItemId, supplierReturn.WarehouseId)))
        {
            // Locks are taken in the one canonical order (HIS-183): one warehouse here, so the order is by item. Two concurrent callers
            // walking the same lines in different sequences could otherwise each hold the lock the
            // other needs. Transaction-scoped locks are never released mid-loop, so a fixed sequence
            // is all that is required -- the acquisition stays where it was.
            await concurrencyLock.AcquireAsync(line.ItemId, supplierReturn.WarehouseId, cancellationToken);

            var held = await dbContext.StockBalances.AsNoTracking()
                .Where(b => b.ItemId == line.ItemId
                            && b.WarehouseId == supplierReturn.WarehouseId
                            && b.LocationId == line.LocationId
                            && b.StockLotId == line.StockLotId
                            && b.StockStatus == line.FromStatus)
                .SumAsync(b => b.QuantityOnHand, cancellationToken);

            if (held < line.Quantity)
            {
                var itemCode = await dbContext.Items.AsNoTracking()
                    .Where(i => i.Id == line.ItemId).Select(i => i.Code).FirstAsync(cancellationToken);

                return Result.Failure(Error.Conflict(
                    "SupplierReturn.InsufficientStock",
                    $"Cannot return {line.Quantity} of {itemCode}; only {held} is held in {line.FromStatus}."));
            }
        }

        try
        {
            supplierReturn.Complete(completedByUserId, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SupplierReturn.NotCompletable", ex.Message));
        }

        unitOfWork.Repository<SupplierReturn>().Update(supplierReturn);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var line in supplierReturn.Lines)
        {
            var transaction = InventoryTransaction.Create(
                InventoryTransactionType.Issue,
                line.ItemId,
                supplierReturn.WarehouseId,
                line.Quantity,
                locationId: line.LocationId,
                referenceNumber: supplierReturn.Number,
                reasonCode: InventoryReasonCodes.SupplierReturn,
                lotNumber: line.LotNumber,
                stockLotId: line.StockLotId,
                stockSerialId: line.StockSerialId,
                stockStatus: line.FromStatus);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Cancel --------------------------------------------------------------------------------

public sealed record CancelSupplierReturnCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:supplier-returns:write";

    public string EntityName => "SupplierReturn";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.SupplierReturn;
}

public sealed class CancelSupplierReturnCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelSupplierReturnCommand, Result>
{
    public async Task<Result> Handle(CancelSupplierReturnCommand request, CancellationToken cancellationToken)
    {
        var supplierReturn = await dbContext.SupplierReturns.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (supplierReturn is null)
            return Result.Failure(Error.NotFound("SupplierReturn.NotFound", $"Supplier return '{request.Id}' was not found."));

        try
        {
            supplierReturn.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("SupplierReturn.NotCancellable", ex.Message));
        }

        unitOfWork.Repository<SupplierReturn>().Update(supplierReturn);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record GetSupplierReturnByIdQuery(Guid Id) : IQuery<Result<SupplierReturnDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:supplier-returns:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetSupplierReturnByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSupplierReturnByIdQuery, Result<SupplierReturnDto>>
{
    public async Task<Result<SupplierReturnDto>> Handle(GetSupplierReturnByIdQuery request, CancellationToken cancellationToken)
    {
        var supplierReturn = await dbContext.SupplierReturns.AsNoTracking()
            .Where(r => r.Id == request.Id)
            .InFacility(dbContext, request.FacilityId, r => r.WarehouseId)
            .Select(r => new
            {
                r.Id,
                r.Number,
                r.SupplierId,
                r.WarehouseId,
                r.SourceGoodsReceiptId,
                r.PurchaseOrderId,
                r.QualityInspectionId,
                r.Reason,
                r.Status,
                r.ReferenceNumber,
                r.Notes,
                r.CompletedAt,
                Lines = r.Lines.Select(l => new
                {
                    l.Id,
                    l.ItemId,
                    l.Quantity,
                    l.FromStatus,
                    l.StockLotId,
                    l.LotNumber,
                    l.LocationId,
                    l.UnitCost,
                    l.ConditionNote,
                }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (supplierReturn is null)
            return Result.Failure<SupplierReturnDto>(Error.NotFound("SupplierReturn.NotFound", $"Supplier return '{request.Id}' was not found."));

        var supplier = await dbContext.Suppliers.AsNoTracking()
            .Where(s => s.Id == supplierReturn.SupplierId)
            .Select(s => new { s.Name, s.ArabicName })
            .FirstAsync(cancellationToken);

        var warehouse = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == supplierReturn.WarehouseId)
            .Select(w => new { w.Name, w.ArabicName })
            .FirstAsync(cancellationToken);

        var goodsReceiptNumber = supplierReturn.SourceGoodsReceiptId is { } receiptId
            ? await dbContext.GoodsReceipts.AsNoTracking().Where(g => g.Id == receiptId).Select(g => g.Number).FirstOrDefaultAsync(cancellationToken)
            : null;

        var purchaseOrderNumber = supplierReturn.PurchaseOrderId is { } poId
            ? await dbContext.PurchaseOrders.AsNoTracking().Where(p => p.Id == poId).Select(p => p.Number).FirstOrDefaultAsync(cancellationToken)
            : null;

        var inspectionNumber = supplierReturn.QualityInspectionId is { } inspectionId
            ? await dbContext.QualityInspections.AsNoTracking().Where(q => q.Id == inspectionId).Select(q => q.Number).FirstOrDefaultAsync(cancellationToken)
            : null;

        var itemIds = supplierReturn.Lines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var locationIds = supplierReturn.Lines.Where(l => l.LocationId.HasValue).Select(l => l.LocationId!.Value).Distinct().ToList();

        var locationNames = await dbContext.WarehouseLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .Select(l => new { l.Id, l.Name })
            .ToDictionaryAsync(l => l.Id, l => l.Name, cancellationToken);

        var lineDtos = supplierReturn.Lines
            .Select(l => new SupplierReturnLineDto(
                l.Id, l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, items[l.ItemId].ArabicName,
                l.Quantity, l.FromStatus, l.StockLotId, l.LotNumber, l.LocationId,
                l.LocationId is { } loc ? locationNames.GetValueOrDefault(loc) : null,
                l.UnitCost, l.ConditionNote))
            .ToList();

        var totalValue = lineDtos.Any(l => l.UnitCost.HasValue)
            ? lineDtos.Sum(l => (l.UnitCost ?? 0m) * l.Quantity)
            : (decimal?)null;

        return Result.Success(new SupplierReturnDto(
            supplierReturn.Id, supplierReturn.Number, supplierReturn.SupplierId, supplier.Name, supplier.ArabicName,
            supplierReturn.WarehouseId, warehouse.Name, warehouse.ArabicName,
            supplierReturn.SourceGoodsReceiptId, goodsReceiptNumber,
            supplierReturn.PurchaseOrderId, purchaseOrderNumber,
            supplierReturn.QualityInspectionId, inspectionNumber,
            supplierReturn.Reason, supplierReturn.Status, supplierReturn.ReferenceNumber, supplierReturn.Notes,
            supplierReturn.CompletedAt, lineDtos.Sum(l => l.Quantity), totalValue, lineDtos));
    }
}

public sealed record ListSupplierReturnsQuery(
    string? Search,
    Guid? AfterId,
    int PageSize = 20,
    SupplierReturnStatus? Status = null,
    Guid? SupplierId = null) : IQuery<Result<CursorPagedResult<SupplierReturnSummaryDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:supplier-returns:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListSupplierReturnsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSupplierReturnsQuery, Result<CursorPagedResult<SupplierReturnSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<SupplierReturnSummaryDto>>> Handle(
        ListSupplierReturnsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SupplierReturns.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, r => r.WarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(r => r.Number.Contains(search) || (r.ReferenceNumber != null && r.ReferenceNumber.Contains(search)));
        }

        if (request.Status is { } status)
            query = query.Where(r => r.Status == status);

        if (request.SupplierId is { } supplierId)
            query = query.Where(r => r.SupplierId == supplierId);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(r => r.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var returns = await query
            .OrderByDescending(r => r.Id)
            .Take(pageSize + 1)
            .Join(dbContext.Suppliers.AsNoTracking(), r => r.SupplierId, s => s.Id, (r, s) => new { r, s })
            .Join(dbContext.Warehouses.AsNoTracking(), x => x.r.WarehouseId, w => w.Id, (x, w) => new SupplierReturnSummaryDto(
                x.r.Id, x.r.Number, x.s.Id, x.s.Name, x.s.ArabicName, w.Name, w.ArabicName,
                x.r.Reason, x.r.Status, x.r.CreatedAt, x.r.CompletedAt, x.r.Lines.Sum(l => l.Quantity)))
            .ToListAsync(cancellationToken);

        var hasMore = returns.Count > pageSize;
        var pageItems = hasMore ? returns.Take(pageSize).ToList() : returns;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<SupplierReturnSummaryDto>(pageItems, nextCursor, totalCount));
    }
}
