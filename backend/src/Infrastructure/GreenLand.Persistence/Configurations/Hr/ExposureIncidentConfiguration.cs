using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ExposureIncidentConfiguration : IEntityTypeConfiguration<ExposureIncident>
{
    public void Configure(EntityTypeBuilder<ExposureIncident> builder)
    {
        builder.ToTable("ExposureIncidents", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.ExposureType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(e => e.IncidentDateTime).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(4000).IsRequired();
        builder.Property(e => e.SourceDetails).HasMaxLength(1000);
        builder.Property(e => e.ImmediateActionTaken).HasMaxLength(2000).IsRequired();
        builder.Property(e => e.ReportedBy).HasMaxLength(200);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.AssessmentNotes).HasMaxLength(2000);
        builder.Property(e => e.ProphylaxisDetails).HasMaxLength(1000);
        builder.Property(e => e.WorkRestrictionDetails).HasMaxLength(1000);
        builder.Property(e => e.ClearedBy).HasMaxLength(200);
        builder.Property(e => e.ClosureNotes).HasMaxLength(2000);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.EmployeeId);
        builder.HasIndex(e => e.Status);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
