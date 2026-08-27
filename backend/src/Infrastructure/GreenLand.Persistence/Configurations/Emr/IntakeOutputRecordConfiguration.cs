using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class IntakeOutputRecordConfiguration : IEntityTypeConfiguration<IntakeOutputRecord>
{
    public void Configure(EntityTypeBuilder<IntakeOutputRecord> builder)
    {
        builder.ToTable("IntakeOutputRecords", "emr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PatientId).IsRequired();
        builder.Property(r => r.EncounterId).IsRequired();
        builder.Property(r => r.Type).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.Category).HasMaxLength(50).IsRequired();
        builder.Property(r => r.AmountMl).HasPrecision(10, 2).IsRequired();
        builder.Property(r => r.RecordedAt).IsRequired();
        builder.Property(r => r.RecordedBy).IsRequired();
        builder.Property(r => r.Notes).HasMaxLength(1000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Encounter>().WithMany().HasForeignKey(r => r.EncounterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.RecordedBy).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ClinicalCatalogItem>().WithMany()
            .HasForeignKey(x => x.CategoryItemId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.PatientId, r.EncounterId, r.Type });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
