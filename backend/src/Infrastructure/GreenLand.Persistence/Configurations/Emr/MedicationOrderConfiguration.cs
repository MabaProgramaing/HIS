using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class MedicationOrderConfiguration : IEntityTypeConfiguration<MedicationOrder>
{
    public void Configure(EntityTypeBuilder<MedicationOrder> builder)
    {
        builder.ToTable("MedicationOrders", "emr");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.PatientId).IsRequired();
        builder.Property(m => m.EncounterId).IsRequired();
        builder.Property(m => m.MedicationName).HasMaxLength(300).IsRequired();
        builder.Property(m => m.GenericName).HasMaxLength(300);
        builder.Property(m => m.Brand).HasMaxLength(300);
        builder.Property(m => m.Strength).HasMaxLength(100);
        builder.Property(m => m.Dose).HasMaxLength(100).IsRequired();
        builder.Property(m => m.Route).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(m => m.Frequency).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Duration).HasMaxLength(100);
        builder.Property(m => m.Timing).HasMaxLength(200);
        builder.Property(m => m.StartDate).IsRequired();
        builder.Property(m => m.EndDate);
        builder.Property(m => m.Indication).HasMaxLength(500);
        builder.Property(m => m.PrescriberId).IsRequired();
        builder.Property(m => m.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(m => m.Source).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(m => m.Instructions).HasMaxLength(2000);
        builder.Property(m => m.DiscontinuationReason).HasMaxLength(1000);

        builder.Property(m => m.CreatedAt).IsRequired();
        builder.Property(m => m.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(m => m.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(m => m.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(m => m.PrescriberId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<MedicationDefinition>().WithMany()
            .HasForeignKey(x => x.MedicationDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.DoseUnitItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.FrequencyItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.DiscontinuationReasonItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Diagnosis>().WithMany()
            .HasForeignKey(x => x.IndicationDiagnosisId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(m => new { m.PatientId, m.Status });
        builder.HasIndex(m => m.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
