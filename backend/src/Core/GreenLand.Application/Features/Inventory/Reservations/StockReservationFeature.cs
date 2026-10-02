using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Reservations;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record StockReservationDto(
    Guid Id,
    string Number,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    decimal Quantity,
    decimal ConsumedQuantity,
    decimal RemainingQuantity,
    ReservationType Type,
    ReservationStrength Strength,
    ReservationStatus Status,
    Guid? SourceReferenceId,
    string? SourceReferenceType,
    Guid? OwnerUserId,
    string? OwnerUserName,
    Guid? StockLotId,
    string? LotNumber,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    string? Notes);

/// <summary>
/// How much of an item is spoken for in a warehouse (spec §38). Available-to-promise is what a
/// planner actually needs: on-hand minus what is already held for someone else.
/// </summary>
public sealed record ReservationCoverageDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    decimal AvailableQuantity,
    decimal HardReservedQuantity,
    decimal SoftReservedQuantity,
    decimal AvailableToPromise,
    int ActiveReservationCount);

// ---- Availability ------------------------------------------------------------------------------

/// <summary>
/// The one place that answers "how much of this can still be promised". Hard reservations already
/// sit in the Reserved bucket rather than Available, so they are not subtracted twice; soft ones do
/// not withhold stock at all and are reported separately for visibility.
/// </summary>
internal static class ReservationAvailability
{
    internal static async Task<decimal> AvailableQuantityAsync(
        IApplicationDbContext dbContext, Guid itemId, Guid warehouseId, Guid? stockLotId, Guid? locationId,
        CancellationToken cancellationToken)
    {
        var query = dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == itemId && b.WarehouseId == warehouseId && b.StockStatus == StockStatus.Available);

        // A lot- or location-specific reservation can only draw on that lot or location.
        if (stockLotId is { } lotId)
            query = query.Where(b => b.StockLotId == lotId);

        if (locationId is { } locId)
            query = query.Where(b => b.LocationId == locId);

        return await query.SumAsync(b => b.QuantityOnHand, cancellationToken);
    }
}

// ---- Create ------------------------------------------------------------------------------------

public sealed record CreateStockReservationCommand(
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    ReservationType Type,
    ReservationStrength Strength = ReservationStrength.Hard,
    Guid? SourceReferenceId = null,
    string? SourceReferenceType = null,
    Guid? StockLotId = null,
    Guid? LocationId = null,
    DateTimeOffset? ExpiresAt = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:reservations:write";

    public string EntityName => "StockReservation";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Claims stock for a patient, procedure, or request (spec §25, §16.3). The advisory lock is taken
/// <em>before</em> the availability read, so two concurrent reservations of the same constrained
/// stock serialize: the second sees the first's hold and is refused rather than both succeeding.
/// This is the spec's "Reservation Race" requirement, and it is why the check and the ledger post
/// must sit inside the one transaction TransactionBehavior opens per command.
///
/// A hard reservation posts a ReservationHold pair moving quantity out of Available and into
/// Reserved. A soft one posts nothing — it records intent for planning without withholding stock, so
/// an urgent case is never blocked by a provisional booking.
/// </summary>
public sealed class CreateStockReservationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService)
    : IRequestHandler<CreateStockReservationCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateStockReservationCommand request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            return Result.Failure<Guid>(Error.Validation("Reservation.InvalidQuantity", "Reserved quantity must be positive."));

        // A sales-order hold belongs to its order line: made on confirmation, drawn down on delivery. One
        // keyed here would point at no line and could never be delivered against.
        if (request.Type == ReservationType.SalesOrder)
            return Result.Failure<Guid>(Error.Validation("Reservation.SalesOrderManaged", "Sales order reservations are made by confirming the sales order."));

        if (request.ExpiresAt is { } expiry && expiry <= dateTimeProvider.UtcNow)
            return Result.Failure<Guid>(Error.Validation("Reservation.ExpiryInPast", "The expiry must be in the future."));

        if (!await dbContext.Items.AsNoTracking().AnyAsync(i => i.Id == request.ItemId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Reservation.InvalidItem", "The specified item does not exist."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Reservation.InvalidWarehouse", "The specified warehouse does not exist."));

        // Lock first, then read: reversing these two lines is exactly the double-allocation bug.
        await concurrencyLock.AcquireAsync(request.ItemId, request.WarehouseId, cancellationToken);

        if (request.Strength == ReservationStrength.Hard)
        {
            var available = await ReservationAvailability.AvailableQuantityAsync(
                dbContext, request.ItemId, request.WarehouseId, request.StockLotId, request.LocationId, cancellationToken);

            if (available < request.Quantity)
            {
                return Result.Failure<Guid>(Error.Conflict(
                    "Reservation.InsufficientAvailableStock",
                    $"Cannot reserve {request.Quantity}; only {available} is available and unreserved."));
            }
        }

        var number = await documentNumberGenerator.GenerateAsync("RSV", cancellationToken);

        var reservation = StockReservation.Create(
            _ => number, request.ItemId, request.WarehouseId, request.Quantity, request.Type, request.Strength,
            request.SourceReferenceId, request.SourceReferenceType, currentUserService.UserId,
            request.StockLotId, request.LocationId, request.ExpiresAt, request.Notes);

        await unitOfWork.Repository<StockReservation>().AddAsync(reservation, cancellationToken);

        if (reservation.HoldsStock)
        {
            await ReservationLedger.PostHoldAsync(
                unitOfWork, dbContext, reservation, request.Quantity, hold: true, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reservation.Id);
    }
}

/// <summary>Posts the paired status move that puts quantity into, or takes it out of, the Reserved bucket.</summary>
internal static class ReservationLedger
{
    internal static async Task PostHoldAsync(
        IUnitOfWork unitOfWork,
        IApplicationDbContext dbContext,
        StockReservation reservation,
        decimal quantity,
        bool hold,
        CancellationToken cancellationToken)
    {
        if (quantity <= 0)
            return;

        var lotNumber = reservation.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        // Holding moves Available -> Reserved; releasing moves it back. Both legs are status moves,
        // so total on-hand never changes -- only which bucket the quantity sits in.
        var (outStatus, inStatus) = hold
            ? (StockStatus.Available, StockStatus.Reserved)
            : (StockStatus.Reserved, StockStatus.Available);

        var outLeg = InventoryTransaction.Create(
            InventoryTransactionType.ReservationHold,
            reservation.ItemId, reservation.WarehouseId, quantity,
            locationId: reservation.LocationId,
            referenceNumber: reservation.Number,
            reasonCode: hold ? "RESERVATION_HOLD" : "RESERVATION_RELEASE",
            lotNumber: lotNumber,
            stockLotId: reservation.StockLotId,
            stockStatus: outStatus);

        var inLeg = InventoryTransaction.Create(
            InventoryTransactionType.ReservationRelease,
            reservation.ItemId, reservation.WarehouseId, quantity,
            locationId: reservation.LocationId,
            referenceNumber: reservation.Number,
            reasonCode: hold ? "RESERVATION_HOLD" : "RESERVATION_RELEASE",
            lotNumber: lotNumber,
            stockLotId: reservation.StockLotId,
            stockStatus: inStatus);

        foreach (var transaction in new[] { outLeg, inLeg })
        {
            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        }
    }
}

// ---- Release -------------------------------------------------------------------------------------

public sealed record ReleaseStockReservationCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:reservations:write";

    public string EntityName => "StockReservation";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockReservation;
}

public sealed class ReleaseStockReservationCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<ReleaseStockReservationCommand, Result>
{
    public async Task<Result> Handle(ReleaseStockReservationCommand request, CancellationToken cancellationToken)
    {
        var reservation = await dbContext.StockReservations.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (reservation is null)
            return Result.Failure(Error.NotFound("Reservation.NotFound", $"Reservation '{request.Id}' was not found."));

        await concurrencyLock.AcquireAsync(reservation.ItemId, reservation.WarehouseId, cancellationToken);

        decimal releasedQuantity;

        try
        {
            releasedQuantity = reservation.Release(dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Reservation.NotActive", ex.Message));
        }

        unitOfWork.Repository<StockReservation>().Update(reservation);

        await ReservationLedger.PostHoldAsync(unitOfWork, dbContext, reservation, releasedQuantity, hold: false, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Convert to issue -------------------------------------------------------------------------

public sealed record ConvertReservationToIssueCommand(
    Guid Id,
    decimal Quantity,
    Guid? DestinationWarehouseId = null,
    string? ReferenceNumber = null) : ICommand<Result>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:reservations:write";

    public string EntityName => "StockReservation";

    public string? EntityId => Id.ToString();

    public IEnumerable<Guid?> WarehouseIds => [DestinationWarehouseId];

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.StockReservation;
}

/// <summary>
/// Issues held stock to whoever it was held for, atomically (spec §16.3). The quantity goes straight
/// out of the Reserved bucket rather than being released to Available first — releasing and then
/// issuing would open a window where another caller could take the stock the reservation was
/// protecting, which defeats the point of having reserved it.
/// </summary>
public sealed class ConvertReservationToIssueCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<ConvertReservationToIssueCommand, Result>
{
    public async Task<Result> Handle(ConvertReservationToIssueCommand request, CancellationToken cancellationToken)
    {
        var reservation = await dbContext.StockReservations.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (reservation is null)
            return Result.Failure(Error.NotFound("Reservation.NotFound", $"Reservation '{request.Id}' was not found."));

        if (request.Quantity <= 0)
            return Result.Failure(Error.Validation("Reservation.InvalidQuantity", "Issued quantity must be positive."));

        await concurrencyLock.AcquireAsync(reservation.ItemId, reservation.WarehouseId, cancellationToken);

        // A soft reservation never withheld anything, so issuing against it must draw on Available
        // and can fail if the stock went elsewhere in the meantime -- which is what "soft" means.
        var issueFromStatus = reservation.HoldsStock ? StockStatus.Reserved : StockStatus.Available;

        var held = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == reservation.ItemId
                        && b.WarehouseId == reservation.WarehouseId
                        && b.LocationId == reservation.LocationId
                        && b.StockLotId == reservation.StockLotId
                        && b.StockStatus == issueFromStatus)
            .SumAsync(b => b.QuantityOnHand, cancellationToken);

        if (held < request.Quantity)
        {
            return Result.Failure(Error.Conflict(
                "Reservation.InsufficientStock",
                $"Cannot issue {request.Quantity}; only {held} is held in {issueFromStatus} for this reservation."));
        }

        try
        {
            reservation.Consume(request.Quantity, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Reservation.CannotConsume", ex.Message));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return Result.Failure(Error.Validation("Reservation.InvalidQuantity", ex.Message));
        }

        var lotNumber = reservation.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        var issue = InventoryTransaction.Create(
            InventoryTransactionType.Issue,
            reservation.ItemId,
            reservation.WarehouseId,
            request.Quantity,
            locationId: reservation.LocationId,
            referenceNumber: request.ReferenceNumber ?? reservation.Number,
            reasonCode: "RESERVATION_ISSUE",
            lotNumber: lotNumber,
            destinationWarehouseId: request.DestinationWarehouseId,
            stockLotId: reservation.StockLotId,
            stockStatus: issueFromStatus);

        issue.RaiseIssued();

        unitOfWork.Repository<StockReservation>().Update(reservation);
        await unitOfWork.Repository<InventoryTransaction>().AddAsync(issue, cancellationToken);
        await StockBalanceProjector.ApplyAsync(dbContext, issue, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, issue, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Expire stale ---------------------------------------------------------------------------------

/// <summary>
/// Deliberately carries no <c>IRequirePermission</c>: the scheduled sweep runs with no signed-in
/// user, and the pipeline's authorization behaviour would reject it as unauthenticated. Callers
/// arriving over HTTP go through <see cref="RequestReservationExpirySweepCommand"/>, which carries
/// the permission.
/// </summary>
public sealed record ExpireStaleReservationsCommand : ICommand<Result<int>>, ISystemDispatchedRequest;

/// <summary>The permission-gated entry point for the same sweep, used by the on-demand endpoint.</summary>
public sealed record RequestReservationExpirySweepCommand : ICommand<Result<int>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:reservations:write";

    public string EntityName => "StockReservation";
}

/// <remarks>
/// Invokes the sweep handler directly rather than dispatching <see cref="ExpireStaleReservationsCommand"/>
/// through <c>ISender</c>: this command is already inside the transaction the pipeline opened for it,
/// and a nested <c>Send</c> would run the pipeline again and begin a second transaction on the same
/// connection, which EF refuses. Permission and audit are carried by this command; the inner one has
/// nothing of its own to skip. Same shape as <c>AcceptReplenishmentSuggestionCommandHandler</c>.
/// </remarks>
public sealed class RequestReservationExpirySweepCommandHandler(
    IRequestHandler<ExpireStaleReservationsCommand, Result<int>> expireStaleReservations)
    : IRequestHandler<RequestReservationExpirySweepCommand, Result<int>>
{
    public Task<Result<int>> Handle(RequestReservationExpirySweepCommand request, CancellationToken cancellationToken) =>
        expireStaleReservations.Handle(new ExpireStaleReservationsCommand(), cancellationToken);
}

/// <summary>
/// Releases reservations whose expiry has passed (spec §25.3). Stock held by a lapsed claim is stock
/// nobody can use, so this runs on a schedule as well as on demand; each reservation is locked
/// individually so the sweep does not block unrelated activity across the whole warehouse.
/// </summary>
public sealed class ExpireStaleReservationsCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock)
    : IRequestHandler<ExpireStaleReservationsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(ExpireStaleReservationsCommand request, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        // The DateTimeOffset comparison is done in memory: SQLite cannot translate it, and the
        // candidate set is only the active reservations that carry an expiry at all.
        var expiringReservations = await dbContext.StockReservations
            .Where(r => r.Status == ReservationStatus.Active && r.ExpiresAt != null)
            .ToListAsync(cancellationToken);

        // Ordered by the lock key, which is what stops two concurrent sweeps deadlocking.
        //
        // HIS-183: this used to sort ItemId then WarehouseId. Self-consistent, so two sweeps were safe
        // from each other -- but the OPPOSITE of the warehouse-then-item order every other multi-lock
        // site uses, and a sweep spans many warehouses. A sweep and a receipt touching the same two
        // pairs could therefore each hold the lock the other was waiting for. It now goes through the
        // one ordering helper, so "the same order" is a property of the code rather than of two
        // comments happening to agree. Each
        // advisory lock is transaction-scoped and so is held until the whole sweep commits; taking
        // them in an order that depends on how Postgres happened to return the rows means one sweep
        // can hold (A) wanting (B) while the other holds (B) wanting (A). A single global order
        // makes that impossible. Invisible on SQLite, where the lock is a no-op.
        var stale = expiringReservations
            .Where(r => r.IsExpired(now))
            .InLockOrder(r => (r.ItemId, r.WarehouseId))
            .ToList();

        foreach (var reservation in stale)
        {
            await concurrencyLock.AcquireAsync(reservation.ItemId, reservation.WarehouseId, cancellationToken);

            var releasedQuantity = reservation.Release(now, expired: true);

            unitOfWork.Repository<StockReservation>().Update(reservation);

            await ReservationLedger.PostHoldAsync(unitOfWork, dbContext, reservation, releasedQuantity, hold: false, cancellationToken);
        }

        if (stale.Count > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(stale.Count);
    }
}

// ---- Queries ---------------------------------------------------------------------------------------

public sealed record ListStockReservationsQuery(
    string? Search,
    Guid? AfterId,
    int PageSize = 20,
    ReservationStatus? Status = null,
    ReservationType? Type = null,
    Guid? ItemId = null,
    Guid? WarehouseId = null) : IQuery<Result<CursorPagedResult<StockReservationDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:reservations:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListStockReservationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListStockReservationsQuery, Result<CursorPagedResult<StockReservationDto>>>
{
    public async Task<Result<CursorPagedResult<StockReservationDto>>> Handle(
        ListStockReservationsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.StockReservations.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, r => r.WarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(r => r.Number.Contains(search));
        }

        if (request.Status is { } status)
            query = query.Where(r => r.Status == status);

        if (request.Type is { } type)
            query = query.Where(r => r.Type == type);

        if (request.ItemId is { } itemId)
            query = query.Where(r => r.ItemId == itemId);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(r => r.WarehouseId == warehouseId);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(r => r.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var reservations = await query
            .OrderByDescending(r => r.Id)
            .Take(pageSize + 1)
            .Select(r => new
            {
                r.Id,
                r.Number,
                r.ItemId,
                r.WarehouseId,
                r.Quantity,
                r.ConsumedQuantity,
                r.Type,
                r.Strength,
                r.Status,
                r.SourceReferenceId,
                r.SourceReferenceType,
                r.OwnerUserId,
                r.StockLotId,
                r.ExpiresAt,
                r.CreatedAt,
                r.ClosedAt,
                r.Notes,
            })
            .ToListAsync(cancellationToken);

        var hasMore = reservations.Count > pageSize;
        var pageRows = hasMore ? reservations.Take(pageSize).ToList() : reservations;

        var itemIds = pageRows.Select(r => r.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouseIds = pageRows.Select(r => r.WarehouseId).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var lotIds = pageRows.Where(r => r.StockLotId.HasValue).Select(r => r.StockLotId!.Value).Distinct().ToList();

        var lotNumbers = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .Select(l => new { l.Id, l.LotNumber })
            .ToDictionaryAsync(l => l.Id, l => l.LotNumber, cancellationToken);

        var ownerIds = pageRows.Where(r => r.OwnerUserId.HasValue).Select(r => r.OwnerUserId!.Value).Distinct().ToList();

        var ownerNames = await dbContext.AppUsers.AsNoTracking()
            .Where(u => ownerIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Username })
            .ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);

        var dtos = pageRows
            .Select(r => new StockReservationDto(
                r.Id, r.Number, r.ItemId, items[r.ItemId].Code, items[r.ItemId].Name, items[r.ItemId].ArabicName,
                r.WarehouseId, warehouses[r.WarehouseId].Name, warehouses[r.WarehouseId].ArabicName,
                r.Quantity, r.ConsumedQuantity, r.Quantity - r.ConsumedQuantity,
                r.Type, r.Strength, r.Status, r.SourceReferenceId, r.SourceReferenceType,
                r.OwnerUserId, r.OwnerUserId is { } o ? ownerNames.GetValueOrDefault(o) : null,
                r.StockLotId, r.StockLotId is { } l ? lotNumbers.GetValueOrDefault(l) : null,
                r.ExpiresAt, r.CreatedAt, r.ClosedAt, r.Notes))
            .ToList();

        var nextCursor = hasMore ? dtos[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<StockReservationDto>(dtos, nextCursor, totalCount));
    }
}

public sealed record GetReservationCoverageQuery(Guid? WarehouseId = null)
    : IQuery<Result<IReadOnlyList<ReservationCoverageDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:reservations:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

/// <summary>
/// Reservation pressure per item (spec §38): what is on hand, what is held, and what can still be
/// promised. Only items with an active reservation appear — the report is about contention, and an
/// item nobody has claimed has none.
/// </summary>
public sealed class GetReservationCoverageQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetReservationCoverageQuery, Result<IReadOnlyList<ReservationCoverageDto>>>
{
    public async Task<Result<IReadOnlyList<ReservationCoverageDto>>> Handle(
        GetReservationCoverageQuery request, CancellationToken cancellationToken)
    {
        var reservationQuery = dbContext.StockReservations.AsNoTracking()
            .Where(r => r.Status == ReservationStatus.Active)
            .InFacility(dbContext, request.FacilityId, r => r.WarehouseId);

        if (request.WarehouseId is { } filterWarehouseId)
            reservationQuery = reservationQuery.Where(r => r.WarehouseId == filterWarehouseId);

        var reservations = await reservationQuery
            .Select(r => new { r.ItemId, r.WarehouseId, r.Quantity, r.ConsumedQuantity, r.Strength })
            .ToListAsync(cancellationToken);

        if (reservations.Count == 0)
            return Result.Success<IReadOnlyList<ReservationCoverageDto>>([]);

        var pairs = reservations.Select(r => new { r.ItemId, r.WarehouseId }).Distinct().ToList();
        var itemIds = pairs.Select(p => p.ItemId).Distinct().ToList();
        var warehouseIds = pairs.Select(p => p.WarehouseId).Distinct().ToList();

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId) && warehouseIds.Contains(b.WarehouseId) && b.StockStatus == StockStatus.Available)
            .Select(b => new { b.ItemId, b.WarehouseId, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var results = pairs
            .Select(pair =>
            {
                var forPair = reservations.Where(r => r.ItemId == pair.ItemId && r.WarehouseId == pair.WarehouseId).ToList();

                var available = balances
                    .Where(b => b.ItemId == pair.ItemId && b.WarehouseId == pair.WarehouseId)
                    .Sum(b => b.QuantityOnHand);

                var hardReserved = forPair.Where(r => r.Strength == ReservationStrength.Hard).Sum(r => r.Quantity - r.ConsumedQuantity);
                var softReserved = forPair.Where(r => r.Strength == ReservationStrength.Soft).Sum(r => r.Quantity - r.ConsumedQuantity);

                return new ReservationCoverageDto(
                    pair.ItemId, items[pair.ItemId].Code, items[pair.ItemId].Name, items[pair.ItemId].ArabicName,
                    pair.WarehouseId, warehouses[pair.WarehouseId].Name, warehouses[pair.WarehouseId].ArabicName,
                    available, hardReserved, softReserved,
                    // Hard holds already left the Available bucket, so only soft claims are netted off.
                    available - softReserved,
                    forPair.Count);
            })
            .OrderBy(r => r.ItemCode)
            .ToList();

        return Result.Success<IReadOnlyList<ReservationCoverageDto>>(results);
    }
}
