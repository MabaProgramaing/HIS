using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class DevelopmentActivityConfiguration : IEntityTypeConfiguration<DevelopmentActivity>
{
    public void Configure(EntityTypeBuilder<DevelopmentActivity> builder)
    {
        builder.ToTable("DevelopmentActivities", "hr");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Description).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.TargetDate).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.RowVersion).IsConcurrencyToken();

        builder.HasOne<CareerDevelopmentPlan>().WithMany().HasForeignKey(a => a.PlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<TrainingCourse>().WithMany().HasForeignKey(a => a.TrainingCourseId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.PlanId);
        builder.HasIndex(a => a.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
