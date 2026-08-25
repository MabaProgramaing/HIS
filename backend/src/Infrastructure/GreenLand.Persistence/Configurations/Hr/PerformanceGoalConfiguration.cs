using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PerformanceGoalConfiguration : IEntityTypeConfiguration<PerformanceGoal>
{
    public void Configure(EntityTypeBuilder<PerformanceGoal> builder)
    {
        builder.ToTable("PerformanceGoals", "hr");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Level).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(g => g.Description).HasMaxLength(1000).IsRequired();
        builder.Property(g => g.Measurement).HasMaxLength(500).IsRequired();
        builder.Property(g => g.Target).HasMaxLength(500).IsRequired();
        builder.Property(g => g.Baseline).HasMaxLength(500);
        builder.Property(g => g.Weight).HasPrecision(5, 2).IsRequired();
        builder.Property(g => g.DueDate).IsRequired();
        builder.Property(g => g.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(g => g.ProgressPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(g => g.LatestEvidence).HasMaxLength(2000);
        builder.Property(g => g.ManagerRating).HasPrecision(4, 2);
        builder.Property(g => g.EmployeeRating).HasPrecision(4, 2);

        builder.Property(g => g.CreatedAt).IsRequired();
        builder.Property(g => g.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(g => g.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PerformanceReviewCycle>().WithMany().HasForeignKey(g => g.CycleId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(g => new { g.EmployeeId, g.CycleId });
        builder.HasIndex(g => g.Status);
        builder.HasIndex(g => g.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
