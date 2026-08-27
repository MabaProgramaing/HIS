using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class LaboratoryResultConfiguration : IEntityTypeConfiguration<LaboratoryResult>
{
    public void Configure(EntityTypeBuilder<LaboratoryResult> builder)
    {
        builder.ToTable("LaboratoryResults", "emr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PatientId).IsRequired();
        builder.Property(r => r.ClinicalOrderId).IsRequired();
        builder.Property(r => r.Domain).IsRequired().HasConversion<string>().HasMaxLength(24);
        builder.Property(r => r.TestName).HasMaxLength(300).IsRequired();
        builder.Property(r => r.Panel).HasMaxLength(300);
        builder.Property(r => r.SpecimenInfo).HasMaxLength(500);
        builder.Property(r => r.CollectedAt);
        builder.Property(r => r.ResultedAt);
        builder.Property(r => r.NumericResult).HasPrecision(18, 4);
        builder.Property(r => r.TextResult).HasMaxLength(2000);
        builder.Property(r => r.Unit).HasMaxLength(32);
        builder.Property(r => r.ReferenceRange).HasMaxLength(200);
        builder.Property(r => r.AbnormalFlag).IsRequired();
        builder.Property(r => r.CriticalFlag).IsRequired();
        builder.Property(r => r.Interpretation).HasMaxLength(1000);
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.PerformingLaboratory).HasMaxLength(300);
        builder.Property(r => r.Comments).HasMaxLength(2000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalOrder>().WithMany().HasForeignKey(r => r.ClinicalOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.VerifiedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.CriticalAcknowledgedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LaboratoryResult>().WithMany().HasForeignKey(r => r.CorrectsResultId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<LabTestDefinition>().WithMany()
            .HasForeignKey(x => x.LabTestDefinitionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.PatientId, r.Status });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
