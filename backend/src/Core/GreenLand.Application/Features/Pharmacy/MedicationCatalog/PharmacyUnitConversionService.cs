using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Pharmacy.MedicationCatalog;

/// <summary>
/// The units a product can be counted in and how they relate (spec §5.2, HIS-071): the Inventory
/// item's stock-keeping unit, the pack, the dispensing unit and the administration unit, with every
/// conversion the product and the item declare. Built once per product and handed to
/// <see cref="IPharmacyUnitConversionService"/> to do arithmetic with.
/// </summary>
public sealed record ProductUnitProfile(
    Guid MedicationProductId,
    Guid InventoryItemId,
    Guid StockUnitOfMeasureId,
    Guid? PackageUnitOfMeasureId,
    Guid? DispensingUnitOfMeasureId,
    Guid? AdministrationUnitOfMeasureId,
    IReadOnlyList<UnitConversionEdge> Conversions)
{
    /// <summary>The unit a bare pharmacy quantity is in when the caller names none: the dispensing unit, else the stock unit.</summary>
    public Guid DefaultUnitOfMeasureId => DispensingUnitOfMeasureId ?? StockUnitOfMeasureId;
}

/// <summary>1 <see cref="FromUomId"/> = <see cref="Factor"/> × <see cref="ToUomId"/>; <see cref="Source"/> says who defined it.</summary>
public sealed record UnitConversionEdge(Guid FromUomId, Guid ToUomId, decimal Factor, UnitConversionSource Source);

public enum UnitConversionSource
{
    /// <summary>An <see cref="ItemUnitConversion"/> on the Inventory item -- the one source when both define the same pair.</summary>
    Inventory = 1,

    /// <summary>Declared on the <see cref="MedicationProduct"/> (units per package, administration units per dispensing unit).</summary>
    Product = 2,
}

/// <summary>A quantity together with the unit it is counted in -- what every pharmacy quantity is stored as (HIS-071).</summary>
public sealed record UnitQuantity(decimal Quantity, Guid UnitOfMeasureId);

/// <summary>
/// Converts pharmacy quantities between a product's units and into the Inventory item's stock unit,
/// so a dispense of 20 tablets against a 10-tablet box issues 2 packs to the ledger rather than 20
/// of something the ledger does not count in (spec §5.2, §8). Reuses the item's own
/// <see cref="ItemUnitConversion"/>s wherever it defines them -- one source of truth for a factor --
/// and falls back to what the product declares.
/// </summary>
public interface IPharmacyUnitConversionService
{
    Task<Result<ProductUnitProfile>> GetProfileAsync(Guid medicationProductId, CancellationToken cancellationToken);

    /// <summary>Converts between any two units the profile connects; the identity conversion always succeeds.</summary>
    Result<decimal> Convert(ProductUnitProfile profile, decimal quantity, Guid fromUomId, Guid toUomId);

    /// <summary>A pharmacy quantity (in <paramref name="unitOfMeasureId"/>, or the profile's default unit when null) as the ledger counts it.</summary>
    Result<decimal> ToStockUnits(ProductUnitProfile profile, decimal quantity, Guid? unitOfMeasureId);

    /// <summary>A pharmacy quantity in the product's dispensing unit -- the unit dispense lines and order balances are kept in.</summary>
    Result<decimal> ToDispensingUnits(ProductUnitProfile profile, decimal quantity, Guid? unitOfMeasureId);
}

public sealed class PharmacyUnitConversionService(IApplicationDbContext dbContext) : IPharmacyUnitConversionService
{
    public async Task<Result<ProductUnitProfile>> GetProfileAsync(Guid medicationProductId, CancellationToken cancellationToken)
    {
        var product = await dbContext.MedicationProducts.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == medicationProductId, cancellationToken);

        if (product is null)
        {
            return Result.Failure<ProductUnitProfile>(Error.NotFound(
                "MedicationProduct.NotFound", "The requested product does not exist."));
        }

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == product.InventoryItemId)
            .Select(i => new { i.BaseUomId })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
        {
            return Result.Failure<ProductUnitProfile>(Error.Conflict(
                "MedicationProduct.InventoryItemMissing", "The product's Inventory item no longer exists."));
        }

        var itemConversions = await dbContext.ItemUnitConversions.AsNoTracking()
            .Where(c => c.ItemId == product.InventoryItemId && c.IsActive)
            .OrderByDescending(c => c.EffectiveDate)
            .Select(c => new { c.FromUomId, c.ToUomId, c.Factor })
            .ToListAsync(cancellationToken);

        return Result.Success(Build(product, item.BaseUomId, itemConversions.Select(c => (c.FromUomId, c.ToUomId, c.Factor))));
    }

    /// <summary>
    /// Pure assembly, exposed so the profile a handler already has the rows for can be built without
    /// another round trip. Inventory edges are taken first; a product edge for a pair Inventory
    /// already defines (in either direction) is dropped -- the item's factor is the one that counts.
    /// </summary>
    public static ProductUnitProfile Build(
        MedicationProduct product, Guid stockUnitOfMeasureId, IEnumerable<(Guid FromUomId, Guid ToUomId, decimal Factor)> itemConversions)
    {
        var edges = new List<UnitConversionEdge>();
        var covered = new HashSet<(Guid, Guid)>();

        foreach (var (from, to, factor) in itemConversions)
        {
            if (factor <= 0 || from == to || !covered.Add((from, to)))
                continue;

            covered.Add((to, from));
            edges.Add(new UnitConversionEdge(from, to, factor, UnitConversionSource.Inventory));
        }

        foreach (var (from, to, factor) in product.DeclaredConversions())
        {
            if (factor <= 0 || !covered.Add((from, to)))
                continue;

            covered.Add((to, from));
            edges.Add(new UnitConversionEdge(from, to, factor, UnitConversionSource.Product));
        }

        return new ProductUnitProfile(
            product.Id,
            product.InventoryItemId,
            stockUnitOfMeasureId,
            product.PackageUnitOfMeasureId,
            product.DispensingUnitOfMeasureId,
            product.AdministrationUnitOfMeasureId,
            edges);
    }

    public Result<decimal> Convert(ProductUnitProfile profile, decimal quantity, Guid fromUomId, Guid toUomId)
    {
        if (fromUomId == toUomId)
            return Result.Success(quantity);

        var factor = FactorBetween(profile, fromUomId, toUomId);

        return factor is { } f
            ? Result.Success(quantity * f.Numerator / f.Denominator)
            : Result.Failure<decimal>(Error.Validation(
                "MedicationProduct.NoUnitConversion",
                "The product defines no conversion between those units; add it on the product or the Inventory item."));
    }

    public Result<decimal> ToStockUnits(ProductUnitProfile profile, decimal quantity, Guid? unitOfMeasureId) =>
        Convert(profile, quantity, unitOfMeasureId ?? profile.DefaultUnitOfMeasureId, profile.StockUnitOfMeasureId);

    public Result<decimal> ToDispensingUnits(ProductUnitProfile profile, decimal quantity, Guid? unitOfMeasureId) =>
        Convert(profile, quantity, unitOfMeasureId ?? profile.DefaultUnitOfMeasureId, profile.DefaultUnitOfMeasureId);

    /// <summary>
    /// Breadth-first over the conversion graph, each edge usable both ways (1 from = f to, so 1 to =
    /// 1/f from). The graph is three or four nodes, so the shortest path is the only sensible one and
    /// there is nothing to weigh; a pair no path joins is a configuration gap, reported as such.
    /// The factor is carried as numerator/denominator and divided once, so 24 tablets of a 12-pack
    /// is exactly 2 and not 1.999…: a dispense must never post a fractional pack by rounding.
    /// </summary>
    private static (decimal Numerator, decimal Denominator)? FactorBetween(ProductUnitProfile profile, Guid fromUomId, Guid toUomId)
    {
        var factors = new Dictionary<Guid, (decimal Numerator, decimal Denominator)> { [fromUomId] = (1m, 1m) };
        var queue = new Queue<Guid>();
        queue.Enqueue(fromUomId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            var soFar = factors[current];

            foreach (var edge in profile.Conversions)
            {
                if (edge.FromUomId == current && !factors.ContainsKey(edge.ToUomId))
                {
                    factors[edge.ToUomId] = (soFar.Numerator * edge.Factor, soFar.Denominator);
                    queue.Enqueue(edge.ToUomId);
                }
                else if (edge.ToUomId == current && !factors.ContainsKey(edge.FromUomId))
                {
                    factors[edge.FromUomId] = (soFar.Numerator, soFar.Denominator * edge.Factor);
                    queue.Enqueue(edge.FromUomId);
                }

                if (factors.TryGetValue(toUomId, out var found))
                    return found;
            }
        }

        return null;
    }
}
