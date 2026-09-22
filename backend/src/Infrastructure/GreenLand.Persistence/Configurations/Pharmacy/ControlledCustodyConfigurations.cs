using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>The custody matrix: role x location x schedule x dates (spec §22; HIS-090).</summary>
public sealed class ControlledAuthorizationConfiguration : IEntityTypeConfiguration<ControlledAuthorization>
{
    public void Configure(EntityTypeBuilder<ControlledAuthorization> builder)
    {
        builder.ToTable("ControlledAuthorizations", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.EffectiveFrom).IsRequired();
        builder.Property(x => x.IsActive).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Role>().WithMany().HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ControlledCategoryItemId).OnDelete(DeleteBehavior.Restrict);

        // One live grant per (role, location, schedule); a withdrawn one stays for the history.
        builder.HasIndex(x => new { x.RoleId, x.PharmacyLocationId, x.ControlledCategoryItemId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false AND \"IsActive\" = true");
    }
}

/// <summary>The destruction chain of custody (spec §22; HIS-090).</summary>
public sealed class ControlledDestructionConfiguration : IEntityTypeConfiguration<ControlledDestruction>
{
    public void Configure(EntityTypeBuilder<ControlledDestruction> builder)
    {
        builder.ToTable("ControlledDestructions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.CollectedAt).IsRequired();
        builder.Property(x => x.DestructionStoreReference).HasMaxLength(200);
        builder.Property(x => x.CertificateReference).HasMaxLength(200);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.Ignore(x => x.IsWitnessedEndToEnd);

        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany().HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationProduct>().WithMany().HasForeignKey(x => x.MedicationProductId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.CollectedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.MethodItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.PharmacyLocationId, x.Status });
        builder.HasIndex(x => x.CollectedAt);
    }
}

/// <summary>The enhanced read audit: exports and patient-history views (spec §22, §47; HIS-090).</summary>
public sealed class ControlledAccessRecordConfiguration : IEntityTypeConfiguration<ControlledAccessRecord>
{
    public void Configure(EntityTypeBuilder<ControlledAccessRecord> builder)
    {
        builder.ToTable("ControlledAccessRecords", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.AccessedAt).IsRequired();
        builder.Property(x => x.RowCount).IsRequired();
        builder.Property(x => x.Format).HasMaxLength(16);
        // 64 hex characters of SHA-256 (HIS-116). Fixed length, so a truncated digest cannot be
        // mistaken for a short one.
        builder.Property(x => x.ContentHash).HasMaxLength(64);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Patient>().WithMany().HasForeignKey(x => x.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.ControlledCategoryItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.Kind, x.AccessedAt });
        // "Has this exact file been issued before?" is the question a regulator asks.
        builder.HasIndex(x => x.ContentHash);
        builder.HasIndex(x => x.PatientId);
        builder.HasIndex(x => x.UserId);
    }
}
