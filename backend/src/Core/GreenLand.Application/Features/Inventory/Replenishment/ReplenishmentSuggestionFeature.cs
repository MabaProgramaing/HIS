using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.PurchaseRequisitions;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Replenishment;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>
/// A suggestion together with the arithmetic behind it. Spec §19.3 requires the recommendation to be
/// transparent enough for a planner to understand, so the inputs travel with the answer rather than
/// being left in the calculation that produced it.
/// </summary>
public sealed record ReplenishmentSuggestionDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseName,
    string? WarehouseArabicName,
    ReplenishmentAction Action,
    ReplenishmentSuggestionStatus Status,
    decimal SuggestedQuantity,
    decimal? OverriddenQuantity,
    decimal EffectiveQuantity,
    string? OverrideReason,
    decimal QuantityOnHand,
    decimal ReorderPoint,
    decimal ParQuantity,
    decimal SafetyStock,
    decimal AverageDailyConsumption,
    int ConsumptionWindowDays,
    int? LeadTimeDays,
    decimal OnOrderQuantity,
    decimal ReservedQuantity,
    decimal LeadTimeDemand,
    Guid? ResultingRequisitionId,
    DateTimeOffset CalculatedAt);

// ---- Generate ----------------------------------------------------------------------------------

/// <summary>
/// Runs the §19.1 rule and records what it found. Suggestions already open for the same item and
/// warehouse are replaced, so running twice in a day does not leave a planner with two versions of
/// the same recommendation to compare.
/// </summary>
public sealed record GenerateReplenishmentSuggestionsCommand(Guid? WarehouseId)
    : ICommand<Result<int>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:replenishment:plan";

    public string EntityName => "ReplenishmentSuggestion";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

public sealed class GenerateReplenishmentSuggestionsCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<GenerateReplenishmentSuggestionsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
        GenerateReplenishmentSuggestionsCommand request, CancellationToken cancellationToken)
    {
        var planned = await ReplenishmentPlanner.PlanAsync(dbContext, request.WarehouseId, cancellationToken);

        // Only untouched suggestions are cleared. One a planner has already accepted, overridden or
        // dismissed is a record of a decision and outlives the next planning run.
        var staleQuery = dbContext.ReplenishmentSuggestions
            .Where(s => s.Status == ReplenishmentSuggestionStatus.Suggested);

        if (request.WarehouseId is { } warehouseId)
            staleQuery = staleQuery.Where(s => s.WarehouseId == warehouseId);

        dbContext.ReplenishmentSuggestions.RemoveRange(await staleQuery.ToListAsync(cancellationToken));

        foreach (var p in planned)
        {
            dbContext.ReplenishmentSuggestions.Add(ReplenishmentSuggestion.Create(
                p.ItemId, p.WarehouseId, p.Action, p.SuggestedQuantity, p.QuantityOnHand, p.ReorderPoint,
                p.ParQuantity, p.SafetyStock, p.AverageDailyConsumption, ReplenishmentPlanner.ConsumptionWindowDays,
                p.LeadTimeDays, p.OnOrderQuantity, p.ReservedQuantity, p.LeadTimeDemand));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(planned.Count);
    }
}

// ---- Act on a suggestion -------------------------------------------------------------------------

/// <summary>
/// Takes a suggestion up, optionally at a different quantity, by raising a draft purchase
/// requisition. Spec §19.3: a suggestion is not itself a purchase commitment, so what this
/// produces is a draft that still goes through approval like any other.
/// </summary>
public sealed record AcceptReplenishmentSuggestionCommand(
    Guid Id, Guid FacilityId, decimal? OverrideQuantity, string? OverrideReason)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:replenishment:plan";

    public string EntityName => "ReplenishmentSuggestion";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ReplenishmentSuggestion;
}

/// <remarks>
/// The requisition handler is invoked directly rather than through <c>ISender</c>. This command is
/// already inside the transaction the pipeline opened for it, and a nested <c>Send</c> would run the
/// pipeline again, whose <c>TransactionBehavior</c> begins a second transaction on the same connection
/// -- which EF refuses. Going straight to the handler keeps the requisition and the suggestion's
/// status change in the one transaction: both land or neither does. The pipeline concerns that are
/// skipped are covered by this command -- it carries its own permission and audit -- and the input
/// is built here, not taken from a client, so the requisition's validator has nothing to catch.
/// Same shape as <c>CreateGoodsReceiptFromAsnCommandHandler</c>.
/// </remarks>
public sealed class AcceptReplenishmentSuggestionCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IRequestHandler<CreatePurchaseRequisitionCommand, Result<Guid>> createPurchaseRequisition)
    : IRequestHandler<AcceptReplenishmentSuggestionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        AcceptReplenishmentSuggestionCommand request, CancellationToken cancellationToken)
    {
        var suggestion = await dbContext.ReplenishmentSuggestions
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (suggestion is null)
            return Result.Failure<Guid>(Error.NotFound("Replenishment.NotFound", "The specified suggestion does not exist."));

        if (suggestion.Status != ReplenishmentSuggestionStatus.Suggested)
            return Result.Failure<Guid>(Error.Conflict("Replenishment.AlreadyActioned", "This suggestion has already been acted on."));

        var quantity = request.OverrideQuantity ?? suggestion.SuggestedQuantity;

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == suggestion.ItemId)
            .Select(i => new { i.BaseUomId })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.Validation("Replenishment.InvalidItem", "The suggested item no longer exists."));

        var requisition = await createPurchaseRequisition.Handle(
            new CreatePurchaseRequisitionCommand(
                request.FacilityId,
                suggestion.WarehouseId,
                "Raised from a replenishment suggestion.",
                PurchaseRequisitionPriority.Routine,
                [
                    new PurchaseRequisitionLineInput(
                        suggestion.ItemId, quantity, item.BaseUomId, null, null,
                        "Stock at or below its reorder point.", PurchaseRequisitionLineUrgency.Routine,
                        null, null, null, null),
                ]),
            cancellationToken);

        if (requisition.IsFailure)
            return requisition;

        try
        {
            if (request.OverrideQuantity is { } overridden && overridden != suggestion.SuggestedQuantity)
                suggestion.Override(overridden, request.OverrideReason ?? string.Empty, requisition.Value);
            else
                suggestion.Accept(requisition.Value);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("Replenishment.InvalidOverride", ex.Message));
        }

        unitOfWork.Repository<ReplenishmentSuggestion>().Update(suggestion);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(requisition.Value);
    }
}

public sealed record DismissReplenishmentSuggestionCommand(Guid Id, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:replenishment:plan";

    public string EntityName => "ReplenishmentSuggestion";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.ReplenishmentSuggestion;
}

public sealed class DismissReplenishmentSuggestionCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<DismissReplenishmentSuggestionCommand, Result>
{
    public async Task<Result> Handle(DismissReplenishmentSuggestionCommand request, CancellationToken cancellationToken)
    {
        var suggestion = await dbContext.ReplenishmentSuggestions
            .FirstOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        if (suggestion is null)
            return Result.Failure(Error.NotFound("Replenishment.NotFound", "The specified suggestion does not exist."));

        try
        {
            suggestion.Dismiss(request.Reason);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Replenishment.InvalidDismissal", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Replenishment.AlreadyActioned", ex.Message));
        }

        unitOfWork.Repository<ReplenishmentSuggestion>().Update(suggestion);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Query ---------------------------------------------------------------------------------------

public sealed record ListReplenishmentSuggestionsQuery(Guid? WarehouseId, ReplenishmentSuggestionStatus? Status)
    : IQuery<Result<IReadOnlyList<ReplenishmentSuggestionDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:parlevels:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListReplenishmentSuggestionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListReplenishmentSuggestionsQuery, Result<IReadOnlyList<ReplenishmentSuggestionDto>>>
{
    public async Task<Result<IReadOnlyList<ReplenishmentSuggestionDto>>> Handle(
        ListReplenishmentSuggestionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ReplenishmentSuggestions.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, s => s.WarehouseId);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(s => s.WarehouseId == warehouseId);

        query = request.Status is { } status
            ? query.Where(s => s.Status == status)
            // The open worklist is what a planner wants by default; actioned ones are history.
            : query.Where(s => s.Status == ReplenishmentSuggestionStatus.Suggested);

        var suggestions = await query.ToListAsync(cancellationToken);

        if (suggestions.Count == 0)
            return Result.Success<IReadOnlyList<ReplenishmentSuggestionDto>>([]);

        var itemIds = suggestions.Select(s => s.ItemId).Distinct().ToList();
        var warehouseIds = suggestions.Select(s => s.WarehouseId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var result = suggestions
            // Sorted in memory: CalculatedAt is a DateTimeOffset, which SQLite cannot order by.
            .OrderByDescending(s => s.CalculatedAt)
            .ThenBy(s => items.GetValueOrDefault(s.ItemId)?.Code)
            .Select(s =>
            {
                var item = items.GetValueOrDefault(s.ItemId);
                var warehouse = warehouses.GetValueOrDefault(s.WarehouseId);

                return new ReplenishmentSuggestionDto(
                    s.Id, s.ItemId, item?.Code ?? "-", item?.Name ?? "-", item?.ArabicName,
                    s.WarehouseId, warehouse?.Name ?? "-", warehouse?.ArabicName,
                    s.Action, s.Status, s.SuggestedQuantity, s.OverriddenQuantity, s.EffectiveQuantity,
                    s.OverrideReason, s.QuantityOnHand, s.ReorderPoint, s.ParQuantity, s.SafetyStock,
                    s.AverageDailyConsumption, s.ConsumptionWindowDays, s.LeadTimeDays,
                    s.OnOrderQuantity, s.ReservedQuantity, s.LeadTimeDemand,
                    s.ResultingRequisitionId, s.CalculatedAt);
            })
            .ToList();

        return Result.Success<IReadOnlyList<ReplenishmentSuggestionDto>>(result);
    }
}
