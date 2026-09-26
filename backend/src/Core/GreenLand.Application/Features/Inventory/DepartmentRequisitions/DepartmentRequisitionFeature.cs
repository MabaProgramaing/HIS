using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.DepartmentRequisitions;

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record DepartmentRequisitionLineDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal RequestedQuantity,
    decimal IssuedQuantity,
    decimal UnfulfilledQuantity,
    decimal OutstandingQuantity,
    string? UnfulfilledReason,
    string? Note,
    // AvailableAtSupplier is what the supplying store can actually cover right now (spec §14.2).
    decimal AvailableAtSupplier);

public sealed record DepartmentRequisitionDto(
    Guid Id,
    string Number,
    Guid RequestingWarehouseId,
    string RequestingWarehouseName,
    string? RequestingWarehouseArabicName,
    Guid SupplyingWarehouseId,
    string SupplyingWarehouseName,
    string? SupplyingWarehouseArabicName,
    DateOnly? NeededByDate,
    DepartmentRequisitionPriority Priority,
    DepartmentRequisitionStatus Status,
    Guid? PatientReferenceId,
    Guid? ProcedureReferenceId,
    string? CostCenterReference,
    Guid? DestinationLocationId,
    string? DestinationLocationName,
    Guid? RequestedByUserId,
    string? RequestedByUserName,
    Guid? IssuedByUserId,
    string? IssuedByUserName,
    DateTimeOffset? IssuedAt,
    Guid? ReceivedByUserId,
    string? ReceivedByUserName,
    DateTimeOffset? ReceivedAt,
    string? Notes,
    string? ClosureExplanation,
    decimal TotalRequestedQuantity,
    decimal TotalIssuedQuantity,
    decimal TotalOutstandingQuantity,
    bool HasBackorder,
    DateTimeOffset CreatedAt,
    IReadOnlyList<DepartmentRequisitionLineDto> Lines);

public sealed record DepartmentRequisitionSummaryDto(
    Guid Id,
    string Number,
    string RequestingWarehouseName,
    string? RequestingWarehouseArabicName,
    string SupplyingWarehouseName,
    string? SupplyingWarehouseArabicName,
    DateOnly? NeededByDate,
    DepartmentRequisitionPriority Priority,
    DepartmentRequisitionStatus Status,
    decimal TotalRequestedQuantity,
    decimal TotalOutstandingQuantity,
    bool HasBackorder,
    DateTimeOffset CreatedAt);

public sealed record CreateDepartmentRequisitionLineInput(Guid ItemId, decimal RequestedQuantity, string? Note = null);

// ---- Create ------------------------------------------------------------------------------------

public sealed record CreateDepartmentRequisitionCommand(
    Guid RequestingWarehouseId,
    Guid SupplyingWarehouseId,
    IReadOnlyList<CreateDepartmentRequisitionLineInput> Lines,
    DepartmentRequisitionPriority Priority = DepartmentRequisitionPriority.Routine,
    DateOnly? NeededByDate = null,
    Guid? PatientReferenceId = null,
    Guid? ProcedureReferenceId = null,
    string? CostCenterReference = null,
    Guid? DestinationLocationId = null,
    string? Notes = null,
    bool SubmitImmediately = true) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:department-requisitions:write";

    public string EntityName => "DepartmentRequisition";

    public IEnumerable<Guid?> WarehouseIds => [RequestingWarehouseId, SupplyingWarehouseId];
}

public sealed class CreateDepartmentRequisitionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService)
    : IRequestHandler<CreateDepartmentRequisitionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateDepartmentRequisitionCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
            return Result.Failure<Guid>(Error.Validation("DepartmentRequisition.NoLines", "A requisition needs at least one line."));

        var warehouseIds = new[] { request.RequestingWarehouseId, request.SupplyingWarehouseId };

        var knownWarehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .CountAsync(cancellationToken);

        if (knownWarehouses != warehouseIds.Distinct().Count())
            return Result.Failure<Guid>(Error.Validation("DepartmentRequisition.InvalidWarehouse", "One or more specified warehouses do not exist."));

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();

        var knownItems = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .CountAsync(cancellationToken);

        if (knownItems != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("DepartmentRequisition.InvalidItem", "One or more specified items do not exist."));

        var number = await documentNumberGenerator.GenerateAsync("DRQ", cancellationToken);

        DepartmentRequisition requisition;

        try
        {
            requisition = DepartmentRequisition.Create(
                _ => number, request.RequestingWarehouseId, request.SupplyingWarehouseId, request.Priority,
                request.NeededByDate, request.PatientReferenceId, request.ProcedureReferenceId,
                request.CostCenterReference, request.DestinationLocationId, currentUserService.UserId, request.Notes);

            foreach (var line in request.Lines)
                requisition.AddLine(line.ItemId, line.RequestedQuantity, line.Note);

            if (request.SubmitImmediately)
                requisition.Submit();
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DepartmentRequisition.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("DepartmentRequisition.Invalid", ex.Message));
        }

        await unitOfWork.Repository<DepartmentRequisition>().AddAsync(requisition, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(requisition.Id);
    }
}

// ---- Lifecycle transitions ---------------------------------------------------------------------

public sealed record SubmitDepartmentRequisitionCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:department-requisitions:write";

    public string EntityName => "DepartmentRequisition";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DepartmentRequisition;
}

public sealed class SubmitDepartmentRequisitionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<SubmitDepartmentRequisitionCommand, Result>
{
    public async Task<Result> Handle(SubmitDepartmentRequisitionCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.DepartmentRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("DepartmentRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            requisition.Submit();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DepartmentRequisition.CannotSubmit", ex.Message));
        }

        unitOfWork.Repository<DepartmentRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record ApproveDepartmentRequisitionCommand(Guid Id, bool Approved)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:department-requisitions:approve";

    public string EntityName => "DepartmentRequisition";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DepartmentRequisition;
}

public sealed class ApproveDepartmentRequisitionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ApproveDepartmentRequisitionCommand, Result>
{
    public async Task<Result> Handle(ApproveDepartmentRequisitionCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.DepartmentRequisitions.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("DepartmentRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            requisition.RecordApprovalOutcome(request.Approved);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DepartmentRequisition.CannotApprove", ex.Message));
        }

        unitOfWork.Repository<DepartmentRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record RecordUnfulfilledQuantityCommand(Guid Id, Guid LineId, decimal Quantity, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:department-requisitions:write";

    public string EntityName => "DepartmentRequisition";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DepartmentRequisition;
}

/// <summary>
/// Writes off outstanding quantity the supplying store will not send (spec §14.2). Distinct from
/// simply closing the requisition: this says what happened to the shortfall, rather than letting it
/// disappear when the document closes.
/// </summary>
public sealed class RecordUnfulfilledQuantityCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RecordUnfulfilledQuantityCommand, Result>
{
    public async Task<Result> Handle(RecordUnfulfilledQuantityCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.DepartmentRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("DepartmentRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            requisition.RecordUnfulfilled(request.LineId, request.Quantity, request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("DepartmentRequisition.InvalidUnfulfilled", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DepartmentRequisition.InvalidUnfulfilled", ex.Message));
        }

        unitOfWork.Repository<DepartmentRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record CloseDepartmentRequisitionCommand(Guid Id, string? Explanation)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:department-requisitions:write";

    public string EntityName => "DepartmentRequisition";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DepartmentRequisition;
}

public sealed class CloseDepartmentRequisitionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CloseDepartmentRequisitionCommand, Result>
{
    public async Task<Result> Handle(CloseDepartmentRequisitionCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.DepartmentRequisitions
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("DepartmentRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            requisition.Close(request.Explanation);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DepartmentRequisition.CannotClose", ex.Message));
        }

        unitOfWork.Repository<DepartmentRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

public sealed record CancelDepartmentRequisitionCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:department-requisitions:write";

    public string EntityName => "DepartmentRequisition";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.DepartmentRequisition;
}

public sealed class CancelDepartmentRequisitionCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelDepartmentRequisitionCommand, Result>
{
    public async Task<Result> Handle(CancelDepartmentRequisitionCommand request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.DepartmentRequisitions.FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (requisition is null)
            return Result.Failure(Error.NotFound("DepartmentRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        try
        {
            requisition.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("DepartmentRequisition.CannotCancel", ex.Message));
        }

        unitOfWork.Repository<DepartmentRequisition>().Update(requisition);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Queries ---------------------------------------------------------------------------------

public sealed record GetDepartmentRequisitionByIdQuery(Guid Id)
    : IQuery<Result<DepartmentRequisitionDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:department-requisitions:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetDepartmentRequisitionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetDepartmentRequisitionByIdQuery, Result<DepartmentRequisitionDto>>
{
    public async Task<Result<DepartmentRequisitionDto>> Handle(
        GetDepartmentRequisitionByIdQuery request, CancellationToken cancellationToken)
    {
        var requisition = await dbContext.DepartmentRequisitions.AsNoTracking()
            .Where(r => r.Id == request.Id)
            .InFacility(dbContext, request.FacilityId, r => r.RequestingWarehouseId, r => r.SupplyingWarehouseId)
            .Select(r => new
            {
                r.Id,
                r.Number,
                r.RequestingWarehouseId,
                r.SupplyingWarehouseId,
                r.NeededByDate,
                r.Priority,
                r.Status,
                r.PatientReferenceId,
                r.ProcedureReferenceId,
                r.CostCenterReference,
                r.DestinationLocationId,
                r.RequestedByUserId,
                r.IssuedByUserId,
                r.IssuedAt,
                r.ReceivedByUserId,
                r.ReceivedAt,
                r.Notes,
                r.ClosureExplanation,
                r.CreatedAt,
                Lines = r.Lines.Select(l => new
                {
                    l.Id,
                    l.ItemId,
                    l.RequestedQuantity,
                    l.IssuedQuantity,
                    l.UnfulfilledQuantity,
                    l.UnfulfilledReason,
                    l.Note,
                }).ToList(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (requisition is null)
            return Result.Failure<DepartmentRequisitionDto>(Error.NotFound("DepartmentRequisition.NotFound", $"Requisition '{request.Id}' was not found."));

        var warehouseIds = new[] { requisition.RequestingWarehouseId, requisition.SupplyingWarehouseId };

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var itemIds = requisition.Lines.Select(l => l.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        // The availability panel: what the supplying store can actually cover today (spec §14.2).
        var availability = await dbContext.StockBalances.AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId)
                        && b.WarehouseId == requisition.SupplyingWarehouseId
                        && b.StockStatus == StockStatus.Available)
            .GroupBy(b => b.ItemId)
            .Select(g => new { ItemId = g.Key, Quantity = g.Sum(b => b.QuantityOnHand) })
            .ToDictionaryAsync(x => x.ItemId, x => x.Quantity, cancellationToken);

        var locationName = requisition.DestinationLocationId is { } locationId
            ? await dbContext.WarehouseLocations.AsNoTracking().Where(l => l.Id == locationId).Select(l => l.Name).FirstOrDefaultAsync(cancellationToken)
            : null;

        var userIds = new[] { requisition.RequestedByUserId, requisition.IssuedByUserId, requisition.ReceivedByUserId }
            .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();

        var userNames = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Username })
            .ToDictionaryAsync(u => u.Id, u => u.Username, cancellationToken);

        var lineDtos = requisition.Lines
            .Select(l => new DepartmentRequisitionLineDto(
                l.Id, l.ItemId, items[l.ItemId].Code, items[l.ItemId].Name, items[l.ItemId].ArabicName,
                l.RequestedQuantity, l.IssuedQuantity, l.UnfulfilledQuantity,
                l.RequestedQuantity - l.IssuedQuantity - l.UnfulfilledQuantity,
                l.UnfulfilledReason, l.Note, availability.GetValueOrDefault(l.ItemId, 0m)))
            .ToList();

        return Result.Success(new DepartmentRequisitionDto(
            requisition.Id, requisition.Number,
            requisition.RequestingWarehouseId, warehouses[requisition.RequestingWarehouseId].Name, warehouses[requisition.RequestingWarehouseId].ArabicName,
            requisition.SupplyingWarehouseId, warehouses[requisition.SupplyingWarehouseId].Name, warehouses[requisition.SupplyingWarehouseId].ArabicName,
            requisition.NeededByDate, requisition.Priority, requisition.Status,
            requisition.PatientReferenceId, requisition.ProcedureReferenceId, requisition.CostCenterReference,
            requisition.DestinationLocationId, locationName,
            requisition.RequestedByUserId, requisition.RequestedByUserId is { } rq ? userNames.GetValueOrDefault(rq) : null,
            requisition.IssuedByUserId, requisition.IssuedByUserId is { } iss ? userNames.GetValueOrDefault(iss) : null,
            requisition.IssuedAt,
            requisition.ReceivedByUserId, requisition.ReceivedByUserId is { } rec ? userNames.GetValueOrDefault(rec) : null,
            requisition.ReceivedAt, requisition.Notes, requisition.ClosureExplanation,
            lineDtos.Sum(l => l.RequestedQuantity), lineDtos.Sum(l => l.IssuedQuantity),
            lineDtos.Sum(l => l.OutstandingQuantity), lineDtos.Any(l => l.OutstandingQuantity > 0),
            requisition.CreatedAt, lineDtos));
    }
}

public sealed record ListDepartmentRequisitionsQuery(
    string? Search,
    Guid? AfterId,
    int PageSize = 20,
    DepartmentRequisitionStatus? Status = null,
    Guid? SupplyingWarehouseId = null,
    Guid? RequestingWarehouseId = null,
    bool? BackorderedOnly = null) : IQuery<Result<CursorPagedResult<DepartmentRequisitionSummaryDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:department-requisitions:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListDepartmentRequisitionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListDepartmentRequisitionsQuery, Result<CursorPagedResult<DepartmentRequisitionSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<DepartmentRequisitionSummaryDto>>> Handle(
        ListDepartmentRequisitionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.DepartmentRequisitions.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, r => r.RequestingWarehouseId, r => r.SupplyingWarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(r => r.Number.Contains(search));
        }

        if (request.Status is { } status)
            query = query.Where(r => r.Status == status);

        if (request.SupplyingWarehouseId is { } supplyingId)
            query = query.Where(r => r.SupplyingWarehouseId == supplyingId);

        if (request.RequestingWarehouseId is { } requestingId)
            query = query.Where(r => r.RequestingWarehouseId == requestingId);

        if (request.BackorderedOnly == true)
        {
            query = query.Where(r => r.Lines.Any(l => l.RequestedQuantity - l.IssuedQuantity - l.UnfulfilledQuantity > 0)
                                     && r.Status != DepartmentRequisitionStatus.Cancelled
                                     && r.Status != DepartmentRequisitionStatus.Rejected);
        }

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(r => r.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var rows = await query
            .OrderByDescending(r => r.Id)
            .Take(pageSize + 1)
            .Select(r => new
            {
                r.Id,
                r.Number,
                r.RequestingWarehouseId,
                r.SupplyingWarehouseId,
                r.NeededByDate,
                r.Priority,
                r.Status,
                r.CreatedAt,
                TotalRequested = r.Lines.Sum(l => l.RequestedQuantity),
                TotalOutstanding = r.Lines.Sum(l => l.RequestedQuantity - l.IssuedQuantity - l.UnfulfilledQuantity),
            })
            .ToListAsync(cancellationToken);

        var hasMore = rows.Count > pageSize;
        var pageRows = hasMore ? rows.Take(pageSize).ToList() : rows;

        var warehouseIds = pageRows.SelectMany(r => new[] { r.RequestingWarehouseId, r.SupplyingWarehouseId }).Distinct().ToList();

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var dtos = pageRows
            .Select(r => new DepartmentRequisitionSummaryDto(
                r.Id, r.Number,
                warehouses[r.RequestingWarehouseId].Name, warehouses[r.RequestingWarehouseId].ArabicName,
                warehouses[r.SupplyingWarehouseId].Name, warehouses[r.SupplyingWarehouseId].ArabicName,
                r.NeededByDate, r.Priority, r.Status, r.TotalRequested, r.TotalOutstanding,
                r.TotalOutstanding > 0, r.CreatedAt))
            .ToList();

        var nextCursor = hasMore ? dtos[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<DepartmentRequisitionSummaryDto>(dtos, nextCursor, totalCount));
    }
}
