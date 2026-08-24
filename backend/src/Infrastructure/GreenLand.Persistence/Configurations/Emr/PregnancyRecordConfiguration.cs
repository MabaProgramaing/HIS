using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class PregnancyRecordConfiguration : IEntityTypeConfiguration<PregnancyRecord>
{
    public void Configure(EntityTypeBuilder<PregnancyRecord> builder)
    {
        builder.ToTable("PregnancyRecords", "emr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PatientId).IsRequired();
        builder.Property(r => r.LastMenstrualPeriodDate);
        builder.Property(r => r.EstimatedDueDate).IsRequired();
        builder.Property(r => r.Gravidity).IsRequired();
        builder.Property(r => r.Parity).IsRequired();
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.ConcludedDate);
        builder.Property(r => r.Outcome).HasMaxLength(2000);
        builder.Property(r => r.Notes).HasMaxLength(2000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.PatientId, r.Status });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
