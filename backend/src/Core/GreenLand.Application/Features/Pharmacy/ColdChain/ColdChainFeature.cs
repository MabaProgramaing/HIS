using FluentValidation;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Integration;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.ColdChain;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record ColdChainReviewLotDto(
    Guid Id,
    Guid StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    Guid InventoryItemId,
    string ItemCode,
    Guid? MedicationProductId,
    string? ProductCode,
    string? MedicationGenericName,
    decimal QuantityAtRisk,
    int DispensesDuringExcursion,
    Guid? QuarantineTransactionId);

public sealed record ColdChainReviewDto(
    Guid Id,
    Guid TemperatureExcursionId,
    string ExcursionNumber,
    Guid WarehouseId,
    string WarehouseName,
    Guid? LocationId,
    DateTimeOffset ExcursionStartedAt,
    DateTimeOffset? ExcursionEndedAt,
    decimal PeakTemperatureCelsius,
    decimal? MinAllowedCelsius,
    decimal? MaxAllowedCelsius,
    ColdChainDecision Decision,
    Guid? DecidedByUserId,
    string? DecidedByName,
    DateTimeOffset? DecidedAt,
    string? DecisionNotes,
    int DispensesDuringExcursion,
    IReadOnlyList<ColdChainReviewLotDto> Lots);

// ---- Raising the review when Inventory reports an excursion --------------------------------------

/// <summary>
/// Turns an Inventory temperature excursion into a pharmacist's work item (spec §37; HIS-080).
///
/// The affected lots are the refrigerated medication lots that were on hand in the excursion's
/// location, and each carries how many dispense lines of it went out since the excursion started —
/// the first question anyone asks is who already received stock from a warm fridge.
///
/// A failure here is logged, not thrown: Inventory's excursion stands regardless, and a pharmacy that
/// cannot keep up must not be able to fail somebody else's event dispatch.
/// </summary>
public sealed class TemperatureExcursionColdChainProjector(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    ILogger<TemperatureExcursionColdChainProjector> logger)
    : INotificationHandler<IntegrationEventNotification>
{
    public async Task Handle(IntegrationEventNotification notification, CancellationToken cancellationToken)
    {
        if (notification.Event.EventType != InventoryEventTypes.TemperatureExcursionDetected)
            return;

        if (!notification.Event.Payload.TryGetValue("excursionId", out var text) || !Guid.TryParse(text, out var excursionId))
            return;

        try
        {
            if (await RaiseAsync(dbContext, excursionId, cancellationToken))
                await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "A cold-chain review could not be raised for excursion {ExcursionId}; those lots are not held by pharmacy.",
                excursionId);
        }
    }

    /// <summary>Shared with the command that raises a review by hand, so both produce the same work item.</summary>
    public static async Task<bool> RaiseAsync(IApplicationDbContext dbContext, Guid excursionId, CancellationToken cancellationToken)
    {
        var already = await dbContext.ColdChainReviews.AsNoTracking()
            .AnyAsync(r => r.TemperatureExcursionId == excursionId, cancellationToken);

        if (already)
            return false;

        var excursion = await dbContext.TemperatureExcursions.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == excursionId, cancellationToken);

        if (excursion is null)
            return false;

        var review = ColdChainReview.Raise(
            excursion.Id, excursion.Number, excursion.WarehouseId, excursion.LocationId,
            excursion.StartedAt, excursion.EndedAt, excursion.PeakTemperatureCelsius,
            excursion.MinAllowedCelsius, excursion.MaxAllowedCelsius);

        // What was standing in the affected place when the temperature went out of range.
        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.WarehouseId == excursion.WarehouseId
                        && b.StockLotId != null
                        && b.QuantityOnHand > 0
                        && (excursion.LocationId == null || b.LocationId == excursion.LocationId))
            .Select(b => new { b.ItemId, StockLotId = b.StockLotId!.Value, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        if (balances.Count == 0)
            return false;

        var itemIds = balances.Select(b => b.ItemId).Distinct().ToList();

        // Only medicines the pharmacy would dispense, and only the ones that actually need the fridge:
        // a warm fridge says nothing about the saline stored beside them.
        var products = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where itemIds.Contains(product.InventoryItemId) && concept.RequiresRefrigeration
            select new { product.Id, product.InventoryItemId, ConceptId = concept.Id, product.IsPreferred })
            .ToListAsync(cancellationToken);

        if (products.Count == 0)
            return false;

        var productByItem = products
            .GroupBy(p => p.InventoryItemId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.IsPreferred).First());

        var affected = balances.Where(b => productByItem.ContainsKey(b.ItemId)).ToList();

        if (affected.Count == 0)
            return false;

        var lotIds = affected.Select(b => b.StockLotId).Distinct().ToList();

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => new { l.LotNumber, l.ExpiryDate }, cancellationToken);

        // Dispense lines of those lots since the excursion began. SQLite cannot compare a
        // DateTimeOffset in SQL, so the window is applied after materialisation -- the standing
        // convention for every dated read in this codebase.
        // Through the allocations, not the line's own lot column (HIS-106): a line that drew part of
        // its quantity from an excursed lot carries that lot only on its allocation row, and a
        // cold-chain review that missed it would be telling a ward the stock was never given out.
        var dispensed = await (
            from allocation in dbContext.DispenseLineLotAllocations.AsNoTracking()
            join line in dbContext.DispenseLines.AsNoTracking() on allocation.DispenseLineId equals line.Id
            join dispense in dbContext.Dispenses.AsNoTracking() on line.DispenseId equals dispense.Id
            where lotIds.Contains(allocation.StockLotId)
            select new { allocation.StockLotId, dispense.CreatedAt })
            .ToListAsync(cancellationToken);

        var dispensesByLot = dispensed
            .Where(d => d.CreatedAt >= excursion.StartedAt)
            .GroupBy(d => d.StockLotId)
            .ToDictionary(g => g.Key, g => g.Count());

        foreach (var group in affected.GroupBy(b => b.StockLotId))
        {
            var item = group.First().ItemId;
            var product = productByItem[item];
            var lot = lots.GetValueOrDefault(group.Key);

            review.AddLot(
                group.Key,
                item,
                product.Id,
                product.ConceptId,
                lot?.LotNumber,
                lot?.ExpiryDate,
                group.Sum(b => b.QuantityOnHand),
                dispensesByLot.GetValueOrDefault(group.Key));
        }

        dbContext.ColdChainReviews.Add(review);

        return true;
    }
}

// ---- The gate the rest of the pharmacy reads ------------------------------------------------------

/// <summary>
/// Which lots a cold-chain review is holding (HIS-080). Read by lot selection (HIS-073) so one rule
/// answers "may this lot be dispensed" for excursions as it already does for acceptance.
/// </summary>
public interface IColdChainGate
{
    Task<IReadOnlySet<Guid>> BlockedLotsAsync(IReadOnlyCollection<Guid> stockLotIds, CancellationToken cancellationToken);
}

public sealed class ColdChainGate(IApplicationDbContext dbContext) : IColdChainGate
{
    public async Task<IReadOnlySet<Guid>> BlockedLotsAsync(IReadOnlyCollection<Guid> stockLotIds, CancellationToken cancellationToken)
    {
        if (stockLotIds.Count == 0)
            return new HashSet<Guid>();

        var ids = stockLotIds.Distinct().ToList();

        var blocked = await (
            from lot in dbContext.ColdChainReviewLots.AsNoTracking()
            join review in dbContext.ColdChainReviews.AsNoTracking() on lot.ColdChainReviewId equals review.Id
            where ids.Contains(lot.StockLotId) && review.Decision != ColdChainDecision.Released
            select lot.StockLotId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return blocked.ToHashSet();
    }
}

// ---- Reading -------------------------------------------------------------------------------------

public sealed record ColdChainReviewsQuery(bool PendingOnly = true, Guid? WarehouseId = null, int Limit = 100)
    : IQuery<Result<IReadOnlyList<ColdChainReviewDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:cold-chain:read";
}

public sealed class ColdChainReviewsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ColdChainReviewsQuery, Result<IReadOnlyList<ColdChainReviewDto>>>
{
    public async Task<Result<IReadOnlyList<ColdChainReviewDto>>> Handle(
        ColdChainReviewsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ColdChainReviews.AsNoTracking().Include(r => r.Lots).AsQueryable();

        if (request.PendingOnly)
            query = query.Where(r => r.Decision == ColdChainDecision.Pending);

        if (request.WarehouseId is { } warehouseId)
            query = query.Where(r => r.WarehouseId == warehouseId);

        var reviews = await query.Take(request.Limit <= 0 ? 100 : request.Limit).ToListAsync(cancellationToken);

        if (reviews.Count == 0)
            return Result.Success<IReadOnlyList<ColdChainReviewDto>>([]);

        var warehouseIds = reviews.Select(r => r.WarehouseId).Distinct().ToList();
        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

        var itemIds = reviews.SelectMany(r => r.Lots).Select(l => l.InventoryItemId).Distinct().ToList();
        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var productIds = reviews.SelectMany(r => r.Lots).Select(l => l.MedicationProductId).OfType<Guid>().Distinct().ToList();

        var products = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where productIds.Contains(product.Id)
            select new { product.Id, product.Code, concept.GenericNameEn })
            .ToListAsync(cancellationToken);

        var productsById = products.ToDictionary(p => p.Id, p => (p.Code, p.GenericNameEn));

        var userIds = reviews.Select(r => r.DecidedByUserId).OfType<Guid>().Distinct().ToList();
        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = reviews
            .OrderByDescending(r => r.ExcursionStartedAt)
            .Select(review => new ColdChainReviewDto(
                review.Id,
                review.TemperatureExcursionId,
                review.ExcursionNumber,
                review.WarehouseId,
                warehouses.GetValueOrDefault(review.WarehouseId) ?? string.Empty,
                review.LocationId,
                review.ExcursionStartedAt,
                review.ExcursionEndedAt,
                review.PeakTemperatureCelsius,
                review.MinAllowedCelsius,
                review.MaxAllowedCelsius,
                review.Decision,
                review.DecidedByUserId,
                review.DecidedByUserId is { } decidedBy ? users.GetValueOrDefault(decidedBy) : null,
                review.DecidedAt,
                review.DecisionNotes,
                review.DispensesDuringExcursion,
                review.Lots
                    .OrderByDescending(l => l.DispensesDuringExcursion)
                    .Select(lot =>
                    {
                        var product = lot.MedicationProductId is { } productId ? productsById.GetValueOrDefault(productId) : default;

                        return new ColdChainReviewLotDto(
                            lot.Id,
                            lot.StockLotId,
                            lot.LotNumber,
                            lot.ExpiryDate,
                            lot.InventoryItemId,
                            items.GetValueOrDefault(lot.InventoryItemId) ?? string.Empty,
                            lot.MedicationProductId,
                            product.Code,
                            product.GenericNameEn,
                            lot.QuantityAtRisk,
                            lot.DispensesDuringExcursion,
                            lot.QuarantineTransactionId);
                    })
                    .ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<ColdChainReviewDto>>(dtos);
    }
}

// ---- Deciding ------------------------------------------------------------------------------------

public sealed record RecordColdChainDecisionCommand(
    Guid ColdChainReviewId,
    ColdChainDecision Decision,
    string? Notes = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:cold-chain:decide";

    public string EntityName => "ColdChainReview";

    public string? EntityId => ColdChainReviewId.ToString();
}

public sealed class RecordColdChainDecisionCommandValidator : AbstractValidator<RecordColdChainDecisionCommand>
{
    public RecordColdChainDecisionCommandValidator()
    {
        RuleFor(x => x.ColdChainReviewId).NotEmpty();
        RuleFor(x => x.Decision).NotEqual(ColdChainDecision.Pending);
        RuleFor(x => x.Notes).NotEmpty().When(x => x.Decision != ColdChainDecision.Released)
            .WithMessage("Withdrawing stock from use needs the assessment that justifies it.");
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

/// <summary>
/// The pharmacist's stability judgement (spec §37). Releasing lets the lots be dispensed again;
/// quarantining or destroying asks Inventory to hold the stock, because a lot a pharmacist has
/// condemned should not be available to anyone. Destruction itself stays Inventory's — this marks the
/// stock as held and says why.
/// </summary>
public sealed class RecordColdChainDecisionCommandHandler(
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock,
    ILogger<RecordColdChainDecisionCommandHandler> logger)
    : IRequestHandler<RecordColdChainDecisionCommand, Result>
{
    public async Task<Result> Handle(RecordColdChainDecisionCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure(Error.Validation("ColdChain.NoUser", "A decision must be recorded by a signed-in user."));

        var review = await dbContext.ColdChainReviews
            .Include(r => r.Lots)
            .FirstOrDefaultAsync(r => r.Id == request.ColdChainReviewId, cancellationToken);

        if (review is null)
            return Result.Failure(Error.NotFound("ColdChain.NotFound", "That cold-chain review no longer exists."));

        try
        {
            review.Decide(request.Decision, userId, clock.UtcNow, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("ColdChain.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ColdChain.AlreadyDecided", ex.Message));
        }

        if (request.Decision is ColdChainDecision.Quarantined or ColdChainDecision.Destroyed)
        {
            foreach (var lot in review.Lots.Where(l => l.QuantityAtRisk > 0))
            {
                var quarantine = await stockGateway.QuarantineAsync(
                    new StockQuarantineRequest(
                        lot.InventoryItemId,
                        review.WarehouseId,
                        lot.QuantityAtRisk,
                        request.Decision is ColdChainDecision.Destroyed ? "COLD_CHAIN_DESTROY" : "COLD_CHAIN_QUARANTINE",
                        lot.StockLotId,
                        review.LocationId,
                        ReferenceNumber: review.ExcursionNumber),
                    cancellationToken);

                if (quarantine.IsSuccess)
                {
                    review.AttachQuarantine(lot.StockLotId, quarantine.Value);
                }
                else
                {
                    // The judgement stands and still blocks dispensing; what failed is the shelf
                    // movement, and saying so beats losing the assessment.
                    logger.LogWarning(
                        "Cold-chain review {Excursion}: lot {LotNumber} could not be quarantined: {Code} {Message}",
                        review.ExcursionNumber, lot.LotNumber, quarantine.FirstError.Code, quarantine.FirstError.Message);
                }
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
