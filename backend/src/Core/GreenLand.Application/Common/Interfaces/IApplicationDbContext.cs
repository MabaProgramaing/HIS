using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Common.Interfaces;

public interface IApplicationDbContext
{
    DbSet<AppUser> AppUsers { get; }

    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<Item> Items { get; }

    DbSet<ItemCategory> ItemCategories { get; }

    DbSet<UnitOfMeasure> UnitsOfMeasure { get; }

    DbSet<Warehouse> Warehouses { get; }

    DbSet<WarehouseLocation> WarehouseLocations { get; }

    DbSet<InventoryTransaction> InventoryTransactions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
