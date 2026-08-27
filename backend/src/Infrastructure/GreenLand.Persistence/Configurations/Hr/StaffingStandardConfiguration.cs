using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class StaffingStandardConfiguration : IEntityTypeConfiguration<StaffingStandard>
{
    public void Configure(EntityTypeBuilder<StaffingStandard> builder)
    {
        builder.ToTable("StaffingStandards", "hr");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.MetricType).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(s => s.WorkloadUnitsPerStaff).IsRequired().HasPrecision(18, 4);
        builder.Property(s => s.EffectiveFrom).IsRequired();
        builder.Property(s => s.IsActive).IsRequired();

        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.RowVersion).IsConcurrencyToken();

        builder.HasOne<OrgUnit>().WithMany().HasForeignKey(s => s.OrgUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Job>().WithMany().HasForeignKey(s => s.JobId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.OrgUnitId, s.JobId, s.MetricType });
        builder.HasIndex(s => s.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
