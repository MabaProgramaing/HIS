using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Mappings for medication returns, waste and destruction (spec §28, §48).</summary>
public sealed class PharmacyReturnConfiguration : IEntityTypeConfiguration<PharmacyReturn>
{
    public void Configure(EntityTypeBuilder<PharmacyReturn> builder)
    {
        builder.ToTable("PharmacyReturns", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Number).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ReturnedAt).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.StockCommitError).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Dispense>().WithMany().HasForeignKey(x => x.DispenseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyOrder>().WithMany().HasForeignKey(x => x.PharmacyOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReceivedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.WitnessUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReasonItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines).WithOne()
            .HasForeignKey(l => l.PharmacyReturnId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).HasField("_lines").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.Number).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.DispenseId, x.Status });
        builder.HasIndex(x => x.PatientId);
    }
}

public sealed class PharmacyReturnLineConfiguration : IEntityTypeConfiguration<PharmacyReturnLine>
{
    public void Configure(EntityTypeBuilder<PharmacyReturnLine> builder)
    {
        builder.ToTable("PharmacyReturnLines", "pharmacy");
        builder.Property(x => x.StockQuantity).HasPrecision(18, 4);

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Disposition).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.StockSourceKey).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<DispenseLine>().WithMany().HasForeignKey(x => x.DispenseLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryTransaction>().WithMany().HasForeignKey(x => x.InventoryTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.DispositionReasonItemId).OnDelete(DeleteBehavior.Restrict);

        // "How much of this dispense line has come back" is the question the return guard asks, so
        // the dispense line leads.
        builder.HasIndex(x => x.DispenseLineId);
        builder.HasIndex(x => x.PharmacyReturnId);
        builder.HasIndex(x => x.StockSourceKey).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}
