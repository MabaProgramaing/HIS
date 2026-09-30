using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Pharmacy;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Pharmacy;

/// <summary>Label layouts per class and facility (HIS-081).</summary>
public sealed class PharmacyLabelTemplateConfiguration : IEntityTypeConfiguration<PharmacyLabelTemplate>
{
    public void Configure(EntityTypeBuilder<PharmacyLabelTemplate> builder)
    {
        builder.ToTable("PharmacyLabelTemplates", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
        builder.Property(x => x.NameAr).HasMaxLength(200);
        builder.Property(x => x.LabelClass).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.LanguageOrder).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(x => x.WidthMm).HasPrecision(6, 2).IsRequired();
        builder.Property(x => x.HeightMm).HasPrecision(6, 2).IsRequired();
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(x => new { x.LabelClass, x.FacilityId, x.IsDefault });
    }
}

/// <summary>Every label that came off a printer, and why a reprint happened (HIS-081).</summary>
public sealed class LabelPrintRecordConfiguration : IEntityTypeConfiguration<LabelPrintRecord>
{
    public void Configure(EntityTypeBuilder<LabelPrintRecord> builder)
    {
        builder.ToTable("LabelPrintRecords", "pharmacy");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.LabelClass).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(x => x.ReprintComment).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsConcurrencyToken();

        builder.HasOne<PharmacyLabelTemplate>().WithMany().HasForeignKey(x => x.PharmacyLabelTemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Dispense>().WithMany().HasForeignKey(x => x.DispenseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<DispenseLine>().WithMany().HasForeignKey(x => x.DispenseLineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PharmacyLocation>().WithMany().HasForeignKey(x => x.PharmacyLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany().HasForeignKey(x => x.ReprintReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(x => x.PrintedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.DispenseId);
        builder.HasIndex(x => new { x.IsReprint, x.PrintedAt });
    }
}
