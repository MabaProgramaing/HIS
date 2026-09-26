using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Disposals;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record DisposalRequestDto(
    Guid Id,
    string Number,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    Guid? LocationId,
    Guid? StockLotId,
    string? LotNumber,
    Guid? StockSerialId,
    decimal Quantity,
    StockStatus SourceStockStatus,
    DisposalReason Reason,
    DisposalMethod Method,
    DisposalRequestStatus Status,
    string Justification,
    decimal? EstimatedValue,
    Guid? RequestedByUserId,
    DateTimeOffset RequestedAt,
    Guid? ApprovedByUserId,
    DateTimeOffset? ApprovedAt,
    string? RejectionReason,
    DateTimeOffset? DisposedAt,
    Guid? DisposedByUserId,
    Guid? WitnessedByUserId,
    string? DestructionCertificateReference,
    Guid? PostedTransactionId,
    string? Notes,
    DateTimeOffset CreatedAt);

// ---- Create ----------------------------------------------------------------------------------

public sealed record CreateDisposalRequestCommand(
    Guid ItemId,
    decimal Quantity,
    Guid WarehouseId,
    DisposalReason Reason,
    DisposalMethod Method,
    string Justification,
    StockStatus SourceStockStatus = StockStatus.Quarantine,
    Guid? LocationId = null,
    Guid? StockLotId = null,
    Guid? StockSerialId = null,
    decimal? EstimatedValue = null,
    string? Notes = null,
    bool SubmitImmediately = true) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:disposals:write";

    public string EntityName => "DisposalRequest";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Raises a request to destroy stock (spec §21.2). Nothing leaves the balance here — the whole point
/// of the document is that authorization comes before the ledger entry. The requested quantity is
/// checked against what the warehouse actually holds in the stated status, so a request cannot be
/// raised for stock that is not there to destroy.
/// </summary>
public sealed class CreateDisposalRequestCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService)
    : IRequestHandler<CreateDisposalRequestCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDisposalRequestCommand request, CancellationToken cancellationToken)
    {
        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.ItemId)
            .Select(i => new { i.Id, i.BaseUomId })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.Validation("Disposal.InvalidItem", "The specified item does not exist."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("Disposal.InvalidWarehouse", "The specified warehouse does not exist."));

        var onHand = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == request.ItemId
                        && b.WarehouseId == request.WarehouseId
                        && b.StockStatus == request.SourceStockStatus
                        && (request.StockLotId == null || b.StockLotId == request.StockLotId))
            .SumAsync(b => (decimal?)b.QuantityOnHand, cancellationToken) ?? 0m;

        if (onHand < request.Quantity)
        {
            return Result.Failure<Guid>(Error.Validation(
                "Disposal.InsufficientStock",
                $"Only {onHand} is held in {request.SourceStockStatus} status; {request.Quantity} cannot be disposed of."));
        }

        var lotNumber = request.StockLotId is { } lotId
            ? await dbContext.StockLots.AsNoTracking().Where(l => l.Id == lotId).Select(l => l.LotNumber).FirstOrDefaultAsync(cancellationToken)
            : null;

        var number = await documentNumberGenerator.GenerateAsync("DSP", cancellationToken);

        DisposalRequest disposal;

        try
        {
            disposal = DisposalRequest.Create(
                _ => number, request.ItemId, request.Quantity, item.BaseUomId, request.WarehouseId,
                request.Reason, request.Method, request.Justification, dateTimeProvider.UtcNow,
                request.SourceStockStatus, request.LocationId, request.StockLotId, lotNumber,
                request.StockSerialId, request.EstimatedValue, currentUserService.UserId, request.Notes);

            if (request.SubmitImmediately)
                disposal.Submit();
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Disposal.Invalid", ex.Message));
        }

        await unitOfWork.Repository<DisposalRequest>().AddAsync(disposal, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(disposal.Id);
    }
}

// ---- Submit ----------------------------------------------------------------------------------

public sealed record SubmitDisposalRequestCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:disposals:write";

    public string EntityName => "DisposalRequest";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DisposalRequest;
}

public sealed class SubmitDisposalRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SubmitDisposalRequestCommand, Result>
{
    public async Task<Result> Handle(SubmitDisposalRequestCommand request, CancellationToken cancellationToken)
    {
        var disposal = await dbContext.DisposalRequests.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (disposal is null)
            return Result.Failure(Error.NotFound("Disposal.NotFound", $"Disposal request '{request.Id}' was not found."));

        try
        {
            disposal.Submit();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Disposal.CannotSubmit", ex.Message));
        }

        unitOfWork.Repository<DisposalRequest>().Update(disposal);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Approve / Reject ------------------------------------------------------------------------

public sealed record ApproveDisposalRequestCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:disposals:approve";

    public string EntityName => "DisposalRequest";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DisposalRequest;
}

/// <summary>
/// Authorizes destruction inline, for disposals that do not route through the workflow platform.
/// Deliberately a different permission from raising the request: destruction is irreversible, so the
/// person who wants stock gone should not be the only person who agrees it should go.
/// </summary>
public sealed class ApproveDisposalRequestCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUserService)
    : IRequestHandler<ApproveDisposalRequestCommand, Result>
{
    public async Task<Result> Handle(ApproveDisposalRequestCommand request, CancellationToken cancellationToken)
    {
        var disposal = await dbContext.DisposalRequests.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (disposal is null)
            return Result.Failure(Error.NotFound("Disposal.NotFound", $"Disposal request '{request.Id}' was not found."));

        // HIS-180: the approver was already assigned from the caller here rather than taken from the
        // request -- this command was in the census's "no approver" group because the COMMAND has no
        // approver field, which is the correct shape, not the defect. What was missing is this refusal:
        // DisposalRequest.Approve takes a Guid?, so an unauthenticated caller silently authorized an
        // irreversible destruction with nobody recorded against it.
        if (currentUserService.UserId is not { } approverUserId)
        {
            return Result.Failure(Error.Unauthorized(
                "Disposal.ApproverUnknown",
                "Authorizing a disposal must be recorded against an authenticated user."));
        }

        // Asked here so the caller gets a NAMED refusal rather than the generic Disposal.CannotApprove the
        // catch below produces (HIS-190). The rule itself is the entity's -- this asks its predicate rather
        // than re-implementing the comparison, so the handler and the invariant cannot disagree about who
        // the requester was.
        if (disposal.IsRequestedBy(approverUserId))
        {
            return Result.Failure(Error.Forbidden(
                "Disposal.CannotApproveOwnRequest",
                "You cannot approve a disposal you requested; destruction needs a second person."));
        }

        try
        {
            disposal.Approve(approverUserId, dateTimeProvider.UtcNow);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Disposal.CannotApprove", ex.Message));
        }

        unitOfWork.Repository<DisposalRequest>().Update(disposal);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record RejectDisposalRequestCommand(Guid Id, string? Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:disposals:approve";

    public string EntityName => "DisposalRequest";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DisposalRequest;
}

public sealed class RejectDisposalRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RejectDisposalRequestCommand, Result>
{
    public async Task<Result> Handle(RejectDisposalRequestCommand request, CancellationToken cancellationToken)
    {
        var disposal = await dbContext.DisposalRequests.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (disposal is null)
            return Result.Failure(Error.NotFound("Disposal.NotFound", $"Disposal request '{request.Id}' was not found."));

        try
        {
            disposal.Reject(request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Disposal.CannotReject", ex.Message));
        }

        unitOfWork.Repository<DisposalRequest>().Update(disposal);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Record the destruction --------------------------------------------------------------------

public sealed record RecordDisposalCommand(
    Guid Id,
    Guid? WitnessedByUserId = null,
    string? DestructionCertificateReference = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:disposals:dispose";

    public string EntityName => "DisposalRequest";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DisposalRequest;
}

/// <summary>
/// Posts the DisposalOut entry and records the destruction evidence (spec §21.2, §34).
///
/// This is the only place stock actually leaves, and it runs only from an approved request — the
/// aggregate enforces that, because unlike every other movement in the module this one has no
/// reversing entry. The availability re-check under the concurrency lock is not redundant with the
/// one at creation: an approval can sit for days, and the stock may have moved in the meantime.
/// </summary>
public sealed class RecordDisposalCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IInventoryConcurrencyLock concurrencyLock,
    ICurrentUserService currentUserService)
    : IRequestHandler<RecordDisposalCommand, Result>
{
    public async Task<Result> Handle(RecordDisposalCommand request, CancellationToken cancellationToken)
    {
        var disposal = await dbContext.DisposalRequests.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (disposal is null)
            return Result.Failure(Error.NotFound("Disposal.NotFound", $"Disposal request '{request.Id}' was not found."));

        if (disposal.Status != DisposalRequestStatus.Approved)
        {
            return Result.Failure(Error.Conflict(
                "Disposal.NotApproved",
                $"Stock cannot be disposed of from {disposal.Status} status; destruction requires an approved request."));
        }

        await concurrencyLock.AcquireAsync(disposal.ItemId, disposal.WarehouseId, cancellationToken);

        var onHand = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == disposal.ItemId
                        && b.WarehouseId == disposal.WarehouseId
                        && b.StockStatus == disposal.SourceStockStatus
                        && (disposal.StockLotId == null || b.StockLotId == disposal.StockLotId))
            .SumAsync(b => (decimal?)b.QuantityOnHand, cancellationToken) ?? 0m;

        if (onHand < disposal.Quantity)
        {
            // Distinct from Disposal.InsufficientStock at creation: that means the request was never
            // satisfiable, this means an approved quantity has since moved. A client keying off the
            // code needs to tell those apart -- one is a mistake, the other is a race.
            return Result.Failure(Error.Conflict(
                "Disposal.StockNoLongerAvailable",
                $"Only {onHand} remains in {disposal.SourceStockStatus} status; the approved {disposal.Quantity} is no longer there to destroy."));
        }

        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.DisposalOut,
            disposal.ItemId,
            disposal.WarehouseId,
            disposal.Quantity,
            locationId: disposal.LocationId,
            referenceNumber: disposal.Number,
            reasonCode: $"DISPOSAL_{disposal.Reason.ToString().ToUpperInvariant()}",
            lotNumber: disposal.LotNumber,
            stockLotId: disposal.StockLotId,
            stockSerialId: disposal.StockSerialId,
            stockStatus: disposal.SourceStockStatus);

        await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
        await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);

        try
        {
            disposal.MarkDisposed(
                transaction.Id, dateTimeProvider.UtcNow, currentUserService.UserId,
                request.WitnessedByUserId, request.DestructionCertificateReference);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Disposal.InvalidEvidence", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Disposal.CannotDispose", ex.Message));
        }

        unitOfWork.Repository<DisposalRequest>().Update(disposal);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Cancel ----------------------------------------------------------------------------------

public sealed record CancelDisposalRequestCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:disposals:write";

    public string EntityName => "DisposalRequest";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DisposalRequest;
}

public sealed class CancelDisposalRequestCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelDisposalRequestCommand, Result>
{
    public async Task<Result> Handle(CancelDisposalRequestCommand request, CancellationToken cancellationToken)
    {
        var disposal = await dbContext.DisposalRequests.FirstOrDefaultAsync(d => d.Id == request.Id, cancellationToken);

        if (disposal is null)
            return Result.Failure(Error.NotFound("Disposal.NotFound", $"Disposal request '{request.Id}' was not found."));

        try
        {
            disposal.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Disposal.CannotCancel", ex.Message));
        }

        unitOfWork.Repository<DisposalRequest>().Update(disposal);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record GetDisposalRequestByIdQuery(Guid Id) : IQuery<Result<DisposalRequestDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:disposals:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetDisposalRequestByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetDisposalRequestByIdQuery, Result<DisposalRequestDto>>
{
    public async Task<Result<DisposalRequestDto>> Handle(GetDisposalRequestByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await DisposalProjection.Project(dbContext, dbContext.DisposalRequests.AsNoTracking()
                .Where(d => d.Id == request.Id)
                .InFacility(dbContext, request.FacilityId, d => d.WarehouseId))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<DisposalRequestDto>(Error.NotFound("Disposal.NotFound", $"Disposal request '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}

public sealed record ListDisposalRequestsQuery(
    string? Search = null,
    Guid? AfterId = null,
    int PageSize = 20,
    DisposalRequestStatus? Status = null,
    DisposalReason? Reason = null,
    Guid? WarehouseId = null,
    Guid? ItemId = null) : IQuery<Result<CursorPagedResult<DisposalRequestDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:disposals:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListDisposalRequestsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDisposalRequestsQuery, Result<CursorPagedResult<DisposalRequestDto>>>
{
    public async Task<Result<CursorPagedResult<DisposalRequestDto>>> Handle(
        ListDisposalRequestsQuery request, CancellationToken cancellationToken)
    {
        // Filters are applied to the entity, before the join-and-project. Predicating on the
        // projected DTO makes the provider try to translate a comparison against a constructed
        // object, which it cannot do.
        var filtered = dbContext.DisposalRequests.AsNoTracking();
        filtered = filtered.InFacility(dbContext, request.FacilityId, d => d.WarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            filtered = filtered.Where(d => d.Number.Contains(search)
                                           || (d.DestructionCertificateReference != null
                                               && d.DestructionCertificateReference.Contains(search)));
        }

        if (request.Status is { } status)
            filtered = filtered.Where(d => d.Status == status);

        if (request.Reason is { } reason)
            filtered = filtered.Where(d => d.Reason == reason);

        if (request.WarehouseId is { } warehouseId)
            filtered = filtered.Where(d => d.WarehouseId == warehouseId);

        if (request.ItemId is { } itemId)
            filtered = filtered.Where(d => d.ItemId == itemId);

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await filtered.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            filtered = filtered.Where(d => d.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        // Order and page on the entity too: sorting the projected DTO makes the provider try to
        // order by a member of a constructed object, which it cannot translate.
        var page = filtered.OrderByDescending(d => d.Id).Take(pageSize + 1);

        var rows = await DisposalProjection.Project(dbContext, page).ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;
        var nextCursor = hasMore ? pageRows[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<DisposalRequestDto>(pageRows, nextCursor, totalCount));
    }
}

/// <summary>
/// One projection shared by the list and detail queries, so the two can never drift into showing
/// different things about the same disposal.
/// </summary>
internal static class DisposalProjection
{
    internal static IQueryable<DisposalRequestDto> Query(IApplicationDbContext dbContext) =>
        Project(dbContext, dbContext.DisposalRequests.AsNoTracking());

    internal static IQueryable<DisposalRequestDto> Project(
        IApplicationDbContext dbContext, IQueryable<DisposalRequest> source) =>
        from d in source
        join i in dbContext.Items.AsNoTracking() on d.ItemId equals i.Id
        join w in dbContext.Warehouses.AsNoTracking() on d.WarehouseId equals w.Id
        select new DisposalRequestDto(
            d.Id, d.Number, d.ItemId, i.Code, i.Name, i.ArabicName,
            d.WarehouseId, w.Name, w.ArabicName, d.LocationId,
            d.StockLotId, d.LotNumber, d.StockSerialId, d.Quantity, d.SourceStockStatus,
            d.Reason, d.Method, d.Status, d.Justification, d.EstimatedValue,
            d.RequestedByUserId, d.RequestedAt, d.ApprovedByUserId, d.ApprovedAt, d.RejectionReason,
            d.DisposedAt, d.DisposedByUserId, d.WitnessedByUserId, d.DestructionCertificateReference,
            d.PostedTransactionId, d.Notes, d.CreatedAt);
}
