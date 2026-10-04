using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Pharmacy.Recalls;

// ---- Recall closure and traceability (spec §39; HIS-096) ----------------------------------------
//
// Three things the recall record could not answer before: what pharmacy actually found and took off
// the shelf, where every unit that left went, and whether the recall may honestly be closed.
//
// The last one is the point. A closed recall says "this is finished", and a recall closed while a
// ward still holds four of the six ampoules it was sent says something false about a medicine that
// was withdrawn for a reason.

// ---- Taking it off the shelf --------------------------------------------------------------------

/// <summary>
/// Moves what is still on the pharmacy's shelves into quarantine when a recall is declared
/// (spec §39). Explicit rather than automatic on the Inventory event, because a stock movement that
/// happens invisibly is one nobody can be asked about afterwards — and because a pharmacist choosing
/// the moment is how the physical sweep and the ledger stay in step.
///
/// Additive and safe to re-run: a second sweep quarantines what the first did not find, and the lot
/// row accumulates rather than being overwritten.
/// </summary>
public sealed record QuarantineRecalledStockCommand(Guid ProductRecallId)
    : ICommand<Result<decimal>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:recalls:manage";

    public string EntityName => "ProductRecall";

    public string? EntityId => ProductRecallId.ToString();

    public string? Summary => "Recalled stock quarantined";
}

public sealed class QuarantineRecalledStockCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IDateTimeProvider clock,
    ILogger<QuarantineRecalledStockCommandHandler> logger)
    : IRequestHandler<QuarantineRecalledStockCommand, Result<decimal>>
{
    /// <summary>The ledger reason code, so a recall sweep is distinguishable from every other hold.</summary>
    internal const string ReasonCode = "RECALL_QUARANTINE";

    public async Task<Result<decimal>> Handle(QuarantineRecalledStockCommand request, CancellationToken cancellationToken)
    {
        var recall = await dbContext.ProductRecalls
            .Include(r => r.Lots)
            .FirstOrDefaultAsync(r => r.Id == request.ProductRecallId, cancellationToken);

        if (recall is null)
            return Result.Failure<decimal>(Error.NotFound("Recall.NotFound", "The requested recall does not exist."));

        if (recall.Status is not ProductRecallStatus.Active)
        {
            return Result.Failure<decimal>(Error.Conflict(
                "Recall.NotActive", "Stock is swept off the shelf for an active recall; this one is not active."));
        }

        if (recall.Lots.Count == 0)
        {
            return Result.Failure<decimal>(Error.Conflict(
                "Recall.NoLots", "This recall names no lots yet, so there is nothing to take off the shelf."));
        }

        var lotIds = recall.Lots.Select(l => l.StockLotId).ToList();

        // Only the warehouses pharmacy actually keeps stock in: a recall is a hospital-wide notice,
        // and quarantining another department's shelf from the pharmacy screen would be a movement
        // nobody there asked for.
        var pharmacyWarehouseIds = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => l.IsActive)
            .Select(l => l.WarehouseId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var onHand = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.StockLotId != null
                        && lotIds.Contains(b.StockLotId.Value)
                        && b.StockStatus == StockStatus.Available
                        && b.QuantityOnHand > 0
                        && pharmacyWarehouseIds.Contains(b.WarehouseId))
            .Select(b => new { StockLotId = b.StockLotId!.Value, b.ItemId, b.WarehouseId, b.LocationId, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var quarantined = 0m;

        foreach (var balance in onHand)
        {
            var movement = await stockGateway.QuarantineAsync(
                new StockQuarantineRequest(
                    balance.ItemId,
                    balance.WarehouseId,
                    balance.QuantityOnHand,
                    ReasonCode,
                    balance.StockLotId,
                    balance.LocationId,
                    ReferenceNumber: recall.Number),
                cancellationToken);

            if (movement.IsFailure)
            {
                // The sweep is a list of independent movements; one warehouse refusing is not a
                // reason to leave the others on the shelf. It is a reason to say so.
                logger.LogWarning(
                    "Recall {Number}: lot {LotId} in warehouse {WarehouseId} could not be quarantined: {Code} {Message}",
                    recall.Number, balance.StockLotId, balance.WarehouseId,
                    movement.FirstError.Code, movement.FirstError.Message);

                continue;
            }

            recall.Lots.First(l => l.StockLotId == balance.StockLotId)
                .RecordQuarantine(balance.QuantityOnHand, movement.Value, clock.UtcNow);

            quarantined += balance.QuantityOnHand;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(quarantined);
    }
}

// ---- Closing it ------------------------------------------------------------------------------------

/// <summary>
/// Closes a recall, and refuses while anything that left the pharmacy is unaccounted for (spec §39).
///
/// The Inventory record owns the recall's status; what pharmacy owns is the question of whether it
/// may be closed, because pharmacy holds the distribution. So the balance is computed here and the
/// aggregate is closed only if it reconciles.
/// </summary>
public sealed record CloseRecallCommand(Guid ProductRecallId, string? ClosureNote = null)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:recalls:manage";

    public string EntityName => "ProductRecall";

    public string? EntityId => ProductRecallId.ToString();

    public string? Summary => "Recall closed";
}

public sealed class CloseRecallCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider clock)
    : IRequestHandler<CloseRecallCommand, Result>
{
    public async Task<Result> Handle(CloseRecallCommand request, CancellationToken cancellationToken)
    {
        var recall = await dbContext.ProductRecalls
            .Include(r => r.Lots)
            .FirstOrDefaultAsync(r => r.Id == request.ProductRecallId, cancellationToken);

        if (recall is null)
            return Result.Failure(Error.NotFound("Recall.NotFound", "The requested recall does not exist."));

        var followUps = await dbContext.RecallFollowUps.AsNoTracking()
            .Where(f => f.ProductRecallId == recall.Id)
            .Select(f => new { f.Status, f.Quantity, f.RetrievedQuantity })
            .ToListAsync(cancellationToken);

        var open = followUps.Count(f => f.Status is not (RecallFollowUpStatus.Returned
            or RecallFollowUpStatus.Destroyed
            or RecallFollowUpStatus.NotRetrievable));

        var unaccounted = RecallClosureRules.Unaccounted(
            followUps.Sum(f => f.Quantity),
            followUps.Where(f => f.Status is RecallFollowUpStatus.Returned).Sum(f => f.RetrievedQuantity),
            followUps.Where(f => f.Status is RecallFollowUpStatus.Destroyed).Sum(f => f.RetrievedQuantity),
            followUps.Where(f => f.Status is RecallFollowUpStatus.NotRetrievable).Sum(f => f.Quantity));

        if (!RecallClosureRules.CanClose(open, unaccounted))
        {
            return Result.Failure(Error.Conflict(
                "Recall.NotReconciled",
                $"{open} follow-up(s) are still open and {unaccounted} unit(s) that left the pharmacy are unaccounted for. "
                + "Record what happened to each — returned, destroyed, or not retrievable with the reason — before closing."));
        }

        // A shortfall between what the recall said to block and what was found is not a bar to
        // closing; it usually means the batch was issued before the notice arrived. It is a fact the
        // closure note has to carry, so the person reading the closed recall is not left to guess.
        var shortfall = RecallClosureRules.QuarantineShortfall(
            recall.Lots.Sum(l => l.QuantityBlocked), recall.Lots.Sum(l => l.QuantityQuarantined));

        if (shortfall > 0 && string.IsNullOrWhiteSpace(request.ClosureNote))
        {
            return Result.Failure(Error.Validation(
                "Recall.ShortfallUnexplained",
                $"{shortfall} unit(s) of the blocked quantity were never found on the shelf. Say where they went in the closure note."));
        }

        try
        {
            recall.Close(currentUser.UserId, clock.UtcNow, request.ClosureNote);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("Recall.NotClosable", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- The traceability report -------------------------------------------------------------------------

/// <param name="Unaccounted">Units that left and nobody has accounted for. What a regulator asks about first.</param>
public sealed record RecallExposureGroupDto(
    RecallExposureKind ExposureKind,
    Guid? WardId,
    string? WardName,
    int FollowUps,
    int Patients,
    decimal Distributed,
    decimal Retrieved,
    decimal Unaccounted);

public sealed record RecallTraceabilityDto(
    Guid ProductRecallId,
    string Number,
    string Reason,
    string Status,
    DateTimeOffset AnnouncedAt,
    DateTimeOffset? ClosedAt,
    RecallReconciliationDto Reconciliation,
    IReadOnlyList<RecallExposureGroupDto> Exposure,
    IReadOnlyList<RecallFollowUpDto> FollowUps);

/// <summary>
/// Everything about one recall in the shape somebody has to answer for it (spec §39): the balance,
/// where it went grouped by how and by ward, and every follow-up behind those numbers.
/// </summary>
public sealed record RecallTraceabilityQuery(Guid ProductRecallId)
    : IQuery<Result<RecallTraceabilityDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:recalls:read";
}

public sealed class RecallTraceabilityQueryHandler(IApplicationDbContext dbContext, ISender sender)
    : IRequestHandler<RecallTraceabilityQuery, Result<RecallTraceabilityDto>>
{
    public async Task<Result<RecallTraceabilityDto>> Handle(
        RecallTraceabilityQuery request, CancellationToken cancellationToken)
    {
        var recall = await dbContext.ProductRecalls.AsNoTracking()
            .Where(r => r.Id == request.ProductRecallId)
            .Select(r => new { r.Id, r.Number, r.Reason, r.Status, r.AnnouncedAt, r.ClosedAt })
            .FirstOrDefaultAsync(cancellationToken);

        if (recall is null)
            return Result.Failure<RecallTraceabilityDto>(Error.NotFound("Recall.NotFound", "The requested recall does not exist."));

        var followUps = await RecallFollowUpReader.BuildAsync(
            dbContext,
            dbContext.RecallFollowUps.AsNoTracking().Where(f => f.ProductRecallId == recall.Id),
            cancellationToken);

        var reconciliation = await sender.Send(new GetRecallReconciliationQuery(recall.Id), cancellationToken);

        if (reconciliation.IsFailure)
            return Result.Failure<RecallTraceabilityDto>(reconciliation.FirstError);

        var exposure = followUps
            .GroupBy(f => new { f.ExposureKind, f.WardId, f.WardName })
            .Select(g => new RecallExposureGroupDto(
                g.Key.ExposureKind,
                g.Key.WardId,
                g.Key.WardName,
                g.Count(),
                g.Where(f => f.PatientId is not null).Select(f => f.PatientId!.Value).Distinct().Count(),
                g.Sum(f => f.Quantity),
                g.Sum(f => f.RetrievedQuantity),
                g.Sum(f => f.UnaccountedQuantity)))
            // Unaccounted first: the report is read to find what is still out there.
            .OrderByDescending(g => g.Unaccounted)
            .ThenBy(g => g.ExposureKind)
            .ToList();

        return Result.Success(new RecallTraceabilityDto(
            recall.Id,
            recall.Number,
            recall.Reason,
            recall.Status.ToString(),
            recall.AnnouncedAt,
            recall.ClosedAt,
            reconciliation.Value,
            exposure,
            followUps.OrderBy(f => f.IsClosed).ThenByDescending(f => f.UnaccountedQuantity).ToList()));
    }
}
