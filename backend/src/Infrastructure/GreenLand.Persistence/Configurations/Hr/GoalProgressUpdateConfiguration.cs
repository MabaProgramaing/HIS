using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class GoalProgressUpdateConfiguration : IEntityTypeConfiguration<GoalProgressUpdate>
{
    public void Configure(EntityTypeBuilder<GoalProgressUpdate> builder)
    {
        builder.ToTable("GoalProgressUpdates", "hr");

        builder.HasKey(u => u.Id);

        builder.Property(u => u.ProgressPercent).HasPrecision(5, 2).IsRequired();
        builder.Property(u => u.Evidence).HasMaxLength(2000);
        builder.Property(u => u.RecordedAt).IsRequired();

        builder.Property(u => u.CreatedAt).IsRequired();
        builder.Property(u => u.RowVersion).IsConcurrencyToken();

        builder.HasOne<PerformanceGoal>().WithMany().HasForeignKey(u => u.GoalId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(u => u.UpdatedById).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(u => u.GoalId);
        builder.HasIndex(u => u.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
