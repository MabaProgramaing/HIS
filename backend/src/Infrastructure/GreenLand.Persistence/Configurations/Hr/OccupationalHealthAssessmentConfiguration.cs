using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class OccupationalHealthAssessmentConfiguration : IEntityTypeConfiguration<OccupationalHealthAssessment>
{
    public void Configure(EntityTypeBuilder<OccupationalHealthAssessment> builder)
    {
        builder.ToTable("OccupationalHealthAssessments", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.AssessmentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.ScheduledDate).IsRequired();
        builder.Property(a => a.Notes).HasMaxLength(1000);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.ConductedBy).HasMaxLength(200);
        builder.Property(a => a.FitnessStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.RestrictionDetails).HasMaxLength(1000);
        builder.Property(a => a.CancellationReason).HasMaxLength(1000);

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.EmployeeId);
        builder.HasIndex(a => a.NextAssessmentDueDate);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
