using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PipObjectiveConfiguration : IEntityTypeConfiguration<PipObjective>
{
    public void Configure(EntityTypeBuilder<PipObjective> builder)
    {
        builder.ToTable("PipObjectives", "hr");

        builder.HasKey(o => o.Id);

        builder.Property(o => o.Description).HasMaxLength(1000).IsRequired();
        builder.Property(o => o.TargetDate).IsRequired();
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.RowVersion).IsConcurrencyToken();

        builder.HasOne<PerformanceImprovementPlan>().WithMany().HasForeignKey(o => o.PlanId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(o => o.PlanId);
        builder.HasIndex(o => o.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
