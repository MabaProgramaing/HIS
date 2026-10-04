using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Picking;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ProcedureTemplates;

// ---- DTOs ------------------------------------------------------------------------------------

/// <summary>
/// One item a procedure will need, with what the store can actually cover (spec §10.3). Kit
/// components appear as their own rows — that is what "exploded" means, and it is the only way the
/// availability figures mean anything, since the components are what is actually stocked.
/// </summary>
public sealed record ProcedureDemandLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal RequiredQuantity,
    bool IsMandatory,
    // FromKitId is set when this row came from exploding a kit rather than a direct template line.
    Guid? FromKitId,
    string? FromKitName,
    decimal AvailableQuantity,
    decimal EligibleQuantity,
    decimal ShortageQuantity,
    string? SuggestedLotNumber,
    DateOnly? SuggestedExpiryDate);

public sealed record ProcedureDemandDto(
    Guid ProcedureTemplateId,
    string ProcedureCode,
    string TemplateName,
    int TemplateVersionNumber,
    DateOnly VersionEffectiveDate,
    Guid WarehouseId,
    string WarehouseName,
    int LineCount,
    int ShortageCount,
    bool HasMandatoryShortage,
    IReadOnlyList<ProcedureDemandLineDto> Lines);

// ---- Calculate demand -----------------------------------------------------------------------------

public sealed record CalculateProcedureMaterialDemandQuery(
    Guid ProcedureTemplateId,
    Guid WarehouseId,
    int? TemplateVersionNumber = null,
    DateOnly? AsOfDate = null,
    int Multiplier = 1) : IQuery<Result<ProcedureDemandDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
    public string PermissionCode => "inventory:procedure-templates:read";
}

/// <summary>
/// Works out what a planned procedure will consume and whether the store can cover it (spec §10.3).
///
/// Version selection is the subtle part. Given an explicit version number it uses that; given a date
/// it resolves the protocol that was in force then; given neither it uses the current published one.
/// A procedure performed under an older protocol must resolve to that protocol, not today's — for
/// audit, cost analysis, and answering what should have been used.
///
/// Availability is reported twice on purpose: <c>AvailableQuantity</c> is everything on the shelf,
/// <c>EligibleQuantity</c> is what picking would actually release once expiry, recall, quarantine and
/// shelf-life rules are applied. Shortage is measured against the eligible figure, because that is
/// the number that determines whether the case can go ahead.
/// </summary>
public sealed class CalculateProcedureMaterialDemandQueryHandler(
    IApplicationDbContext dbContext,
    IPickLotSuggestionService suggestionService)
    : IRequestHandler<CalculateProcedureMaterialDemandQuery, Result<ProcedureDemandDto>>
{
    public async Task<Result<ProcedureDemandDto>> Handle(
        CalculateProcedureMaterialDemandQuery request, CancellationToken cancellationToken)
    {
        if (request.Multiplier <= 0)
            return Result.Failure<ProcedureDemandDto>(Error.Validation("ProcedureDemand.InvalidMultiplier", "Multiplier must be positive."));

        var template = await dbContext.ProcedureTemplates
            .AsNoTracking()
            .Include(t => t.Versions).ThenInclude(v => v.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.ProcedureTemplateId, cancellationToken);

        if (template is null)
            return Result.Failure<ProcedureDemandDto>(Error.NotFound("ProcedureTemplate.NotFound", $"Template '{request.ProcedureTemplateId}' was not found."));

        var version = ResolveVersion(template, request.TemplateVersionNumber, request.AsOfDate);

        if (version is null)
        {
            return Result.Failure<ProcedureDemandDto>(Error.NotFound(
                "ProcedureTemplate.NoApplicableVersion",
                "This template has no published version applicable to the requested version or date."));
        }

        // A warehouse outside the caller's facility is the same NotFound an unknown id gets.
        var warehouse = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == request.WarehouseId)
            .InFacility(dbContext, request.FacilityId, w => w.Id)
            .Select(w => new { w.Id, w.Name })
            .FirstOrDefaultAsync(cancellationToken);

        if (warehouse is null)
            return Result.Failure<ProcedureDemandDto>(Error.Validation("ProcedureDemand.InvalidWarehouse", "The specified warehouse does not exist."));

        var demand = await ExplodeAsync(dbContext, version, request.Multiplier, cancellationToken);

        if (demand.Count == 0)
            return Result.Failure<ProcedureDemandDto>(Error.Conflict("ProcedureDemand.NothingRequired", "This template version requires no materials."));

        var itemIds = demand.Select(d => d.ItemId).Distinct().ToList();

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var kitIds = demand.Where(d => d.FromKitId.HasValue).Select(d => d.FromKitId!.Value).Distinct().ToList();

        var kitNames = await dbContext.LogicalKits.AsNoTracking()
            .Where(k => kitIds.Contains(k.Id))
            .Select(k => new { k.Id, k.Name })
            .ToDictionaryAsync(k => k.Id, k => k.Name, cancellationToken);

        var lines = new List<ProcedureDemandLineDto>();

        foreach (var required in demand)
        {
            var suggestion = await suggestionService.SuggestAsync(
                required.ItemId, request.WarehouseId, required.Quantity, cancellationToken: cancellationToken);

            // Everything on the shelf, versus what picking would actually let out.
            var onShelf = suggestion.Lots.Sum(l => l.AvailableQuantity)
                          + suggestion.Ineligible.Sum(l => l.AvailableQuantity);

            var eligible = suggestion.CoveredQuantity;
            var best = suggestion.Lots.FirstOrDefault();

            lines.Add(new ProcedureDemandLineDto(
                required.ItemId,
                items[required.ItemId].Code,
                items[required.ItemId].Name,
                items[required.ItemId].ArabicName,
                required.Quantity,
                required.IsMandatory,
                required.FromKitId,
                required.FromKitId is { } kitId ? kitNames.GetValueOrDefault(kitId) : null,
                onShelf,
                eligible,
                Math.Max(0m, required.Quantity - eligible),
                best?.LotNumber,
                best?.ExpiryDate));
        }

        var shortages = lines.Where(l => l.ShortageQuantity > 0).ToList();

        return Result.Success(new ProcedureDemandDto(
            template.Id, template.ProcedureCode, template.Name,
            version.VersionNumber, version.EffectiveDate,
            warehouse.Id, warehouse.Name,
            lines.Count, shortages.Count, shortages.Any(l => l.IsMandatory),
            lines.OrderBy(l => l.ItemCode).ToList()));
    }

    /// <summary>Explicit version wins; then the one in force on the given date; then the current published one.</summary>
    internal static ProcedureTemplateVersion? ResolveVersion(
        ProcedureTemplate template, int? versionNumber, DateOnly? asOfDate) =>
        versionNumber is { } number
            ? template.Versions.FirstOrDefault(v => v.VersionNumber == number)
            : asOfDate is { } date
                ? template.VersionInForceOn(date)
                : template.CurrentVersion;

    internal sealed record RequiredMaterial(Guid ItemId, decimal Quantity, bool IsMandatory, Guid? FromKitId);

    /// <summary>
    /// Turns template lines into item-level demand, replacing each kit line with its components
    /// (spec §11.1). Components of the same item from different sources are summed, because the
    /// store cares how much is needed in total, not which line asked for it.
    /// </summary>
    internal static async Task<List<RequiredMaterial>> ExplodeAsync(
        IApplicationDbContext dbContext, ProcedureTemplateVersion version, int multiplier, CancellationToken cancellationToken)
    {
        var kitIds = version.Lines.Where(l => l.LogicalKitId.HasValue).Select(l => l.LogicalKitId!.Value).Distinct().ToList();

        var kitComponents = kitIds.Count == 0
            ? []
            : await dbContext.KitComponents.AsNoTracking()
                .Where(c => kitIds.Contains(c.LogicalKitId))
                .Select(c => new { c.LogicalKitId, c.ItemId, c.Quantity, c.IsMandatory })
                .ToListAsync(cancellationToken);

        var required = new List<RequiredMaterial>();

        foreach (var line in version.Lines)
        {
            if (line.LogicalKitId is { } kitId)
            {
                foreach (var component in kitComponents.Where(c => c.LogicalKitId == kitId))
                {
                    required.Add(new RequiredMaterial(
                        component.ItemId,
                        component.Quantity * line.StandardQuantity * multiplier,
                        // A component is only truly mandatory when both the kit line and the
                        // component itself are.
                        line.IsMandatory && component.IsMandatory,
                        kitId));
                }

                continue;
            }

            required.Add(new RequiredMaterial(line.ItemId, line.StandardQuantity * multiplier, line.IsMandatory, null));
        }

        return required
            .GroupBy(r => r.ItemId)
            .Select(g => new RequiredMaterial(
                g.Key,
                g.Sum(r => r.Quantity),
                g.Any(r => r.IsMandatory),
                g.Select(r => r.FromKitId).FirstOrDefault(id => id is not null)))
            .ToList();
    }
}

// ---- Reserve the materials -------------------------------------------------------------------------

public sealed record ReserveProcedureMaterialsCommand(
    Guid ProcedureTemplateId,
    Guid WarehouseId,
    int? TemplateVersionNumber = null,
    Guid? ProcedureReferenceId = null,
    DateTimeOffset? ExpiresAt = null,
    int Multiplier = 1,
    bool MandatoryOnly = true) : ICommand<Result<int>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:reservations:write";

    public string EntityName => "StockReservation";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];
}

/// <summary>
/// Holds a procedure's materials so the case is not undermined by another ward drawing the same stock
/// (spec §10.3). Reservations are created directly rather than by calling the reservation command
/// per line, because a partially-reserved theatre case is worse than none: the surgeon believes the
/// stock is held when only some of it is. Everything commits in the one pipeline transaction.
///
/// Optional components are skipped by default: holding stock for something the case may not use is
/// how a store ends up with phantom shortages.
/// </summary>
public sealed class ReserveProcedureMaterialsCommandHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUserService,
    IPickLotSuggestionService suggestionService)
    : IRequestHandler<ReserveProcedureMaterialsCommand, Result<int>>
{
    public async Task<Result<int>> Handle(ReserveProcedureMaterialsCommand request, CancellationToken cancellationToken)
    {
        if (request.Multiplier <= 0)
            return Result.Failure<int>(Error.Validation("ProcedureDemand.InvalidMultiplier", "Multiplier must be positive."));

        var template = await dbContext.ProcedureTemplates
            .Include(t => t.Versions).ThenInclude(v => v.Lines)
            .FirstOrDefaultAsync(t => t.Id == request.ProcedureTemplateId, cancellationToken);

        if (template is null)
            return Result.Failure<int>(Error.NotFound("ProcedureTemplate.NotFound", $"Template '{request.ProcedureTemplateId}' was not found."));

        var version = CalculateProcedureMaterialDemandQueryHandler.ResolveVersion(
            template, request.TemplateVersionNumber, asOfDate: null);

        if (version is null)
            return Result.Failure<int>(Error.NotFound("ProcedureTemplate.NoApplicableVersion", "This template has no published version to reserve against."));

        var demand = await CalculateProcedureMaterialDemandQueryHandler.ExplodeAsync(
            dbContext, version, request.Multiplier, cancellationToken);

        if (request.MandatoryOnly)
            demand = demand.Where(d => d.IsMandatory).ToList();

        if (demand.Count == 0)
            return Result.Failure<int>(Error.Conflict("ProcedureDemand.NothingToReserve", "This template version requires no materials to reserve."));

        // Verify every line can be held before holding any of them: a half-reserved case gives false
        // confidence that the theatre is stocked.
        foreach (var required in demand.InLockOrder(d => (d.ItemId, request.WarehouseId)))
        {
            // Locks are taken in the one canonical order (HIS-183): one warehouse here, so the order is by item. Two concurrent callers
            // walking the same lines in different sequences could otherwise each hold the lock the
            // other needs. Transaction-scoped locks are never released mid-loop, so a fixed sequence
            // is all that is required -- the acquisition stays where it was.
            await concurrencyLock.AcquireAsync(required.ItemId, request.WarehouseId, cancellationToken);

            var suggestion = await suggestionService.SuggestAsync(
                required.ItemId, request.WarehouseId, required.Quantity, cancellationToken: cancellationToken);

            if (suggestion.CoveredQuantity < required.Quantity)
            {
                var itemCode = await dbContext.Items.AsNoTracking()
                    .Where(i => i.Id == required.ItemId).Select(i => i.Code).FirstAsync(cancellationToken);

                return Result.Failure<int>(Error.Conflict(
                    "ProcedureDemand.InsufficientStock",
                    $"Cannot reserve {required.Quantity} of {itemCode}; only {suggestion.CoveredQuantity} is eligible."));
            }
        }

        foreach (var required in demand)
        {
            var number = await documentNumberGenerator.GenerateAsync("RSV", cancellationToken);

            var reservation = StockReservation.Create(
                _ => number, required.ItemId, request.WarehouseId, required.Quantity,
                ReservationType.Procedure, ReservationStrength.Hard,
                request.ProcedureReferenceId, "Procedure", currentUserService.UserId,
                expiresAt: request.ExpiresAt,
                notes: $"{template.ProcedureCode} v{version.VersionNumber}");

            await unitOfWork.Repository<StockReservation>().AddAsync(reservation, cancellationToken);

            await Features.Inventory.Reservations.ReservationLedger.PostHoldAsync(
                unitOfWork, dbContext, reservation, required.Quantity, hold: true, cancellationToken);
        }

        template.RaiseMaterialsReserved(
            request.ProcedureReferenceId, request.WarehouseId, demand.Count, demand.Sum(d => d.Quantity));

        unitOfWork.Repository<ProcedureTemplate>().Update(template);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(demand.Count);
    }
}
