using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.MedicationCatalog;

/// <summary>Which kind of row is missing its unit, because the fix for each is a different one.</summary>
public enum UnitlessQuantityKind
{
    /// <summary>A pharmacy order whose requested quantity has no unit.</summary>
    PharmacyOrder = 1,

    /// <summary>An ingredient use whose consumed quantity has no unit.</summary>
    CompoundingIngredientUse = 2,
}

public sealed record UnitlessQuantityRowDto(
    UnitlessQuantityKind Kind,
    Guid Id,
    Guid? PatientId,
    string Description,
    decimal Quantity,
    /// <summary>The unit the readers fall back to, so a reader can see what the row is being treated as meanwhile.</summary>
    Guid? AssumedUnitOfMeasureId,
    string? AssumedUnitName);

/// <summary>
/// The quantities still counted by convention rather than in a named unit (spec §5.2; HIS-110).
///
/// <para>
/// HIS-110 gave <c>PharmacyOrder.RequestedQuantity</c> and <c>CompoundingIngredientUse.Quantity</c> a
/// unit and backfilled every row it could infer one for. This lists the rest — the ones where the
/// inference had nothing to go on, which is almost always an order with no medication concept or a
/// concept with no preferred product.
/// </para>
///
/// <para>
/// It matters because a row without a unit is not broken, it is <em>assumed</em>: the readers fall
/// back to the product's default unit exactly as they did before, so nothing changes behaviour and
/// nothing announces itself. The assumption is right nearly always and silently wrong the once —
/// "30" against a 10-tablet box is 30 tablets to a prescriber and 30 boxes to a storeman. This is
/// the list of places where somebody still has to say which.
/// </para>
/// </summary>
public sealed record UnitlessQuantitiesQuery(int Limit = 200)
    : IQuery<Result<IReadOnlyList<UnitlessQuantityRowDto>>>, IRequirePermission
{
    public string PermissionCode => "pharmacy:medications:read";
}

public sealed class UnitlessQuantitiesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<UnitlessQuantitiesQuery, Result<IReadOnlyList<UnitlessQuantityRowDto>>>
{
    public async Task<Result<IReadOnlyList<UnitlessQuantityRowDto>>> Handle(
        UnitlessQuantitiesQuery request, CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(request.Limit, 1, 1000);

        // Only the live version of an order: a superseded version's quantity is history and nobody
        // is going to go back and unit it.
        var orders = await dbContext.PharmacyOrders.AsNoTracking()
            .Where(o => o.IsCurrentVersion && o.RequestedQuantity != null && o.QuantityUnitOfMeasureId == null)
            .Select(o => new
            {
                o.Id,
                o.PatientId,
                o.MedicationDisplay,
                o.ReceivedAt,
                Quantity = o.RequestedQuantity!.Value,
                // What the readers actually fall back to, which is not only the preferred product:
                // ProductUnitProfile.DefaultUnitOfMeasureId resolves against whichever product the
                // dispense picks, and "no preferred product" is the commonest reason a unit could
                // not be inferred in the first place. Preferred first, then any active product.
                AssumedUnitId = dbContext.MedicationProducts.AsNoTracking()
                    .Where(p => p.MedicationConceptId == o.MedicationConceptId && p.IsActive)
                    .OrderByDescending(p => p.IsPreferred)
                    .Select(p => p.DispensingUnitOfMeasureId)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        // Newest first, in memory: SQLite cannot order by a DateTimeOffset in SQL, and every dated
        // read in this codebase materialises before sorting for that reason.
        orders = [.. orders.OrderByDescending(o => o.ReceivedAt).Take(limit)];

        var uses = await dbContext.CompoundingIngredientUses.AsNoTracking()
            .Where(u => u.QuantityUnitOfMeasureId == null)
            .Take(limit)
            .Select(u => new
            {
                u.Id,
                u.Quantity,
                Display = dbContext.MedicationProducts.AsNoTracking()
                    .Where(p => p.Id == u.MedicationProductId)
                    .Select(p => p.BrandNameEn)
                    .FirstOrDefault(),
                PatientId = dbContext.CompoundedPreparations.AsNoTracking()
                    .Where(p => p.Id == u.CompoundedPreparationId)
                    .Select(p => p.PatientId)
                    .FirstOrDefault(),
                AssumedUnitId = dbContext.Items.AsNoTracking()
                    .Where(i => i.Id == u.InventoryItemId)
                    .Select(i => (Guid?)i.BaseUomId)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var unitIds = orders.Select(o => o.AssumedUnitId)
            .Concat(uses.Select(u => u.AssumedUnitId))
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var unitNames = unitIds.Count == 0
            ? []
            : await dbContext.UnitsOfMeasure.AsNoTracking()
                .Where(u => unitIds.Contains(u.Id))
                .Select(u => new { u.Id, u.Name })
                .ToDictionaryAsync(u => u.Id, u => u.Name, cancellationToken);

        string? NameOf(Guid? id) => id is { } value ? unitNames.GetValueOrDefault(value) : null;

        var rows = orders
            .Select(o => new UnitlessQuantityRowDto(
                UnitlessQuantityKind.PharmacyOrder, o.Id, o.PatientId, o.MedicationDisplay,
                o.Quantity, o.AssumedUnitId, NameOf(o.AssumedUnitId)))
            .Concat(uses.Select(u => new UnitlessQuantityRowDto(
                UnitlessQuantityKind.CompoundingIngredientUse, u.Id, u.PatientId, u.Display ?? string.Empty,
                u.Quantity, u.AssumedUnitId, NameOf(u.AssumedUnitId))))
            .ToList();

        return Result.Success<IReadOnlyList<UnitlessQuantityRowDto>>(rows);
    }
}
