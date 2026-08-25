using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class PerformanceImprovementPlanConfiguration : IEntityTypeConfiguration<PerformanceImprovementPlan>
{
    public void Configure(EntityTypeBuilder<PerformanceImprovementPlan> builder)
    {
        builder.ToTable("PerformanceImprovementPlans", "hr");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.Issue).HasMaxLength(2000).IsRequired();
        builder.Property(p => p.ExpectedImprovement).HasMaxLength(2000).IsRequired();
        builder.Property(p => p.SupportProvided).HasMaxLength(2000);
        builder.Property(p => p.StartDate).IsRequired();
        builder.Property(p => p.EndDate).IsRequired();
        builder.Property(p => p.Outcome).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.ClosureNotes).HasMaxLength(2000);

        builder.Property(p => p.CreatedAt).IsRequired();
        builder.Property(p => p.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(p => p.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(p => p.ManagerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany().HasForeignKey(p => p.HrRepresentativeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.EmployeeId);
        builder.HasIndex(p => p.Outcome);
        builder.HasIndex(p => p.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
