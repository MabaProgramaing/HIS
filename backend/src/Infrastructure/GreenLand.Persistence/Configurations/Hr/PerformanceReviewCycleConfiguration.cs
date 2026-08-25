using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PerformanceReviewCycleConfiguration : IEntityTypeConfiguration<PerformanceReviewCycle>
{
    public void Configure(EntityTypeBuilder<PerformanceReviewCycle> builder)
    {
        builder.ToTable("PerformanceReviewCycles", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.StartDate).IsRequired();
        builder.Property(c => c.EndDate).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.GoalsWeight).HasPrecision(5, 2).IsRequired();
        builder.Property(c => c.CompetenciesWeight).HasPrecision(5, 2).IsRequired();
        builder.Property(c => c.BehaviorWeight).HasPrecision(5, 2).IsRequired();
        builder.Property(c => c.AttendanceWeight).HasPrecision(5, 2).IsRequired();

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasIndex(c => c.Status);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
