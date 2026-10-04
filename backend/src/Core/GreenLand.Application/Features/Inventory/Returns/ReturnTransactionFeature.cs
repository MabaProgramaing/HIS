using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Returns;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ReturnTransactionDto(
    Guid Id,
    string Number,
    ReturnType ReturnType,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid? StockLotId,
    string? LotNumber,
    Guid? StockSerialId,
    decimal Quantity,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    ReturnedCondition Condition,
    ReturnDisposition Disposition,
    ReturnTransactionStatus Status,
    string Reason,
    string? SourceDocumentReference,
    Guid? SourceTransactionId,
    Guid? PostedTransactionId,
    DateTimeOffset ReturnedAt,
    DateTimeOffset? PostedAt,
    string? EvidenceNote,
    DateTimeOffset CreatedAt);

// ---- Create --------------------------------------------------------------------------------

public sealed record CreateReturnCommand(
    ReturnType ReturnType,
    Guid ItemId,
    decimal Quantity,
    Guid WarehouseId,
    string Reason,
    ReturnedCondition Condition = ReturnedCondition.Unknown,
    ReturnDisposition? Disposition = null,
    Guid? StockLotId = null,
    Guid? StockSerialId = null,
    Guid? SourceTransactionId = null,
    Guid? SourceDocumentId = null,
    string? SourceDocumentReference = null,
    Guid? SourceLocationId = null,
    Guid? DestinationLocationId = null,
    string? EvidenceNote = null,
    bool PostImmediately = false) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:returns:write";

    public string EntityName => "ReturnTransaction";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Records stock coming back (spec §20.2). Creating the return moves nothing — posting does — so a
/// return can be raised at the point of hand-over and settled once someone has looked at the goods.
/// The disposition defaults from the condition, conservatively: only sealed stock is presumed usable.
/// </summary>
public sealed class CreateReturnCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService)
    : IRequestHandler<CreateReturnCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateReturnCommand request, CancellationToken cancellationToken)
    {
        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.ItemId)
            .Select(i => new { i.Id, i.BaseUomId })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.Validation("Return.InvalidItem", "The specified item does not exist."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Return.InvalidWarehouse", "The specified warehouse does not exist."));

        var lotNumber = request.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        var number = await documentNumberGenerator.GenerateAsync("RTN", cancellationToken);

        ReturnTransaction returnTransaction;

        try
        {
            returnTransaction = ReturnTransaction.Create(
                _ => number, request.ReturnType, request.ItemId, request.Quantity, item.BaseUomId,
                request.WarehouseId, dateTimeProvider.UtcNow, request.Reason, request.Condition, request.Disposition,
                request.StockLotId, lotNumber, request.StockSerialId, request.SourceTransactionId,
                request.SourceDocumentId, request.SourceDocumentReference, request.SourceLocationId,
                request.DestinationLocationId, currentUserService.UserId, request.EvidenceNote);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Return.Invalid", ex.Message));
        }

        await unitOfWork.Repository<ReturnTransaction>().AddAsync(returnTransaction, cancellationToken);

        if (request.PostImmediately)
        {
            await ReturnPosting.PostAsync(
                unitOfWork, dbContext, concurrencyLock, returnTransaction, dateTimeProvider.UtcNow, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(returnTransaction.Id);
    }
}

/// <summary>
/// Appends the inbound ledger entry for a return. Shared by the create-and-post shortcut and the
/// standalone post command.
/// </summary>
internal static class ReturnPosting
{
    internal static async Task PostAsync(
        IUnitOfWork unitOfWork,
        IApplicationDbContext dbContext,
        IInventoryConcurrencyLock concurrencyLock,
        ReturnTransaction returnTransaction,
        DateTimeOffset postedAt,
        CancellationToken cancellationToken)
    {
        await concurrencyLock.AcquireAsync(returnTransaction.ItemId, returnTransaction.WarehouseId, cancellationToken);

        // A single inbound entry into the disposition's target status. The original issue is left
        // exactly as posted -- an auditor must be able to see that stock went out and later came
        // back, not that it never left (spec §34).
        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.ReturnIn,
            returnTransaction.ItemId,
            returnTransaction.WarehouseId,
            returnTransaction.Quantity,
            locationId: returnTransaction.DestinationLocationId,
            referenceNumber: returnTransaction.Number,
            reasonCode: $"RETURN_{returnTransaction.ReturnType.ToString().ToUpperInvariant()}",
            lotNumber: returnTransaction.LotNumber,
            stockLotId: returnTransaction.StockLotId,
            stockSerialId: returnTransaction.StockSerialId,
            stockStatus: returnTransaction.TargetStatus);

        await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);

        returnTransaction.Post(transaction.Id, postedAt);
    }
}

// ---- Post ------------------------------------------------------------------------------------

public sealed record PostReturnCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:returns:post";

    public string EntityName => "ReturnTransaction";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ReturnTransaction;
}

/// <summary>
/// Puts the returned stock on the books (spec §20.2). Separately permissioned from raising the
/// return: recording that goods came back and deciding they may be used again are different calls,
/// and the second one is what puts stock back in front of a patient.
/// </summary>
public sealed class PostReturnCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<PostReturnCommand, Result>
{
    public async Task<Result> Handle(PostReturnCommand request, CancellationToken cancellationToken)
    {
        var returnTransaction = await dbContext.ReturnTransactions
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (returnTransaction is null)
            return Result.Failure(Error.NotFound("Return.NotFound", $"Return '{request.Id}' was not found."));

        if (returnTransaction.Status != ReturnTransactionStatus.Draft)
            return Result.Failure(Error.Conflict("Return.NotDraft", $"Cannot post a return in {returnTransaction.Status} status."));

        await ReturnPosting.PostAsync(
            unitOfWork, dbContext, concurrencyLock, returnTransaction, dateTimeProvider.UtcNow, cancellationToken);

        unitOfWork.Repository<ReturnTransaction>().Update(returnTransaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Cancel ------------------------------------------------------------------------------------

public sealed record CancelReturnCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:returns:write";

    public string EntityName => "ReturnTransaction";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ReturnTransaction;
}

public sealed class CancelReturnCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelReturnCommand, Result>
{
    public async Task<Result> Handle(CancelReturnCommand request, CancellationToken cancellationToken)
    {
        var returnTransaction = await dbContext.ReturnTransactions
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (returnTransaction is null)
            return Result.Failure(Error.NotFound("Return.NotFound", $"Return '{request.Id}' was not found."));

        try
        {
            returnTransaction.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Return.CannotCancel", ex.Message));
        }

        unitOfWork.Repository<ReturnTransaction>().Update(returnTransaction);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record GetReturnByIdQuery(Guid Id) : IQuery<Result<ReturnTransactionDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:returns:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetReturnByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetReturnByIdQuery, Result<ReturnTransactionDto>>
{
    public async Task<Result<ReturnTransactionDto>> Handle(GetReturnByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await ReturnProjection.Query(dbContext, dbContext.ReturnTransactions.AsNoTracking()
                .Where(r => r.Id == request.Id)
                .InFacility(dbContext, request.FacilityId, r => r.WarehouseId))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ReturnTransactionDto>(Error.NotFound("Return.NotFound", $"Return '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}

public sealed record ListReturnsQuery(
    string? Search = null,
    Guid? AfterId = null,
    int PageSize = 20,
    ReturnType? ReturnType = null,
    ReturnTransactionStatus? Status = null,
    Guid? ItemId = null) : IQuery<Result<CursorPagedResult<ReturnTransactionDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:returns:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListReturnsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListReturnsQuery, Result<CursorPagedResult<ReturnTransactionDto>>>
{
    public async Task<Result<CursorPagedResult<ReturnTransactionDto>>> Handle(
        ListReturnsQuery request, CancellationToken cancellationToken)
    {
        // The filters are applied to the entity set, not to the projection, so the same predicate
        // can serve both the count and the page. Counting over ReturnProjection.Query -- a select
        // of a DTO with a positional constructor over two joins -- is what a provider has to
        // translate into a subquery over a non-comparable projection, and Npgsql cannot: it
        // returned 500 on every returns request in production while the SQLite tests stayed green.
        var filtered = dbContext.ReturnTransactions.AsNoTracking();
        filtered = filtered.InFacility(dbContext, request.FacilityId, r => r.WarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            filtered = filtered.Where(r => r.Number.Contains(search)
                                           || (r.SourceDocumentReference != null && r.SourceDocumentReference.Contains(search)));
        }

        if (request.ReturnType is { } returnType)
            filtered = filtered.Where(r => r.ReturnType == returnType);

        if (request.Status is { } status)
            filtered = filtered.Where(r => r.Status == status);

        if (request.ItemId is { } itemId)
            filtered = filtered.Where(r => r.ItemId == itemId);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await filtered.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            filtered = filtered.Where(r => r.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        // Ordered and paged on the entity, then projected. Ordering the projection instead is what
        // actually broke this endpoint: ReturnTransactionDto is a positional record, so
        // `OrderByDescending(r => r.Id)` over the projected query could not be reduced to a column
        // and EF tried to sort by the whole constructor call -- untranslatable on any provider. It
        // returned 500 on every returns request in production. Projecting last also means the two
        // joins run over one page rather than the whole table.
        var rows = await ReturnProjection
            .Query(dbContext, filtered.OrderByDescending(r => r.Id).Take(pageSize + 1))
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;
        var nextCursor = hasMore ? pageRows[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ReturnTransactionDto>(pageRows, nextCursor, totalCount));
    }
}

/// <summary>
/// One projection shared by the list and detail queries, so the two can never drift into showing
/// different things about the same return.
/// </summary>
internal static class ReturnProjection
{
    internal static IQueryable<ReturnTransactionDto> Query(
        IApplicationDbContext dbContext, IQueryable<ReturnTransaction>? source = null) =>
        from r in source ?? dbContext.ReturnTransactions.AsNoTracking()
        join i in dbContext.Items.AsNoTracking() on r.ItemId equals i.Id
        join w in dbContext.Warehouses.AsNoTracking() on r.WarehouseId equals w.Id
        select new ReturnTransactionDto(
            r.Id, r.Number, r.ReturnType, r.ItemId, i.Code, i.Name, i.ArabicName,
            r.StockLotId, r.LotNumber, r.StockSerialId, r.Quantity,
            r.WarehouseId, w.Name, w.ArabicName,
            r.Condition, r.Disposition, r.Status, r.Reason, r.SourceDocumentReference,
            r.SourceTransactionId, r.PostedTransactionId, r.ReturnedAt, r.PostedAt, r.EvidenceNote, r.CreatedAt);
}
