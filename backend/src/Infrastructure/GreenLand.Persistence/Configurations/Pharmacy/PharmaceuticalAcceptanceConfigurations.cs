using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>
/// Pharmaceutical acceptance (HIS-077). One row per goods-receipt line -- the unique index is what
/// makes the event projector idempotent when the outbox redelivers a receipt.
/// </summary>
public sealed class PharmaceuticalAcceptanceConfiguration : IEntityTypeConfiguration<PharmaceuticalAcceptance>
{
    public void Configure(EntityTypeBuilder<PharmaceuticalAcceptance> builder)
    {
        builder.ToTable("PharmaceuticalAcceptances", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.ReceivedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Outcome).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Comments).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<GoodsReceipt>().WithMany().HasForeignKey(x => x.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<GoodsReceiptLine>().WithMany().HasForeignKey(x => x.GoodsReceiptLineId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Warehouse>().WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Manufacturer>().WithMany().HasForeignKey(x => x.ExpectedManufacturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Manufacturer>().WithMany().HasForeignKey(x => x.ReceivedManufacturerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.RejectionReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.GoodsReceiptLineId).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.Outcome, x.WarehouseId });
        builder.HasIndex(x => x.StockLotId);
        builder.HasIndex(x => x.GoodsReceiptId);
    }
}

/// <summary>One acceptance policy per facility, plus one enterprise row with no facility (HIS-077).</summary>
public sealed class PharmaceuticalAcceptancePolicyConfiguration : IEntityTypeConfiguration<PharmaceuticalAcceptancePolicy>
{
    public void Configure(EntityTypeBuilder<PharmaceuticalAcceptancePolicy> builder)
    {
        builder.ToTable("PharmaceuticalAcceptancePolicies", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Scope).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.FacilityId).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
