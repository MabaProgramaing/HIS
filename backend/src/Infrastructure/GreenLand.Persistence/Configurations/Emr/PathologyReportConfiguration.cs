using GreenLand.Domain.Entities.Emr;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Emr;

public sealed class PathologyReportConfiguration : IEntityTypeConfiguration<PathologyReport>
{
    public void Configure(EntityTypeBuilder<PathologyReport> builder)
    {
        builder.ToTable("PathologyReports", "emr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.PatientId).IsRequired();
        builder.Property(r => r.ClinicalOrderId);
        builder.Property(r => r.SpecimenDescription).HasMaxLength(500).IsRequired();
        builder.Property(r => r.CollectedAt);
        builder.Property(r => r.GrossDescription).HasMaxLength(4000);
        builder.Property(r => r.MicroscopicDescription).HasMaxLength(4000);
        builder.Property(r => r.Diagnosis).HasMaxLength(2000);
        builder.Property(r => r.FinalInterpretation).HasMaxLength(2000);
        builder.Property(r => r.Status).IsRequired().HasConversion<string>().HasMaxLength(16);
        builder.Property(r => r.ReportedAt);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Patient>().WithMany().HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClinicalOrder>().WithMany().HasForeignKey(r => r.ClinicalOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.PathologistId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.PatientId, r.Status });
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
