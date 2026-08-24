using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class MedicationReconciliationConfiguration : IEntityTypeConfiguration<MedicationReconciliation>
{
    public void Configure(EntityTypeBuilder<MedicationReconciliation> builder)
    {
        builder.ToTable("MedicationReconciliations", "emr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PatientId).IsRequired();
        builder.Property(r => r.EncounterId).IsRequired();
        builder.Property(r => r.MedicationOrderId).IsRequired();
        builder.Property(r => r.TransitionType).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(r => r.Classification).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.Property(r => r.PerformedBy).IsRequired();
        builder.Property(r => r.PerformedAt).IsRequired();

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(r => r.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<MedicationOrder>().WithMany().HasForeignKey(r => r.MedicationOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.PerformedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.PatientId, r.MedicationOrderId });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
