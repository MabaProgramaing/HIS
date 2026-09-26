using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Pharmacy.ControlledDrugs;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.FloorStock;

// ---- Running a replenishment ---------------------------------------------------------------------

public sealed record RunFloorStockReplenishmentCommand(
    Guid FloorStockListId,
    FloorStockReplenishmentMethod? Method = null,
    IReadOnlyList<Guid>? OnlyProductIds = null,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:floor-stock:replenish";

    public string EntityName => "FloorStockReplenishment";
}

public sealed class RunFloorStockReplenishmentCommandValidator : AbstractValidator<RunFloorStockReplenishmentCommand>
{
    public RunFloorStockReplenishmentCommandValidator() => RuleFor(x => x.FloorStockListId).NotEmpty();
}

/// <summary>
/// Proposes a top-up and sends it as a real Inventory transfer (spec §38).
///
/// **Lot-explicit, FEFO.** Each line is filled from the serving pharmacy's eligible lots in
/// first-expiry order, so what reaches the trolley is what the pharmacy would have dispensed next —
/// and a recall can answer which ward holds which lot. A line the pharmacy cannot fill is skipped
/// rather than sent short against an unnamed lot: a transfer promising stock that does not exist is
/// worse than a line the pharmacist can see is missing.
///
/// **Nothing moves yet.** The transfer is created and approved; Inventory's own dispatch and receipt
/// commands move the stock, which is what keeps the ward's on-hand a ledger fact rather than a
/// pharmacy opinion.
/// </summary>
public sealed class RunFloorStockReplenishmentCommandHandler(
    IApplicationDbContext dbContext,
    IInventoryStockGateway stockGateway,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock)
    : IRequestHandler<RunFloorStockReplenishmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RunFloorStockReplenishmentCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure<Guid>(Error.Validation("FloorStock.NoUser", "A replenishment must be run by a signed-in user."));

        var list = await dbContext.FloorStockLists.AsNoTracking()
            .Include(l => l.Lines)
            .FirstOrDefaultAsync(l => l.Id == request.FloorStockListId, cancellationToken);

        if (list is null)
            return Result.Failure<Guid>(Error.NotFound("FloorStock.NotFound", "That floor-stock list no longer exists."));

        if (!list.IsActive)
            return Result.Failure<Guid>(Error.Validation("FloorStock.Inactive", "That floor-stock list is not active."));

        var pharmacy = await dbContext.PharmacyLocations.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == list.PharmacyLocationId, cancellationToken);

        if (pharmacy is null)
            return Result.Failure<Guid>(Error.NotFound("PharmacyLocation.NotFound", "The serving pharmacy no longer exists."));

        if (pharmacy.WarehouseId == list.DestinationWarehouseId)
        {
            return Result.Failure<Guid>(Error.Validation(
                "FloorStock.SameWarehouse", "The ward's stock and the serving pharmacy cannot be the same store."));
        }

        var method = request.Method ?? list.Method;
        var figures = await FloorStockReader.ReadAsync(dbContext, clock, list, cancellationToken);
        var asOf = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);

        var candidates = list.Lines
            .Where(line => line.IsActive)
            .Where(line => request.OnlyProductIds is null || request.OnlyProductIds.Contains(line.MedicationProductId))
            .ToList();

        var transferLines = new List<StockTransferLineRequest>();
        var planned = new List<PlannedLine>();

        foreach (var line in candidates)
        {
            var onHand = figures.OnHand.GetValueOrDefault(line.InventoryItemId);
            var consumed = figures.Consumed.GetValueOrDefault(line.InventoryItemId);
            var wanted = FloorStockCalculator.Suggest(method, line, onHand, consumed);

            if (wanted <= 0)
                continue;

            // FEFO out of the serving pharmacy: fill the ask from the soonest-expiring eligible lots.
            var lots = await stockGateway.GetEligibleLotsAsync(
                line.InventoryItemId, pharmacy.WarehouseId, asOf, cancellationToken);

            var remaining = wanted;

            foreach (var lot in lots)
            {
                if (remaining <= 0)
                    break;

                var take = Math.Min(remaining, lot.AvailableQuantity);

                if (take <= 0)
                    continue;

                transferLines.Add(new StockTransferLineRequest(
                    line.InventoryItemId,
                    take,
                    lot.StockLotId,
                    lot.LotNumber,
                    lot.ExpiryDate,
                    pharmacy.WarehouseLocationId,
                    list.DestinationLocationId));

                planned.Add(new PlannedLine(line, onHand, consumed, take, lot.StockLotId, lot.LotNumber, lot.ExpiryDate));
                remaining -= take;
            }
        }

        if (transferLines.Count == 0)
        {
            return Result.Failure<Guid>(Error.Validation(
                "FloorStock.NothingToSend",
                "Nothing is below its level, or the serving pharmacy holds no eligible stock for the lines that are."));
        }

        var transfer = await stockGateway.CreateStockTransferAsync(
            new StockTransferRequest(
                pharmacy.WarehouseId,
                list.DestinationWarehouseId,
                transferLines,
                userId,
                ReferenceNumber: $"FLOOR-{list.WardId:N}"[..24],
                Notes: request.Notes),
            cancellationToken);

        if (transfer.IsFailure)
            return Result.Failure<Guid>(transfer.FirstError);

        var replenishment = FloorStockReplenishment.Create(
            list.Id, list.WardId, list.PharmacyLocationId, transfer.Value.Id, transfer.Value.Number,
            method, userId, clock.UtcNow, request.Notes);

        foreach (var p in planned)
        {
            replenishment.AddLine(
                p.Line.MedicationProductId, p.Line.InventoryItemId, p.OnHand, p.Line.ParQuantity, p.Line.MaxQuantity,
                p.Consumed, p.Quantity, p.StockLotId, p.LotNumber, p.ExpiryDate, p.Line.RequiresWitness);
        }

        dbContext.FloorStockReplenishments.Add(replenishment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(replenishment.Id);
    }

    private sealed record PlannedLine(
        FloorStockListLine Line,
        decimal OnHand,
        decimal Consumed,
        decimal Quantity,
        Guid? StockLotId,
        string? LotNumber,
        DateOnly? ExpiryDate);
}

// ---- Receiving it on the ward --------------------------------------------------------------------

public sealed record ConfirmFloorStockReceiptCommand(
    Guid ReplenishmentId,
    Guid? WitnessUserId = null,
    string? Notes = null) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:floor-stock:replenish";

    public string EntityName => "FloorStockReplenishment";

    public string? EntityId => ReplenishmentId.ToString();
}

/// <summary>
/// The ward signs for the delivery (spec §38, §47). A run carrying controlled or high-alert stock
/// needs a witness who is not the receiver, and the controlled lines are posted to the register so
/// the custody chain does not break at the ward door.
/// </summary>
public sealed class ConfirmFloorStockReceiptCommandHandler(
    IApplicationDbContext dbContext,
    IControlledDrugRegistrar controlledDrugRegistrar,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider clock)
    : IRequestHandler<ConfirmFloorStockReceiptCommand, Result>
{
    public async Task<Result> Handle(ConfirmFloorStockReceiptCommand request, CancellationToken cancellationToken)
    {
        if (currentUserService.UserId is not { } userId)
            return Result.Failure(Error.Validation("FloorStock.NoUser", "A receipt must be recorded by a signed-in user."));

        var replenishment = await dbContext.FloorStockReplenishments
            .Include(r => r.Lines)
            .FirstOrDefaultAsync(r => r.Id == request.ReplenishmentId, cancellationToken);

        if (replenishment is null)
            return Result.Failure(Error.NotFound("FloorStock.ReplenishmentNotFound", "That replenishment no longer exists."));

        try
        {
            replenishment.ConfirmReceipt(userId, request.WitnessUserId, clock.UtcNow, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("FloorStock.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("FloorStock.WitnessRequired", ex.Message));
        }

        // The custody chain follows the stock onto the ward (spec §22, §38): whichever lines are
        // controlled are posted to the register as IssueToWard, witnessed by the same person who
        // signed at the ward door.
        var registered = await controlledDrugRegistrar.RecordFloorStockIssueAsync(
            replenishment.PharmacyLocationId,
            replenishment.WardId,
            [.. replenishment.Lines],
            userId,
            replenishment.WitnessUserId,
            clock.UtcNow,
            cancellationToken);

        if (registered.IsFailure)
            return Result.Failure(registered.FirstError);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

// ---- Reading the runs ----------------------------------------------------------------------------

public sealed record FloorStockReplenishmentsQuery(
    Guid? FloorStockListId = null,
    Guid? WardId = null,
    bool OpenOnly = false,
    int Limit = 100) : IQuery<Result<IReadOnlyList<FloorStockReplenishmentDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:floor-stock:read";
}

public sealed class FloorStockReplenishmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<FloorStockReplenishmentsQuery, Result<IReadOnlyList<FloorStockReplenishmentDto>>>
{
    public async Task<Result<IReadOnlyList<FloorStockReplenishmentDto>>> Handle(
        FloorStockReplenishmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.FloorStockReplenishments.AsNoTracking().Include(r => r.Lines).AsQueryable();

        if (request.FloorStockListId is { } listId)
            query = query.Where(r => r.FloorStockListId == listId);

        if (request.WardId is { } wardId)
            query = query.Where(r => r.WardId == wardId);

        if (request.OpenOnly)
            query = query.Where(r => r.Status == FloorStockReplenishmentStatus.Dispatched);

        var runs = await query.Take(request.Limit <= 0 ? 100 : request.Limit).ToListAsync(cancellationToken);

        if (runs.Count == 0)
            return Result.Success<IReadOnlyList<FloorStockReplenishmentDto>>([]);

        var wardIds = runs.Select(r => r.WardId).Distinct().ToList();
        var wards = await dbContext.Wards.AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.NameEn, cancellationToken);

        var productIds = runs.SelectMany(r => r.Lines).Select(l => l.MedicationProductId).Distinct().ToList();

        var products = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where productIds.Contains(product.Id)
            select new { product.Id, product.Code, concept.GenericNameEn })
            .ToListAsync(cancellationToken);

        var productsById = products.ToDictionary(p => p.Id, p => (p.Code, p.GenericNameEn));

        var userIds = runs
            .SelectMany(r => new[] { (Guid?)r.RequestedByUserId, r.ReceivedByUserId, r.WitnessUserId })
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        var dtos = runs
            .OrderByDescending(r => r.RequestedAt)
            .Select(run => new FloorStockReplenishmentDto(
                run.Id,
                run.FloorStockListId,
                run.WardId,
                wards.GetValueOrDefault(run.WardId) ?? string.Empty,
                run.StockTransferId,
                run.StockTransferNumber,
                run.Method,
                run.Status,
                run.RequiresWitness,
                run.RequestedByUserId,
                users.GetValueOrDefault(run.RequestedByUserId),
                run.RequestedAt,
                run.ReceivedByUserId,
                run.ReceivedByUserId is { } receivedBy ? users.GetValueOrDefault(receivedBy) : null,
                run.WitnessUserId,
                run.WitnessUserId is { } witness ? users.GetValueOrDefault(witness) : null,
                run.ReceivedAt,
                run.Notes,
                run.Lines.Select(line =>
                {
                    var product = productsById.GetValueOrDefault(line.MedicationProductId);

                    return new FloorStockReplenishmentLineDto(
                        line.Id,
                        line.MedicationProductId,
                        product.Code ?? string.Empty,
                        product.GenericNameEn ?? string.Empty,
                        line.OnHandQuantity,
                        line.ParQuantity,
                        line.MaxQuantity,
                        line.ConsumedQuantity,
                        line.RequestedQuantity,
                        line.StockLotId,
                        line.LotNumber,
                        line.ExpiryDate,
                        line.RequiresWitness);
                }).ToList()))
            .ToList();

        return Result.Success<IReadOnlyList<FloorStockReplenishmentDto>>(dtos);
    }
}
