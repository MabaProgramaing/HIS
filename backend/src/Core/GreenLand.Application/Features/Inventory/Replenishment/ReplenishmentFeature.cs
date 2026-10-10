using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Replenishment;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record StockParLevelDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    Guid? LocationId,
    ReplenishmentMethod Method,
    decimal ReorderPoint,
    decimal ParQuantity,
    decimal? SafetyStock,
    bool IsActive,
    string? Notes,
    DateTimeOffset? LastReviewedAt,
    decimal QuantityOnHand,
    bool IsBreached,
    decimal SuggestedQuantity);

public sealed record KanbanBinDto(
    Guid Id,
    Guid StockParLevelId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseName,
    Guid? LocationId,
    string BinCode,
    decimal BinQuantity,
    KanbanBinState State,
    DateTimeOffset? EmptiedAt,
    DateTimeOffset? ReplenishmentRequestedAt,
    Guid? ReplenishmentRequisitionId,
    DateTimeOffset? LastRefilledAt);

// ---- Par levels ------------------------------------------------------------------------------

public sealed record CreateStockParLevelCommand(
    Guid ItemId,
    Guid WarehouseId,
    decimal ReorderPoint,
    decimal ParQuantity,
    ReplenishmentMethod Method = ReplenishmentMethod.ParLevel,
    Guid? LocationId = null,
    decimal? SafetyStock = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:parlevels:write";

    public string EntityName => "StockParLevel";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Sets the level an item should be kept at in one warehouse (spec §23). Exists because the item-level
/// minimum is a single global figure, and a ward trolley and the main store cannot sensibly share one.
/// </summary>
public sealed class CreateStockParLevelCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateStockParLevelCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateStockParLevelCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("ParLevel.InvalidItem", "The specified item does not exist."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("ParLevel.InvalidWarehouse", "The specified warehouse does not exist."));

        var duplicate = await dbContext.StockParLevels.AsNoTracking().AnyAsync(
            p => p.ItemId == request.ItemId
                 && p.WarehouseId == request.WarehouseId
                 && p.LocationId == request.LocationId,
            cancellationToken);

        if (duplicate)
        {
            return Result.Failure<Guid>(Error.Conflict(
                "ParLevel.Duplicate", "A par level is already set for that item in that location."));
        }

        StockParLevel parLevel;

        try
        {
            parLevel = StockParLevel.Create(
                request.ItemId, request.WarehouseId, request.ReorderPoint, request.ParQuantity,
                request.Method, request.LocationId, request.SafetyStock, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("ParLevel.Invalid", ex.Message));
        }

        await unitOfWork.Repository<StockParLevel>().AddAsync(parLevel, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(parLevel.Id);
    }
}

public sealed record UpdateStockParLevelCommand(
    Guid Id,
    decimal ReorderPoint,
    decimal ParQuantity,
    decimal? SafetyStock = null,
    string? Notes = null) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:parlevels:write";

    public string EntityName => "StockParLevel";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockParLevel;
}

public sealed class UpdateStockParLevelCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<UpdateStockParLevelCommand, Result>
{
    public async Task<Result> Handle(UpdateStockParLevelCommand request, CancellationToken cancellationToken)
    {
        var parLevel = await dbContext.StockParLevels.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (parLevel is null)
            return Result.Failure(Error.NotFound("ParLevel.NotFound", $"Par level '{request.Id}' was not found."));

        try
        {
            parLevel.Update(request.ReorderPoint, request.ParQuantity, request.SafetyStock, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("ParLevel.Invalid", ex.Message));
        }

        // Changing the numbers is itself a review; recording it stops the review date going stale.
        parLevel.MarkReviewed(dateTimeProvider.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record DeactivateStockParLevelCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:parlevels:write";

    public string EntityName => "StockParLevel";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockParLevel;
}

public sealed class DeactivateStockParLevelCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DeactivateStockParLevelCommand, Result>
{
    public async Task<Result> Handle(DeactivateStockParLevelCommand request, CancellationToken cancellationToken)
    {
        var parLevel = await dbContext.StockParLevels.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (parLevel is null)
            return Result.Failure(Error.NotFound("ParLevel.NotFound", $"Par level '{request.Id}' was not found."));

        parLevel.Deactivate();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record ListStockParLevelsQuery(
    Guid? WarehouseId = null,
    Guid? ItemId = null,
    ReplenishmentMethod? Method = null,
    bool BreachedOnly = false,
    bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<StockParLevelDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:parlevels:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

/// <summary>
/// Par levels with what is actually on the shelf against each, so the configured level and the real
/// level are read side by side rather than from two screens.
/// </summary>
public sealed class ListStockParLevelsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListStockParLevelsQuery, Result<IReadOnlyList<StockParLevelDto>>>
{
    public async Task<Result<IReadOnlyList<StockParLevelDto>>> Handle(
        ListStockParLevelsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.StockParLevels.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, p => p.WarehouseId);

        if (!request.IncludeInactive)
            query = query.Where(p => p.IsActive);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(p => p.WarehouseId == warehouseId);

        if (request.ItemId is { } itemId)
            query = query.Where(p => p.ItemId == itemId);

        if (request.Method is { } method)
            query = query.Where(p => p.Method == method);

        var rows = await (
            from p in query
            join i in dbContext.Items.AsNoTracking() on p.ItemId equals i.Id
            join w in dbContext.Warehouses.AsNoTracking() on p.WarehouseId equals w.Id
            select new
            {
                p.Id, p.ItemId, i.Code, i.Name, i.ArabicName,
                p.WarehouseId, WarehouseCode = w.Code, WarehouseName = w.Name, WarehouseArabicName = w.ArabicName,
                p.LocationId, p.Method, p.ReorderPoint, p.ParQuantity, p.SafetyStock,
                p.IsActive, p.Notes, p.LastReviewedAt,
            })
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return Result.Success<IReadOnlyList<StockParLevelDto>>([]);

        var onHand = await OnHandLookup.BuildAsync(
            dbContext, rows.Select(r => r.ItemId).Distinct().ToList(), cancellationToken);

        var result = rows
            .Select(r =>
            {
                var held = onHand.GetValueOrDefault((r.ItemId, r.WarehouseId));
                return new StockParLevelDto(
                    r.Id, r.ItemId, r.Code, r.Name, r.ArabicName,
                    r.WarehouseId, r.WarehouseCode, r.WarehouseName, r.WarehouseArabicName, r.LocationId,
                    r.Method, r.ReorderPoint, r.ParQuantity, r.SafetyStock, r.IsActive, r.Notes,
                    r.LastReviewedAt, held, held <= r.ReorderPoint, Math.Max(0m, r.ParQuantity - held));
            })
            .Where(d => !request.BreachedOnly || d.IsBreached)
            .ToList();

        return Result.Success<IReadOnlyList<StockParLevelDto>>(result);
    }
}

// ---- Kanban bins -----------------------------------------------------------------------------

public sealed record CreateKanbanBinCommand(
    Guid StockParLevelId,
    string BinCode,
    decimal BinQuantity) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:parlevels:write";

    public string EntityName => "KanbanBin";

    public Guid DocumentId => StockParLevelId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockParLevel;
}

/// <summary>
/// Adds a physical bin to a kanban loop (spec §23). Item, warehouse and location are taken from the
/// par level rather than passed in: a bin that disagrees with its own par level about where it is
/// would break every query that joins the two.
/// </summary>
public sealed class CreateKanbanBinCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateKanbanBinCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateKanbanBinCommand request, CancellationToken cancellationToken)
    {
        var parLevel = await dbContext.StockParLevels.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == request.StockParLevelId, cancellationToken);

        if (parLevel is null)
            return Result.Failure<Guid>(Error.NotFound("ParLevel.NotFound", $"Par level '{request.StockParLevelId}' was not found."));

        if (parLevel.Method != ReplenishmentMethod.TwoBinKanban)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Kanban.NotKanban", "That location is replenished by par level, not kanban; bins would never be looked at."));
        }

        var duplicate = await dbContext.KanbanBins.AsNoTracking()
            .AnyAsync(b => b.WarehouseId == parLevel.WarehouseId && b.BinCode == request.BinCode.Trim(), cancellationToken);

        if (duplicate)
            return Result.Failure<Guid>(Error.Conflict("Kanban.DuplicateBin", "That bin code is already in use in this warehouse."));

        KanbanBin bin;

        try
        {
            bin = KanbanBin.Create(
                parLevel.Id, parLevel.ItemId, parLevel.WarehouseId,
                request.BinCode, request.BinQuantity, parLevel.LocationId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Kanban.Invalid", ex.Message));
        }

        await unitOfWork.Repository<KanbanBin>().AddAsync(bin, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(bin.Id);
    }
}

public sealed record EmptyKanbanBinCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:kanban:signal";

    public string EntityName => "KanbanBin";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.KanbanBin;
}

/// <summary>
/// The kanban signal (spec §23): someone turned the card because the bin ran dry.
///
/// Separately permissioned from configuring par levels, and deliberately the lowest bar in the module
/// — this is a ward storekeeper flipping a card, not a stock controller setting policy. Requiring an
/// administrative permission here would push people back to phoning the store, which is the behaviour
/// kanban exists to replace.
/// </summary>
public sealed class EmptyKanbanBinCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<EmptyKanbanBinCommand, Result>
{
    public async Task<Result> Handle(EmptyKanbanBinCommand request, CancellationToken cancellationToken)
    {
        var bin = await dbContext.KanbanBins.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);

        if (bin is null)
            return Result.Failure(Error.NotFound("Kanban.NotFound", $"Bin '{request.Id}' was not found."));

        try
        {
            bin.MarkEmpty(dateTimeProvider.UtcNow, currentUserService.UserId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Kanban.CannotEmpty", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record MarkKanbanBinReplenishingCommand(Guid Id, Guid? RequisitionId)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:kanban:signal";

    public string EntityName => "KanbanBin";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.KanbanBin;
}

public sealed class MarkKanbanBinReplenishingCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<MarkKanbanBinReplenishingCommand, Result>
{
    public async Task<Result> Handle(MarkKanbanBinReplenishingCommand request, CancellationToken cancellationToken)
    {
        var bin = await dbContext.KanbanBins.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);

        if (bin is null)
            return Result.Failure(Error.NotFound("Kanban.NotFound", $"Bin '{request.Id}' was not found."));

        try
        {
            bin.MarkReplenishing(dateTimeProvider.UtcNow, request.RequisitionId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Kanban.CannotReplenish", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record RefillKanbanBinCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:kanban:signal";

    public string EntityName => "KanbanBin";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.KanbanBin;
}

public sealed class RefillKanbanBinCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RefillKanbanBinCommand, Result>
{
    public async Task<Result> Handle(RefillKanbanBinCommand request, CancellationToken cancellationToken)
    {
        var bin = await dbContext.KanbanBins.FirstOrDefaultAsync(b => b.Id == request.Id, cancellationToken);

        if (bin is null)
            return Result.Failure(Error.NotFound("Kanban.NotFound", $"Bin '{request.Id}' was not found."));

        try
        {
            bin.MarkRefilled(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Kanban.CannotRefill", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record ListKanbanBinsQuery(
    Guid? WarehouseId = null,
    Guid? ItemId = null,
    KanbanBinState? State = null) : IQuery<Result<IReadOnlyList<KanbanBinDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:parlevels:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListKanbanBinsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListKanbanBinsQuery, Result<IReadOnlyList<KanbanBinDto>>>
{
    public async Task<Result<IReadOnlyList<KanbanBinDto>>> Handle(
        ListKanbanBinsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.KanbanBins.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, b => b.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(b => b.WarehouseId == warehouseId);

        if (request.ItemId is { } itemId)
            query = query.Where(b => b.ItemId == itemId);

        if (request.State is { } state)
            query = query.Where(b => b.State == state);

        var rows = await (
            from b in query
            join i in dbContext.Items.AsNoTracking() on b.ItemId equals i.Id
            join w in dbContext.Warehouses.AsNoTracking() on b.WarehouseId equals w.Id
            select new KanbanBinDto(
                b.Id, b.StockParLevelId, b.ItemId, i.Code, i.Name, i.ArabicName,
                b.WarehouseId, w.Name, b.LocationId, b.BinCode, b.BinQuantity, b.State,
                b.EmptiedAt, b.ReplenishmentRequestedAt, b.ReplenishmentRequisitionId, b.LastRefilledAt))
            .ToListAsync(cancellationToken);

        // Sorted in memory: SQLite, used by the test fixture, cannot ORDER BY a DateTimeOffset column.
        // Empty bins first -- they are the ones somebody has to act on.
        var ordered = rows
            .OrderBy(b => b.State == KanbanBinState.Empty ? 0 : b.State == KanbanBinState.Replenishing ? 1 : 2)
            .ThenBy(b => b.EmptiedAt ?? DateTimeOffset.MaxValue)
            .ThenBy(b => b.BinCode)
            .ToList();

        return Result.Success<IReadOnlyList<KanbanBinDto>>(ordered);
    }
}

// ---- Shared reads ----------------------------------------------------------------------------

/// <summary>
/// On-hand quantity per (item, warehouse), read from the balance projection. Only Available stock
/// counts towards a par level: quarantined or recall-held stock is physically present but cannot be
/// issued, so treating it as cover would leave a ward short with the report showing green.
/// </summary>
internal static class OnHandLookup
{
    internal static async Task<Dictionary<(Guid Item, Guid Warehouse), decimal>> BuildAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken)
    {
        if (itemIds.Count == 0)
            return [];

        return await dbContext.StockBalances.AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId) && b.StockStatus == StockStatus.Available)
            .GroupBy(b => new { b.ItemId, b.WarehouseId })
            .Select(g => new { g.Key.ItemId, g.Key.WarehouseId, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToDictionaryAsync(b => (b.ItemId, b.WarehouseId), b => b.Quantity, cancellationToken);
    }
}
