using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.InventoryAdjustments;

/// <summary>
/// Configurable reason codes for an adjustment line (spec §24.1). Seeded as constants; a future
/// admin screen could make the set data-driven.
/// </summary>
public static class AdjustmentReasonCodes
{
    public static readonly string[] All =
    [
        "COUNT_VARIANCE", "DAMAGE_FOUND", "EXPIRY_WRITE_OFF", "SYSTEM_CORRECTION",
        "THEFT_LOSS", "FOUND_STOCK", "REPACKAGING", "SAMPLE_CONSUMED", "OTHER",
    ];

    public static bool IsValid(string code) => All.Contains(code, StringComparer.OrdinalIgnoreCase);
}

// ---- DTOs ------------------------------------------------------------------------------------

public sealed record InventoryAdjustmentLineDto(
    Guid Id, Guid ItemId, string ItemCode, Guid? LocationId, Guid? StockLotId, string StockStatus,
    decimal BeforeQuantity, decimal AfterQuantity, decimal DifferenceQuantity, string ReasonCode,
    decimal? ValueImpact, string? Note);

public sealed record InventoryAdjustmentDto(
    Guid Id, string Number, Guid WarehouseId, string Status, Guid? SourceCountId, string? Note,
    decimal TotalAbsoluteDifference, decimal TotalValueImpact, DateTimeOffset CreatedAt, DateTimeOffset? PostedAt,
    IReadOnlyList<InventoryAdjustmentLineDto> Lines);

public sealed record InventoryAdjustmentSummaryDto(
    Guid Id, string Number, Guid WarehouseId, string Status, decimal TotalAbsoluteDifference,
    decimal TotalValueImpact, DateTimeOffset CreatedAt);

public sealed record CreateInventoryAdjustmentLineInput(
    Guid ItemId, Guid? LocationId, Guid? StockLotId, StockStatus StockStatus,
    decimal BeforeQuantity, decimal AfterQuantity, string ReasonCode, decimal? ValueImpact, string? Note);

// ---- Create --------------------------------------------------------------------------------

public sealed record CreateInventoryAdjustmentCommand(
    Guid WarehouseId, string? Note, IReadOnlyList<CreateInventoryAdjustmentLineInput> Lines, Guid? SourceCountId = null)
    : ICommand<Result<Guid>>, IRequirePermission, IWarehouseScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:adjustments:write";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];

    public string EntityName => "InventoryAdjustment";

    public string? Summary => $"Inventory adjustment created for warehouse {WarehouseId}";
}

public sealed class CreateInventoryAdjustmentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDocumentNumberGenerator documentNumberGenerator)
    : IRequestHandler<CreateInventoryAdjustmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateInventoryAdjustmentCommand request, CancellationToken cancellationToken)
    {
        if (request.Lines.Count == 0)
            return Result.Failure<Guid>(Error.Validation("InventoryAdjustment.NoLines", "An adjustment needs at least one line."));

        if (!await dbContext.Warehouses.AsNoTracking().AnyAsync(w => w.Id == request.WarehouseId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("InventoryAdjustment.InvalidWarehouse", "The specified warehouse does not exist."));

        foreach (var line in request.Lines)
        {
            if (!AdjustmentReasonCodes.IsValid(line.ReasonCode))
                return Result.Failure<Guid>(Error.Validation("InventoryAdjustment.InvalidReasonCode", $"'{line.ReasonCode}' is not a recognised reason code."));
        }

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();
        var knownItems = await dbContext.Items.AsNoTracking().Where(i => itemIds.Contains(i.Id)).Select(i => i.Id).ToListAsync(cancellationToken);
        if (knownItems.Count != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("InventoryAdjustment.InvalidItem", "One or more specified items do not exist."));

        var number = await documentNumberGenerator.GenerateAsync("ADJ", cancellationToken);
        var adjustment = InventoryAdjustment.Create(_ => number, request.WarehouseId, request.SourceCountId, request.Note);

        foreach (var line in request.Lines)
        {
            try
            {
                adjustment.AddLine(line.ItemId, line.LocationId, line.StockLotId, line.StockStatus,
                    line.BeforeQuantity, line.AfterQuantity, line.ReasonCode, line.ValueImpact, line.Note);
            }
            catch (ArgumentException ex)
            {
                return Result.Failure<Guid>(Error.Validation("InventoryAdjustment.InvalidLine", ex.Message));
            }
        }

        await unitOfWork.Repository<InventoryAdjustment>().AddAsync(adjustment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(adjustment.Id);
    }
}

// ---- Propose (may start a workflow) ------------------------------------------------------

public sealed record ProposeInventoryAdjustmentCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:adjustments:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.InventoryAdjustment;

    public string EntityName => "InventoryAdjustment";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Inventory adjustment {Id} proposed";
}

public sealed class ProposeInventoryAdjustmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<ProposeInventoryAdjustmentCommand, Result>
{
    public async Task<Result> Handle(ProposeInventoryAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var adjustment = await dbContext.InventoryAdjustments
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (adjustment is null)
            return Result.Failure(Error.NotFound("InventoryAdjustment.NotFound", $"Adjustment '{request.Id}' was not found."));

        try
        {
            // Propose() raises InventoryAdjustmentProposedDomainEvent, which the workflow start seam
            // reacts to; with no published definition it degrades to inline authorization.
            adjustment.Propose();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("InventoryAdjustment.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<InventoryAdjustment>().Update(adjustment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Authorize (inline) -----------------------------------------------------------------

public sealed record AuthorizeInventoryAdjustmentCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:adjustments:authorize";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.InventoryAdjustment;

    public string EntityName => "InventoryAdjustment";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Inventory adjustment {Id} authorized";
}

public sealed class AuthorizeInventoryAdjustmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<AuthorizeInventoryAdjustmentCommand, Result>
{
    public async Task<Result> Handle(AuthorizeInventoryAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var adjustment = await dbContext.InventoryAdjustments.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (adjustment is null)
            return Result.Failure(Error.NotFound("InventoryAdjustment.NotFound", $"Adjustment '{request.Id}' was not found."));

        try
        {
            adjustment.Authorize();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("InventoryAdjustment.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<InventoryAdjustment>().Update(adjustment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Post (append ledger transactions) ------------------------------------------------

public sealed record PostInventoryAdjustmentCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction, IAuditSummaryProvider
{
    public string PermissionCode => "inventory:adjustments:authorize";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.InventoryAdjustment;

    public string EntityName => "InventoryAdjustment";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Inventory adjustment {Id} posted";

    /// <summary>What the posting did to stock and to its value, read once the lines have posted.</summary>
    public async Task<string?> SummarizeAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var adjustment = await dbContext.InventoryAdjustments.AsNoTracking()
            .Where(a => a.Id == Id)
            .Select(a => new
            {
                a.Number,
                LineCount = a.Lines.Count,
                Quantity = a.Lines.Sum(l => l.AfterQuantity - l.BeforeQuantity),
                Value = a.Lines.Sum(l => l.ValueImpact ?? 0m),
            })
            .FirstOrDefaultAsync(cancellationToken);

        return adjustment is null
            ? null
            : $"Inventory adjustment {adjustment.Number} posted: {adjustment.LineCount} line(s), net quantity {adjustment.Quantity:+0.####;-0.####;0}, value impact {adjustment.Value:+0.00;-0.00;0.00}";
    }
}

public sealed class PostInventoryAdjustmentCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IInventoryConcurrencyLock concurrencyLock, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<PostInventoryAdjustmentCommand, Result>
{
    public async Task<Result> Handle(PostInventoryAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var adjustment = await dbContext.InventoryAdjustments
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (adjustment is null)
            return Result.Failure(Error.NotFound("InventoryAdjustment.NotFound", $"Adjustment '{request.Id}' was not found."));

        if (adjustment.Status != InventoryAdjustmentStatus.Authorized)
            return Result.Failure(Error.Validation("InventoryAdjustment.NotAuthorized", "Only an authorized adjustment can be posted."));

        foreach (var line in adjustment.Lines.OrderBy(l => l.ItemId))
        {
            await concurrencyLock.AcquireAsync(line.ItemId, adjustment.WarehouseId, cancellationToken);

            var delta = line.DifferenceQuantity;
            var type = delta >= 0 ? InventoryTransactionType.PositiveAdjustment : InventoryTransactionType.NegativeAdjustment;

            var transaction = InventoryTransaction.Create(
                type, line.ItemId, adjustment.WarehouseId, Math.Abs(delta),
                locationId: line.LocationId,
                referenceNumber: adjustment.Number,
                reasonCode: line.ReasonCode,
                stockLotId: line.StockLotId,
                stockStatus: line.StockStatus);

            await unitOfWork.Repository<InventoryTransaction>().AddAsync(transaction, cancellationToken);
            await StockBalanceProjector.ApplyAsync(dbContext, transaction, cancellationToken);
            await InventoryCostProjector.ApplyAsync(dbContext, transaction, cancellationToken);
        }

        adjustment.MarkPosted(dateTimeProvider.UtcNow);
        unitOfWork.Repository<InventoryAdjustment>().Update(adjustment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Cancel -----------------------------------------------------------------------------

public sealed record CancelInventoryAdjustmentCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:adjustments:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.InventoryAdjustment;

    public string EntityName => "InventoryAdjustment";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Inventory adjustment {Id} cancelled";
}

public sealed class CancelInventoryAdjustmentCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CancelInventoryAdjustmentCommand, Result>
{
    public async Task<Result> Handle(CancelInventoryAdjustmentCommand request, CancellationToken cancellationToken)
    {
        var adjustment = await dbContext.InventoryAdjustments.FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);
        if (adjustment is null)
            return Result.Failure(Error.NotFound("InventoryAdjustment.NotFound", $"Adjustment '{request.Id}' was not found."));

        try
        {
            adjustment.Cancel();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("InventoryAdjustment.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<InventoryAdjustment>().Update(adjustment);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

// ---- Queries --------------------------------------------------------------------------

public sealed record ListInventoryAdjustmentsQuery(string? Status = null, Guid? WarehouseId = null)
    : IQuery<Result<IReadOnlyList<InventoryAdjustmentSummaryDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:adjustments:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListInventoryAdjustmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInventoryAdjustmentsQuery, Result<IReadOnlyList<InventoryAdjustmentSummaryDto>>>
{
    public async Task<Result<IReadOnlyList<InventoryAdjustmentSummaryDto>>> Handle(
        ListInventoryAdjustmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.InventoryAdjustments.AsNoTracking().Include(a => a.Lines).AsQueryable();
        query = query.InFacility(dbContext, request.FacilityId, a => a.WarehouseId);

        if (request.WarehouseId is { } w) query = query.Where(a => a.WarehouseId == w);
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse<InventoryAdjustmentStatus>(request.Status, true, out var status))
            query = query.Where(a => a.Status == status);

        var list = await query.OrderByDescending(a => a.Id).Take(200).ToListAsync(cancellationToken);

        var dtos = list
            .Select(a => new InventoryAdjustmentSummaryDto(
                a.Id, a.Number, a.WarehouseId, a.Status.ToString(),
                a.Lines.Sum(l => Math.Abs(l.AfterQuantity - l.BeforeQuantity)),
                a.Lines.Sum(l => l.ValueImpact ?? 0m), a.CreatedAt))
            .ToList();

        return Result.Success<IReadOnlyList<InventoryAdjustmentSummaryDto>>(dtos);
    }
}

public sealed record GetInventoryAdjustmentByIdQuery(Guid Id) : IQuery<Result<InventoryAdjustmentDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:adjustments:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class GetInventoryAdjustmentByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetInventoryAdjustmentByIdQuery, Result<InventoryAdjustmentDto>>
{
    public async Task<Result<InventoryAdjustmentDto>> Handle(GetInventoryAdjustmentByIdQuery request, CancellationToken cancellationToken)
    {
        var adjustment = await dbContext.InventoryAdjustments.AsNoTracking()
            .InFacility(dbContext, request.FacilityId, a => a.WarehouseId)
            .Include(a => a.Lines)
            .FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken);

        if (adjustment is null)
            return Result.Failure<InventoryAdjustmentDto>(Error.NotFound("InventoryAdjustment.NotFound", $"Adjustment '{request.Id}' was not found."));

        var itemCodes = await dbContext.Items.AsNoTracking()
            .Where(i => adjustment.Lines.Select(l => l.ItemId).Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var lines = adjustment.Lines
            .Select(l => new InventoryAdjustmentLineDto(
                l.Id, l.ItemId, itemCodes.GetValueOrDefault(l.ItemId, ""), l.LocationId, l.StockLotId, l.StockStatus.ToString(),
                l.BeforeQuantity, l.AfterQuantity, l.DifferenceQuantity, l.ReasonCode, l.ValueImpact, l.Note))
            .ToList();

        return Result.Success(new InventoryAdjustmentDto(
            adjustment.Id, adjustment.Number, adjustment.WarehouseId, adjustment.Status.ToString(),
            adjustment.SourceCountId, adjustment.Note, adjustment.TotalAbsoluteDifference, adjustment.TotalValueImpact,
            adjustment.CreatedAt, adjustment.PostedAt, lines));
    }
}
