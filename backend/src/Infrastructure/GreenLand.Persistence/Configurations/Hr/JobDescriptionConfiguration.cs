using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class JobDescriptionConfiguration : IEntityTypeConfiguration<JobDescription>
{
    public void Configure(EntityTypeBuilder<JobDescription> builder)
    {
        builder.ToTable("JobDescriptions", "hr");

        builder.HasKey(j => j.Id);

        builder.Property(j => j.Purpose).HasMaxLength(2000).IsRequired();
        builder.Property(j => j.Duties).HasMaxLength(4000);
        builder.Property(j => j.Responsibilities).HasMaxLength(4000);
        builder.Property(j => j.Authorities).HasMaxLength(2000);
        builder.Property(j => j.ReportingRelationships).HasMaxLength(1000);
        builder.Property(j => j.RequiredEducation).HasMaxLength(2000);
        builder.Property(j => j.RequiredExperience).HasMaxLength(2000);
        builder.Property(j => j.RequiredSkills).HasMaxLength(2000);
        builder.Property(j => j.RequiredCertifications).HasMaxLength(2000);
        builder.Property(j => j.RequiredLicenses).HasMaxLength(2000);
        builder.Property(j => j.RequiredCompetencies).HasMaxLength(2000);
        builder.Property(j => j.Kpis).HasMaxLength(2000);
        builder.Property(j => j.PhysicalRequirements).HasMaxLength(2000);
        builder.Property(j => j.WorkingConditions).HasMaxLength(2000);
        builder.Property(j => j.RiskExposure).HasMaxLength(2000);
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(j => j.CreatedAt).IsRequired();
        builder.Property(j => j.RowVersion).IsConcurrencyToken();

        builder.HasOne<Job>().WithMany().HasForeignKey(j => j.JobId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JobDescription>().WithMany().HasForeignKey(j => j.SupersedesJobDescriptionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(j => j.JobId);
        builder.HasIndex(j => j.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
