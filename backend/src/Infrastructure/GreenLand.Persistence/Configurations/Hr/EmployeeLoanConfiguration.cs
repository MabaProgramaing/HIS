using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GreenLand.Persistence.Configurations.Hr;

public sealed class EmployeeLoanConfiguration : IEntityTypeConfiguration<EmployeeLoan>
{
    public void Configure(EntityTypeBuilder<EmployeeLoan> builder)
    {
        builder.ToTable("EmployeeLoans", "hr");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.LoanType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.Principal).HasPrecision(18, 2).IsRequired();
        builder.Property(l => l.InterestRate).HasPrecision(5, 2);
        builder.Property(l => l.NumberOfInstallments).IsRequired();
        builder.Property(l => l.TotalRepayable).HasPrecision(18, 2).IsRequired();
        builder.Property(l => l.MonthlyInstallment).HasPrecision(18, 2).IsRequired();
        builder.Property(l => l.StartDate).IsRequired();
        builder.Property(l => l.Balance).HasPrecision(18, 2).IsRequired();
        builder.Property(l => l.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(l => l.Reason).HasMaxLength(1000);
        builder.Property(l => l.ApprovedBy).HasMaxLength(256);
        builder.Property(l => l.RejectionReason).HasMaxLength(1000);
        builder.Property(l => l.CancellationReason).HasMaxLength(1000);

        builder.Property(l => l.CreatedAt).IsRequired();
        builder.Property(l => l.RowVersion).IsConcurrencyToken();

        builder.HasOne<Employee>().WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.EmployeeId);
        builder.HasIndex(l => l.Status);
        builder.HasIndex(l => l.IsDeleted).HasFilter("\"IsDeleted\" = false");
    }
}
