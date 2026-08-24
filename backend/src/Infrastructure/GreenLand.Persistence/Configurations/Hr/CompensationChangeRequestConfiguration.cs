using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class CompensationChangeRequestConfiguration : IEntityTypeConfiguration<CompensationChangeRequest>
{
    public void Configure(EntityTypeBuilder<CompensationChangeRequest> builder)
    {
        builder.ToTable("CompensationChangeRequests", "hr");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.ChangeType).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(r => r.CurrentSalary).HasPrecision(18, 2).IsRequired();
        builder.Property(r => r.ProposedSalary).HasPrecision(18, 2).IsRequired();
        builder.Property(r => r.EffectiveDate).IsRequired();
        builder.Property(r => r.Justification).HasMaxLength(2000);
        builder.Property(r => r.PerformanceScore).HasPrecision(5, 2);
        builder.Property(r => r.DepartmentBudgetAmount).HasPrecision(18, 2);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.CurrentStage).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.RejectionReason).HasMaxLength(1000);
        builder.Property(r => r.CancelledReason).HasMaxLength(1000);

        builder.Property(r => r.CreatedAt).IsRequired();
        builder.Property(r => r.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<EmploymentContract>().WithMany().HasForeignKey(r => r.ResultingContractId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.EmployeeId);
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
