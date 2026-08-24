using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class ExpenseClaimConfiguration : IEntityTypeConfiguration<ExpenseClaim>
{
    public void Configure(EntityTypeBuilder<ExpenseClaim> builder)
    {
        builder.ToTable("ExpenseClaims", "hr");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.ClaimNumber).HasMaxLength(64).IsRequired();
        builder.Property(c => c.Currency).HasMaxLength(3).IsRequired();
        builder.Property(c => c.TotalAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.CurrentStage).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.ReimbursementStatus).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.RejectionReason).HasMaxLength(1000);
        builder.Property(c => c.CancellationReason).HasMaxLength(1000);

        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<CostCenter>().WithMany().HasForeignKey(c => c.CostCenterId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => c.ClaimNumber).IsUnique();
        builder.HasIndex(c => c.EmployeeId);
        builder.HasIndex(c => c.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
