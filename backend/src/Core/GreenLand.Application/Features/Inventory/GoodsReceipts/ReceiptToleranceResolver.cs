using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts;

/// <summary>
/// Finds the receipt tolerance in force, most specific policy winning.
///
/// Returns null when nothing is configured, and the caller then keeps the strict ceiling — ordered
/// plus bonus, not a unit more. That is what every receipt did before tolerances existed, so adding
/// this changes nothing until somebody sets a policy.
/// </summary>
public static class ReceiptToleranceResolver
{
    public static async Task<ReceiptTolerancePolicy?> ResolveAsync(
        IApplicationDbContext dbContext, Guid supplierId, Guid warehouseId, CancellationToken cancellationToken)
    {
        var policies = await dbContext.ReceiptTolerancePolicies.AsNoTracking()
            .Where(p => p.IsActive)
            .ToListAsync(cancellationToken);

        if (policies.Count == 0)
            return null;

        var facilityId = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.Id == warehouseId)
            .Select(w => w.FacilityId)
            .FirstOrDefaultAsync(cancellationToken);

        // Category is left out of the match deliberately: a receipt covers many lines and so many
        // categories, and a per-line tolerance would let one delivery be judged by several rules at
        // once. Supplier and facility are properties of the delivery itself.
        return policies
            .Where(p => p.ItemCategoryId is null && p.Matches(null, supplierId, facilityId))
            .OrderByDescending(p => p.Specificity)
            .FirstOrDefault();
    }
}
