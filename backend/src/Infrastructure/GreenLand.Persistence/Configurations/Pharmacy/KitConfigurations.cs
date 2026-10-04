using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Standard kit and cart contents (HIS-079).</summary>
public sealed class KitTemplateConfiguration : IEntityTypeConfiguration<MedicationKitTemplate>
{
    public void Configure(EntityTypeBuilder<MedicationKitTemplate> builder)
    {
        builder.ToTable("MedicationKitTemplates", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Lines).WithOne().HasForeignKey(l => l.KitTemplateId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class KitTemplateLineConfiguration : IEntityTypeConfiguration<MedicationKitTemplateLine>
{
    public void Configure(EntityTypeBuilder<MedicationKitTemplateLine> builder)
    {
        builder.ToTable("MedicationKitTemplateLines", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.KitTemplateId, x.MedicationProductId });
    }
}

/// <summary>One physical cart or kit, and the lots inside it (HIS-079).</summary>
public sealed class KitInstanceConfiguration : IEntityTypeConfiguration<MedicationKit>
{
    public void Configure(EntityTypeBuilder<MedicationKit> builder)
    {
        builder.ToTable("MedicationKits", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.SealNumber).HasMaxLength(32);
        builder.Property(x => x.LocationNote).HasMaxLength(200);
        builder.Property(x => x.ProcedureReference).HasMaxLength(64);
        builder.Property(x => x.UseReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationKitTemplate>().WithMany().HasForeignKey(x => x.KitTemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Ward>().WithMany().HasForeignKey(x => x.WardId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(x => x.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.SealedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.SealBrokenByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReconciledByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.ReconciliationWitnessUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Components).WithOne().HasForeignKey(c => c.KitInstanceId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Components).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.Status, x.WardId });
        builder.HasIndex(x => x.EarliestComponentExpiry);
    }
}

public sealed class KitComponentConfiguration : IEntityTypeConfiguration<MedicationKitComponent>
{
    public void Configure(EntityTypeBuilder<MedicationKitComponent> builder)
    {
        builder.ToTable("MedicationKitComponents", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.UsedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.ReturnedQuantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.LotNumber).HasMaxLength(64);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Item>().WithMany().HasForeignKey(x => x.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StockLot>().WithMany().HasForeignKey(x => x.StockLotId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.KitInstanceId);
        builder.HasIndex(x => x.StockLotId);
    }
}
