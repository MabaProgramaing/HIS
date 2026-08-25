using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class SafetyIncidentConfiguration : IEntityTypeConfiguration<SafetyIncident>
{
    public void Configure(EntityTypeBuilder<SafetyIncident> builder)
    {
        builder.ToTable("SafetyIncidents", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.IncidentType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(s => s.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.IncidentDateTime).IsRequired();
        builder.Property(s => s.Location).HasMaxLength(500);
        builder.Property(s => s.Description).HasMaxLength(4000).IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.RootCause).HasMaxLength(2000);
        builder.Property(s => s.CorrectiveActions).HasMaxLength(2000);
        builder.Property(s => s.PreventiveActions).HasMaxLength(2000);
        builder.Property(s => s.ClosureNotes).HasMaxLength(2000);

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(s => s.FacilityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(s => s.OrgUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(s => s.ReportedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(s => s.InjuredEmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(s => s.InvestigatorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ExposureIncident>().WithMany().HasForeignKey(s => s.LinkedExposureIncidentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.FacilityId);
        builder.HasIndex(s => s.Status);
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
