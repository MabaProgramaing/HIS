using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Ward floor-stock lists (HIS-078): one approved list per ward, its lines owned by it.</summary>
public sealed class FloorStockListConfiguration : IEntityTypeConfiguration<FloorStockList>
{
    public void Configure(EntityTypeBuilder<FloorStockList> builder)
    {
        builder.ToTable("FloorStockLists", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Method).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.DestinationWarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<WarehouseLocation>().WithMany().HasForeignKey(x => x.DestinationLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ResponsibleNurseManagerUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(l => l.FloorStockListId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        // One active list per ward: two approved lists for the same trolley is two answers to
        // "what may this ward hold".
        builder.HasIndex(x => x.WardId).IsUnique().HasFilter("\"IsDeleted\" = false AND \"IsActive\" = true");
        builder.HasIndex(x => x.PharmacyLocationId);
    }
}

public sealed class FloorStockListLineConfiguration : IEntityTypeConfiguration<FloorStockListLine>
{
    public void Configure(EntityTypeBuilder<FloorStockListLine> builder)
    {
        builder.ToTable("FloorStockListLines", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ParQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.MaxQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.FloorStockListId, x.MedicationProductId });
    }
}

/// <summary>A ward top-up (HIS-078): the pharmacy's record of the decision and the custody handover.</summary>
public sealed class FloorStockReplenishmentConfiguration : IEntityTypeConfiguration<FloorStockReplenishment>
{
    public void Configure(EntityTypeBuilder<FloorStockReplenishment> builder)
    {
        builder.ToTable("FloorStockReplenishments", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.StockTransferNumber).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Method).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<FloorStockList>().WithMany().HasForeignKey(x => x.FloorStockListId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockTransfer>().WithMany().HasForeignKey(x => x.StockTransferId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReceivedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.WitnessUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines)
            .WithOne()
            .HasForeignKey(l => l.FloorStockReplenishmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => new { x.WardId, x.Status });
        builder.HasIndex(x => x.StockTransferId);
    }
}

public sealed class FloorStockReplenishmentLineConfiguration : IEntityTypeConfiguration<FloorStockReplenishmentLine>
{
    public void Configure(EntityTypeBuilder<FloorStockReplenishmentLine> builder)
    {
        builder.ToTable("FloorStockReplenishmentLines", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OnHandQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ParQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.MaxQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ConsumedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.RequestedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.FloorStockReplenishmentId);
    }
}
