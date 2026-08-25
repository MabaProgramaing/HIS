using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CareerDevelopmentPlanConfiguration : IEntityTypeConfiguration<CareerDevelopmentPlan>
{
    public void Configure(EntityTypeBuilder<CareerDevelopmentPlan> builder)
    {
        builder.ToTable("CareerDevelopmentPlans", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.CareerGoal).HasMaxLength(2000).IsRequired();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Notes).HasMaxLength(2000);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Position>().WithMany().HasForeignKey(p => p.TargetPositionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.EmployeeId);
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
