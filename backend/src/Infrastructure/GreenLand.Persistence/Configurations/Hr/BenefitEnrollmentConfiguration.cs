using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class BenefitEnrollmentConfiguration : IEntityTypeConfiguration<BenefitEnrollment>
{
    public void Configure(EntityTypeBuilder<BenefitEnrollment> builder)
    {
        builder.ToTable("BenefitEnrollments", "hr");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EffectiveFrom).IsRequired();
        builder.Property(e => e.EmployerCostOverride).HasPrecision(18, 2);
        builder.Property(e => e.EmployeeCostOverride).HasPrecision(18, 2);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(e => e.TerminationReason).HasMaxLength(1000);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<BenefitPlan>().WithMany().HasForeignKey(e => e.BenefitPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EmployeeDependent>().WithMany().HasForeignKey(e => e.DependentId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.EmployeeId);
        builder.HasIndex(e => e.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
