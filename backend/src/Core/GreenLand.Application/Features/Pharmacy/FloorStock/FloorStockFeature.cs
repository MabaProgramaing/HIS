using FluentValidation;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.FloorStock;

// ---- DTOs ----------------------------------------------------------------------------------------

public sealed record FloorStockListLineDto(
    Guid Id,
    Guid MedicationProductId,
    string ProductCode,
    string BrandNameEn,
    Guid MedicationConceptId,
    string MedicationGenericName,
    Guid InventoryItemId,
    string ItemCode,
    decimal ParQuantity,
    decimal MaxQuantity,
    bool RequiresWitness,
    bool IsControlled,
    bool IsHighAlert,
    bool IsActive);

public sealed record FloorStockListDto(
    Guid Id,
    Guid WardId,
    string WardCode,
    string WardNameEn,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    Guid DestinationWarehouseId,
    string DestinationWarehouseName,
    Guid? DestinationLocationId,
    Guid? ResponsibleNurseManagerUserId,
    string? ResponsibleNurseManagerName,
    FloorStockReplenishmentMethod Method,
    int ConsumptionWindowDays,
    bool RequiresWitnessOnReceipt,
    bool IsActive,
    string? Notes,
    IReadOnlyList<FloorStockListLineDto> Lines);

/// <summary>One line of the ward's floor stock as it stands now: what is there against what should be.</summary>
public sealed record FloorStockStatusLineDto(
    Guid FloorStockListLineId,
    Guid MedicationProductId,
    string ProductCode,
    string BrandNameEn,
    string MedicationGenericName,
    Guid InventoryItemId,
    string ItemCode,
    decimal OnHandQuantity,
    decimal ParQuantity,
    decimal MaxQuantity,
    decimal VarianceToPar,
    decimal ConsumedInWindow,
    decimal SuggestedQuantity,
    bool IsBelowPar,
    bool RequiresWitness,
    bool IsControlled,
    bool IsHighAlert,
    DateOnly? EarliestExpiry);

public sealed record FloorStockStatusDto(
    Guid FloorStockListId,
    Guid WardId,
    string WardNameEn,
    Guid PharmacyLocationId,
    string PharmacyLocationName,
    FloorStockReplenishmentMethod Method,
    int ConsumptionWindowDays,
    bool RequiresWitnessOnReceipt,
    DateTimeOffset AsOf,
    IReadOnlyList<FloorStockStatusLineDto> Lines);

public sealed record FloorStockReplenishmentLineDto(
    Guid Id,
    Guid MedicationProductId,
    string ProductCode,
    string MedicationGenericName,
    decimal OnHandQuantity,
    decimal ParQuantity,
    decimal MaxQuantity,
    decimal ConsumedQuantity,
    decimal RequestedQuantity,
    Guid? StockLotId,
    string? LotNumber,
    DateOnly? ExpiryDate,
    bool RequiresWitness);

public sealed record FloorStockReplenishmentDto(
    Guid Id,
    Guid FloorStockListId,
    Guid WardId,
    string WardNameEn,
    Guid StockTransferId,
    string StockTransferNumber,
    FloorStockReplenishmentMethod Method,
    FloorStockReplenishmentStatus Status,
    bool RequiresWitness,
    Guid RequestedByUserId,
    string? RequestedByName,
    DateTimeOffset RequestedAt,
    Guid? ReceivedByUserId,
    string? ReceivedByName,
    Guid? WitnessUserId,
    string? WitnessName,
    DateTimeOffset? ReceivedAt,
    string? Notes,
    IReadOnlyList<FloorStockReplenishmentLineDto> Lines);

// ---- The arithmetic ------------------------------------------------------------------------------

/// <summary>
/// What a ward should be sent (spec §38). Kept apart from the handler so the two rules can be read,
/// and tested, without a database: par-level tops the ward back up to par; consumption-based replaces
/// what it actually used. Both respect the ward's ceiling, because the failure mode of floor stock is
/// not running out — it is a trolley holding six months of a drug that expires in three.
/// </summary>
public static class FloorStockCalculator
{
    public static decimal Suggest(
        FloorStockReplenishmentMethod method,
        FloorStockListLine line,
        decimal onHand,
        decimal consumedInWindow) =>
        method switch
        {
            FloorStockReplenishmentMethod.ConsumptionBased => line.ConsumptionTopUp(onHand, consumedInWindow),
            _ => line.ParTopUp(onHand),
        };
}

// ---- Reading the list ----------------------------------------------------------------------------

public sealed record FloorStockListsQuery(Guid? WardId = null, Guid? PharmacyLocationId = null, bool ActiveOnly = true)
    : IQuery<Result<IReadOnlyList<FloorStockListDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:floor-stock:read";
}

public sealed class FloorStockListsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<FloorStockListsQuery, Result<IReadOnlyList<FloorStockListDto>>>
{
    public async Task<Result<IReadOnlyList<FloorStockListDto>>> Handle(
        FloorStockListsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.FloorStockLists.AsNoTracking().Include(l => l.Lines).AsQueryable();

        if (request.ActiveOnly)
            query = query.Where(l => l.IsActive);

        if (request.WardId is { } wardId)
            query = query.Where(l => l.WardId == wardId);

        if (request.PharmacyLocationId is { } locationId)
            query = query.Where(l => l.PharmacyLocationId == locationId);

        var lists = await query.ToListAsync(cancellationToken);

        if (lists.Count == 0)
            return Result.Success<IReadOnlyList<FloorStockListDto>>([]);

        var context = await ReadContextAsync(dbContext, lists, cancellationToken);

        return Result.Success<IReadOnlyList<FloorStockListDto>>(lists.Select(list => ToDto(list, context)).ToList());
    }

    internal sealed record Context(
        IReadOnlyDictionary<Guid, (string Code, string NameEn)> Wards,
        IReadOnlyDictionary<Guid, string> PharmacyLocations,
        IReadOnlyDictionary<Guid, string> Warehouses,
        IReadOnlyDictionary<Guid, (string Code, string BrandNameEn, Guid ConceptId, string GenericName, bool IsControlled, bool IsHighAlert)> Products,
        IReadOnlyDictionary<Guid, string> Items,
        IReadOnlyDictionary<Guid, string> Users);

    internal static async Task<Context> ReadContextAsync(
        IApplicationDbContext dbContext, IReadOnlyList<FloorStockList> lists, CancellationToken cancellationToken)
    {
        var wardIds = lists.Select(l => l.WardId).Distinct().ToList();
        var locationIds = lists.Select(l => l.PharmacyLocationId).Distinct().ToList();
        var warehouseIds = lists.Select(l => l.DestinationWarehouseId).Distinct().ToList();
        var productIds = lists.SelectMany(l => l.Lines).Select(l => l.MedicationProductId).Distinct().ToList();
        var itemIds = lists.SelectMany(l => l.Lines).Select(l => l.InventoryItemId).Distinct().ToList();
        var userIds = lists.Select(l => l.ResponsibleNurseManagerUserId).OfType<Guid>().Distinct().ToList();

        var wards = await dbContext.Wards.AsNoTracking()
            .Where(w => wardIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => (w.Code, w.NameEn), cancellationToken);

        var locations = await dbContext.PharmacyLocations.AsNoTracking()
            .Where(l => locationIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.NameEn, cancellationToken);

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .ToDictionaryAsync(w => w.Id, w => w.Name, cancellationToken);

        var products = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where productIds.Contains(product.Id)
            select new { product.Id, product.Code, product.BrandNameEn, ConceptId = concept.Id, concept.GenericNameEn, concept.IsControlled, concept.IsHighAlert })
            .ToListAsync(cancellationToken);

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .ToDictionaryAsync(i => i.Id, i => i.Code, cancellationToken);

        var users = await dbContext.AppUsers.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Name.FullName, cancellationToken);

        return new Context(
            wards,
            locations,
            warehouses,
            products.ToDictionary(p => p.Id, p => (p.Code, p.BrandNameEn, p.ConceptId, p.GenericNameEn, p.IsControlled, p.IsHighAlert)),
            items,
            users);
    }

    internal static FloorStockListDto ToDto(FloorStockList list, Context context)
    {
        var ward = context.Wards.GetValueOrDefault(list.WardId);

        return new FloorStockListDto(
            list.Id,
            list.WardId,
            ward.Code ?? string.Empty,
            ward.NameEn ?? string.Empty,
            list.PharmacyLocationId,
            context.PharmacyLocations.GetValueOrDefault(list.PharmacyLocationId) ?? string.Empty,
            list.DestinationWarehouseId,
            context.Warehouses.GetValueOrDefault(list.DestinationWarehouseId) ?? string.Empty,
            list.DestinationLocationId,
            list.ResponsibleNurseManagerUserId,
            list.ResponsibleNurseManagerUserId is { } managerId ? context.Users.GetValueOrDefault(managerId) : null,
            list.Method,
            list.ConsumptionWindowDays,
            list.RequiresWitnessOnReceipt,
            list.IsActive,
            list.Notes,
            list.Lines
                .Where(line => line.IsActive)
                .Select(line =>
                {
                    var product = context.Products.GetValueOrDefault(line.MedicationProductId);

                    return new FloorStockListLineDto(
                        line.Id,
                        line.MedicationProductId,
                        product.Code ?? string.Empty,
                        product.BrandNameEn ?? string.Empty,
                        product.ConceptId,
                        product.GenericName ?? string.Empty,
                        line.InventoryItemId,
                        context.Items.GetValueOrDefault(line.InventoryItemId) ?? string.Empty,
                        line.ParQuantity,
                        line.MaxQuantity,
                        line.RequiresWitness,
                        product.IsControlled,
                        product.IsHighAlert,
                        line.IsActive);
                })
                .ToList());
    }
}

// ---- Saving the list -----------------------------------------------------------------------------

public sealed record FloorStockLineInput(Guid MedicationProductId, decimal ParQuantity, decimal MaxQuantity);

public sealed record SaveFloorStockListCommand(
    Guid? Id,
    Guid WardId,
    Guid PharmacyLocationId,
    Guid DestinationWarehouseId,
    Guid? DestinationLocationId,
    Guid? ResponsibleNurseManagerUserId,
    FloorStockReplenishmentMethod Method,
    int ConsumptionWindowDays,
    IReadOnlyList<FloorStockLineInput> Lines,
    string? Notes = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "pharmacy:floor-stock:govern";

    public string EntityName => "FloorStockList";
}

public sealed class SaveFloorStockListCommandValidator : AbstractValidator<SaveFloorStockListCommand>
{
    public SaveFloorStockListCommandValidator()
    {
        RuleFor(x => x.WardId).NotEmpty();
        RuleFor(x => x.PharmacyLocationId).NotEmpty();
        RuleFor(x => x.DestinationWarehouseId).NotEmpty();
        RuleFor(x => x.ConsumptionWindowDays).InclusiveBetween(1, 90);
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.MedicationProductId).NotEmpty();
            line.RuleFor(l => l.ParQuantity).GreaterThan(0);
            line.RuleFor(l => l.MaxQuantity).GreaterThan(0);
        });
    }
}

/// <summary>
/// Approves (or re-approves) what a ward may hold. The witness rule per line is taken from the
/// catalogue at approval time and stored on the line, so a later edit to a medication cannot quietly
/// relax a list somebody signed off.
/// </summary>
public sealed class SaveFloorStockListCommandHandler(
    IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<SaveFloorStockListCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SaveFloorStockListCommand request, CancellationToken cancellationToken)
    {
        var productIds = request.Lines.Select(l => l.MedicationProductId).Distinct().ToList();

        var products = await (
            from product in dbContext.MedicationProducts.AsNoTracking()
            join concept in dbContext.MedicationConcepts.AsNoTracking() on product.MedicationConceptId equals concept.Id
            where productIds.Contains(product.Id)
            select new { product.Id, product.InventoryItemId, concept.IsControlled, concept.IsHighAlert })
            .ToListAsync(cancellationToken);

        if (products.Count != productIds.Count)
            return Result.Failure<Guid>(Error.Validation("FloorStock.InvalidProduct", "One or more products do not exist."));

        var list = request.Id is { } id
            ? await dbContext.FloorStockLists.Include(l => l.Lines).FirstOrDefaultAsync(l => l.Id == id, cancellationToken)
            : null;

        if (request.Id is not null && list is null)
            return Result.Failure<Guid>(Error.NotFound("FloorStock.NotFound", "That floor-stock list no longer exists."));

        try
        {
            if (list is null)
            {
                list = FloorStockList.Create(
                    request.WardId, request.PharmacyLocationId, request.DestinationWarehouseId,
                    request.DestinationLocationId, request.ResponsibleNurseManagerUserId,
                    request.Method, request.ConsumptionWindowDays, request.Notes);

                dbContext.FloorStockLists.Add(list);
            }
            else
            {
                list.SetDestination(request.PharmacyLocationId, request.DestinationWarehouseId, request.DestinationLocationId);
                list.Update(request.ResponsibleNurseManagerUserId, request.Method, request.ConsumptionWindowDays, request.Notes);
                list.Activate();
            }

            var keep = new HashSet<Guid>();

            foreach (var input in request.Lines)
            {
                var product = products.First(p => p.Id == input.MedicationProductId);
                var requiresWitness = product.IsControlled || product.IsHighAlert;
                var existing = list.Lines.FirstOrDefault(l => l.MedicationProductId == input.MedicationProductId && l.IsActive);

                if (existing is null)
                {
                    existing = list.AddLine(
                        input.MedicationProductId, product.InventoryItemId, input.ParQuantity, input.MaxQuantity, requiresWitness);

                    // A client-keyed child added to an already-tracked parent is inferred as Modified
                    // rather than Added, which updates a row that was never inserted (HIS-079).
                    dbContext.FloorStockListLines.Add(existing);
                }
                else
                {
                    existing.UpdateLevels(input.ParQuantity, input.MaxQuantity, requiresWitness);
                }

                keep.Add(existing.Id);
            }

            // A product taken off the approved list stops being floor stock; the row stays for history.
            foreach (var dropped in list.Lines.Where(l => l.IsActive && !keep.Contains(l.Id)).ToList())
                list.RemoveLine(dropped.Id);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FloorStock.Invalid", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Validation("FloorStock.Invalid", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(list.Id);
    }
}

// ---- Status --------------------------------------------------------------------------------------

public sealed record FloorStockStatusQuery(Guid FloorStockListId)
    : IQuery<Result<FloorStockStatusDto>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:floor-stock:read";
}

/// <summary>
/// What the ward holds right now, from Inventory's balances (spec §38: never a hidden quantity), with
/// the variance against par and what a run would propose today.
/// </summary>
public sealed class FloorStockStatusQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<FloorStockStatusQuery, Result<FloorStockStatusDto>>
{
    public async Task<Result<FloorStockStatusDto>> Handle(FloorStockStatusQuery request, CancellationToken cancellationToken)
    {
        var list = await dbContext.FloorStockLists.AsNoTracking()
            .Include(l => l.Lines)
            .FirstOrDefaultAsync(l => l.Id == request.FloorStockListId, cancellationToken);

        if (list is null)
            return Result.Failure<FloorStockStatusDto>(Error.NotFound("FloorStock.NotFound", "That floor-stock list no longer exists."));

        var reader = await FloorStockReader.ReadAsync(dbContext, clock, list, cancellationToken);
        var context = await FloorStockListsQueryHandler.ReadContextAsync(dbContext, [list], cancellationToken);
        var ward = context.Wards.GetValueOrDefault(list.WardId);

        var lines = list.Lines
            .Where(line => line.IsActive)
            .Select(line =>
            {
                var product = context.Products.GetValueOrDefault(line.MedicationProductId);
                var onHand = reader.OnHand.GetValueOrDefault(line.InventoryItemId);
                var consumed = reader.Consumed.GetValueOrDefault(line.InventoryItemId);

                return new FloorStockStatusLineDto(
                    line.Id,
                    line.MedicationProductId,
                    product.Code ?? string.Empty,
                    product.BrandNameEn ?? string.Empty,
                    product.GenericName ?? string.Empty,
                    line.InventoryItemId,
                    context.Items.GetValueOrDefault(line.InventoryItemId) ?? string.Empty,
                    onHand,
                    line.ParQuantity,
                    line.MaxQuantity,
                    onHand - line.ParQuantity,
                    consumed,
                    FloorStockCalculator.Suggest(list.Method, line, onHand, consumed),
                    onHand < line.ParQuantity,
                    line.RequiresWitness,
                    product.IsControlled,
                    product.IsHighAlert,
                    reader.EarliestExpiry.GetValueOrDefault(line.InventoryItemId));
            })
            .OrderByDescending(l => l.IsBelowPar)
            .ThenBy(l => l.MedicationGenericName)
            .ToList();

        return Result.Success(new FloorStockStatusDto(
            list.Id,
            list.WardId,
            ward.NameEn ?? string.Empty,
            list.PharmacyLocationId,
            context.PharmacyLocations.GetValueOrDefault(list.PharmacyLocationId) ?? string.Empty,
            list.Method,
            list.ConsumptionWindowDays,
            list.RequiresWitnessOnReceipt,
            clock.UtcNow,
            lines));
    }
}

/// <summary>
/// The two Inventory figures a floor-stock decision needs: what the ward holds, and what left the
/// ward over the look-back window. Shared by the status query and the replenishment run so the screen
/// and the run cannot disagree.
/// </summary>
internal static class FloorStockReader
{
    internal sealed record Figures(
        IReadOnlyDictionary<Guid, decimal> OnHand,
        IReadOnlyDictionary<Guid, decimal> Consumed,
        IReadOnlyDictionary<Guid, DateOnly?> EarliestExpiry);

    internal static async Task<Figures> ReadAsync(
        IApplicationDbContext dbContext, IDateTimeProvider clock, FloorStockList list, CancellationToken cancellationToken)
    {
        var itemIds = list.Lines.Where(l => l.IsActive).Select(l => l.InventoryItemId).Distinct().ToList();

        if (itemIds.Count == 0)
            return new Figures(new Dictionary<Guid, decimal>(), new Dictionary<Guid, decimal>(), new Dictionary<Guid, DateOnly?>());

        var balances = await dbContext.StockBalances.AsNoTracking()
            .Where(b => itemIds.Contains(b.ItemId)
                        && b.WarehouseId == list.DestinationWarehouseId
                        && b.StockStatus == StockStatus.Available
                        && (list.DestinationLocationId == null || b.LocationId == list.DestinationLocationId))
            .Select(b => new { b.ItemId, b.StockLotId, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var onHand = balances
            .GroupBy(b => b.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(b => b.QuantityOnHand));

        var lotIds = balances.Select(b => b.StockLotId).OfType<Guid>().Distinct().ToList();

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => lotIds.Contains(l.Id))
            .Select(l => new { l.Id, l.ItemId, l.ExpiryDate })
            .ToListAsync(cancellationToken);

        var earliestExpiry = lots
            .Where(l => l.ExpiryDate != null)
            .GroupBy(l => l.ItemId)
            .ToDictionary(g => g.Key, g => (DateOnly?)g.Min(l => l.ExpiryDate!.Value));

        // What the ward used: outbound consumption from the ward's own warehouse. Read after
        // materialisation because SQLite cannot compare a DateTimeOffset in SQL -- the standing
        // convention for every windowed read in this codebase.
        var since = clock.UtcNow.AddDays(-list.ConsumptionWindowDays);

        var movements = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => itemIds.Contains(t.ItemId)
                        && t.WarehouseId == list.DestinationWarehouseId
                        && (t.Type == InventoryTransactionType.Issue
                            || t.Type == InventoryTransactionType.NegativeAdjustment))
            .Select(t => new { t.ItemId, t.Quantity, t.CreatedAt })
            .ToListAsync(cancellationToken);

        var consumed = movements
            .Where(t => t.CreatedAt >= since)
            .GroupBy(t => t.ItemId)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Quantity));

        return new Figures(onHand, consumed, earliestExpiry);
    }
}
