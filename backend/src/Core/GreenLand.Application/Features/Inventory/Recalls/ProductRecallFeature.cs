using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Pharmacy.Recalls;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Recalls;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record ProductRecallLotDto(
    Guid Id,
    Guid StockLotId,
    string? LotNumber,
    decimal QuantityBlocked);

public sealed record ProductRecallDto(
    Guid Id,
    string Number,
    string? ExternalReference,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    RecallSource Source,
    RecallClassification Classification,
    ProductRecallStatus Status,
    string Reason,
    string? NoticeText,
    Guid? SupplierId,
    Guid? ManufacturerId,
    DateTimeOffset AnnouncedAt,
    DateTimeOffset? ActivatedAt,
    DateTimeOffset? ClosedAt,
    string? ClosureNote,
    decimal TotalQuantityBlocked,
    int AffectedLotCount,
    DateTimeOffset CreatedAt);

/// <summary>
/// What a recall actually reached: the batches still on the shelf that were blocked, and the patients
/// who already received the batch. The second list is the one that matters clinically and the one no
/// amount of stock blocking can shorten.
/// </summary>
public sealed record RecallImpactDto(
    Guid ProductRecallId,
    string Number,
    ProductRecallStatus Status,
    IReadOnlyList<ProductRecallLotDto> BlockedLots,
    decimal TotalQuantityBlocked,
    IReadOnlyList<RecallAffectedPatientDto> AffectedPatients);

/// <summary>
/// Identifiers only — no names, no diagnoses. Inventory has no business holding clinical content
/// (spec §41); the receiving system resolves these against the patient record it already owns.
/// </summary>
public sealed record RecallAffectedPatientDto(
    Guid PatientId,
    Guid? EncounterId,
    Guid StockLotId,
    string? LotNumber,
    decimal Quantity,
    DateTimeOffset ConsumedAt);

// ---- Create ----------------------------------------------------------------------------------

public sealed record CreateProductRecallCommand(
    Guid ItemId,
    RecallSource Source,
    RecallClassification Classification,
    string Reason,
    string? ExternalReference = null,
    string? NoticeText = null,
    Guid? SupplierId = null,
    Guid? ManufacturerId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:recalls:write";

    public string EntityName => "ProductRecall";
}

/// <summary>
/// Records a recall notice (spec §21.3). Creating it blocks nothing — activation does — so a notice
/// can be logged the moment it arrives and acted on once someone has confirmed it applies here.
/// </summary>
public sealed class CreateProductRecallCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateProductRecallCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateProductRecallCommand request, CancellationToken cancellationToken)
    {
        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Recall.InvalidItem", "The specified item does not exist."));

        var number = await documentNumberGenerator.GenerateAsync("RCL", cancellationToken);

        ProductRecall recall;

        try
        {
            recall = ProductRecall.Create(
                _ => number, request.ItemId, request.Source, request.Classification, request.Reason,
                dateTimeProvider.UtcNow, request.ExternalReference, request.NoticeText,
                request.SupplierId, request.ManufacturerId);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Recall.Invalid", ex.Message));
        }

        await unitOfWork.Repository<ProductRecall>().AddAsync(recall, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(recall.Id);
    }
}

// ---- Activate --------------------------------------------------------------------------------

public sealed record ActivateProductRecallCommand(Guid Id, IReadOnlyList<Guid>? StockLotIds = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:recalls:activate";

    public string EntityName => "ProductRecall";

    public string? EntityId => Id.ToString();
}

/// <summary>
/// Activates the recall and sweeps the affected batches off the shelf (spec §21.3).
///
/// Each affected lot is flagged <c>IsRecallBlocked</c> — which is what the picking, suggestion and
/// dispensing paths already check — and every warehouse holding it moves its available quantity into
/// <see cref="StockStatus.RecallHold"/> via a paired RecallBlockOut / StatusChangeIn. Blocking the
/// lot flag alone would not be enough: the flag stops new issues, but the balance would still show the
/// stock as available to anyone reading the numbers rather than the flag.
///
/// A lot with nothing left on the shelf is still recorded, with zero blocked. That is not a no-op — it
/// is the case where the entire batch already reached patients, which is precisely what the impact
/// report has to surface.
/// </summary>
public sealed class ActivateProductRecallCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    ICurrentUserService currentUserService)
    : IRequestHandler<ActivateProductRecallCommand, Result>
{
    public async Task<Result> Handle(ActivateProductRecallCommand request, CancellationToken cancellationToken)
    {
        var recall = await dbContext.ProductRecalls
            .Include(r => r.Lots)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recall is null)
            return Result.Failure(Error.NotFound("Recall.NotFound", $"Recall '{request.Id}' was not found."));

        if (recall.Status != ProductRecallStatus.Draft)
            return Result.Failure(Error.Conflict("Recall.NotDraft", $"Cannot activate a recall in {recall.Status} status."));

        // Named lots when the notice identifies specific batches; otherwise every lot of the item,
        // which is the correct reading of a notice that names no batch at all.
        var lotsQuery = dbContext.StockLots.Where(l => l.ItemId == recall.ItemId);
        if (request.StockLotIds is { Count: > 0 } named)
            lotsQuery = lotsQuery.Where(l => named.Contains(l.Id));

        var lots = await lotsQuery.ToListAsync(cancellationToken);

        if (lots.Count == 0)
            return Result.Failure(Error.Validation("Recall.NoMatchingLots", "No stock lots of that item match the recall."));

        recall.Activate(currentUserService.UserId, dateTimeProvider.UtcNow);

        foreach (var lot in lots)
        {
            lot.BlockForRecall();

            var holdings = await dbContext.StockBalances.AsNoTracking()
                .Where(b => b.StockLotId == lot.Id
                            && b.StockStatus == StockStatus.Available
                            && b.QuantityOnHand > 0)
                .Select(b => new { b.WarehouseId, b.LocationId, b.QuantityOnHand })
                .ToListAsync(cancellationToken);

            var blocked = 0m;

            foreach (var holding in holdings.InLockOrder(h => (recall.ItemId, h.WarehouseId)))
            {
                // One item across many warehouses here, which is the mirror image of the other eight
                // sites -- so this one orders by warehouse. Both are the same canonical sequence
                // (warehouse, then item) restricted to what actually varies (HIS-183).
                await concurrencyLock.AcquireAsync(recall.ItemId, holding.WarehouseId, cancellationToken);

                var blockOut = InventoryTransaction.Create(
                    InventoryTransactionType.RecallBlockOut,
                    recall.ItemId,
                    holding.WarehouseId,
                    holding.QuantityOnHand,
                    locationId: holding.LocationId,
                    referenceNumber: recall.Number,
                    reasonCode: "RECALL_BLOCK",
                    lotNumber: lot.LotNumber,
                    stockLotId: lot.Id,
                    stockStatus: StockStatus.Available);

                var holdIn = InventoryTransaction.Create(
                    InventoryTransactionType.StatusChangeIn,
                    recall.ItemId,
                    holding.WarehouseId,
                    holding.QuantityOnHand,
                    locationId: holding.LocationId,
                    referenceNumber: recall.Number,
                    reasonCode: "RECALL_BLOCK",
                    lotNumber: lot.LotNumber,
                    stockLotId: lot.Id,
                    stockStatus: StockStatus.RecallHold);

                foreach (var transaction in new[] { blockOut, holdIn })
                {
                    await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
                    await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
                    await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
                }

                blocked += holding.QuantityOnHand;
            }

            // Registered through the DbSet as well: adding into the aggregate's field-backed
            // collection leaves EF treating the new child as Modified, which UPDATEs a row that was
            // never inserted.
            var recorded = recall.RecordAffectedLot(lot.Id, lot.LotNumber, blocked);
            dbContext.ProductRecallLots.Add(recorded);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Close -----------------------------------------------------------------------------------

/// <param name="OverrideReason">
/// Why this recall is being closed although doses are still unaccounted for (HIS-158). Closure is
/// sometimes a judgement call — a ward that has physically gone, a patient who cannot be reached — and
/// the answer to that is to <b>record</b> it, not to forbid it. Leave it null and closure is refused
/// while anything is unaccounted.
/// </param>
public sealed record CloseProductRecallCommand(Guid Id, string? ClosureNote, string? OverrideReason = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:recalls:activate";

    public string EntityName => "ProductRecall";

    public string? EntityId => Id.ToString();
}

/// <summary>
/// Closes a recall that has run its course. Deliberately does <b>not</b> release the held stock:
/// closing means every affected unit was accounted for — returned to the supplier, destroyed, or
/// released on its own decision — not that the batch is usable again.
///
/// <para>
/// <b>Since HIS-158 that sentence is checked rather than assumed.</b> Pharmacy computes
/// <c>QuantityUnaccounted</c> and documents it as <i>"This is what bars closure"</i>; this handler used
/// to call <c>recall.Close(...)</c>, which is a <b>lifecycle</b> guard — is this recall in a closable
/// state — and never asked. So <b>the number that was supposed to bar closure was produced by one
/// module and never read by the other</b>, and a closed recall could sit alongside its own open
/// follow-ups: two true records that contradict each other, one saying the recall ran its course while
/// doses were still unchased.
/// </para>
///
/// <para>
/// The override exists because closure is sometimes a judgement call, and the right answer to a
/// judgement call is to record who made it and why — not to forbid it and have it taken by editing the
/// database.
/// </para>
/// </summary>
public sealed class CloseProductRecallCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService,
    RecallReconciliationReader reconciliation)
    : IRequestHandler<CloseProductRecallCommand, Result>
{
    public async Task<Result> Handle(CloseProductRecallCommand request, CancellationToken cancellationToken)
    {
        var recall = await dbContext.ProductRecalls
            .Include(r => r.Lots)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recall is null)
            return Result.Failure(Error.NotFound("Recall.NotFound", $"Recall '{request.Id}' was not found."));

        var readiness = await reconciliation.ReadAsync(request.Id, cancellationToken);
        var overridden = !string.IsNullOrWhiteSpace(request.OverrideReason);

        if (readiness.QuantityUnaccounted > 0m && !overridden)
        {
            return Result.Failure(Error.Conflict(
                "Recall.UnaccountedDoses",
                $"{readiness.QuantityUnaccounted} unit(s) that left the pharmacy are still unaccounted for "
                + $"across {readiness.OpenFollowUps} open follow-up(s). Close them, or supply an override reason."));
        }

        // The note is where the override lives. It is appended rather than replacing the closure note,
        // because both are things a later reader needs: what was concluded, and on what authority it was
        // concluded early.
        var note = overridden
            ? $"{request.ClosureNote}{(string.IsNullOrWhiteSpace(request.ClosureNote) ? "" : " | ")}"
              + $"OVERRIDE by {currentUserService.Username ?? currentUserService.UserId?.ToString() ?? "unknown"} "
              + $"at {dateTimeProvider.UtcNow:O}: closed with {readiness.QuantityUnaccounted} unit(s) unaccounted "
              + $"across {readiness.OpenFollowUps} open follow-up(s). Reason: {request.OverrideReason!.Trim()}"
            : request.ClosureNote;

        try
        {
            recall.Close(currentUserService.UserId, dateTimeProvider.UtcNow, note);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Recall.CannotClose", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Cancel ----------------------------------------------------------------------------------

public sealed record CancelProductRecallCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:recalls:activate";

    public string EntityName => "ProductRecall";

    public string? EntityId => Id.ToString();
}

/// <summary>
/// Withdraws a recall and puts the held stock back. Manufacturers do retract notices, and the stock
/// was only ever held — never destroyed — so this restores it rather than requiring an adjustment.
/// </summary>
public sealed class CancelProductRecallCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<CancelProductRecallCommand, Result>
{
    public async Task<Result> Handle(CancelProductRecallCommand request, CancellationToken cancellationToken)
    {
        var recall = await dbContext.ProductRecalls
            .Include(r => r.Lots)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recall is null)
            return Result.Failure(Error.NotFound("Recall.NotFound", $"Recall '{request.Id}' was not found."));

        var wasActive = recall.Status == ProductRecallStatus.Active;

        try
        {
            recall.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Recall.CannotCancel", ex.Message));
        }

        if (wasActive)
        {
            // Both lookups are fetched once for every affected lot rather than once per lot. A recall
            // is exactly the case with many lots, so a query per lot in this loop is the shape that
            // gets slow on the biggest recalls -- the ones where withdrawal matters most.
            var lotIds = recall.Lots.Select(l => l.StockLotId).ToList();

            var lots = await dbContext.StockLots
                .Where(l => lotIds.Contains(l.Id))
                .ToListAsync(cancellationToken);

            var heldByLot = (await dbContext.StockBalances.AsNoTracking()
                    .Where(b => b.StockLotId != null
                                && lotIds.Contains(b.StockLotId.Value)
                                && b.StockStatus == StockStatus.RecallHold
                                && b.QuantityOnHand > 0)
                    .Select(b => new { StockLotId = b.StockLotId!.Value, b.WarehouseId, b.LocationId, b.QuantityOnHand })
                    .ToListAsync(cancellationToken))
                .GroupBy(b => b.StockLotId)
                .ToDictionary(g => g.Key, g => g.ToList());

            foreach (var recallLot in recall.Lots)
            {
                lots.FirstOrDefault(l => l.Id == recallLot.StockLotId)?.ReleaseRecallBlock();

                if (!heldByLot.TryGetValue(recallLot.StockLotId, out var held))
                    continue;

                foreach (var holding in held.InLockOrder(h => (recall.ItemId, h.WarehouseId)))
                {
                    // One item across many warehouses: ordered by warehouse, the same canonical
                    // sequence as everywhere else, restricted to what varies (HIS-183).
                    await concurrencyLock.AcquireAsync(recall.ItemId, holding.WarehouseId, cancellationToken);

                    var holdOut = InventoryTransaction.Create(
                        InventoryTransactionType.StatusChangeOut,
                        recall.ItemId,
                        holding.WarehouseId,
                        holding.QuantityOnHand,
                        locationId: holding.LocationId,
                        referenceNumber: recall.Number,
                        reasonCode: "RECALL_WITHDRAWN",
                        lotNumber: recallLot.LotNumber,
                        stockLotId: recallLot.StockLotId,
                        stockStatus: StockStatus.RecallHold);

                    var releaseIn = InventoryTransaction.Create(
                        InventoryTransactionType.RecallReleaseIn,
                        recall.ItemId,
                        holding.WarehouseId,
                        holding.QuantityOnHand,
                        locationId: holding.LocationId,
                        referenceNumber: recall.Number,
                        reasonCode: "RECALL_WITHDRAWN",
                        lotNumber: recallLot.LotNumber,
                        stockLotId: recallLot.StockLotId,
                        stockStatus: StockStatus.Available);

                    foreach (var transaction in new[] { holdOut, releaseIn })
                    {
                        await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
                        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
                        await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
                    }
                }
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record GetProductRecallByIdQuery(Guid Id) : IQuery<Result<ProductRecallDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:recalls:read";
}

public sealed class GetProductRecallByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetProductRecallByIdQuery, Result<ProductRecallDto>>
{
    public async Task<Result<ProductRecallDto>> Handle(GetProductRecallByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await RecallProjection
            .Project(dbContext, dbContext.ProductRecalls.AsNoTracking().Where(r => r.Id == request.Id))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ProductRecallDto>(Error.NotFound("Recall.NotFound", $"Recall '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}

public sealed record ListProductRecallsQuery(
    string? Search = null,
    Guid? AfterId = null,
    int PageSize = 20,
    ProductRecallStatus? Status = null,
    RecallClassification? Classification = null,
    Guid? ItemId = null) : IQuery<Result<CursorPagedResult<ProductRecallDto>>>, IRequirePermission, IKeysetPagedQuery, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:recalls:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };
}

/// <summary>The filters the list and its summary share, so the header can never describe a different set than the rows.</summary>
public static class RecallFilters
{
    public static IQueryable<ProductRecall> Apply(
        IQueryable<ProductRecall> recalls, string? search, ProductRecallStatus? status, RecallClassification? classification, Guid? itemId)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            recalls = recalls.Where(r => r.Number.Contains(term)
                                         || (r.ExternalReference != null && r.ExternalReference.Contains(term)));
        }

        if (status is { } s)
            recalls = recalls.Where(r => r.Status == s);

        if (classification is { } c)
            recalls = recalls.Where(r => r.Classification == c);

        if (itemId is { } i)
            recalls = recalls.Where(r => r.ItemId == i);

        return recalls;
    }
}

public sealed class ListProductRecallsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListProductRecallsQuery, Result<CursorPagedResult<ProductRecallDto>>>
{
    public async Task<Result<CursorPagedResult<ProductRecallDto>>> Handle(
        ListProductRecallsQuery request, CancellationToken cancellationToken)
    {
        var filtered = RecallFilters.Apply(
            dbContext.ProductRecalls.AsNoTracking(), request.Search, request.Status, request.Classification, request.ItemId);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await filtered.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            filtered = filtered.Where(r => r.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;
        var page = filtered.OrderByDescending(r => r.Id).Take(pageSize + 1);

        var rows = await RecallProjection.Project(dbContext, page).ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;
        var nextCursor = hasMore ? pageRows[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ProductRecallDto>(pageRows, nextCursor, totalCount));
    }
}

// ---- Impact ----------------------------------------------------------------------------------

public sealed record GetRecallImpactQuery(Guid Id) : IQuery<Result<RecallImpactDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:recalls:read";
}

/// <summary>
/// Answers the question a recall actually poses (spec §21.3, §12.3): which batches were pulled, and
/// which patients already received them. The patient half is a read of the consumption records — it
/// is the reason lot and serial are captured there at all — and returns identifiers only, never
/// clinical content (spec §41).
/// </summary>
public sealed class GetRecallImpactQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetRecallImpactQuery, Result<RecallImpactDto>>
{
    public async Task<Result<RecallImpactDto>> Handle(GetRecallImpactQuery request, CancellationToken cancellationToken)
    {
        var recall = await dbContext.ProductRecalls.AsNoTracking()
            .Include(r => r.Lots)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recall is null)
            return Result.Failure<RecallImpactDto>(Error.NotFound("Recall.NotFound", $"Recall '{request.Id}' was not found."));

        var blockedLots = recall.Lots
            .Select(l => new ProductRecallLotDto(l.Id, l.StockLotId, l.LotNumber, l.QuantityBlocked))
            .ToList();

        var lotIds = blockedLots.Select(l => l.StockLotId).ToList();

        var consumptions = await dbContext.PatientConsumptions.AsNoTracking()
            // Consumption that names no patient (theatre stock, ward floor stock) cannot be chased, so
            // it is excluded rather than listed as an unidentifiable row.
            .Where(c => c.StockLotId != null && c.PatientId != null && lotIds.Contains(c.StockLotId.Value))
            .Select(c => new
            {
                PatientId = c.PatientId!.Value,
                c.EncounterId,
                StockLotId = c.StockLotId!.Value,
                c.Quantity,
                c.ConsumedAt,
            })
            .ToListAsync(cancellationToken);

        var lotNumbersById = blockedLots.ToDictionary(l => l.StockLotId, l => l.LotNumber);

        // Sorted in memory: SQLite, used by the test fixture, cannot ORDER BY a DateTimeOffset column.
        var affected = consumptions
            .OrderByDescending(c => c.ConsumedAt)
            .Select(c => new RecallAffectedPatientDto(
                c.PatientId, c.EncounterId, c.StockLotId,
                lotNumbersById.GetValueOrDefault(c.StockLotId), c.Quantity, c.ConsumedAt))
            .ToList();

        return Result.Success(new RecallImpactDto(
            recall.Id, recall.Number, recall.Status, blockedLots, recall.TotalQuantityBlocked, affected));
    }
}

/// <summary>One projection shared by the list and detail queries, so the two cannot drift apart.</summary>
internal static class RecallProjection
{
    internal static IQueryable<ProductRecallDto> Project(IApplicationDbContext dbContext, IQueryable<ProductRecall> source) =>
        from r in source
        join i in dbContext.Items.AsNoTracking() on r.ItemId equals i.Id
        select new ProductRecallDto(
            r.Id, r.Number, r.ExternalReference, r.ItemId, i.Code, i.Name, i.ArabicName,
            r.Source, r.Classification, r.Status, r.Reason, r.NoticeText,
            r.SupplierId, r.ManufacturerId, r.AnnouncedAt, r.ActivatedAt, r.ClosedAt, r.ClosureNote,
            r.Lots.Sum(l => l.QuantityBlocked), r.Lots.Count, r.CreatedAt);
}
