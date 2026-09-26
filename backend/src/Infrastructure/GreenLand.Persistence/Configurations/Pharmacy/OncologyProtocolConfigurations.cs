using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>The approved regimen library and the dose bands an order is judged against (HIS-113, spec §35).</summary>
public sealed class OncologyProtocolConfiguration : IEntityTypeConfiguration<OncologyProtocol>
{
    public void Configure(EntityTypeBuilder<OncologyProtocol> builder)
    {
        builder.ToTable("OncologyProtocols", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.TumourGroupItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.TreatmentIntentItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class OncologyProtocolVersionConfiguration : IEntityTypeConfiguration<OncologyProtocolVersion>
{
    public void Configure(EntityTypeBuilder<OncologyProtocolVersion> builder)
    {
        builder.ToTable("OncologyProtocolVersions", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.Reference).HasMaxLength(1000);
        builder.Property(x => x.Notes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<OncologyProtocol>().WithMany()
            .HasForeignKey(x => x.OncologyProtocolId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.PublishedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Days).WithOne()
            .HasForeignKey(d => d.OncologyProtocolVersionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Days).UsePropertyAccessMode(PropertyAccessMode.Field);

        // One row per protocol and version number, the same guard CompoundingFormulaVersion carries.
        builder.HasIndex(x => new { x.OncologyProtocolId, x.Version }).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => x.Status);
    }
}

public sealed class OncologyProtocolDayConfiguration : IEntityTypeConfiguration<OncologyProtocolDay>
{
    public void Configure(EntityTypeBuilder<OncologyProtocolDay> builder)
    {
        builder.ToTable("OncologyProtocolDays", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasMany(x => x.Bands).WithOne()
            .HasForeignKey(b => b.OncologyProtocolDayId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Bands).UsePropertyAccessMode(PropertyAccessMode.Field);

        // "Day 8 of this version" has to name one row, or the band check has two answers.
        builder.HasIndex(x => new { x.OncologyProtocolVersionId, x.DayNumber }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class OncologyProtocolDoseBandConfiguration : IEntityTypeConfiguration<OncologyProtocolDoseBand>
{
    public void Configure(EntityTypeBuilder<OncologyProtocolDoseBand> builder)
    {
        builder.ToTable("OncologyProtocolDoseBands", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Basis).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.PlannedDose).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.MinimumDose).HasPrecision(18, 4);
        builder.Property(x => x.MaximumDose).HasPrecision(18, 4);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GreenLand.Domain.Entities.Inventory.UnitOfMeasure>().WithMany()
            .HasForeignKey(x => x.DoseUnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.RouteItemId).OnDelete(DeleteBehavior.Restrict);

        // One band per drug per day: two ranges for the same cytotoxic on the same day is how a
        // check passes against the wrong one.
        builder.HasIndex(x => new { x.OncologyProtocolDayId, x.MedicationConceptId }).IsUnique().HasFilter("\"IsDeleted\" = false");
    }
}

public sealed class OncologyDoseBandCheckConfiguration : IEntityTypeConfiguration<OncologyDoseBandCheck>
{
    public void Configure(EntityTypeBuilder<OncologyDoseBandCheck> builder)
    {
        builder.ToTable("OncologyDoseBandChecks", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.OrderedDose).HasPrecision(18, 4).IsRequired();
        builder.Property(x => x.AllowedMinimum).HasPrecision(18, 4);
        builder.Property(x => x.AllowedMaximum).HasPrecision(18, 4);
        builder.Property(x => x.Verdict).HasConversion<string>().HasMaxLength(24).IsRequired();
        builder.Property(x => x.Explanation).HasMaxLength(1000);
        builder.Property(x => x.OverrideNotes).HasMaxLength(2000);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<CompoundingOrder>().WithMany()
            .HasForeignKey(x => x.CompoundingOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<OncologyProtocolDoseBand>().WithMany()
            .HasForeignKey(x => x.OncologyProtocolDoseBandId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationConcept>().WithMany()
            .HasForeignKey(x => x.MedicationConceptId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GreenLand.Domain.Entities.Inventory.UnitOfMeasure>().WithMany()
            .HasForeignKey(x => x.DoseUnitOfMeasureId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.OverrideReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.OverriddenByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany()
            .HasForeignKey(x => x.SecondCheckByUserId).OnDelete(DeleteBehavior.Restrict);

        // The release gate asks this for every chemotherapy batch.
        builder.HasIndex(x => new { x.CompoundingOrderId, x.Verdict });
    }
}
