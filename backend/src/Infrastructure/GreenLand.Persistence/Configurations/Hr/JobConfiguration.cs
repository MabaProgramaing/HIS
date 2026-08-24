using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.ToTable("Jobs", "hr");

        builder.HasKey(j => j.Id);

        builder.Property(j => j.Code).HasMaxLength(64).IsRequired();
        builder.Property(j => j.Name).HasMaxLength(300).IsRequired();
        builder.Property(j => j.ArabicName).HasMaxLength(300);
        builder.Property(j => j.JobFunction).HasMaxLength(200);
        builder.Property(j => j.JobCategory).HasMaxLength(200);
        builder.Property(j => j.JobLevel).HasMaxLength(200);
        builder.Property(j => j.CareerLevel).HasMaxLength(200);
        builder.Property(j => j.Description).HasMaxLength(4000);
        builder.Property(j => j.Responsibilities).HasMaxLength(4000);
        builder.Property(j => j.RequiredQualifications).HasMaxLength(4000);
        builder.Property(j => j.RequiredEducation).HasMaxLength(1000);
        builder.Property(j => j.RequiredSkills).HasMaxLength(4000);
        builder.Property(j => j.WorkingConditions).HasMaxLength(2000);
        builder.Property(j => j.PhysicalRequirements).HasMaxLength(2000);
        builder.Property(j => j.RiskClassification).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(j => j.IsActive).IsRequired();

        builder.Property(j => j.CreatedAt).IsRequired();
        builder.Property(j => j.RowVersion).IsConcurrencyToken();

        builder.HasOne<JobFamily>()
            .WithMany()
            .HasForeignKey(j => j.JobFamilyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<JobGrade>()
            .WithMany()
            .HasForeignKey(j => j.JobGradeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(j => j.Code).IsUnique();
        builder.HasIndex(j => j.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
