using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class WorkforcePlanningScenarioConfiguration : IEntityTypeConfiguration<WorkforcePlanningScenario>
{
    public void Configure(EntityTypeBuilder<WorkforcePlanningScenario> builder)
    {
        builder.ToTable("WorkforcePlanningScenarios", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.PeriodStart).IsRequired();
        builder.Property(s => s.PeriodEnd).IsRequired();
        builder.Property(s => s.AssumedAnnualAttritionRatePercent).HasPrecision(5, 2).IsRequired();
        builder.Property(s => s.PlannedNetHeadcountChange).IsRequired();
        builder.Property(s => s.AssumedAverageAnnualSalary).HasPrecision(18, 2);
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.Property(s => s.IsActive).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<Facility>().WithMany().HasForeignKey(s => s.FacilityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(s => s.OrgUnitId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => s.FacilityId);
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
